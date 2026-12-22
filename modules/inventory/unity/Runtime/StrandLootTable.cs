#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// Random loot: each entry may drop, by its chance, an amount between its Min and Max. A Strand Inventory rolls it
    /// once into its bag (a chest); a Strand Pickup rolls it into the bag of whoever takes it (a supply crate).
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Loot Table", fileName = "New Loot Table", order = 21)]
    public sealed class StrandLootTable : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public StrandItem? item;
            [Tooltip("Chance it drops, 0 to 1.")]
            [Range(0f, 1f)] public float chance = 1f;
            [Min(1)] public int min = 1;
            [Min(1)] public int max = 1;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        public List<Entry> Entries => entries;

        /// <summary>What one roll drops.</summary>
        public List<(StrandItem Item, int Amount)> Roll()
        {
            var dropped = new List<(StrandItem, int)>();
            foreach (var e in entries)
            {
                if (e.item == null || UnityEngine.Random.value > e.chance) continue;
                int amount = UnityEngine.Random.Range(Mathf.Max(1, e.min), Mathf.Max(e.min, e.max) + 1);
                dropped.Add((e.item, amount));
            }
            return dropped;
        }

        /// <summary>Sets the table up from code (demo builders, tests).</summary>
        public void Configure(params (StrandItem Item, float Chance, int Min, int Max)[] drops)
        {
            entries = new List<Entry>();
            foreach (var (item, chance, min, max) in drops) entries.Add(new Entry { item = item, chance = chance, min = min, max = max });
        }
    }
}
