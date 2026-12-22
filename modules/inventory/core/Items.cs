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
        /// <summary>How heavy one is; bags with a Max Weight take only what they can carry. 0: weightless.</summary>
        public double Weight { get; set; }
        /// <summary>Free properties, read with the "Item property" Signal.</summary>
        public Dictionary<string, Value> Properties { get; } = new Dictionary<string, Value>(StringComparer.Ordinal);
        /// <summary>The engine's icon (a Sprite in Unity), for views.</summary>
        public object? Icon { get; set; }
        /// <summary>The engine asset this definition was built from, if any.</summary>
        public object? Source { get; set; }
        /// <summary>The id of the item this one is a kind of ("sword" is a kind of "weapon"); empty for none. Its properties are inherited.</summary>
        public string Parent { get; set; } = "";
        /// <summary>A color for views, as #RRGGBB; empty for the default.</summary>
        public string Color { get; set; } = "";
        /// <summary>What one is worth, in the smallest coin of a currency. Shops buy and sell at a share of it.</summary>
        public double Price { get; set; }
        /// <summary>The currency its price is in; empty for the game's first currency.</summary>
        public string Currency { get; set; } = "";
        /// <summary>How many cells it takes across and down in a grid bag.</summary>
        public int Width { get; set; } = 1;
        public int Height { get; set; } = 1;
        /// <summary>How many other items (gems, runes) a copy of it holds in sockets.</summary>
        public int Sockets { get; set; }
        /// <summary>What its sockets take: an item id that a gem is, or is a kind of. Empty: any item.</summary>
        public string SocketKind { get; set; } = "";
        /// <summary>Seconds before it can be used again. 0: no wait.</summary>
        public double Cooldown { get; set; }
        /// <summary>Items with the same group share one cooldown (every potion); empty: its own id.</summary>
        public string CooldownGroup { get; set; } = "";
        /// <summary>What dismantling one gives back.</summary>
        public List<(string Item, int Amount)> Parts { get; } = new List<(string, int)>();

        public int StackLimit => MaxStack <= 0 ? int.MaxValue : MaxStack;
        public string CooldownKey => CooldownGroup.Length > 0 ? CooldownGroup : Id;

        public override string ToString() => Name;
    }

    /// <summary>One coin of a currency: copper 1, silver 100, gold 10000.</summary>
    public sealed class Coin
    {
        public Coin(string name, string symbol, double value) { Name = name; Symbol = symbol; Value = Math.Max(1, value); }
        public string Name { get; }
        /// <summary>Short text after an amount: "g", "s", "c". Empty uses the name.</summary>
        public string Symbol { get; }
        /// <summary>How many of the smallest unit one is worth.</summary>
        public double Value { get; }
        public string Color { get; set; } = "";
        public object? Icon { get; set; }
    }

    /// <summary>
    /// A kind of money (gold, credits, souls). Amounts are counted in its smallest unit; its coins only
    /// change how an amount is written ("1g 20s 5c").
    /// </summary>
    public sealed class CurrencyDefinition
    {
        public CurrencyDefinition(string id, string name)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A currency needs an id", nameof(id));
            Id = id;
            Name = string.IsNullOrEmpty(name) ? id : name;
        }

        public string Id { get; }
        public string Name { get; set; }
        public object? Source { get; set; }
        /// <summary>Its coins, from the most valuable to the least. Empty: amounts are written as plain numbers.</summary>
        public List<Coin> Coins { get; } = new List<Coin>();

        /// <summary>An amount in coins, biggest first: 10205 → "1g 2s 5c". Zero shows the smallest coin.</summary>
        public string Format(double amount)
        {
            long left = (long)Math.Floor(Math.Max(0, amount));
            if (Coins.Count == 0) return left.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var coins = new List<Coin>(Coins);
            coins.Sort((a, b) => b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            foreach (var coin in coins)
            {
                long n = (long)Math.Floor(left / coin.Value);
                if (n <= 0) continue;
                left -= (long)(n * coin.Value);
                parts.Add(n + (coin.Symbol.Length > 0 ? coin.Symbol : " " + coin.Name));
            }
            var smallest = coins[coins.Count - 1];
            return parts.Count > 0 ? string.Join(" ", parts) : "0" + (smallest.Symbol.Length > 0 ? smallest.Symbol : " " + smallest.Name);
        }

        /// <summary>The amount in each coin, biggest first, skipping coins with none (views draw one icon each).</summary>
        public List<(Coin Coin, long Amount)> Split(double amount)
        {
            long left = (long)Math.Floor(Math.Max(0, amount));
            var coins = new List<Coin>(Coins);
            coins.Sort((a, b) => b.Value.CompareTo(a.Value));
            var result = new List<(Coin, long)>();
            foreach (var coin in coins)
            {
                long n = (long)Math.Floor(left / coin.Value);
                left -= (long)(n * coin.Value);
                if (n > 0) result.Add((coin, n));
            }
            return result;
        }

        public override string ToString() => Name;
    }

    /// <summary>A recipe: the items it takes and the items it makes. A station ("anvil") limits where it can be made.</summary>
    public sealed class RecipeDefinition
    {
        public RecipeDefinition(string id, string name)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A recipe needs an id", nameof(id));
            Id = id;
            Name = string.IsNullOrEmpty(name) ? id : name;
        }

        public string Id { get; }
        public string Name { get; set; }
        public string Description { get; set; } = "";
        /// <summary>Where it is made: crafting windows opened for a station list only its recipes. Empty: anywhere.</summary>
        public string Station { get; set; } = "";
        public List<(string Item, int Amount)> Ingredients { get; } = new List<(string, int)>();
        public List<(string Item, int Amount)> Results { get; } = new List<(string, int)>();
        public object? Source { get; set; }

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
