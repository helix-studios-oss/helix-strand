using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Modules.Stats;
using Strand.Values;

namespace Strand.Modules.Melee
{
    /// <summary>The state of one fighter: its settings, what it is doing, its combo and its guard.</summary>
    public sealed class FighterState
    {
        internal FighterState(object obj, MeleeSettings settings)
        {
            Object = obj;
            Settings = settings;
        }

        public object Object { get; }

        /// <summary>This fighter's own copy of its settings (Instructions may change it).</summary>
        public MeleeSettings Settings { get; }

        public MeleePhase Phase { get; internal set; }

        /// <summary>Game time the current phase ends.</summary>
        public double PhaseEnd { get; internal set; }

        /// <summary>The current (or last) attack's place in the combo, from 0; -1 before the first.</summary>
        public int Attack { get; internal set; } = -1;

        /// <summary>How many attacks it has started; the current one's number while it attacks.</summary>
        public int Swings { get; internal set; }

        /// <summary>True while an attack is waiting to follow the current one.</summary>
        public bool Queued => queued >= 0;

        public bool Blocking { get; internal set; }

        /// <summary>Game time the guard went up (for parries).</summary>
        public double BlockStart { get; internal set; }

        public bool Attacking => Phase == MeleePhase.Windup || Phase == MeleePhase.Active || Phase == MeleePhase.Recovery;
        public bool Staggered => Phase == MeleePhase.Stagger;

        /// <summary>Its place in the combo, from 1, while it attacks; 0 otherwise.</summary>
        public int Combo => Attacking ? Attack + 1 : 0;

        public MeleeAttack? Current => Attack >= 0 && Attack < Settings.Attacks.Count ? Settings.Attacks[Attack] : null;

        internal int queued = -1;
        internal double lastEnd = double.NegativeInfinity;
        internal readonly HashSet<object> hit = new HashSet<object>();
        internal bool attackHeld;
        internal bool blockByButton;
    }

    /// <summary>
    /// The melee fighters of one Host. Runs their attacks (wind-up, strike, recovery), combos, guards,
    /// parries and staggers, finds what each strike reaches, deals damage through the Stats module and
    /// fires the Triggers on the fighters' own Events. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class MeleeService
    {
        readonly Host host;
        readonly Dictionary<object, FighterState> fighters = new Dictionary<object, FighterState>();
        readonly List<FighterState> order = new List<FighterState>();
        readonly List<object> buffer = new List<object>();
        readonly List<MeleeTarget> targets = new List<MeleeTarget>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();

        MeleeService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static MeleeService Of(Host host) => host.Service(h => new MeleeService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleMeleeWorld"/>.</summary>
        public IMeleeWorld World { get; set; } = new SimpleMeleeWorld();

        public IReadOnlyList<FighterState> Fighters => order;

        /// <summary>The state of a fighter. Fails with a clear error when the object is not one.</summary>
        public FighterState Fighter(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (fighters.TryGetValue(obj, out var f)) return f;
            if (!World.IsFighter(obj)) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} does not fight in melee. Add a Strand Melee to it.");
            var settings = World.SettingsOf(obj).Clone();
            if (settings.Attacks.Count == 0) settings.Attacks.Add(new MeleeAttack());
            f = new FighterState(obj, settings);
            fighters.Add(obj, f);
            order.Add(f);
            return f;
        }

        public bool TryGetFighter(object obj, out FighterState fighter) => fighters.TryGetValue(obj, out fighter!);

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

        double Now => host.Time + 1e-9;

        // ---- attacking

        /// <summary>
        /// Attacks. With no name it is the next attack of the combo; with a name, that attack. A fighter that is
        /// already attacking queues it to follow the current one. Fails (returns 0) while staggered, or when the
        /// fighter is dead or has no such attack. Returns the number the attack gets (see <see cref="FighterState.Swings"/>).
        /// </summary>
        public int Attack(object obj, string? name = null)
        {
            var f = Fighter(obj);
            if (f.Staggered || IsDead(obj)) return 0;
            int index;
            if (!string.IsNullOrEmpty(name))
            {
                index = f.Settings.Attacks.FindIndex(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
                if (index < 0) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} has no attack named \"{name}\".");
            }
            else index = NextIndex(f);

            if (f.Attacking)
            {
                if (f.Phase == MeleePhase.Recovery && index != 0) { Start(f, index); return f.Swings; }
                f.queued = index;
                return f.Swings + 1;
            }
            Start(f, index);
            return f.Swings;
        }

