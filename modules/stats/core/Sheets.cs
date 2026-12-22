using System;
using System.Collections.Generic;

namespace Strand.Modules.Stats
{
    /// <summary>A stat an object starts with: a number such as max-health, attack or defense.</summary>
    [Serializable]
    public sealed class StatDefinition
    {
        public StatDefinition(string id, double value, string formula = "") { Id = id; Value = value; Formula = formula ?? ""; }

        public string Id { get; }

        /// <summary>The base value, before modifiers.</summary>
        public double Value { get; }

        /// <summary>A formula that works the stat out from other stats (base reads the value above); empty: none.</summary>
        public string Formula { get; }
    }

    /// <summary>
    /// An attribute an object starts with: a value that goes up and down between 0 and a stat, such as
    /// health (up to max-health) or stamina (up to max-stamina).
    /// </summary>
    [Serializable]
    public sealed class AttributeDefinition
    {
        public AttributeDefinition(string id, string max, double start = 1, double regen = 0, double regenDelay = 0, double min = 0)
        {
            Min = min;
            Id = id;
            Max = max;
            Start = start;
            Regen = regen;
            RegenDelay = regenDelay;
        }

        public string Id { get; }

        /// <summary>The stat that is its maximum.</summary>
        public string Max { get; }

        /// <summary>Where it starts, as a fraction of the maximum (1 is full).</summary>
        public double Start { get; }

        /// <summary>How much it recovers per second (0: none).</summary>
        public double Regen { get; }

        /// <summary>Seconds without going down before it starts to recover.</summary>
        public double RegenDelay { get; }

        /// <summary>The lowest it goes (0 by default); at it, it counts as empty.</summary>
        public double Min { get; }
    }

    /// <summary>What an engine says an object has: its stats and attributes, and which attribute damage lowers.</summary>
    public sealed class StatSheet
    {
        public List<StatDefinition> Stats { get; } = new List<StatDefinition>();
        public List<AttributeDefinition> Attributes { get; } = new List<AttributeDefinition>();

        /// <summary>The attribute that damage lowers. Defaults to health.</summary>
        public string Health { get; set; } = "health";

        /// <summary>Levels from experience; null: it does not level up.</summary>
        public Progression? Progression { get; set; }

        /// <summary>The stat that holds the level (made at 1 when missing).</summary>
        public string LevelStat { get; set; } = "level";

        /// <summary>The stat that holds the total experience (made at 0 when missing).</summary>
        public string XpStat { get; set; } = "xp";

        /// <summary>A sheet with max-health and health, the shape most things that can be hurt have.</summary>
        public static StatSheet WithHealth(double maxHealth = 100)
        {
            var sheet = new StatSheet();
            sheet.Stats.Add(new StatDefinition("max-health", maxHealth));
            sheet.Attributes.Add(new AttributeDefinition("health", "max-health"));
            return sheet;
        }
    }

    /// <summary>What the Stats module needs from an engine.</summary>
    public interface IStatsWorld
    {
        /// <summary>The stats an object starts with, or false when it has none.</summary>
        bool TryGetSheet(object obj, out StatSheet sheet);

        /// <summary>False while an object is inactive: its timers wait.</summary>
        bool IsPresent(object obj);

        /// <summary>False once an object is destroyed: its stats are forgotten.</summary>
        bool Exists(object obj);
    }

    /// <summary>A world for headless hosts (tests, the MCP simulator): sheets by object.</summary>
    public sealed class SimpleStatsWorld : IStatsWorld
    {
        public Dictionary<object, StatSheet> Sheets { get; } = new Dictionary<object, StatSheet>();
        public HashSet<object> Absent { get; } = new HashSet<object>();
        public HashSet<object> Destroyed { get; } = new HashSet<object>();

        public StatSheet Add(object obj, StatSheet sheet)
        {
            Sheets[obj] = sheet;
            return sheet;
        }

        public bool TryGetSheet(object obj, out StatSheet sheet) => Sheets.TryGetValue(obj, out sheet!);

        public bool IsPresent(object obj) => !Absent.Contains(obj) && !Destroyed.Contains(obj);

        public bool Exists(object obj) => !Destroyed.Contains(obj);
    }
}
