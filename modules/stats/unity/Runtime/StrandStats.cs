#nullable enable
using System;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// Gives a GameObject stats (numbers such as max-health, attack, defense) and attributes (values
    /// between 0 and a stat, such as health and stamina). Stats nodes read and change them, and damage
    /// lowers the health attribute.
    /// </summary>
    [AddComponentMenu("Strand/Stats")]
    [DisallowMultipleComponent]
    public sealed class StrandStats : MonoBehaviour
    {
        /// <summary>How a stat or attribute shows in UI: its name, short name, description, color and icon.</summary>
        [Serializable]
        public sealed class Look
        {
            [Tooltip("The name shown in UI, such as Strength. Empty: the id, capitalized.")]
            public string name = "";

            [Tooltip("A short name, such as STR or HP.")]
            public string acronym = "";

            [TextArea] public string description = "";

            public Color color = Color.white;

            public Sprite? icon;
        }

        [Serializable]
        public sealed class StatEntry
        {
            [Tooltip("Its name, such as max-health, attack, defense or speed. Defense lowers all damage.")]
            public string id = "max-health";

            [Tooltip("The base value, before modifiers.")]
            public float value = 100f;

            [Tooltip("Optional: works the stat out from other stats, such as base + strength * 2 + level * 5 (base is the value above; write max_health for max-health). Empty: the value above.")]
            public string formula = "";

            public Look look = new Look();

            public StatEntry() { }
            public StatEntry(string id, float value, string formula = "") { this.id = id; this.value = value; this.formula = formula; }
        }

        [Serializable]
        public sealed class AttributeEntry
        {
            [Tooltip("Its name, such as health, stamina or mana.")]
            public string id = "health";

            [Tooltip("The stat that is its maximum.")]
            public string max = "max-health";

            [Tooltip("Where it starts, as a fraction of the maximum.")]
            [Range(0f, 1f)] public float start = 1f;

            [Tooltip("How much it recovers per second. 0: none.")]
            public float regen = 0f;

            [Tooltip("Seconds without going down before it starts to recover.")]
            [Min(0f)] public float regenDelay = 0f;

            [Tooltip("The lowest it goes. At it, it counts as empty (When it runs out).")]
            public float min = 0f;

            public Look look = new Look();

            public AttributeEntry() { }
            public AttributeEntry(string id, string max, float start = 1f) { this.id = id; this.max = max; this.start = start; }
        }

        [Tooltip("Optional: a class with the stats and attributes to start from. The lists below add to it, and an entry with the same name replaces the class's one (a trait).")]
        [SerializeField] StrandStatClass? statClass = null;

        [SerializeField] List<StatEntry> stats = new List<StatEntry> { new StatEntry() };

        [SerializeField] List<AttributeEntry> attributes = new List<AttributeEntry> { new AttributeEntry() };

        [Tooltip("The attribute that damage lowers.")]
        [SerializeField] string health = "health";

        [Tooltip("Optional: levels from experience (Add experience). Overrides the class's.")]
        [SerializeField] StrandProgression? progression = null;

        public List<StatEntry> Stats => stats;
        public List<AttributeEntry> Attributes => attributes;
        public string Health { get => health; set => health = value; }
        public StrandStatClass? Class { get => statClass; set => statClass = value; }
        public StrandProgression? Progression { get => progression; set => progression = value; }

        /// <summary>The stats with the class's first, replaced by this object's entries with the same name.</summary>
        public List<StatEntry> AllStats()
        {
            var list = new List<StatEntry>();
            if (statClass != null) list.AddRange(statClass.Stats);
            foreach (var s in stats)
            {
                int i = list.FindIndex(e => e.id == s.id);
                if (i >= 0) list[i] = s; else list.Add(s);
            }
            return list;
        }

        /// <summary>The attributes with the class's first, replaced by this object's entries with the same name.</summary>
        public List<AttributeEntry> AllAttributes()
        {
            var list = new List<AttributeEntry>();
            if (statClass != null) list.AddRange(statClass.Attributes);
            foreach (var a in attributes)
            {
                int i = list.FindIndex(e => e.id == a.id);
                if (i >= 0) list[i] = a; else list.Add(a);
            }
            return list;
        }

        /// <summary>How a stat or attribute shows in UI; null when it has neither.</summary>
        public Look? LookOf(string id)
        {
            foreach (var a in AllAttributes()) if (a.id == id) return a.look;
            foreach (var s in AllStats()) if (s.id == id) return s.look;
            return null;
        }

        /// <summary>The name a stat or attribute shows in UI: its look's name, else the id capitalized (max-health is Max health).</summary>
        public string DisplayName(string id)
        {
            var look = LookOf(id);
            if (look != null && !string.IsNullOrEmpty(look.name)) return look.name;
            return Pretty(id);
        }

        /// <summary>max-health is Max health.</summary>
        public static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string s = id.Replace('-', ' ').Replace('_', ' ');
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>The sheet the Stats module starts this object from.</summary>
        public StatSheet ToSheet()
        {
            var sheet = new StatSheet { Health = health };
            foreach (var s in AllStats()) if (!string.IsNullOrEmpty(s.id)) sheet.Stats.Add(new StatDefinition(s.id, s.value, s.formula));
            foreach (var a in AllAttributes())
                if (!string.IsNullOrEmpty(a.id)) sheet.Attributes.Add(new AttributeDefinition(a.id, a.max, a.start, a.regen, a.regenDelay, a.min));
            var table = progression != null ? progression : statClass != null ? statClass.Progression : null;
            if (table != null)
            {
                sheet.Progression = table.ToProgression();
                sheet.LevelStat = table.LevelStat;
                sheet.XpStat = table.XpStat;
            }
            return sheet;
        }

        /// <summary>The current value of an attribute while playing (its start value otherwise).</summary>
        public float Current(string attribute)
        {
            var host = StrandRunner.Host;
            if (host != null && StatsService.Of(host).TryGetBlock(gameObject, out var block) && block.TryGetAttribute(attribute, out var a))
                return (float)a.Current;
            foreach (var entry in AllAttributes())
                if (entry.id == attribute)
                    foreach (var s in AllStats())
                        if (s.id == entry.max) return s.value * entry.start;
            return 0f;
        }

        /// <summary>How full an attribute is, 0 to 1, while playing.</summary>
        public float Fraction(string attribute)
        {
            var host = StrandRunner.Host;
            if (host != null && StatsService.Of(host).TryGetBlock(gameObject, out var block) && block.TryGetAttribute(attribute, out var a))
            {
                double max = block.MaxOf(a);
                return max <= 0 ? 0f : (float)(a.Current / max);
            }
            foreach (var entry in AllAttributes()) if (entry.id == attribute) return entry.start;
            return 0f;
        }

        void OnValidate()
        {
            var known = new HashSet<string>();
            foreach (var s in AllStats())
            {
                if (!string.IsNullOrEmpty(s.id)) known.Add(s.id);
                if (!string.IsNullOrEmpty(s.formula) && !Formula.TryParse(s.formula, out _, out var error))
                    Debug.LogWarning($"[Strand] {name}, stat '{s.id}': {error}", this);
            }
            foreach (var a in AllAttributes())
                if (!string.IsNullOrEmpty(a.id) && !known.Contains(a.max))
                    Debug.LogWarning($"[Strand] {name}: the attribute '{a.id}' uses '{a.max}' as its maximum, but there is no stat with that name.", this);
        }
    }
}
