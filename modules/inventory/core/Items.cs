using System;
using System.Collections.Generic;
using Strand.Values;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// What an item is: its id (what Events use), name, description, how many fit in one slot and its
    /// properties (price, weight, damage…). Engines build these from their own assets.
    /// </summary>
    public sealed class ItemDefinition
    {
        public ItemDefinition(string id, string name)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("An item needs an id", nameof(id));
            Id = id;
            Name = string.IsNullOrEmpty(name) ? id : name;
        }

        public string Id { get; }
        public string Name { get; set; }
        public string Description { get; set; } = "";
        /// <summary>How many fit in one slot. 0 or less means no limit.</summary>
        public int MaxStack { get; set; } = 99;
        /// <summary>When true, using the item takes one away.</summary>
        public bool ConsumeOnUse { get; set; }
        /// <summary>Free properties, read with the "Item property" Signal.</summary>
        public Dictionary<string, Value> Properties { get; } = new Dictionary<string, Value>(StringComparer.Ordinal);
        /// <summary>The engine's icon (a Sprite in Unity), for views.</summary>
        public object? Icon { get; set; }
        /// <summary>The engine asset this definition was built from, if any.</summary>
        public object? Source { get; set; }

        public int StackLimit => MaxStack <= 0 ? int.MaxValue : MaxStack;

        public override string ToString() => Name;
    }

    /// <summary>The items a game knows, by id.</summary>
    public sealed class ItemCatalog
    {
        readonly Dictionary<string, ItemDefinition> items = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);

        public IEnumerable<ItemDefinition> All => items.Values;
        public int Count => items.Count;

        /// <summary>Adds or replaces an item.</summary>
        public ItemDefinition Add(ItemDefinition item)
        {
            items[item.Id] = item ?? throw new ArgumentNullException(nameof(item));
            return item;
        }

        public bool TryGet(string id, out ItemDefinition item) => items.TryGetValue(id ?? "", out item!);

        public bool Remove(string id) => items.Remove(id);

        public void Clear() => items.Clear();
    }
}
