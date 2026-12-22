using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Modules.Stats;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Destruction
{
    /// <summary>A character that can lose limbs: the ones already off and the damage each one took.</summary>
    public sealed class DismemberState
    {
        internal DismemberState(object obj) => Object = obj;

        public object Object { get; }
        public Limbs Severed { get; internal set; }
        internal readonly double[] wounds = new double[LimbInfo.Count];

        /// <summary>Damage a limb took so far (Wounds).</summary>
        public double WoundOf(Limb limb) => wounds[(int)limb];
    }

    /// <summary>An object that breaks: its health and whether it is in pieces.</summary>
    public sealed class DestructibleState
    {
        internal DestructibleState(object obj, double health)
        {
            Object = obj;
            Health = health;
        }

        public object Object { get; }
        public double Health { get; internal set; }
        public bool Broken { get; internal set; }
        /// <summary>Host time it is whole again (infinity: never by itself).</summary>
        public double RespawnAt { get; internal set; } = double.PositiveInfinity;
    }

    /// <summary>
    /// Dismemberment and destructible objects of one Host. Hits (from the Shooter, the Melee module or an Instruction)
    /// land at a point: on a character they wound the limb there until it comes off (or only on the killing blow), on a
    /// destructible they take its health until it breaks into pieces, and it can come back after a while. Losing a lethal
    /// limb (the head, a leg) empties the character's health through the Stats module. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class DestructionService
    {
        readonly Host host;
        readonly Random random = new Random();
        readonly Dictionary<object, DismemberState> bodies = new Dictionary<object, DismemberState>();
        readonly Dictionary<object, DestructibleState> things = new Dictionary<object, DestructibleState>();
        readonly List<DestructibleState> order = new List<DestructibleState>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();

        DestructionService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static DestructionService Of(Host host) => host.Service(h => new DestructionService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleDestructionWorld"/>.</summary>
        public IDestructionWorld World { get; set; } = new SimpleDestructionWorld();

        /// <summary>The character <paramref name="obj"/> belongs to, if it can lose limbs.</summary>
        public DismemberState? Body(object obj)
        {
            if (World.BodyOf(obj) is not object key) return null;
            if (!bodies.TryGetValue(key, out var b)) bodies.Add(key, b = new DismemberState(key));
            return b;
        }

        /// <summary>The destructible <paramref name="obj"/> belongs to, if any.</summary>
        public DestructibleState? Destructible(object obj)
        {
            if (World.DestructibleOf(obj) is not object key) return null;
            if (!things.TryGetValue(key, out var d))
            {
                things.Add(key, d = new DestructibleState(key, World.RulesOfDestructible(key).Health));
                order.Add(d);
            }
            return d;
        }

        // ---- hits

        /// <summary>
        /// A hit at <paramref name="point"/> going along <paramref name="direction"/>: a destructible takes the damage, a
        /// character wounds the limb there (none on the trunk; <paramref name="sweep"/>, a blade or a blast: the nearest
        /// limb) and loses it by its rules. <paramref name="force"/> throws what comes off. <paramref name="slice"/>: a
        /// blade's cutting plane (its normal), so a destructible it breaks falls in two along it.
        /// </summary>
        public void Hit(object target, Vec3 point, Vec3 direction, double damage, double force, bool sweep, object? source, Vec3? slice = null)
        {
            if (damage <= 0) return;
            if (Destructible(target) is DestructibleState d)
            {
                Damage(d.Object, damage, point, direction, force, source, slice);
                return;
            }
            if (Body(target) is not DismemberState b) return;
            var rules = World.RulesOf(b.Object);
            var among = rules.Allowed & ~b.Severed;
            if (rules.When == SeverWhen.Never || among == Limbs.None) return;
            if (World.LimbAt(b.Object, point, among, sweep) is Limb limb) Wound(b.Object, limb, direction, damage, force, source);
        }

        /// <summary>
        /// Wounds one limb of a character (a blade that went through it) and cuts it off by its rules. False when it can't
        /// lose limbs, the limb is off already, or it stays on.
        /// </summary>
        public bool Wound(object target, Limb limb, Vec3 direction, double damage, double force, object? source)
        {
            if (damage <= 0 || Body(target) is not DismemberState b) return false;
            var rules = World.RulesOf(b.Object);
            if (rules.When == SeverWhen.Never || !LimbInfo.Has(rules.Allowed & ~b.Severed, limb)) return false;
            bool sever;
            if (rules.When == SeverWhen.Wounds)
            {
                b.wounds[(int)limb] += damage;
                sever = b.wounds[(int)limb] >= rules.LimbHealth - 1e-9;
            }
            else sever = StatsService.Of(host).IsDead(b.Object);
            return sever && random.NextDouble() < Math.Max(0, Math.Min(1, rules.Chance)) + 1e-9
                && Sever(b.Object, limb, direction, force, source);
        }

        // ---- limbs

        /// <summary>
        /// Cuts a limb off (and the one below it: an arm takes its forearm). A lethal one empties its health. False when it
        /// can't lose limbs, the limb is already off, or the model can't be cut.
        /// </summary>
        public bool Sever(object obj, Limb limb, Vec3 direction, double force, object? source)
        {
            if (Body(obj) is not DismemberState b) return false;
            var cut = LimbInfo.WithBelow(limb) & ~b.Severed;
            if (!LimbInfo.Has(cut, limb)) return false;
            if (!World.Sever(b.Object, limb, cut, direction, force)) return false;
            b.Severed |= cut;
            bool lethal = (World.RulesOf(b.Object).Lethal & cut) != 0;
            Fire(DestructionIds.OnSever, b.Object, source, ("limb", LimbInfo.Id(limb)), new Dictionary<string, Value>
            {
                ["limb"] = Value.FromText(LimbInfo.Id(limb)),
                ["lethal"] = Value.FromBool(lethal),
            });
            var stats = StatsService.Of(host);
            if (lethal && stats.TryGetBlock(b.Object, out _) && !stats.IsDead(b.Object))
                stats.Damage(b.Object, 1e9, "dismember", source);
            return true;
        }

        /// <summary>Puts every limb back on and forgets their wounds. False when it can't lose limbs.</summary>
        public bool Mend(object obj)
        {
            if (Body(obj) is not DismemberState b) return false;
            b.Severed = Limbs.None;
            Array.Clear(b.wounds, 0, b.wounds.Length);
            World.Mend(b.Object);
            return true;
        }

        /// <summary>True when <paramref name="limb"/> is off (null: any limb).</summary>
        public bool IsSevered(object obj, Limb? limb) =>
            Body(obj) is DismemberState b && (limb is Limb l ? LimbInfo.Has(b.Severed, l) : b.Severed != Limbs.None);

        // ---- destructibles

        /// <summary>
        /// Takes damage off a destructible's health: one that breaks bit by bit loses pieces where it is hit; at 0 it
        /// breaks. Returns the damage taken (0: not one, or broken).
        /// </summary>
        public double Damage(object obj, double amount, Vec3? point, Vec3 direction, double force, object? source, Vec3? slice = null)
        {
            if (Destructible(obj) is not DestructibleState d || d.Broken || amount <= 0) return 0;
            d.Health -= amount;
            double full = World.RulesOfDestructible(d.Object).Health;
            if (d.Health <= 1e-9 || !World.Chip(d.Object, point, direction, force, full > 0 ? Math.Max(0, Math.Min(1, d.Health / full)) : 1))
                Break(d.Object, point, direction, force, source, slice);
            return amount;
        }

        /// <summary>
        /// Breaks it into pieces now, whatever its health (<paramref name="slice"/>: in two, along a blade's plane). False
        /// when it is not destructible or already broken.
        /// </summary>
        public bool Break(object obj, Vec3? point, Vec3 direction, double force, object? source, Vec3? slice = null)
        {
            if (Destructible(obj) is not DestructibleState d || d.Broken) return false;
            d.Broken = true;
            d.Health = 0;
            double respawn = World.RulesOfDestructible(d.Object).Respawn;
            d.RespawnAt = respawn > 0 ? host.Time + respawn : double.PositiveInfinity;
            World.Shatter(d.Object, point, direction, force, slice);
            Fire(DestructionIds.OnBreak, d.Object, source, null, new Dictionary<string, Value>());
            return true;
        }

        /// <summary>Makes a broken object whole again where it started, with full health. False when it is not broken.</summary>
        public bool Rebuild(object obj)
        {
            if (Destructible(obj) is not DestructibleState d || !d.Broken) return false;
            d.Broken = false;
            d.Health = World.RulesOfDestructible(d.Object).Health;
            d.RespawnAt = double.PositiveInfinity;
            World.Rebuild(d.Object);
            return true;
        }

        public bool IsBroken(object obj) => Destructible(obj) is DestructibleState d && d.Broken;

        void OnTicked(double dt)
        {
            // By index: a rebuild's Events may break more of them.
            for (int i = 0; i < order.Count; i++)
                if (order[i].Broken && order[i].RespawnAt <= host.Time) Rebuild(order[i].Object);
        }

        // ---- triggers

        /// <summary>The object an Event belongs to (its Self).</summary>
        public object? OwnerOf(EventInstance ev)
        {
            if (!ownerOf.TryGetValue(ev, out var box))
            {
                box = new[] { host.ResolveObject(ev, RunArgs.Empty, null) };
                ownerOf.Add(ev, box);
            }
            return box[0];
        }

        /// <summary>Fires on <paramref name="obj"/>'s own Events; <paramref name="filter"/>: a parameter that must match (or be "any").</summary>
        void Fire(string trigger, object obj, object? source, (string Param, string Value)? filter, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), obj) && Matches(node, filter), _ => new RunArgs(null, source, args));
        }

        static bool Matches(CompiledNode node, (string Param, string Value)? filter)
        {
            if (filter == null || !node.TryGetLiteral(filter.Value.Param, out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == filter.Value.Value;
        }
    }
}
