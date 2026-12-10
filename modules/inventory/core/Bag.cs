using System;
using System.Collections.Generic;

namespace Strand.Modules.Inventory
{
    /// <summary>A pile of one item in one slot of a bag.</summary>
    public sealed class ItemStack
    {
        internal ItemStack(ItemDefinition item, int amount) { Item = item; Amount = amount; }

        public ItemDefinition Item { get; }
        public int Amount { get; internal set; }
    }

    /// <summary>
    /// The items an object carries: a player's backpack, a chest, a shop. Items stack up to their
    /// <see cref="ItemDefinition.MaxStack"/>; <see cref="Slots"/> limits how many stacks fit (0 = no
    /// limit). Change bags through <see cref="InventoryService"/> so Triggers fire and views refresh.
    /// </summary>
    public sealed class Bag
    {
        readonly List<ItemStack> stacks = new List<ItemStack>();

        internal Bag(object owner, int slots, string name)
        {
            Owner = owner;
            Slots = Math.Max(0, slots);
            Name = name;
        }

        /// <summary>The engine object that carries the bag.</summary>
        public object Owner { get; }
        /// <summary>How many stacks fit. 0 means no limit.</summary>
        public int Slots { get; internal set; }
        /// <summary>A title for views ("Backpack", "Old chest").</summary>
        public string Name { get; internal set; }
        public IReadOnlyList<ItemStack> Stacks => stacks;
        public bool IsEmpty => stacks.Count == 0;
        /// <summary>True when every slot holds a stack (a bag with no slot limit is never full).</summary>
        public bool IsFull => Slots > 0 && stacks.Count >= Slots;

        /// <summary>How many of an item the bag holds, in all its stacks.</summary>
        public int Count(ItemDefinition item)
        {
            int n = 0;
            foreach (var s in stacks) if (s.Item.Id == item.Id) n += s.Amount;
            return n;
        }

        public int Count(string itemId)
        {
            int n = 0;
            foreach (var s in stacks) if (s.Item.Id == itemId) n += s.Amount;
            return n;
        }

        /// <summary>How many items the bag holds in total.</summary>
        public int Total
        {
            get
            {
                int n = 0;
                foreach (var s in stacks) n += s.Amount;
                return n;
            }
        }

        /// <summary>How many more of an item fit: room in its stacks plus empty slots.</summary>
        public int SpaceFor(ItemDefinition item)
        {
            long space = 0;
            int limit = item.StackLimit;
            foreach (var s in stacks) if (s.Item.Id == item.Id) space += limit - s.Amount;
            if (Slots == 0) return int.MaxValue;
            space += (long)(Slots - stacks.Count) * limit;
            return (int)Math.Min(int.MaxValue, Math.Max(0, space));
        }

        internal int Add(ItemDefinition item, int amount)
        {
            if (amount <= 0) return 0;
            int left = amount;
            int limit = item.StackLimit;
            foreach (var s in stacks)
            {
                if (left == 0) break;
                if (s.Item.Id != item.Id || s.Amount >= limit) continue;
                int put = Math.Min(left, limit - s.Amount);
                s.Amount += put;
                left -= put;
            }
            while (left > 0 && (Slots == 0 || stacks.Count < Slots))
            {
                int put = Math.Min(left, limit);
                stacks.Add(new ItemStack(item, put));
                left -= put;
            }
            return amount - left;
        }

        /// <summary>Removes up to <paramref name="amount"/>, from the last stacks first. Returns how many it removed.</summary>
        internal int Remove(ItemDefinition item, int amount)
        {
            if (amount <= 0) return 0;
            int left = amount;
            for (int i = stacks.Count - 1; i >= 0 && left > 0; i--)
            {
                var s = stacks[i];
                if (s.Item.Id != item.Id) continue;
                int take = Math.Min(left, s.Amount);
                s.Amount -= take;
                left -= take;
                if (s.Amount == 0) stacks.RemoveAt(i);
            }
            return amount - left;
        }

        internal void Clear() => stacks.Clear();

        public override string ToString() => Name;
    }
}
