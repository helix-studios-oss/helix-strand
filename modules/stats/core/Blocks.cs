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

    /// <summary>A stat of one object: its base value (or a formula of other stats) and modifiers.</summary>
    public sealed class Stat
    {
        internal readonly List<Modifier> modifiers = new List<Modifier>();
        internal StatBlock? owner;
        bool evaluating;

        internal Stat(string id, double value, Formula? formula = null) { Id = id; Base = value; Formula = formula; }

        public string Id { get; }

        /// <summary>The value set on it: the start value, Set stat, level ups. A formula can read it as base.</summary>
        public double Base { get; internal set; }

        /// <summary>Works out the stat from other stats (strength * 2 + level); null: the stat is its base.</summary>
        public Formula? Formula { get; internal set; }

        public IReadOnlyList<Modifier> Modifiers => modifiers;

        /// <summary>The base, or the formula's result when it has one, before modifiers.</summary>
        public double BaseValue
        {
            get
            {
                if (Formula == null || owner?.scope == null) return Base;
                if (evaluating) throw new FormulaException($"The formula of the stat '{Id}' ({Formula.Text}) needs its own value.");
                evaluating = true;
                try { return owner.scope.ForStat(this).Run(Formula); }
                finally { evaluating = false; }
            }
        }

        /// <summary>(base + flat modifiers) × (1 + percent modifiers / 100).</summary>
        public double Value
        {
            get
            {
                double flat = 0, percent = 0;
                foreach (var m in modifiers) { flat += m.Flat; percent += m.Percent; }
                return (BaseValue + flat) * (1 + percent / 100);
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
            Min = definition.Min;
            Current = current;
        }

        public string Id { get; }

        /// <summary>The stat that is its maximum.</summary>
        public string Max { get; }

        public double Current { get; internal set; }

        /// <summary>The lowest it goes; at it, it counts as empty (When it runs out).</summary>
        public double Min { get; internal set; }
        public double Regen { get; internal set; }
        public double RegenDelay { get; internal set; }

        /// <summary>Game time it last went down (regeneration waits <see cref="RegenDelay"/> after it).</summary>
        public double LastDrop { get; internal set; } = double.NegativeInfinity;
    }

    /// <summary>Whether an effect helps, harms or neither: Remove effects can clear one kind (a cleanse clears the negative ones).</summary>
    public enum EffectKind { Neutral, Positive, Negative }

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

        public EffectKind Kind { get; internal set; }

        /// <summary>How many times it is on: adding it again while below <see cref="MaxStacks"/> adds one; each multiplies its change.</summary>
        public int Stacks { get; internal set; } = 1;

        public int MaxStacks { get; internal set; } = 1;

        /// <summary>Not shown in effect lists (a hidden curse, a bookkeeping effect).</summary>
        public bool Hidden { get; internal set; }

        /// <summary>How long it lasts each time it is added, in seconds; 0 until removed.</summary>
        public double Duration { get; internal set; }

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

        internal StatScope? scope;

        internal StatBlock(object obj, string health) { Object = obj; Health = health; }

        /// <summary>The experience needed per level, or null when it does not level up.</summary>
        public Progression? Progression { get; internal set; }

        /// <summary>The stat that holds its level (with a progression).</summary>
        public string LevelStat { get; internal set; } = "level";

        /// <summary>The stat that holds its total experience (with a progression).</summary>
        public string XpStat { get; internal set; } = "xp";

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

        /// <summary>The maximum of an attribute (the value of its max stat, at least its minimum).</summary>
        public double MaxOf(Attribute attribute) => Math.Max(attribute.Min, StatValue(attribute.Max));

        /// <summary>A stat's value, else an attribute's current value; false when it has neither.</summary>
        public bool TryGetValue(string id, out double value)
        {
            if (stats.TryGetValue(id, out var s)) { value = s.Value; return true; }
            if (attributes.TryGetValue(id, out var a)) { value = a.Current; return true; }
            value = 0;
            return false;
        }
    }
}