        /// <summary>The combo's next attack: the one after the current, or after the last within the combo window; else the first.</summary>
        int NextIndex(FighterState f)
        {
            bool goesOn = f.Attack >= 0 && (f.Attacking || Now - f.lastEnd <= f.Settings.ComboWindow);
            return goesOn ? (f.Attack + 1) % f.Settings.Attacks.Count : 0;
        }

        void Start(FighterState f, int index)
        {
            if (f.Blocking) SetBlocking(f, false);
            var a = f.Settings.Attacks[index];
            f.Attack = index;
            f.Swings++;
            f.queued = -1;
            f.hit.Clear();
            f.Phase = MeleePhase.Windup;
            f.PhaseEnd = host.Time + Math.Max(0, a.Windup);
            World.ShowPhase(f.Object, MeleePhase.Windup, index, Math.Max(0, a.Windup), false);
            FireOwn(f.Object, MeleeIds.OnAttack, AttackFilter(a.Name), null, Args(("attack", Value.FromText(a.Name)), ("combo", Value.FromNumber(index + 1))));
        }

        /// <summary>Stops the current attack (and any queued one). False when it was not attacking.</summary>
        public bool Cancel(object obj)
        {
            var f = Fighter(obj);
            f.queued = -1;
            if (!f.Attacking) return false;
            Idle(f);
            return true;
        }

        /// <summary>Staggers a fighter: its attack stops and it cannot attack or block for a while.</summary>
        public void Stagger(object obj, double seconds, object? source = null)
        {
            var f = Fighter(obj);
            if (seconds <= 0) return;
            f.queued = -1;
            if (f.Blocking) SetBlocking(f, false);
            f.Phase = MeleePhase.Stagger;
            f.PhaseEnd = host.Time + seconds;
            World.ShowPhase(f.Object, MeleePhase.Stagger, f.Attack, seconds, false);
            FireOwn(f.Object, MeleeIds.OnStagger, _ => true, source, Args(("seconds", Value.FromNumber(seconds))));
        }

        void Idle(FighterState f)
        {
            if (f.Attacking) f.lastEnd = host.Time;
            f.Phase = MeleePhase.Idle;
            f.PhaseEnd = host.Time;
            World.ShowPhase(f.Object, MeleePhase.Idle, f.Attack, 0, f.Blocking);
        }

        // ---- blocking

        /// <summary>Raises the guard. False while attacking (before the recovery), staggered or dead, or when it already blocks.</summary>
        public bool Block(object obj)
        {
            var f = Fighter(obj);
            if (f.Blocking || f.Staggered || IsDead(obj)) return false;
            if (f.Phase == MeleePhase.Windup || f.Phase == MeleePhase.Active) return false;
            if (f.Phase == MeleePhase.Recovery) { f.queued = -1; f.lastEnd = host.Time; f.Phase = MeleePhase.Idle; }
            SetBlocking(f, true);
            return true;
        }

        /// <summary>Lowers the guard. False when it was not blocking.</summary>
        public bool StopBlocking(object obj)
        {
            var f = Fighter(obj);
            if (!f.Blocking) return false;
            SetBlocking(f, false);
            return true;
        }

        void SetBlocking(FighterState f, bool on)
        {
            f.Blocking = on;
            if (on) f.BlockStart = host.Time;
            else f.blockByButton = false;
            World.ShowPhase(f.Object, f.Phase, f.Attack, Math.Max(0, f.PhaseEnd - host.Time), on);
        }

