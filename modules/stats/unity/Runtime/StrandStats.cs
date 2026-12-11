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
        [Serializable]
        public sealed class StatEntry
        {
            [Tooltip("Its name, such as max-health, attack, defense or speed. Defense lowers all damage.")]
            public string id = "max-health";

            [Tooltip("The base value, before modifiers.")]
            public float value = 100f;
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
        }

        [SerializeField] List<StatEntry> stats = new List<StatEntry> { new StatEntry() };

        [SerializeField] List<AttributeEntry> attributes = new List<AttributeEntry> { new AttributeEntry() };

        [Tooltip("The attribute that damage lowers.")]
        [SerializeField] string health = "health";

        public List<StatEntry> Stats => stats;
        public List<AttributeEntry> Attributes => attributes;
        public string Health { get => health; set => health = value; }

        /// <summary>The sheet the Stats module starts this object from.</summary>
        public StatSheet ToSheet()
        {
            var sheet = new StatSheet { Health = health };
            foreach (var s in stats) if (!string.IsNullOrEmpty(s.id)) sheet.Stats.Add(new StatDefinition(s.id, s.value));
            foreach (var a in attributes)
                if (!string.IsNullOrEmpty(a.id)) sheet.Attributes.Add(new AttributeDefinition(a.id, a.max, a.start, a.regen, a.regenDelay));
            return sheet;
        }

        /// <summary>The current value of an attribute while playing (its start value otherwise).</summary>
        public float Current(string attribute)
        {
            var host = StrandRunner.Host;
            if (host != null && StatsService.Of(host).TryGetBlock(gameObject, out var block) && block.TryGetAttribute(attribute, out var a))
                return (float)a.Current;
            foreach (var entry in attributes)
                if (entry.id == attribute)
                    foreach (var s in stats)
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
            foreach (var entry in attributes) if (entry.id == attribute) return entry.start;
            return 0f;
        }

        void OnValidate()
        {
            var known = new HashSet<string>();
            foreach (var s in stats) if (!string.IsNullOrEmpty(s.id)) known.Add(s.id);
            foreach (var a in attributes)
                if (!string.IsNullOrEmpty(a.id) && !known.Contains(a.max))
                    Debug.LogWarning($"[Strand] {name}: the attribute '{a.id}' uses '{a.max}' as its maximum, but there is no stat with that name.", this);
        }
    }
}
