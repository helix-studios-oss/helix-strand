using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// The stats of one Host. An object gets its block the first time something reads or changes it,
    /// from the sheet the engine gives. Every tick it ends timed modifiers and effects, pulses effects
    /// once per second and regenerates attributes. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class StatsService
    {
        /// <summary>The stat that lowers all damage: damage × 100 / (100 + defense).</summary>
        public const string Defense = "defense";

        readonly Host host;
        readonly Dictionary<object, StatBlock> blocks = new Dictionary<object, StatBlock>();
        readonly List<StatBlock> order = new List<StatBlock>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();
        readonly List<Effect> ended = new List<Effect>();

        StatsService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static StatsService Of(Host host) => host.Service(h => new StatsService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleStatsWorld"/>.</summary>
        public IStatsWorld World { get; set; } = new SimpleStatsWorld();

        /// <summary>The blocks made so far, in the order they appeared.</summary>
        public IReadOnlyList<StatBlock> Blocks => order;

        /// <summary>The block of an object. Fails with a clear error when it has no stats.</summary>
        public StatBlock Block(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (TryGetBlock(obj, out var block)) return block;
            throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} has no stats. Add a Strand Stats to it.");
        }

        /// <summary>The block of an object, made from its sheet the first time; false when it has no stats.</summary>
        public bool TryGetBlock(object obj, out StatBlock block)
        {
            if (blocks.TryGetValue(obj, out block!)) return true;
            if (!World.TryGetSheet(obj, out var sheet)) return false;
            block = new StatBlock(obj, string.IsNullOrEmpty(sheet.Health) ? "health" : sheet.Health);
            foreach (var s in sheet.Stats) block.stats[s.Id] = new Stat(s.Id, s.Value);
            foreach (var a in sheet.Attributes)
            {
                var attribute = new Attribute(a, 0);
                block.attributes[a.Id] = attribute;
                attribute.Current = Clamp01(a.Start) * block.MaxOf(attribute);
            }
            blocks.Add(obj, block);
            order.Add(block);
            return true;
        }

        /// <summary>Forgets an object's block, so the next read starts from its sheet again.</summary>
        public void Reset(object obj)
        {
            if (blocks.TryGetValue(obj, out var block)) { blocks.Remove(obj); order.Remove(block); }
        }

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

        // ---- stats

        public Stat StatOf(object obj, string id)
        {
            var block = Block(obj);
            if (block.stats.TryGetValue(id, out var stat)) return stat;
            throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} has no stat '{id}'. Add it to its Strand Stats.");
        }

        public Attribute AttributeOf(object obj, string id)
        {
            var block = Block(obj);
            if (block.attributes.TryGetValue(id, out var attribute)) return attribute;
            throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} has no attribute '{id}'. Add it to its Strand Stats.");
        }

        /// <summary>Sets a stat's base value; attributes it is the maximum of stay at most the new maximum.</summary>
        public void SetBase(object obj, string id, double value)
        {
            StatOf(obj, id).Base = value;
            ClampAttributes(Block(obj), null);
        }

        /// <summary>Adds a modifier to a stat, or replaces the one with the same id. Seconds 0 or less: until removed.</summary>
        public void AddModifier(object obj, string stat, string id, double flat, double percent, double seconds)
        {
            var s = StatOf(obj, stat);
            s.modifiers.RemoveAll(m => m.Id == id);
            s.modifiers.Add(new Modifier(id, flat, percent, seconds > 0 ? host.Time + seconds : double.PositiveInfinity));
            ClampAttributes(Block(obj), null);
        }

        /// <summary>Removes the modifiers with this id from one stat, or from every stat when <paramref name="stat"/> is empty.</summary>
        public int RemoveModifier(object obj, string id, string stat = "")
        {
            var block = Block(obj);
            int removed = 0;
            foreach (var s in block.stats.Values)
                if (stat.Length == 0 || s.Id == stat) removed += s.modifiers.RemoveAll(m => m.Id == id);
            if (removed > 0) ClampAttributes(block, null);
            return removed;
        }

        // ---- attributes

        /// <summary>Changes an attribute by <paramref name="amount"/>, kept between 0 and its maximum. Returns the change that happened.</summary>
        public double Change(object obj, string id, double amount, object? source = null)
        {
            var a = AttributeOf(obj, id);
            return SetCurrent(Block(obj), a, a.Current + amount, source);
        }

        /// <summary>Sets an attribute, kept between 0 and its maximum. Returns the change that happened.</summary>
        public double Set(object obj, string id, double value, object? source = null)
        {
            var a = AttributeOf(obj, id);
            return SetCurrent(Block(obj), a, value, source);
        }

        double SetCurrent(StatBlock block, Attribute a, double value, object? source, bool regen = false)
        {
            double previous = a.Current;
            a.Current = Clamp(value, 0, block.MaxOf(a));
            double change = a.Current - previous;
            if (change < 0) a.LastDrop = host.Time;
            if (change == 0 || regen) return change;
            var args = new Dictionary<string, Value>
            {
                ["attribute"] = Value.FromText(a.Id),
                ["value"] = Value.FromNumber(a.Current),
                ["previous"] = Value.FromNumber(previous),
                ["change"] = Value.FromNumber(change),
            };
            FireOwn(block.Object, StatsIds.OnChange, AttributeFilter(a.Id), source, args);
            if (a.Current <= 0 && previous > 0)
                FireOwn(block.Object, StatsIds.OnEmpty, AttributeFilter(a.Id), source, new Dictionary<string, Value> { ["attribute"] = Value.FromText(a.Id) });
            return change;
        }

        void ClampAttributes(StatBlock block, object? source)
        {
            foreach (var a in block.attributes.Values)
                if (a.Current > block.MaxOf(a)) SetCurrent(block, a, a.Current, source);
        }

        // ---- damage

        /// <summary>
        /// Hurts an object: the amount, lowered by its defense stat, comes off its health attribute, and
        /// When it is damaged fires on its own Events. Objects without stats only get the Trigger.
        /// Returns the damage dealt (0 for objects without stats).
        /// </summary>
        public double Damage(object obj, double amount, string kind, object? source)
        {
            if (amount < 0) amount = 0;
            double dealt = 0;
            bool hasStats = TryGetBlock(obj, out var block);
            if (hasStats)
            {
                double defense = Math.Max(0, block.StatValue(Defense));
                amount = amount * 100 / (100 + defense);
            }
            FireOwn(obj, StatsIds.OnDamage, KindFilter(kind), source, new Dictionary<string, Value>
            {
                ["amount"] = Value.FromNumber(amount),
                ["kind"] = Value.FromText(kind),
            });
            if (hasStats && block.attributes.TryGetValue(block.Health, out var health) && amount > 0)
                dealt = -SetCurrent(block, health, health.Current - amount, source);
            return dealt;
        }

        /// <summary>True when the object has stats and its health attribute is at 0.</summary>
        public bool IsDead(object obj) =>
            TryGetBlock(obj, out var block) && block.attributes.TryGetValue(block.Health, out var health) && health.Current <= 0;

        // ---- effects

        /// <summary>
        /// Adds a timed effect, or renews it (new values, new time) when the object already has one with
        /// that id. Seconds 0 or less: until removed.
        /// </summary>
        public Effect AddEffect(object obj, string id, double seconds, string stat, double flat, double percent,
            string attribute, double perSecond, object? source = null)
        {
            var block = Block(obj);
            if (stat.Length > 0) StatOf(obj, stat);
            if (attribute.Length > 0) AttributeOf(obj, attribute);
            var effect = block.FindEffect(id);
            bool started = effect == null;
            if (effect == null)
            {
                effect = new Effect(id);
                block.effects.Add(effect);
                effect.NextPulse = host.Time + 1;
            }
            else RemoveEffectModifier(block, effect);
            effect.Until = seconds > 0 ? host.Time + seconds : double.PositiveInfinity;
            effect.Stat = stat;
            effect.Flat = flat;
            effect.Percent = percent;
            effect.Attribute = attribute;
            effect.PerSecond = perSecond;
            effect.Source = source;
            if (stat.Length > 0 && (flat != 0 || percent != 0))
            {
                block.stats[stat].modifiers.Add(new Modifier(EffectModifierId(id), flat, percent, double.PositiveInfinity));
                ClampAttributes(block, source);
            }
            if (started)
                FireOwn(obj, StatsIds.OnEffectStart, EffectFilter(id), source, new Dictionary<string, Value> { ["effect"] = Value.FromText(id) });
            return effect;
        }

        /// <summary>Ends an effect now. False when the object has no such effect.</summary>
        public bool RemoveEffect(object obj, string id)
        {
            var block = Block(obj);
            var effect = block.FindEffect(id);
            if (effect == null) return false;
            End(block, effect);
            return true;
        }

        public bool HasEffect(object obj, string id) => TryGetBlock(obj, out var block) && block.FindEffect(id) != null;

        void End(StatBlock block, Effect effect)
        {
            block.effects.Remove(effect);
            RemoveEffectModifier(block, effect);
            FireOwn(block.Object, StatsIds.OnEffectEnd, EffectFilter(effect.Id), effect.Source,
                new Dictionary<string, Value> { ["effect"] = Value.FromText(effect.Id) });
        }

        void RemoveEffectModifier(StatBlock block, Effect effect)
        {
            if (effect.Stat.Length == 0 || !block.stats.TryGetValue(effect.Stat, out var s)) return;
            if (s.modifiers.RemoveAll(m => m.Id == EffectModifierId(effect.Id)) > 0) ClampAttributes(block, null);
        }

        static string EffectModifierId(string effect) => "effect:" + effect;

        // ---- tick

        void OnTicked(double dt)
        {
            // A hair of slack so 10 ticks of 0.1 s reach a pulse due at 1 s.
            double now = host.Time + 1e-9;
            for (int i = 0; i < order.Count; i++)
            {
                var block = order[i];
                if (!World.Exists(block.Object))
                {
                    blocks.Remove(block.Object);
                    order.RemoveAt(i--);
                    continue;
                }
                if (!World.IsPresent(block.Object)) continue;

                // Timed modifiers.
                bool expired = false;
                foreach (var s in block.stats.Values)
                    if (s.modifiers.RemoveAll(m => m.Until <= now) > 0) expired = true;
                if (expired) ClampAttributes(block, null);

                // Effect pulses, then effects that ran out.
                ended.Clear();
                foreach (var e in block.effects.ToArray())
                {
                    while (e.Attribute.Length > 0 && e.PerSecond != 0 && e.NextPulse <= now && e.NextPulse <= e.Until)
                    {
                        e.NextPulse += 1;
                        if (block.attributes.TryGetValue(e.Attribute, out var a)) SetCurrent(block, a, a.Current + e.PerSecond, e.Source);
                    }
                    if (e.Until <= now) ended.Add(e);
                }
                foreach (var e in ended) if (block.effects.Contains(e)) End(block, e);

                // Regeneration: no When it changes for it (it would fire every frame).
                foreach (var a in block.attributes.Values)
                    if (a.Regen != 0 && now - a.LastDrop >= a.RegenDelay && (a.Regen < 0 ? a.Current > 0 : a.Current < block.MaxOf(a)))
                        SetCurrent(block, a, a.Current + a.Regen * Math.Max(0, dt), null, regen: true);
            }
        }

        // ---- saving

        /// <summary>The state of a block to save: stat bases, attribute values, lasting modifiers and effects.</summary>
        public JsonValue Write(StatBlock block)
        {
            double now = host.Time;
            var stats = new List<KeyValuePair<string, JsonValue>>();
            var modifiers = new List<JsonValue>();
            foreach (var s in block.stats.Values)
            {
                stats.Add(new KeyValuePair<string, JsonValue>(s.Id, JsonValue.FromNumber(s.Base)));
                foreach (var m in s.modifiers)
                {
                    if (m.Id.StartsWith("effect:", StringComparison.Ordinal)) continue;
                    modifiers.Add(Obj(("stat", JsonValue.FromString(s.Id)), ("id", JsonValue.FromString(m.Id)), ("flat", JsonValue.FromNumber(m.Flat)),
                        ("percent", JsonValue.FromNumber(m.Percent)), ("seconds", JsonValue.FromNumber(Remaining(m.Until, now)))));
                }
            }
            var attributes = new List<KeyValuePair<string, JsonValue>>();
            foreach (var a in block.attributes.Values) attributes.Add(new KeyValuePair<string, JsonValue>(a.Id, JsonValue.FromNumber(a.Current)));
            var effects = new List<JsonValue>();
            foreach (var e in block.effects)
                effects.Add(Obj(("id", JsonValue.FromString(e.Id)), ("seconds", JsonValue.FromNumber(Remaining(e.Until, now))),
                    ("stat", JsonValue.FromString(e.Stat)), ("flat", JsonValue.FromNumber(e.Flat)), ("percent", JsonValue.FromNumber(e.Percent)),
                    ("attribute", JsonValue.FromString(e.Attribute)), ("perSecond", JsonValue.FromNumber(e.PerSecond))));
            return Obj(("stats", JsonValue.FromObject(stats)), ("attributes", JsonValue.FromObject(attributes)),
                ("modifiers", JsonValue.FromArray(modifiers)), ("effects", JsonValue.FromArray(effects)));
        }

        /// <summary>Restores what <see cref="Write"/> saved. Stats and attributes the object no longer has are skipped. Fires no Triggers.</summary>
        public void Read(StatBlock block, JsonValue saved)
        {
            double now = host.Time;
            foreach (var s in block.stats.Values) s.modifiers.Clear();
            block.effects.Clear();
            if (saved.TryGet("stats", out var stats))
                foreach (var p in stats.Properties)
                    if (block.stats.TryGetValue(p.Key, out var s) && p.Value.Kind == JsonKind.Number) s.Base = p.Value.AsNumber;
            if (saved.TryGet("modifiers", out var modifiers))
                foreach (var m in modifiers.Items)
                    if (block.stats.TryGetValue(m.GetString("stat") ?? "", out var s))
                        s.modifiers.Add(new Modifier(m.GetString("id") ?? "", Num(m, "flat"), Num(m, "percent"), Until(Num(m, "seconds"), now)));
            if (saved.TryGet("effects", out var effects))
                foreach (var e in effects.Items)
                {
                    var effect = new Effect(e.GetString("id") ?? "")
                    {
                        Until = Until(Num(e, "seconds"), now), Stat = e.GetString("stat") ?? "", Flat = Num(e, "flat"), Percent = Num(e, "percent"),
                        Attribute = e.GetString("attribute") ?? "", PerSecond = Num(e, "perSecond"), NextPulse = now + 1,
                    };
                    block.effects.Add(effect);
                    if (effect.Stat.Length > 0 && block.stats.TryGetValue(effect.Stat, out var s) && (effect.Flat != 0 || effect.Percent != 0))
                        s.modifiers.Add(new Modifier(EffectModifierId(effect.Id), effect.Flat, effect.Percent, double.PositiveInfinity));
                }
            if (saved.TryGet("attributes", out var attributes))
                foreach (var p in attributes.Properties)
                    if (block.attributes.TryGetValue(p.Key, out var a) && p.Value.Kind == JsonKind.Number)
                        a.Current = Clamp(p.Value.AsNumber, 0, block.MaxOf(a));
        }

        static double Remaining(double until, double now) => double.IsPositiveInfinity(until) ? 0 : Math.Max(0.001, until - now);
        static double Until(double seconds, double now) => seconds > 0 ? now + seconds : double.PositiveInfinity;
        static double Num(JsonValue o, string name) => o.TryGet(name, out var v) && v.Kind == JsonKind.Number ? v.AsNumber : 0;

        static JsonValue Obj(params (string Key, JsonValue Value)[] items)
        {
            var list = new List<KeyValuePair<string, JsonValue>>();
            foreach (var (k, v) in items) list.Add(new KeyValuePair<string, JsonValue>(k, v));
            return JsonValue.FromObject(list);
        }

        // ---- triggers

        static Func<CompiledNode, bool> AttributeFilter(string id) => node => Matches(node, "attribute", id);
        static Func<CompiledNode, bool> KindFilter(string kind) => node => Matches(node, "kind", kind);
        static Func<CompiledNode, bool> EffectFilter(string id) => node => Matches(node, "effect", id);

        /// <summary>A Trigger's text param matches when it is empty or equal to the value.</summary>
        static bool Matches(CompiledNode node, string param, string value) =>
            !node.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text || v.AsText.Length == 0 || v.AsText == value;

        void FireOwn(object obj, string trigger, Func<CompiledNode, bool> match, object? source, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), obj) && match(node), _ => new RunArgs(null, source, args));
        }

        static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
        static double Clamp01(double v) => Clamp(v, 0, 1);
    }
}