        // ---- reach

        /// <summary>True when a target is within reach and in front of the fighter for its next attack.</summary>
        public bool InReach(object obj, object target)
        {
            var f = Fighter(obj);
            var a = f.Settings.Attacks[NextIndex(f)];
            if (!World.TryGetPose(obj, out var middle, out var forward)) return false;
            foreach (var t in World.Nearby(obj, middle, a.Reach))
                if (Equals(t.Object, target) && Reaches(middle, forward, a, t.Point)) return true;
            return false;
        }

        static bool Reaches(Vec3 middle, Vec3 forward, MeleeAttack a, Vec3 point)
        {
            if (Vec3.Distance(middle, point) > a.Reach + 1e-9) return false;
            return Within(forward, point - middle, a.Arc);
        }

        /// <summary>True when a direction is within an arc (whole angle, degrees) around forward, on the ground plane.</summary>
        static bool Within(Vec3 forward, Vec3 direction, double arc)
        {
            if (arc >= 360) return true;
            var f = forward.Flat.Normalized;
            var d = direction.Flat;
            if (d.Length < 1e-6 || f == Vec3.Zero) return true;
            double cos = Vec3.Dot(f, d.Normalized);
            return cos >= Math.Cos(arc * Math.PI / 360) - 1e-9;
        }

        // ---- hits

        void Strike(FighterState f)
        {
            var a = f.Current;
            if (a == null || !World.TryGetPose(f.Object, out var middle, out var forward)) return;
            targets.Clear();
            targets.AddRange(World.Nearby(f.Object, middle, a.Reach));
            foreach (var t in targets)
            {
                if (t.Object == null || f.hit.Contains(t.Object) || !Reaches(middle, forward, a, t.Point)) continue;
                if (IsDead(t.Object)) continue;
                f.hit.Add(t.Object);
                Hit(f, a, t, middle);
                if (f.Phase != MeleePhase.Active) return;   // parried: the swing is over
            }
        }

