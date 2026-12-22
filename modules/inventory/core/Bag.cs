using System;
using System.Collections.Generic;
using Strand.Values;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// A pile of one item in one slot of a bag. A stack can carry values of its own (a sword's durability)
    /// and items in its sockets; such a stack takes no more copies from outside. In a grid bag it sits at
    /// <see cref="X"/>, <see cref="Y"/> and covers the item's width and height.
    /// </summary>
    public sealed class ItemStack
    {
        internal ItemStack(ItemDefinition item, int amount) { Item = item; Amount = amount; }

        public ItemDefinition Item { get; }
        public int Amount { get; internal set; }
        /// <summary>Its own values, over the item's properties (durability, a name the player gave it).</summary>
        public Dictionary<string, Value> Properties { get; } = new Dictionary<string, Value>(StringComparer.Ordinal);
        /// <summary>The items in its sockets.</summary>
        public List<ItemDefinition> Socketed { get; } = new List<ItemDefinition>();
        /// <summary>Where it sits in a grid bag (column, row from the top left).</summary>
        public int X { get; internal set; }
        public int Y { get; internal set; }

        /// <summary>True when it carries its own values or socketed items: it does not merge with plain copies.</summary>
        public bool IsCustom => Properties.Count > 0 || Socketed.Count > 0;
        public int FreeSockets => Math.Max(0, Item.Sockets - Socketed.Count);

        internal ItemStack CopyWith(int amount)
        {
            var copy = new ItemStack(Item, amount);
            foreach (var p in Properties) copy.Properties[p.Key] = p.Value;
            copy.Socketed.AddRange(Socketed);
            return copy;
        }
    }

    /// <summary>
    /// The items an object carries: a player's backpack, a chest, a shop. Items stack up to their
    /// <see cref="ItemDefinition.MaxStack"/>. A list bag holds <see cref="Slots"/> stacks (0 = no limit); a grid
    /// bag (<see cref="Columns"/> above 0) holds what fits in its cells, each item covering its width and height.
    /// Change bags through <see cref="InventoryService"/> so Triggers fire and views refresh.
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
        int slots;
        /// <summary>How many stacks fit (a grid: how many cells it has). 0 means no limit.</summary>
        public int Slots { get => IsGrid ? Columns * Rows : slots; internal set => slots = value; }
        /// <summary>Above 0: a grid this many cells wide, <see cref="Rows"/> tall.</summary>
        public int Columns { get; internal set; }
        public int Rows { get; internal set; }
        public bool IsGrid => Columns > 0 && Rows > 0;
        /// <summary>How much weight it carries at most (items' Weight). 0 means no limit.</summary>
        public double MaxWeight { get; internal set; }
        /// <summary>A title for views ("Backpack", "Old chest").</summary>
        public string Name { get; internal set; }
        public IReadOnlyList<ItemStack> Stacks => stacks;
        public bool IsEmpty => stacks.Count == 0;
        /// <summary>Money it carries, by currency id.</summary>
        public Dictionary<string, double> Wealth { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        /// <summary>Item ids on its hotbar, by slot ("" = empty).</summary>
        public List<string> Hotbar { get; } = new List<string>();
        /// <summary>When each cooldown (an item's id or group) ends, in Host time.</summary>
        internal Dictionary<string, (double Until, double Length)> Cooldowns { get; } = new Dictionary<string, (double, double)>(StringComparer.Ordinal);

        public double WealthOf(string currency) => Wealth.TryGetValue(currency, out var w) ? w : 0;
        /// <summary>True when nothing more fits in a new slot (a bag with no slot limit is never full).</summary>
        public bool IsFull => IsGrid ? FindPlace(1, 1, null) == null : Slots > 0 && stacks.Count >= Slots;

        /// <summary>How many of an item the bag holds, in all its stacks.</summary>
        public int Count(ItemDefinition item) => Count(item.Id);

        public int Count(string itemId)
        {
            int n = 0;
            foreach (var s in stacks) if (s.Item.Id == itemId) n += s.Amount;
            return n;
        }

        /// <summary>The first stack of an item, or null.</summary>
        public ItemStack? First(string itemId)
        {
            foreach (var s in stacks) if (s.Item.Id == itemId) return s;
            return null;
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

        /// <summary>The weight of everything in it.</summary>
        public double Weight
        {
            get
            {
                double w = 0;
                foreach (var s in stacks) w += s.Item.Weight * s.Amount;
                return w;
            }
        }

        /// <summary>How many more of an item fit: room in its stacks plus new stacks, and the weight it can still carry.</summary>
        public int SpaceFor(ItemDefinition item)
        {
            long space = 0;
            int limit = item.StackLimit;
            foreach (var s in stacks) if (s.Item.Id == item.Id && !s.IsCustom) space += limit - s.Amount;
            if (IsGrid) space += (long)NewStacksThatFit(item) * limit;
            else space = Slots == 0 ? int.MaxValue : space + (long)(Slots - stacks.Count) * limit;
            return (int)Math.Min(Math.Min(int.MaxValue, Math.Max(0, space)), WeightRoomFor(item));
        }

        /// <summary>True when a whole stack (a custom copy) can go in a new slot.</summary>
        public bool HasRoomForStack(ItemStack stack) =>
            WeightRoomFor(stack.Item) >= stack.Amount && (IsGrid ? FindPlace(stack.Item.Width, stack.Item.Height, null) != null : Slots == 0 || stacks.Count < Slots);

        /// <summary>How many of an item the weight left allows.</summary>
        int WeightRoomFor(ItemDefinition item)
        {
            if (MaxWeight <= 0 || item.Weight <= 0) return int.MaxValue;
            return (int)Math.Max(0, Math.Min(int.MaxValue, Math.Floor((MaxWeight - Weight) / item.Weight + 1e-9)));
        }

        internal int Add(ItemDefinition item, int amount)
        {
            amount = Math.Min(amount, WeightRoomFor(item));
            if (amount <= 0) return 0;
            int left = amount;
            int limit = item.StackLimit;
            foreach (var s in stacks)
            {
                if (left == 0) break;
                if (s.Item.Id != item.Id || s.IsCustom || s.Amount >= limit) continue;
                int put = Math.Min(left, limit - s.Amount);
                s.Amount += put;
                left -= put;
            }
            while (left > 0)
            {
                var stack = new ItemStack(item, Math.Min(left, limit));
                if (!Place(stack)) break;
                left -= stack.Amount;
            }
            return amount - left;
        }

        /// <summary>Puts a whole stack (with its own values) in a new slot. Returns false when it does not fit.</summary>
        internal bool AddStack(ItemStack stack)
        {
            if (WeightRoomFor(stack.Item) < stack.Amount) return false;
            if (!stack.IsCustom)
            {
                // A plain stack may merge into others.
                return Add(stack.Item, stack.Amount) == stack.Amount;
            }
            return Place(stack);
        }

        /// <summary>Puts a stack at a free place: the first free cell of a grid, or the end of a list.</summary>
        bool Place(ItemStack stack)
        {
            if (IsGrid)
            {
                var at = FindPlace(stack.Item.Width, stack.Item.Height, null);
                if (at == null) return false;
                stack.X = at.Value.X;
                stack.Y = at.Value.Y;
            }
            else if (Slots > 0 && stacks.Count >= Slots) return false;
            stacks.Add(stack);
            return true;
        }

        /// <summary>Puts a stack at a cell of a grid when it fits there (saved bags). Falls back to a free place.</summary>
        internal bool PlaceAt(ItemStack stack, int x, int y)
        {
            if (IsGrid && Fits(stack.Item.Width, stack.Item.Height, x, y, null))
            {
                stack.X = x;
                stack.Y = y;
                stacks.Add(stack);
                return true;
            }
            return Place(stack);
        }

        /// <summary>Removes up to <paramref name="amount"/>, plain stacks and the last ones first. Returns how many it removed.</summary>
        internal int Remove(ItemDefinition item, int amount)
        {
            if (amount <= 0) return 0;
            int left = amount;
            for (int pass = 0; pass < 2 && left > 0; pass++)
                for (int i = stacks.Count - 1; i >= 0 && left > 0; i--)
                {
                    var s = stacks[i];
                    if (s.Item.Id != item.Id || (pass == 0 && s.IsCustom)) continue;
                    int take = Math.Min(left, s.Amount);
                    s.Amount -= take;
                    left -= take;
                    if (s.Amount == 0) stacks.RemoveAt(i);
                }
            return amount - left;
        }

        /// <summary>Takes up to <paramref name="amount"/> out of one stack, as a stack of its own (with its values).</summary>
        internal ItemStack? Take(ItemStack stack, int amount)
        {
            if (!stacks.Contains(stack) || amount <= 0) return null;
            amount = Math.Min(amount, stack.Amount);
            if (amount == stack.Amount)
            {
                stacks.Remove(stack);
                return stack;
            }
            stack.Amount -= amount;
            return stack.CopyWith(amount);
        }

        /// <summary>True while the stack is in this bag.</summary>
        public bool Contains(ItemStack stack) => stacks.Contains(stack);

        /// <summary>Puts a new stack in a free slot without merging it (a split).</summary>
        internal bool PlaceNew(ItemStack stack) => WeightRoomFor(stack.Item) >= stack.Amount && Place(stack);

        /// <summary>Takes a stack out of its slot (its amount moves elsewhere).</summary>
        internal void Detach(ItemStack stack) => stacks.Remove(stack);

        /// <summary>Swaps two stacks' places: grid cells or list order.</summary>
        internal bool Swap(ItemStack a, ItemStack b)
        {
            int ia = stacks.IndexOf(a), ib = stacks.IndexOf(b);
            if (ia < 0 || ib < 0 || a == b) return false;
            if (!IsGrid)
            {
                stacks[ia] = b;
                stacks[ib] = a;
                return true;
            }
            int ax = a.X, ay = a.Y, bx = b.X, by = b.Y;
            a.X = bx; a.Y = by; b.X = ax; b.Y = ay;
            bool ok = Fits(a.Item.Width, a.Item.Height, a.X, a.Y, a) && Fits(b.Item.Width, b.Item.Height, b.X, b.Y, b);
            if (ok) return true;
            a.X = ax; a.Y = ay; b.X = bx; b.Y = by;
            return false;
        }

        /// <summary>Moves a stack to a place in the list order (list bags).</summary>
        internal bool MoveToIndex(ItemStack stack, int index)
        {
            int from = stacks.IndexOf(stack);
            if (from < 0) return false;
            index = Math.Max(0, Math.Min(stacks.Count - 1, index));
            stacks.RemoveAt(from);
            stacks.Insert(index, stack);
            return true;
        }

        /// <summary>What the bag holds now, to put back if a change goes wrong.</summary>
        internal List<(ItemStack Stack, int Amount, int X, int Y)> Snapshot()
        {
            var list = new List<(ItemStack, int, int, int)>();
            foreach (var s in stacks) list.Add((s, s.Amount, s.X, s.Y));
            return list;
        }

        internal void Restore(List<(ItemStack Stack, int Amount, int X, int Y)> snapshot)
        {
            stacks.Clear();
            foreach (var (stack, amount, x, y) in snapshot)
            {
                stack.Amount = amount;
                stack.X = x;
                stack.Y = y;
                stacks.Add(stack);
            }
        }

        internal void Clear() => stacks.Clear();

        // ---- grid

        /// <summary>True when an item of this size fits at a cell, not counting <paramref name="ignore"/> (the stack being moved).</summary>
        public bool Fits(int width, int height, int x, int y, ItemStack? ignore)
        {
            if (!IsGrid) return true;
            if (x < 0 || y < 0 || x + width > Columns || y + height > Rows) return false;
            foreach (var s in stacks)
            {
                if (s == ignore) continue;
                if (x < s.X + s.Item.Width && s.X < x + width && y < s.Y + s.Item.Height && s.Y < y + height) return false;
            }
            return true;
        }

        /// <summary>The first cell, row by row, where an item of this size fits; null when none.</summary>
        public (int X, int Y)? FindPlace(int width, int height, ItemStack? ignore)
        {
            for (int y = 0; y + height <= Rows; y++)
                for (int x = 0; x + width <= Columns; x++)
                    if (Fits(width, height, x, y, ignore)) return (x, y);
            return null;
        }

        /// <summary>The stack covering a cell, or null.</summary>
        public ItemStack? At(int x, int y)
        {
            foreach (var s in stacks)
                if (x >= s.X && x < s.X + s.Item.Width && y >= s.Y && y < s.Y + s.Item.Height) return s;
            return null;
        }

        /// <summary>How many new stacks of an item fit in the free cells, placing them one after another.</summary>
        int NewStacksThatFit(ItemDefinition item)
        {
            var placed = new List<ItemStack>();
            try
            {
                while (true)
                {
                    var at = FindPlace(item.Width, item.Height, null);
                    if (at == null) return placed.Count;
                    var ghost = new ItemStack(item, 0) { X = at.Value.X, Y = at.Value.Y };
                    stacks.Add(ghost);
                    placed.Add(ghost);
                    if (placed.Count > Columns * Rows) return placed.Count;
                }
            }
            finally
            {
                foreach (var ghost in placed) stacks.Remove(ghost);
            }
        }

        /// <summary>Moves a stack to a cell of the grid. Returns false when it does not fit there.</summary>
        internal bool MoveTo(ItemStack stack, int x, int y)
        {
            if (!IsGrid || !stacks.Contains(stack) || !Fits(stack.Item.Width, stack.Item.Height, x, y, stack)) return false;
            stack.X = x;
            stack.Y = y;
            return true;
        }

        /// <summary>
        /// Changes the size: a grid's columns and rows, or a list's slots. Returns false (and changes nothing)
        /// when what it holds would not fit any more.
        /// </summary>
        internal bool Resize(int columns, int rows, int listSlots)
        {
            int oldColumns = Columns, oldRows = Rows, oldSlots = slots;
            Columns = Math.Max(0, columns);
            Rows = Math.Max(0, rows);
            slots = Math.Max(0, listSlots);
            if (IsGrid)
            {
                bool inside = true;
                foreach (var s in stacks)
                    if (s.X + s.Item.Width > Columns || s.Y + s.Item.Height > Rows) inside = false;
                if (inside || Repack(stacks.ToArray())) return true;
            }
            else if (slots == 0 || stacks.Count <= slots) return true;
            Columns = oldColumns;
            Rows = oldRows;
            slots = oldSlots;
            return false;
        }

        /// <summary>Puts the stacks back in this order, each at the first free cell. Returns false (and changes nothing) when they do not all fit.</summary>
        internal bool Repack(IList<ItemStack> order)
        {
            var before = new List<(ItemStack, int, int)>();
            foreach (var s in stacks) before.Add((s, s.X, s.Y));
            var all = new List<ItemStack>(order);
            stacks.Clear();
            foreach (var s in all)
            {
                if (Place(s)) continue;
                stacks.Clear();
                foreach (var (stack, x, y) in before) { stack.X = x; stack.Y = y; stacks.Add(stack); }
                return false;
            }
            return true;
        }

        public override string ToString() => Name;
    }
}
