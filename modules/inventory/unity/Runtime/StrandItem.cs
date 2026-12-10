#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// An item: what Events call it (its id), its name, icon and description, how many fit in one slot
    /// and free properties (price, heal, damage). Keep item assets in a Resources folder so Strand finds
    /// them while playing; the Inspector offers to move them there.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Item", fileName = "New Item", order = 20)]
    public sealed class StrandItem : ScriptableObject
    {
        [Tooltip("What Events use to name this item. Lowercase, no spaces: potion, old-key. Keep it once Events use it.")]
        [SerializeField] string id = "";
        [SerializeField] string displayName = "";
        [TextArea(2, 5)]
        [SerializeField] string description = "";
        [SerializeField] Sprite? icon = null;
        [Tooltip("How many fit in one slot. 0 means no limit.")]
        [SerializeField] int maxStack = 99;
        [Tooltip("Using the item takes one away (potions, food). Leave it off for keys and tools.")]
        [SerializeField] bool consumeOnUse = false;
        [Tooltip("Free values Events read with the Item property Signal: price, heal, damage…")]
        [SerializeField] List<StrandVariable> properties = new List<StrandVariable>();

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public string Description => description;
        public Sprite? Icon => icon;
        public int MaxStack => maxStack;
        public bool ConsumeOnUse => consumeOnUse;
        public List<StrandVariable> Properties => properties;

        public ItemDefinition ToDefinition()
        {
            var item = new ItemDefinition(string.IsNullOrEmpty(id) ? IdFrom(name) : id, DisplayName)
            {
                Description = description,
                MaxStack = maxStack,
                ConsumeOnUse = consumeOnUse,
                Icon = icon,
                Source = this,
            };
            foreach (var p in properties)
                if (!string.IsNullOrEmpty(p.name)) item.Properties[p.name] = p.ToValue();
            return item;
        }

        /// <summary>Sets the item up from code (demo builders, tests).</summary>
        public void Configure(string itemId, string itemName, string itemDescription, Sprite? itemIcon, int stack, bool consumedOnUse, params StrandVariable[] itemProperties)
        {
            id = itemId;
            displayName = itemName;
            description = itemDescription;
            icon = itemIcon;
            maxStack = stack;
            consumeOnUse = consumedOnUse;
            properties = new List<StrandVariable>(itemProperties);
        }

        /// <summary>An id made from a name: "Old Key" → "old-key".</summary>
        public static string IdFrom(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in text.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = IdFrom(name);
            if (maxStack < 0) maxStack = 0;
        }
    }
}
