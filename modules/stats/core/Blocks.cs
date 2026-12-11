using System;
using System.Collections.Generic;

namespace Strand.Modules.Stats
{
    /// <summary>A change to a stat: flat adds to the base, percent multiplies the sum.</summary>
    public sealed class Modifier
    {
        public Modifier(string id, double flat, double percent, double until)
        {
            Id = id;
            Flat = flat;
            Percent = percent;
            Until = until;
        }

        /// <summary>Its name. Adding a modifier with the same name to the same stat replaces it.</summary>
        public string Id { get; }

        public double Flat { get; }
        public double Percent { get; }

        /// <summary>Game time when it ends; infinity for one that stays until removed.</summary>
        public double Until { get; internal set; }
    }

    /// <summary>A stat of one object: its base value and modifiers.</summary>
    public sealed class Stat
    {
        internal readonly List<Modifier> modifiers = new List<Modifier>();

        internal Stat(string id, double value) { Id = id; Base = value; }

        public string Id { get; }
        public double Base { get; internal set; }
        public IReadOnlyList<Modifier> Modifiers => modifiers;

        /// <summary>(base + flat modifiers) × (1 + percent modifiers / 100).</summary>
        public double Value
        {
            get
            {
                double flat = 0, percent = 0;
                foreach (var m in modifiers) { flat += m.Flat; percent += m.Percent; }
                return (Base + flat) * (1 + percent / 100);
            }
        }
    }

    /// <summary>An attribute of one object: a value between 0 and a stat.</summary>
    public sealed class Attribute
    {
        internal Attribute(AttributeDefinition definition, double current)
        {
            Id = definition.Id;
            Max = definition.Max;
            Regen = definition.Regen;
            RegenDelay = definition.RegenDelay;
            Current = current;
        }

        public string Id { get; }

        /// <summary>The stat that is its maximum.</summary>
        public string Max { get; }

        public double Current { get; internal set; }
        public double Regen { get; internal set; }
        public double RegenDelay { get; internal set; }

        /// <summary>Game time it last went down (regeneration waits <see cref="RegenDelay"/> after it).</summary>
        public double LastDrop { get; internal set; } = double.NegativeInfinity;
    }

    /// <summary>
    /// A timed effect on one object (poisoned, hasted, burning): a modifier on a stat while it lasts
    /// and/or a change to an attribute every second.
    /// </summary>
    public sealed class Effect
    {
        internal Effect(string id) { Id = id; }

        public string Id { get; }

        /// <summary>Game time when it ends; infinity for one that stays until removed.</summary>
        public double Until { get; internal set; }

        public string Stat { get; internal set; } = "";
        public double Flat { get; internal set; }
        public double Percent { get; internal set; }
        public string Attribute { get; internal set; } = "";
        public double PerSecond { get; internal set; }

        /// <summary>Who caused it, for the damage it deals.</summary>
        public object? Source { get; internal set; }

        /// <summary>Game time of its next pulse (the per-second change).</summary>
        internal double NextPulse;
    }

    /// <summary>The stats, attributes and effects of one object.</summary>
    public sealed class StatBlock
    {
        internal readonly Dictionary<string, Stat> stats = new Dictionary<string, Stat>(StringComparer.Ordinal);
        internal readonly Dictionary<string, Attribute> attributes = new Dictionary<string, Attribute>(StringComparer.Ordinal);
        internal readonly List<Effect> effects = new List<Effect>();

        internal StatBlock(object obj, string health) { Object = obj; Health = health; }

        public object Object { get; }

        /// <summary>The attribute damage lowers.</summary>
        public string Health { get; }

        public IEnumerable<Stat> Stats => stats.Values;
        public IEnumerable<Attribute> Attributes => attributes.Values;
        public IReadOnlyList<Effect> Effects => effects;

        public bool TryGetStat(string id, out Stat stat) => stats.TryGetValue(id, out stat!);
        public bool TryGetAttribute(string id, out Attribute attribute) => attributes.TryGetValue(id, out attribute!);

        public Effect? FindEffect(string id)
        {
            foreach (var e in effects) if (e.Id == id) return e;
            return null;
        }

        /// <summary>The value of a stat; 0 when it has no such stat.</summary>
        public double StatValue(string id) => stats.TryGetValue(id, out var s) ? s.Value : 0;

        /// <summary>The maximum of an attribute (the value of its max stat, at least 0).</summary>
        public double MaxOf(Attribute attribute) => Math.Max(0, StatValue(attribute.Max));
    }
}
