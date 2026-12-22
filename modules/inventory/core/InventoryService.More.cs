using System;
using System.Collections.Generic;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Inventory
{
    /// <summary>How a shop trades: its prices, whether it runs out and what it buys.</summary>
    public sealed class ShopSettings
    {
        /// <summary>What the shop charges: an item's price times this.</summary>
        public double BuyRate { get; set; } = 1;
        /// <summary>What the shop pays: an item's price times this.</summary>
        public double SellRate { get; set; } = 0.5;
        /// <summary>Its items never run out.</summary>
        public bool InfiniteStock { get; set; }
        /// <summary>It pays from nothing. Off: it pays from its own bag's wealth and keeps what it earns.</summary>
        public bool InfiniteMoney { get; set; } = true;
        /// <summary>The kinds of items it buys (item ids an item is, or is a kind of). Empty: anything.</summary>
        public List<string> Buys { get; } = new List<string>();
    }

    public sealed partial class InventoryService
    {
        readonly Dictionary<string, CurrencyDefinition> currencies = new Dictionary<string, CurrencyDefinition>(StringComparer.Ordinal);
        readonly List<string> currencyOrder = new List<string>();
        readonly Dictionary<string, RecipeDefinition> recipes = new Dictionary<string, RecipeDefinition>(StringComparer.Ordinal);
        readonly List<string> recipeOrder = new List<string>();
        readonly Dictionary<Bag, ShopSettings> shops = new Dictionary<Bag, ShopSettings>();

        /// <summary>Why the last buy, sell, craft, dismantle or socket change failed, for views ("Not enough gold").</summary>
        public string LastProblem { get; private set; } = "";

        bool Problem(string text)
        {
            LastProblem = text;
            return false;
        }

        // ---- kinds and values

        /// <summary>True when the item is <paramref name="kind"/> or a kind of it (a sword is a weapon when its Parent is weapon).</summary>
        public bool IsKindOf(ItemDefinition item, string kind)
        {
            if (string.IsNullOrEmpty(kind)) return false;
            var current = item;
            for (int depth = 0; depth < 16 && current != null; depth++)
            {
                if (current.Id == kind) return true;
                if (current.Parent.Length == 0 || !TryGetItem(current.Parent, out var parent)) return false;
                current = parent;
            }
            return false;
        }

        /// <summary>The item this one is a kind of, or null.</summary>
        public ItemDefinition? ParentOf(ItemDefinition item) =>
            item.Parent.Length > 0 && item.Parent != item.Id && TryGetItem(item.Parent, out var parent) ? parent : null;

        /// <summary>A property of an item, or of the items it is a kind of; Null when none has it.</summary>
        public Value PropertyOf(ItemDefinition item, string name)
        {
            var current = item;
            for (int depth = 0; depth < 16 && current != null; depth++)
            {
                if (current.Properties.TryGetValue(name, out var v)) return v;
                current = ParentOf(current);
            }
            return Value.Null;
        }

        /// <summary>Every property name an item has, its own and inherited.</summary>
        public List<string> PropertyNames(ItemDefinition item)
        {
            var names = new List<string>();
            var current = item;
            for (int depth = 0; depth < 16 && current != null; depth++)
            {
                foreach (var k in current.Properties.Keys) if (!names.Contains(k)) names.Add(k);
                current = ParentOf(current);
            }
            return names;
        }

        /// <summary>
        /// A value of one copy: its own value, else the item's property. Numbers add what its socketed items
        /// have under the same name (a ruby's damage 5 on a sword's 10 makes 15).
        /// </summary>
        public Value ValueOf(ItemStack stack, string name)
        {
            var v = stack.Properties.TryGetValue(name, out var own) ? own : PropertyOf(stack.Item, name);
            double extra = 0;
            bool any = false;
            foreach (var gem in stack.Socketed)
            {
                var g = PropertyOf(gem, name);
                if (g.Kind == ValueKind.Number) { extra += g.AsNumber; any = true; }
            }
            if (!any) return v;
            if (v.Kind == ValueKind.Number) return Value.FromNumber(v.AsNumber + extra);
            return v.Kind == ValueKind.Null ? Value.FromNumber(extra) : v;
        }

        /// <summary>Gives one stack a value of its own (durability, a name). The stack stops merging with plain copies.</summary>
        public void SetValue(Bag bag, ItemStack stack, string name, Value value)
        {
            if (string.IsNullOrEmpty(name)) return;
            stack.Properties[name] = value;
            Changed?.Invoke(bag);
        }

        /// <summary>The first stack of an item in a bag that carries a value, else its first stack. Null when the bag has none.</summary>
        public ItemStack? StackOf(Bag bag, ItemDefinition item)
        {
            foreach (var s in bag.Stacks) if (s.Item.Id == item.Id && s.IsCustom) return s;
            return bag.First(item.Id);
        }

        // ---- layout: moving, splitting, sorting, growing

        /// <summary>
        /// Moves a stack to a cell of a grid bag. Onto a plain stack of the same item it fills that stack;
        /// onto one other stack it swaps when both fit. Returns false when nothing changed.
        /// </summary>
        public bool MoveStack(Bag bag, ItemStack stack, int x, int y)
        {
            if (!bag.Contains(stack)) return false;
            var there = bag.At(x, y);
            if (there != null && there != stack && Merge(bag, stack, there)) return true;
            bool done = bag.MoveTo(stack, x, y);
            if (!done && there != null && there != stack && there.X == x && there.Y == y) done = bag.Swap(stack, there);
            if (!done && there == stack) return false;
            if (done) Changed?.Invoke(bag);
            return done;
        }

        /// <summary>Moves a stack to a slot of a list bag: fills a plain stack of the same item there, else swaps.</summary>
        public bool MoveStack(Bag bag, ItemStack stack, int index)
        {
            if (!bag.Contains(stack)) return false;
            var there = index >= 0 && index < bag.Stacks.Count ? bag.Stacks[index] : null;
            if (there != null && there != stack && Merge(bag, stack, there)) return true;
            bool done = there != null ? bag.Swap(stack, there) : bag.MoveToIndex(stack, bag.Stacks.Count - 1);
            if (done) Changed?.Invoke(bag);
            return done;
        }

        bool Merge(Bag bag, ItemStack from, ItemStack into)
        {
            if (from.Item.Id != into.Item.Id || from.IsCustom || into.IsCustom) return false;
            int put = Math.Min(from.Amount, into.Item.StackLimit - into.Amount);
            if (put <= 0) return false;
            into.Amount += put;
            from.Amount -= put;
            if (from.Amount == 0) bag.Detach(from);
            Changed?.Invoke(bag);
            return true;
        }

        /// <summary>Splits <paramref name="amount"/> off a stack into a new slot. Returns the new stack, or null when there is no room.</summary>
        public ItemStack? Split(Bag bag, ItemStack stack, int amount)
        {
            if (!bag.Contains(stack) || amount <= 0 || amount >= stack.Amount) return null;
            var piece = stack.CopyWith(amount);
            stack.Amount -= amount;
            if (!bag.PlaceNew(piece))
            {
                stack.Amount += amount;
                return null;
            }
            Changed?.Invoke(bag);
            return piece;
        }

        /// <summary>
        /// Merges part-filled stacks of the same item, then orders them: by "name", "kind", "price",
        /// "amount" or "weight". Grid bags are packed again, the biggest items first. Returns false when a grid
        /// could not be packed (it stays as it was).
        /// </summary>
        public bool Sort(Bag bag, string by)
        {
            // Merge plain stacks of the same item.
            var plain = new Dictionary<string, ItemStack>(StringComparer.Ordinal);
            foreach (var s in new List<ItemStack>(bag.Stacks))
            {
                if (s.IsCustom) continue;
                if (plain.TryGetValue(s.Item.Id, out var into) && into.Amount < into.Item.StackLimit)
                {
                    int put = Math.Min(s.Amount, into.Item.StackLimit - into.Amount);
                    into.Amount += put;
                    s.Amount -= put;
                    if (s.Amount == 0) { bag.Detach(s); continue; }
                }
                plain[s.Item.Id] = s;
            }
            var order = new List<ItemStack>(bag.Stacks);
            Comparison<ItemStack> key = by switch
            {
                "kind" => (a, b) => Compare(KindName(a.Item), KindName(b.Item), a, b),
                "price" => (a, b) => b.Item.Price != a.Item.Price ? b.Item.Price.CompareTo(a.Item.Price) : Compare("", "", a, b),
                "amount" => (a, b) => b.Amount != a.Amount ? b.Amount.CompareTo(a.Amount) : Compare("", "", a, b),
                "weight" => (a, b) => b.Item.Weight != a.Item.Weight ? b.Item.Weight.CompareTo(a.Item.Weight) : Compare("", "", a, b),
                _ => (a, b) => Compare("", "", a, b),
            };
            bool ok;
            if (bag.IsGrid)
            {
                // Big items first so they find room; the chosen order among equal sizes.
                var packed = new List<ItemStack>(order);
                packed.Sort((a, b) =>
                {
                    int area = (b.Item.Width * b.Item.Height).CompareTo(a.Item.Width * a.Item.Height);
                    return area != 0 ? area : key(a, b);
                });
                ok = bag.Repack(packed);
            }
            else
            {
                order.Sort(key);
                ok = bag.Repack(order);
            }
            Changed?.Invoke(bag);
            return ok;
        }

        static int Compare(string kindA, string kindB, ItemStack a, ItemStack b)
        {
            int c = string.Compare(kindA, kindB, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
            c = string.Compare(a.Item.Name, b.Item.Name, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : b.Amount.CompareTo(a.Amount);
        }

        /// <summary>The name of the kind an item is (its Parent's name), or "" for none.</summary>
        public string KindName(ItemDefinition item) => ParentOf(item)?.Name ?? "";

        /// <summary>
        /// Makes a bag bigger (or smaller with negative numbers): a grid gets columns and rows, a list gets
        /// slots. Returns false (and changes nothing) when what it holds would no longer fit.
        /// </summary>
        public bool Expand(Bag bag, int columns, int rows, int slots)
        {
            bool ok = bag.IsGrid
                ? bag.Resize(Math.Max(1, bag.Columns + columns), Math.Max(1, bag.Rows + rows), 0)
                : bag.Slots == 0 && slots >= 0 || bag.Resize(0, 0, Math.Max(1, bag.Slots + slots));
            if (ok) Changed?.Invoke(bag);
            return ok;
        }

        /// <summary>Makes a bag a grid of this size (engine components call it), keeping what it holds when it fits.</summary>
        public bool SetUpGrid(Bag bag, int columns, int rows) => bag.Resize(Math.Max(1, columns), Math.Max(1, rows), 0);

        // ---- sockets

        /// <summary>True when a copy has a free socket that takes this item.</summary>
        public bool CanAttach(ItemStack host, ItemDefinition gem) =>
            host.FreeSockets > 0 && gem.Id != host.Item.Id && (host.Item.SocketKind.Length == 0 || IsKindOf(gem, host.Item.SocketKind));

        /// <summary>
        /// Puts one <paramref name="gem"/> from the bag in a free socket of a copy. A stack of several copies
        /// gives one copy its own slot first. Fires "item removed" for the gem and "when attached".
        /// </summary>
        public bool Attach(Bag bag, ItemStack host, ItemDefinition gem)
        {
            if (!bag.Contains(host)) return Problem("That item is not in the bag");
            if (bag.Count(gem) < 1) return Problem($"No {gem.Name} to attach");
            if (!CanAttach(host, gem)) return Problem(host.FreeSockets == 0 ? $"{host.Item.Name} has no free socket" : $"{gem.Name} does not fit {host.Item.Name}");
            var before = bag.Snapshot();
            if (host.Amount > 1)
            {
                var one = host.CopyWith(1);
                host.Amount -= 1;
                one.Socketed.Add(gem); // custom now: placed on its own
                if (!bag.PlaceNew(one)) { bag.Restore(before); return Problem("No room to set one apart"); }
                host = one;
            }
            else host.Socketed.Add(gem);
            if (bag.Remove(gem, 1) != 1) { host.Socketed.Remove(gem); bag.Restore(before); return Problem($"No {gem.Name} to attach"); }
            Notify(bag, InventoryIds.OnRemoved, gem, 1);
            FireSocket(InventoryIds.OnAttach, bag, host.Item, gem);
            return true;
        }

        /// <summary>Attaches a gem to the first copy of an item with a socket that takes it.</summary>
        public bool Attach(Bag bag, ItemDefinition item, ItemDefinition gem)
        {
            foreach (var s in bag.Stacks)
                if (s.Item.Id == item.Id && CanAttach(s, gem)) return Attach(bag, s, gem);
            return Problem(bag.Count(item) == 0 ? $"No {item.Name} in the bag" : $"No {item.Name} has a free socket for {gem.Name}");
        }

        /// <summary>Takes a socketed item out (the last one, or the one at <paramref name="index"/>) back into the bag.</summary>
        public bool Detach(Bag bag, ItemStack host, int index = -1)
        {
            if (!bag.Contains(host) || host.Socketed.Count == 0) return Problem("Nothing to take out");
            if (index < 0 || index >= host.Socketed.Count) index = host.Socketed.Count - 1;
            var gem = host.Socketed[index];
            host.Socketed.RemoveAt(index);
            if (bag.Add(gem, 1) != 1)
            {
                host.Socketed.Insert(index, gem);
                return Problem($"No room for {gem.Name}");
            }
            Notify(bag, InventoryIds.OnAdded, gem, 1);
            FireSocket(InventoryIds.OnDetach, bag, host.Item, gem);
            return true;
        }

        /// <summary>Takes a gem (empty: any) out of the first copy of an item that holds it.</summary>
        public bool Detach(Bag bag, ItemDefinition item, string gemId)
        {
            foreach (var s in bag.Stacks)
            {
                if (s.Item.Id != item.Id) continue;
                for (int i = s.Socketed.Count - 1; i >= 0; i--)
                    if (gemId.Length == 0 || s.Socketed[i].Id == gemId) return Detach(bag, s, i);
            }
            return Problem($"No {item.Name} holds that");
        }

        void FireSocket(string trigger, Bag bag, ItemDefinition item, ItemDefinition gem)
        {
            var parameters = new Dictionary<string, Value>
            {
                ["item"] = Value.FromText(item.Id),
                ["name"] = Value.FromText(item.Name),
                ["gem"] = Value.FromText(gem.Id),
            };
            host.FireAll(trigger, (ev, t) => MatchesItem(t, item) && MatchesBag(ev, t, bag), _ => new RunArgs(null, bag.Owner, parameters));
        }

        // ---- cooldowns

        /// <summary>Seconds left before an item (or its cooldown group) can be used again from this bag.</summary>
        public double CooldownLeft(Bag bag, ItemDefinition item) =>
            bag.Cooldowns.TryGetValue(item.CooldownKey, out var c) ? Math.Max(0, c.Until - host.Time) : 0;

        /// <summary>How much of the wait is left, 1 just after use to 0 when ready (views draw it).</summary>
        public double CooldownRatio(Bag bag, ItemDefinition item) =>
            bag.Cooldowns.TryGetValue(item.CooldownKey, out var c) && c.Length > 0 ? Math.Max(0, Math.Min(1, (c.Until - host.Time) / c.Length)) : 0;

        /// <summary>Starts a wait before the item (and every item in its group) can be used again.</summary>
        public void StartCooldown(Bag bag, ItemDefinition item, double seconds)
        {
            if (seconds <= 0) { bag.Cooldowns.Remove(item.CooldownKey); return; }
            bag.Cooldowns[item.CooldownKey] = (host.Time + seconds, seconds);
        }

        /// <summary>Ends an item's wait, or every wait of the bag when <paramref name="item"/> is null.</summary>
        public void ClearCooldowns(Bag bag, ItemDefinition? item)
        {
            if (item == null) bag.Cooldowns.Clear();
            else bag.Cooldowns.Remove(item.CooldownKey);
        }

        // ---- hotbar

        /// <summary>Puts an item on a hotbar slot (0 first); an empty id clears it. An item is on one slot at most.</summary>
        public void SetHotbar(Bag bag, int slot, string itemId)
        {
            if (slot < 0) return;
            itemId ??= "";
            for (int i = 0; i < bag.Hotbar.Count; i++)
                if (itemId.Length > 0 && bag.Hotbar[i] == itemId) bag.Hotbar[i] = "";
            while (bag.Hotbar.Count <= slot) bag.Hotbar.Add("");
            bag.Hotbar[slot] = itemId;
            Changed?.Invoke(bag);
        }

        /// <summary>The item on a hotbar slot, or null when it is empty.</summary>
        public ItemDefinition? HotbarItem(Bag bag, int slot) =>
            slot >= 0 && slot < bag.Hotbar.Count && bag.Hotbar[slot].Length > 0 && TryGetItem(bag.Hotbar[slot], out var item) ? item : null;

        /// <summary>Uses the item on a hotbar slot. False when the slot is empty, the bag has none or it is cooling down.</summary>
        public bool UseHotbar(Bag bag, int slot)
        {
            var item = HotbarItem(bag, slot);
            return item != null && Use(bag, item);
        }

        // ---- currencies and wealth

        public IEnumerable<CurrencyDefinition> Currencies
        {
            get { foreach (var id in currencyOrder) yield return currencies[id]; }
        }

        /// <summary>Adds or replaces a currency. The first one added is the default.</summary>
        public CurrencyDefinition AddCurrency(CurrencyDefinition currency)
        {
            if (!currencies.ContainsKey(currency.Id)) currencyOrder.Add(currency.Id);
            currencies[currency.Id] = currency;
            return currency;
        }

        public bool TryGetCurrency(string id, out CurrencyDefinition currency) => currencies.TryGetValue(Currency(id), out currency!);

        /// <summary>The currency an empty id means: the first one added, else "coins".</summary>
        public string DefaultCurrency => currencyOrder.Count > 0 ? currencyOrder[0] : "coins";

        /// <summary>The currency id itself, or the default for an empty one.</summary>
        public string Currency(string id) => string.IsNullOrEmpty(id) ? DefaultCurrency : id;

        /// <summary>The currency an item's price is in.</summary>
        public string CurrencyOf(ItemDefinition item) => Currency(item.Currency);

        /// <summary>An amount written with its currency's coins ("1g 20s"), or as "120 coins".</summary>
        public string Format(string currency, double amount)
        {
            currency = Currency(currency);
            if (currencies.TryGetValue(currency, out var c)) return c.Coins.Count > 0 ? c.Format(amount) : $"{Math.Floor(amount)} {c.Name}";
            return $"{Math.Floor(amount)} {currency}";
        }

        public double WealthOf(Bag bag, string currency) => bag.WealthOf(Currency(currency));

        /// <summary>Adds (or with a negative change, spends) money. Returns false, changing nothing, when it would go below 0.</summary>
        public bool ChangeWealth(Bag bag, string currency, double change)
        {
            currency = Currency(currency);
            double now = bag.WealthOf(currency);
            if (now + change < -1e-9) return Problem($"Not enough {NameOf(currency)}");
            if (change == 0) return true;
            bag.Wealth[currency] = Math.Max(0, now + change);
            FireWealth(bag, currency, change);
            return true;
        }

        public void SetWealth(Bag bag, string currency, double amount)
        {
            currency = Currency(currency);
            double change = Math.Max(0, amount) - bag.WealthOf(currency);
            bag.Wealth[currency] = Math.Max(0, amount);
            if (change != 0) FireWealth(bag, currency, change);
        }

        /// <summary>Moves up to <paramref name="amount"/> of money. Returns how much moved.</summary>
        public double MoveWealth(Bag from, Bag to, string currency, double amount)
        {
            currency = Currency(currency);
            double n = Math.Min(Math.Max(0, amount), from.WealthOf(currency));
            if (n <= 0 || from == to) return 0;
            ChangeWealth(from, currency, -n);
            ChangeWealth(to, currency, n);
            return n;
        }

        string NameOf(string currency) => currencies.TryGetValue(currency, out var c) ? c.Name : currency;

        void FireWealth(Bag bag, string currency, double change)
        {
            Changed?.Invoke(bag);
            var parameters = new Dictionary<string, Value>
            {
                ["currency"] = Value.FromText(currency),
                ["amount"] = Value.FromNumber(bag.WealthOf(currency)),
                ["change"] = Value.FromNumber(change),
            };
            host.FireAll(InventoryIds.OnWealth, (ev, t) => MatchesText(t, "currency", currency) && MatchesBag(ev, t, bag), _ => new RunArgs(null, bag.Owner, parameters));
        }

        // ---- shops

        /// <summary>Makes an object's bag a shop with these settings (engine components call it).</summary>
        public ShopSettings SetUpShop(object owner)
        {
            var bag = BagOf(owner);
            if (!shops.TryGetValue(bag, out var shop)) shops[bag] = shop = new ShopSettings();
            return shop;
        }

        public bool IsShop(Bag bag) => shops.ContainsKey(bag);

        /// <summary>A bag's shop settings; a bag that was not set up as a shop trades with the defaults.</summary>
        public ShopSettings ShopOf(Bag bag) => shops.TryGetValue(bag, out var s) ? s : SetUpShop(bag.Owner);

        /// <summary>What one copy is worth: the item's price plus what is in its sockets.</summary>
        public double PriceOf(ItemStack stack)
        {
            double p = stack.Item.Price;
            foreach (var gem in stack.Socketed) p += gem.Price;
            return p;
        }

        /// <summary>What the shop charges for one (rounded up).</summary>
        public double BuyPrice(Bag shop, ItemStack stack) => Math.Ceiling(PriceOf(stack) * ShopOf(shop).BuyRate - 1e-9);
        public double BuyPrice(Bag shop, ItemDefinition item) => Math.Ceiling(item.Price * ShopOf(shop).BuyRate - 1e-9);

        /// <summary>What the shop pays for one (rounded down).</summary>
        public double SellPrice(Bag shop, ItemStack stack) => Math.Floor(PriceOf(stack) * ShopOf(shop).SellRate + 1e-9);
        public double SellPrice(Bag shop, ItemDefinition item) => Math.Floor(item.Price * ShopOf(shop).SellRate + 1e-9);

        /// <summary>True when the shop takes this kind of item.</summary>
        public bool Buys(Bag shop, ItemDefinition item)
        {
            var settings = ShopOf(shop);
            if (settings.Buys.Count == 0) return true;
            foreach (var kind in settings.Buys) if (IsKindOf(item, kind)) return true;
            return false;
        }

        /// <summary>Buys <paramref name="amount"/> of a stack the shop shows. All or nothing; see <see cref="LastProblem"/> when false.</summary>
        public bool Buy(Bag shop, Bag client, ItemStack stack, int amount, bool dryRun = false)
        {
            var settings = ShopOf(shop);
            if (shop == client || amount <= 0 || !shop.Contains(stack)) return Problem("Nothing to buy");
            if (!settings.InfiniteStock && stack.Amount < amount) return Problem($"Only {stack.Amount} left");
            string currency = CurrencyOf(stack.Item);
            double total = BuyPrice(shop, stack) * amount;
            if (client.WealthOf(currency) + 1e-9 < total) return Problem($"Not enough {NameOf(currency)}");
            var piece = stack.CopyWith(amount);
            if (piece.IsCustom ? !client.HasRoomForStack(piece) : client.SpaceFor(stack.Item) < amount) return Problem("No room in the bag");
            if (dryRun) return true;
            if (settings.InfiniteStock)
            {
                if (piece.IsCustom) client.AddStack(piece);
                else client.Add(stack.Item, amount);
            }
            else
            {
                Transfer(shop, stack, client, amount, null);
                Notify(shop, InventoryIds.OnRemoved, stack.Item, amount);
            }
            Notify(client, InventoryIds.OnAdded, stack.Item, amount);
            ChangeWealth(client, currency, -total);
            if (!settings.InfiniteMoney) ChangeWealth(shop, currency, total);
            FireTrade(InventoryIds.OnBuy, shop, client, stack.Item, amount, total);
            return true;
        }

        /// <summary>Buys an item the shop has (its first stack).</summary>
        public bool Buy(Bag shop, Bag client, ItemDefinition item, int amount, bool dryRun = false)
        {
            var stack = shop.First(item.Id);
            return stack != null ? Buy(shop, client, stack, amount, dryRun) : Problem($"The shop has no {item.Name}");
        }

        /// <summary>Sells <paramref name="amount"/> of one of the client's stacks to the shop. All or nothing.</summary>
        public bool Sell(Bag shop, Bag client, ItemStack stack, int amount, bool dryRun = false)
        {
            var settings = ShopOf(shop);
            if (shop == client || amount <= 0 || !client.Contains(stack)) return Problem("Nothing to sell");
            if (stack.Amount < amount) return Problem($"You have only {stack.Amount}");
            if (!Buys(shop, stack.Item)) return Problem($"The shop does not buy {stack.Item.Name}");
            string currency = CurrencyOf(stack.Item);
            double total = SellPrice(shop, stack) * amount;
            if (!settings.InfiniteMoney && shop.WealthOf(currency) + 1e-9 < total) return Problem($"The shop cannot pay {Format(currency, total)}");
            var piece = stack.CopyWith(amount);
            if (piece.IsCustom ? !shop.HasRoomForStack(piece) : shop.SpaceFor(stack.Item) < amount) return Problem("The shop has no room");
            if (dryRun) return true;
            Transfer(client, stack, shop, amount, null);
            Notify(client, InventoryIds.OnRemoved, stack.Item, amount);
            Notify(shop, InventoryIds.OnAdded, stack.Item, amount);
            if (!settings.InfiniteMoney) ChangeWealth(shop, currency, -total);
            ChangeWealth(client, currency, total);
            FireTrade(InventoryIds.OnSell, shop, client, stack.Item, amount, total);
            return true;
        }

        /// <summary>Sells an item the client has: plain copies first.</summary>
        public bool Sell(Bag shop, Bag client, ItemDefinition item, int amount, bool dryRun = false)
        {
            if (client.Count(item) < amount) return Problem($"You have only {client.Count(item)} {item.Name}");
            // One stack may not hold them all: sell stack by stack, checking first.
            var stacks = new List<ItemStack>();
            foreach (var s in client.Stacks) if (s.Item.Id == item.Id) stacks.Add(s);
            stacks.Sort((a, b) => a.IsCustom.CompareTo(b.IsCustom));
            int left = amount;
            var plan = new List<(ItemStack, int)>();
            foreach (var s in stacks)
            {
                if (left == 0) break;
                int n = Math.Min(left, s.Amount);
                plan.Add((s, n));
                left -= n;
            }
            if (plan.Count == 1) return Sell(shop, client, plan[0].Item1, plan[0].Item2, dryRun);
            var shopBefore = shop.Snapshot();
            var clientBefore = client.Snapshot();
            double shopMoney = shop.WealthOf(CurrencyOf(item)), clientMoney = client.WealthOf(CurrencyOf(item));
            foreach (var (s, n) in plan)
                if (!Sell(shop, client, s, n, dryRun: true) || !dryRun && !Sell(shop, client, s, n))
                {
                    if (!dryRun)
                    {
                        shop.Restore(shopBefore);
                        client.Restore(clientBefore);
                        shop.Wealth[CurrencyOf(item)] = shopMoney;
                        client.Wealth[CurrencyOf(item)] = clientMoney;
                        Changed?.Invoke(shop);
                        Changed?.Invoke(client);
                    }
                    return false;
                }
            return true;
        }

        void FireTrade(string trigger, Bag shop, Bag client, ItemDefinition item, int amount, double total)
        {
            var parameters = new Dictionary<string, Value>
            {
                ["item"] = Value.FromText(item.Id),
                ["name"] = Value.FromText(item.Name),
                ["amount"] = Value.FromNumber(amount),
                ["price"] = Value.FromNumber(total),
            };
            host.FireAll(trigger, (ev, t) => MatchesItem(t, item) && MatchesBag(ev, t, shop, "shop"), _ => new RunArgs(null, client.Owner, parameters));
        }

        // ---- crafting and dismantling

        public IEnumerable<RecipeDefinition> Recipes
        {
            get { foreach (var id in recipeOrder) yield return recipes[id]; }
        }

        public RecipeDefinition AddRecipe(RecipeDefinition recipe)
        {
            if (!recipes.ContainsKey(recipe.Id)) recipeOrder.Add(recipe.Id);
            recipes[recipe.Id] = recipe;
            return recipe;
        }

        public bool TryGetRecipe(string id, out RecipeDefinition recipe) => recipes.TryGetValue(id ?? "", out recipe!);

        /// <summary>The recipe with this id, or a <c>invalid-value</c> error that names it.</summary>
        public RecipeDefinition RequireRecipe(string id)
        {
            if (TryGetRecipe(id, out var r)) return r;
            throw new StrandException(ErrorCodes.InvalidValue, string.IsNullOrEmpty(id) ? "No recipe was chosen" : $"There is no recipe with the id '{id}'");
        }

        /// <summary>The recipes made at a station ("" = every recipe).</summary>
        public List<RecipeDefinition> RecipesAt(string station)
        {
            var list = new List<RecipeDefinition>();
            foreach (var r in Recipes)
                if (string.IsNullOrEmpty(station) || r.Station.Length == 0 || string.Equals(r.Station, station, StringComparison.OrdinalIgnoreCase)) list.Add(r);
            return list;
        }

        /// <summary>
        /// Makes a recipe <paramref name="times"/> times from what the bag holds: takes the ingredients and puts
        /// in the results. All or nothing; with <paramref name="dryRun"/> it only checks.
        /// </summary>
        public bool Craft(Bag bag, RecipeDefinition recipe, int times = 1, bool dryRun = false)
        {
            if (times <= 0) return Problem("Nothing to make");
            var ingredients = new List<(ItemDefinition Item, int Amount)>();
            foreach (var (id, n) in recipe.Ingredients)
            {
                if (!TryGetItem(id, out var item)) return Problem($"Unknown ingredient '{id}'");
                if (bag.Count(item) < n * times) return Problem($"Needs {n * times} {item.Name}");
                ingredients.Add((item, n * times));
            }
            var results = new List<(ItemDefinition Item, int Amount)>();
            foreach (var (id, n) in recipe.Results)
            {
                if (!TryGetItem(id, out var item)) return Problem($"Unknown result '{id}'");
                results.Add((item, n * times));
            }
            var before = bag.Snapshot();
            foreach (var (item, n) in ingredients) bag.Remove(item, n);
            foreach (var (item, n) in results)
                if (bag.Add(item, n) != n) { bag.Restore(before); return Problem("No room for what it makes"); }
            if (dryRun) { bag.Restore(before); return true; }
            Changed?.Invoke(bag);
            foreach (var (item, n) in ingredients) Fire(InventoryIds.OnRemoved, bag, item, n);
            foreach (var (item, n) in results) Fire(InventoryIds.OnAdded, bag, item, n);
            var parameters = new Dictionary<string, Value>
            {
                ["recipe"] = Value.FromText(recipe.Id),
                ["name"] = Value.FromText(recipe.Name),
                ["item"] = Value.FromText(results.Count > 0 ? results[0].Item.Id : ""),
                ["amount"] = Value.FromNumber(times),
            };
            host.FireAll(InventoryIds.OnCraft, (ev, t) => MatchesText(t, "recipe", recipe.Id) && MatchesBag(ev, t, bag), _ => new RunArgs(null, bag.Owner, parameters));
            return true;
        }

        /// <summary>True when an item gives something back when dismantled (its parts, or what is in its sockets).</summary>
        public bool CanDismantle(ItemDefinition item) => item.Parts.Count > 0 || item.Sockets > 0;

        /// <summary>
        /// Breaks <paramref name="amount"/> copies of a stack into the item's parts; what was in their sockets comes
        /// back too. All or nothing.
        /// </summary>
        public bool Dismantle(Bag bag, ItemStack stack, int amount, bool dryRun = false)
        {
            var item = stack.Item;
            if (!bag.Contains(stack) || amount <= 0 || stack.Amount < amount) return Problem("Nothing to dismantle");
            if (item.Parts.Count == 0 && stack.Socketed.Count == 0) return Problem($"{item.Name} cannot be dismantled");
            var parts = new List<(ItemDefinition Item, int Amount)>();
            foreach (var (id, n) in item.Parts)
            {
                if (!TryGetItem(id, out var part)) return Problem($"Unknown part '{id}'");
                parts.Add((part, n * amount));
            }
            foreach (var gem in stack.Socketed) parts.Add((gem, amount));
            var before = bag.Snapshot();
            bag.Take(stack, amount);
            foreach (var (part, n) in parts)
                if (bag.Add(part, n) != n) { bag.Restore(before); return Problem("No room for the parts"); }
            if (dryRun) { bag.Restore(before); return true; }
            Changed?.Invoke(bag);
            Fire(InventoryIds.OnRemoved, bag, item, amount);
            foreach (var (part, n) in parts) Fire(InventoryIds.OnAdded, bag, part, n);
            var parameters = new Dictionary<string, Value>
            {
                ["item"] = Value.FromText(item.Id),
                ["name"] = Value.FromText(item.Name),
                ["amount"] = Value.FromNumber(amount),
            };
            host.FireAll(InventoryIds.OnDismantle, (ev, t) => MatchesItem(t, item) && MatchesBag(ev, t, bag), _ => new RunArgs(null, bag.Owner, parameters));
            return true;
        }

        /// <summary>Dismantles copies of an item, plain stacks first.</summary>
        public bool Dismantle(Bag bag, ItemDefinition item, int amount, bool dryRun = false)
        {
            if (bag.Count(item) < amount) return Problem($"Needs {amount} {item.Name}");
            var stack = StackOf(bag, item);
            foreach (var s in bag.Stacks) if (s.Item.Id == item.Id && !s.IsCustom && s.Amount >= amount) { stack = s; break; }
            if (stack == null || stack.Amount < amount) return Problem($"Dismantle the {item.Name} one stack at a time");
            return Dismantle(bag, stack, amount, dryRun);
        }
    }
}