        void Hit(FighterState f, MeleeAttack a, MeleeTarget t, Vec3 attackerMiddle)
        {
            double damage = Math.Max(0, a.Damage * f.Settings.DamageMultiplier);
            var stats = StatsService.Of(host);
            var direction = (t.Point - attackerMiddle).Flat.Normalized;
            if (direction == Vec3.Zero) direction = Vec3.Forward;
            bool guarded = false;
            var defender = World.IsFighter(t.Object) ? Fighter(t.Object) : null;
            if (defender != null)
                guarded = defender.Blocking && World.TryGetPose(t.Object, out var dm, out var df) && Within(df, attackerMiddle - dm, defender.Settings.BlockArc);

            if (guarded && defender != null && host.Time - defender.BlockStart <= defender.Settings.ParryWindow + 1e-9)
            {
                FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, 0, blocked: true, parried: true));
                FireOwn(t.Object, MeleeIds.OnParry, _ => true, f.Object, Args(("attack", Value.FromText(a.Name))));
                Stagger(f.Object, defender.Settings.ParryStagger, t.Object);
                return;
            }
            if (guarded && defender != null)
            {
                double left = damage * (100 - Clamp(defender.Settings.BlockReduction, 0, 100)) / 100;
                if (left > 0) stats.Damage(t.Object, left, f.Settings.Kind, f.Object);
                FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, left, blocked: true, parried: false));
                FireOwn(t.Object, MeleeIds.OnBlock, _ => true, f.Object, Args(("damage", Value.FromNumber(left)), ("attack", Value.FromText(a.Name))));
                World.Push(t.Object, t.Point, direction * (a.Force * 0.25));
                return;
            }
            stats.Damage(t.Object, damage, f.Settings.Kind, f.Object);
            World.Push(t.Object, t.Point, direction * a.Force);
            FireOwn(f.Object, MeleeIds.OnHit, AttackFilter(a.Name), t.Object, HitArgs(a, damage, blocked: false, parried: false));
            if (defender != null && a.Stagger > 0 && !IsDead(t.Object)) Stagger(t.Object, a.Stagger, f.Object);
        }

        static Dictionary<string, Value> HitArgs(MeleeAttack a, double damage, bool blocked, bool parried) =>
            Args(("damage", Value.FromNumber(damage)), ("attack", Value.FromText(a.Name)), ("blocked", Value.FromBool(blocked)), ("parried", Value.FromBool(parried)));

        bool IsDead(object obj) => StatsService.Of(host).IsDead(obj);

        // ---- tick

        void OnTicked(double dt)
        {
            double now = Now;
            // The player's buttons.
            buffer.Clear();
            buffer.AddRange(World.PlayerFighters);
            foreach (var obj in buffer)
            {
                if (!World.IsPresent(obj) || !World.TryReadInput(obj, out var input)) continue;
                var f = Fighter(obj);
                bool pressed = input.Attack && !f.attackHeld;
                f.attackHeld = input.Attack;
                if (pressed) Attack(obj);
                if (input.Block && !f.Blocking && Block(obj)) f.blockByButton = true;
                else if (!input.Block && f.Blocking && f.blockByButton) StopBlocking(obj);
            }

            for (int i = 0; i < order.Count; i++)
            {
                var f = order[i];
                if (!World.IsPresent(f.Object)) continue;
                if ((f.Attacking || f.Blocking) && IsDead(f.Object))
                {
                    f.queued = -1;
                    if (f.Blocking) SetBlocking(f, false);
                    if (f.Attacking) Idle(f);
                    continue;
                }
                int guard = 0;
                while (f.Phase != MeleePhase.Idle && now >= f.PhaseEnd && guard++ < 16) Advance(f);
                if (f.Phase == MeleePhase.Active) Strike(f);
            }
        }

        void Advance(FighterState f)
        {
            var a = f.Current;
            switch (f.Phase)
            {
                case MeleePhase.Windup:
                    f.Phase = MeleePhase.Active;
                    f.PhaseEnd += Math.Max(0, a?.Active ?? 0);
                    World.ShowPhase(f.Object, MeleePhase.Active, f.Attack, Math.Max(0, a?.Active ?? 0), false);
                    if (a != null) FireOwn(f.Object, MeleeIds.OnStrike, AttackFilter(a.Name), null, Args(("attack", Value.FromText(a.Name)), ("combo", Value.FromNumber(f.Attack + 1))));
                    Strike(f);   // a strike shorter than a tick still hits
                    break;
                case MeleePhase.Active:
                    Strike(f);
                    if (f.Phase != MeleePhase.Active) break;   // parried
                    if (f.queued > 0) { Start(f, f.queued); break; }
                    f.Phase = MeleePhase.Recovery;
                    f.PhaseEnd += Math.Max(0, a?.Recovery ?? 0);
                    World.ShowPhase(f.Object, MeleePhase.Recovery, f.Attack, Math.Max(0, a?.Recovery ?? 0), false);
                    break;
                case MeleePhase.Recovery:
                    if (f.queued >= 0) { Start(f, f.queued); break; }
                    Idle(f);
                    break;
                case MeleePhase.Stagger:
                    Idle(f);
                    break;
            }
        }

        // ---- triggers

        static Dictionary<string, Value> Args(params (string Key, Value Value)[] items)
        {
            var d = new Dictionary<string, Value>();
            foreach (var (k, v) in items) d[k] = v;
            return d;
        }

        static Func<CompiledNode, bool> AttackFilter(string name) => node =>
            !node.TryGetLiteral("attack", out var v) || v.Kind != ValueKind.Text || v.AsText.Length == 0 ||
            string.Equals(v.AsText, name, StringComparison.OrdinalIgnoreCase);

        void FireOwn(object obj, string trigger, Func<CompiledNode, bool> match, object? target, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), obj) && match(node), _ => new RunArgs(null, target, args));
        }

        static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }
}
