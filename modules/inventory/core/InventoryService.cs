using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// The engine's inventory window. Engines implement it (Unity: Strand Inventory UI); without one,
    /// the open and close Instructions only change <see cref="InventoryService.OpenBag"/>.
    /// </summary>
    public interface IInventoryView
    {
        void Open(Bag bag, string title);
        void Close();
        /// <summary>Shows two bags side by side (a chest, a bank, a shop) or the crafting window. See <see cref="InventoryService.Mode"/>.</summary>
        void OpenWith(Bag bag, Bag? other, WindowMode mode, string title);
    }

    /// <summary>What the inventory window shows.</summary>
    public enum WindowMode
    {
        /// <summary>One bag.</summary>
        Bag,
        /// <summary>Two bags: clicking moves items across (a chest, a bank).</summary>
        Transfer,
        /// <summary>A shop's stock and the client's bag: clicking buys and sells.</summary>
        Shop,
        /// <summary>The recipes of a station and the bag that makes them.</summary>
        Craft,
    }

    /// <summary>
    /// The inventory of one Host: known items, bags by owner, and the operations the nodes use. Every
    /// change goes through here so Triggers fire and views refresh. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed partial class InventoryService
    {
        readonly Host host;
        readonly Dictionary<object, Bag> bags = new Dictionary<object, Bag>();

        InventoryService(Host host) { this.host = host; }

        public static InventoryService Of(Host host) => host.Service(h => new InventoryService(h));

        public Host Host => host;
        public ItemCatalog Items { get; } = new ItemCatalog();

        /// <summary>Asked for an id the catalog does not have (an engine can load it then). May return null.</summary>
        public Func<string, ItemDefinition?>? FindMissing { get; set; }

        /// <summary>When true, an unknown id makes a plain item instead of an error (simulators, tests).</summary>
        public bool CreateUnknownItems { get; set; }

        public IInventoryView? View { get; set; }

        /// <summary>The bag shown in the inventory window, or null when it is closed.</summary>
        public Bag? OpenBag { get; private set; }

        /// <summary>Raised after a bag's contents change, for views.</summary>
        public event Action<Bag>? Changed;

        /// <summary>An item was used (after "item used" fired): equipment puts it on or takes it off.</summary>
        public event Action<Bag, ItemDefinition>? Used;

        public IEnumerable<Bag> Bags => bags.Values;

        // ---- items

        public bool TryGetItem(string id, out ItemDefinition item)
        {
            if (Items.TryGet(id, out item)) return true;
            var found = FindMissing?.Invoke(id);
            if (found == null && CreateUnknownItems && !string.IsNullOrEmpty(id)) found = new ItemDefinition(id, id);
            if (found == null) return false;
            item = Items.Add(found);
            return true;
        }

        /// <summary>The item with this id, or a <c>invalid-value</c> error that names it.</summary>
        public ItemDefinition RequireItem(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new StrandException(ErrorCodes.InvalidValue, "No item was chosen");
            if (TryGetItem(id, out var item)) return item;
            throw new StrandException(ErrorCodes.InvalidValue, $"There is no item with the id '{id}'");
        }

        // ---- bags

        /// <summary>The bag an object carries. Objects without one get an empty bag with no slot limit.</summary>
        public Bag BagOf(object owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (!bags.TryGetValue(owner, out var bag))
            {
                bag = new Bag(owner, 0, host.NameOf(owner));
                bags[owner] = bag;
            }
            return bag;
        }

        public bool TryGetBag(object owner, out Bag bag) => bags.TryGetValue(owner, out bag!);

        /// <summary>Gives an object a bag with these settings (engine components call it). Keeps what it holds.</summary>
        public Bag SetUpBag(object owner, int slots, string name, double maxWeight = 0)
        {
            var bag = BagOf(owner);
            bag.Slots = Math.Max(0, slots);
            bag.MaxWeight = Math.Max(0, maxWeight);
            bag.Name = string.IsNullOrEmpty(name) ? host.NameOf(owner) : name;
            return bag;
        }

        /// <summary>Forgets an object's bag (when the object is destroyed).</summary>
        public void Forget(object owner)
        {
            if (!bags.TryGetValue(owner, out var bag)) return;
            bags.Remove(owner);
            if (OpenBag == bag) Close();
        }

        // ---- changes

        /// <summary>Adds what fits. Returns how many were added; fires "item added" when any were.</summary>
        public int Add(Bag bag, ItemDefinition item, int amount)
        {
            int added = bag.Add(item, amount);
            if (added > 0) Notify(bag, InventoryIds.OnAdded, item, added);
            return added;
        }

        /// <summary>Puts items in a bag without firing Triggers (starting contents). Returns how many fit.</summary>
        public int Stock(Bag bag, ItemDefinition item, int amount)
        {
            int added = bag.Add(item, amount);
            if (added > 0) Changed?.Invoke(bag);
            return added;
        }

        /// <summary>Removes <paramref name="amount"/> when the bag holds that many; otherwise removes nothing and returns false.</summary>
        public bool Remove(Bag bag, ItemDefinition item, int amount)
        {
            if (amount <= 0) return true;
            if (bag.Count(item) < amount) return false;
            bag.Remove(item, amount);
            Notify(bag, InventoryIds.OnRemoved, item, amount);
            return true;
        }

        /// <summary>Moves up to <paramref name="amount"/> that the source holds and the destination has room for. Returns how many moved.</summary>
        public int Move(Bag from, Bag to, ItemDefinition item, int amount)
        {
            if (from == to || amount <= 0) return 0;
            int moved = 0;
            // Plain stacks first, the last ones first; copies with values of their own move whole.
            for (int pass = 0; pass < 2 && moved < amount; pass++)
                for (int i = from.Stacks.Count - 1; i >= 0 && moved < amount; i--)
                {
                    if (i >= from.Stacks.Count) continue;
                    var s = from.Stacks[i];
                    if (s.Item.Id != item.Id || s.IsCustom != (pass == 1)) continue;
                    moved += Transfer(from, s, to, amount - moved, null);
                }
            if (moved <= 0) return 0;
            Notify(from, InventoryIds.OnRemoved, item, moved);
            Notify(to, InventoryIds.OnAdded, item, moved);
            return moved;
        }

        /// <summary>
        /// Moves up to <paramref name="amount"/> of one stack into another bag, keeping its values, without
        /// firing anything. With <paramref name="at"/>, a grid bag gets it at that cell when it fits there.
        /// </summary>
        internal int Transfer(Bag from, ItemStack stack, Bag to, int amount, (int X, int Y)? at)
        {
            if (from == to || !from.Contains(stack)) return 0;
            int n = Math.Min(amount, stack.Amount);
            if (n <= 0) return 0;
            if (stack.IsCustom)
            {
                var piece = n == stack.Amount ? stack : stack.CopyWith(n);
                if (!to.HasRoomForStack(piece)) return 0;
                from.Take(stack, n);
                if (at != null && to.IsGrid) to.PlaceAt(piece, at.Value.X, at.Value.Y);
                else to.AddStack(piece);
                return n;
            }
            if (at != null && to.IsGrid)
            {
                var there = to.At(at.Value.X, at.Value.Y);
                if (there != null && there.Item.Id == stack.Item.Id && !there.IsCustom)
                {
                    // Onto a stack of the same item: fill it.
                    int put = Math.Min(Math.Min(n, stack.Item.StackLimit - there.Amount), to.SpaceFor(stack.Item));
                    if (put <= 0) return 0;
                    from.Take(stack, put);
                    there.Amount += put;
                    return put;
                }
                if (there == null && to.Fits(stack.Item.Width, stack.Item.Height, at.Value.X, at.Value.Y, null))
                {
                    var piece = new ItemStack(stack.Item, Math.Min(n, stack.Item.StackLimit));
                    if (to.PlaceNew(piece))
                    {
                        to.MoveTo(piece, at.Value.X, at.Value.Y);
                        from.Take(stack, piece.Amount);
                        return piece.Amount;
                    }
                }
            }
            n = Math.Min(n, to.SpaceFor(stack.Item));
            if (n <= 0) return 0;
            from.Take(stack, n);
            to.Add(stack.Item, n);
            return n;
        }

        /// <summary>
        /// Moves up to <paramref name="amount"/> of one stack into another bag, keeping its values; with a cell
        /// (<paramref name="x"/>, <paramref name="y"/> ≥ 0) a grid bag gets it there when it fits (views drop it there). Returns how many moved.
        /// </summary>
        public int MoveStack(Bag from, ItemStack stack, Bag to, int amount, int x = -1, int y = -1)
        {
            var item = stack.Item;
            int n = Transfer(from, stack, to, amount, x >= 0 && y >= 0 ? (x, y) : ((int, int)?)null);
            if (n <= 0) return 0;
            Notify(from, InventoryIds.OnRemoved, item, n);
            Notify(to, InventoryIds.OnAdded, item, n);
            return n;
        }

        /// <summary>Takes up to <paramref name="amount"/> out of one stack (a drop). Returns what was taken, with its values, or null.</summary>
        public ItemStack? TakeOut(Bag bag, ItemStack stack, int amount)
        {
            var item = stack.Item;
            var taken = bag.Take(stack, amount);
            if (taken != null) Notify(bag, InventoryIds.OnRemoved, item, taken.Amount);
            return taken;
        }

        /// <summary>Moves every item that fits. Returns true when the source ends up empty.</summary>
        public bool MoveAll(Bag from, Bag to)
        {
            if (from == to) return true;
            var items = new List<ItemDefinition>();
            foreach (var s in from.Stacks) if (!items.Contains(s.Item)) items.Add(s.Item);
            foreach (var item in items) Move(from, to, item, from.Count(item));
            // Money goes too.
            foreach (var currency in new List<string>(from.Wealth.Keys))
                if (from.WealthOf(currency) > 0) MoveWealth(from, to, currency, from.WealthOf(currency));
            return from.IsEmpty;
        }

        public void Clear(Bag bag)
        {
            if (bag.IsEmpty) return;
            var removed = new List<(ItemDefinition Item, int Amount)>();
            foreach (var s in bag.Stacks) removed.Add((s.Item, s.Amount));
            bag.Clear();
            Changed?.Invoke(bag);
            foreach (var (item, amount) in removed) Fire(InventoryIds.OnRemoved, bag, item, amount);
        }

        /// <summary>
        /// Uses an item the bag holds: takes one away when the item is consumed on use, then fires
        /// "item used" with the bag's owner as Target. Returns false when the bag has none.
        /// </summary>
        public bool Use(Bag bag, ItemDefinition item)
        {
            if (bag.Count(item) <= 0 || CooldownLeft(bag, item) > 0) return false;
            if (item.Cooldown > 0) StartCooldown(bag, item, item.Cooldown);
            if (item.ConsumeOnUse) Remove(bag, item, 1);
            Fire(InventoryIds.OnUsed, bag, item, 1);
            Used?.Invoke(bag, item);
            return true;
        }

        void Notify(Bag bag, string trigger, ItemDefinition item, int amount)
        {
            Changed?.Invoke(bag);
            Fire(trigger, bag, item, amount);
        }

        internal void Fire(string trigger, Bag bag, ItemDefinition item, int amount)
        {
            var parameters = new Dictionary<string, Value>
            {
                ["item"] = Value.FromText(item.Id),
                ["name"] = Value.FromText(item.Name),
                ["amount"] = Value.FromNumber(amount),
            };
            host.FireAll(trigger, (ev, t) => MatchesItem(t, item) && MatchesBag(ev, t, bag), _ => new RunArgs(null, bag.Owner, parameters));
        }

        /// <summary>True when a Trigger's text parameter is empty (any) or this id, or (for items) a kind this item is.</summary>
        public bool MatchesItem(CompiledNode trigger, ItemDefinition item, string param = "item") =>
            trigger.TryGetLiteral(param, out var v) && v.Kind == ValueKind.Text && (v.AsText.Length == 0 || IsKindOf(item, v.AsText));

        public static bool MatchesText(CompiledNode trigger, string param, string id) =>
            trigger.TryGetLiteral(param, out var v) && v.Kind == ValueKind.Text && (v.AsText.Length == 0 || v.AsText == id);

        /// <summary>True when a Trigger's object parameter names the bag's owner.</summary>
        public bool MatchesBag(EventInstance ev, CompiledNode trigger, Bag bag, string param = "bag")
        {
            if (!trigger.TryGetLiteral(param, out var v)) return false;
            var owner = host.ResolveObject(ev, RunArgs.Empty, v.Kind == ValueKind.Reference ? v.AsReference : null);
            return owner != null && owner.Equals(bag.Owner);
        }

        // ---- window

        public bool IsOpen => OpenBag != null;

        /// <summary>The second bag of the window (the chest, the shop), or null.</summary>
        public Bag? OtherBag { get; private set; }
        public WindowMode Mode { get; private set; }
        /// <summary>The station whose recipes the crafting window lists ("" = all).</summary>
        public string Station { get; private set; } = "";

        public void Open(Bag bag, string title)
        {
            OpenBag = bag;
            OtherBag = null;
            Mode = WindowMode.Bag;
            View?.Open(bag, string.IsNullOrEmpty(title) ? bag.Name : title);
        }

        /// <summary>Opens the window on a bag and a second one: a chest or bank, a shop (<paramref name="other"/> is the shop), or crafting.</summary>
        public void OpenWith(Bag bag, Bag? other, WindowMode mode, string title, string station = "")
        {
            OpenBag = bag;
            OtherBag = other;
            Mode = mode;
            Station = station ?? "";
            View?.OpenWith(bag, other, mode, string.IsNullOrEmpty(title) ? (other ?? bag).Name : title);
        }

        public void Close()
        {
            if (OpenBag == null) return;
            OpenBag = null;
            OtherBag = null;
            View?.Close();
        }

        /// <summary>For views: call when the player closes the window themselves.</summary>
        public void NotifyClosed()
        {
            OpenBag = null;
            OtherBag = null;
        }

        // ---- saving (strand.save "inventory" part, spec §6)

        /// <summary>
        /// A bag as JSON: <c>{"items": [{"item": "potion", "amount": 3, "x": 0, "y": 0, "values": {…}, "sockets": […]}],
        /// "wealth": {"gold": 120}, "hotbar": ["potion", ""]}</c>. Older saves were just the items array; Read takes both.
        /// </summary>
        public static JsonValue Write(Bag bag)
        {
            var items = new List<JsonValue>();
            foreach (var s in bag.Stacks)
            {
                var fields = new List<KeyValuePair<string, JsonValue>>
                {
                    new KeyValuePair<string, JsonValue>("item", JsonValue.FromString(s.Item.Id)),
                    new KeyValuePair<string, JsonValue>("amount", JsonValue.FromNumber(s.Amount)),
                };
                if (bag.IsGrid)
                {
                    fields.Add(new KeyValuePair<string, JsonValue>("x", JsonValue.FromNumber(s.X)));
                    fields.Add(new KeyValuePair<string, JsonValue>("y", JsonValue.FromNumber(s.Y)));
                }
                if (s.Properties.Count > 0)
                {
                    var values = new List<KeyValuePair<string, JsonValue>>();
                    foreach (var p in s.Properties) values.Add(new KeyValuePair<string, JsonValue>(p.Key, p.Value.ToJson()));
                    fields.Add(new KeyValuePair<string, JsonValue>("values", JsonValue.FromObject(values)));
                }
                if (s.Socketed.Count > 0)
                {
                    var gems = new List<JsonValue>();
                    foreach (var g in s.Socketed) gems.Add(JsonValue.FromString(g.Id));
                    fields.Add(new KeyValuePair<string, JsonValue>("sockets", JsonValue.FromArray(gems)));
                }
                items.Add(JsonValue.FromObject(fields));
            }
            var wealth = new List<KeyValuePair<string, JsonValue>>();
            foreach (var w in bag.Wealth) wealth.Add(new KeyValuePair<string, JsonValue>(w.Key, JsonValue.FromNumber(w.Value)));
            var hotbar = new List<JsonValue>();
            foreach (var h in bag.Hotbar) hotbar.Add(JsonValue.FromString(h ?? ""));
            return JsonValue.FromObject(new[]
            {
                new KeyValuePair<string, JsonValue>("items", JsonValue.FromArray(items)),
                new KeyValuePair<string, JsonValue>("wealth", JsonValue.FromObject(wealth)),
                new KeyValuePair<string, JsonValue>("hotbar", JsonValue.FromArray(hotbar)),
            });
        }

        /// <summary>
        /// Replaces a bag's contents with saved ones, without firing Triggers (views refresh). Unknown
        /// items are skipped and returned, so the engine can warn about them.
        /// </summary>
        public List<string> Read(Bag bag, JsonValue saved)
        {
            var unknown = new List<string>();
            bag.Clear();
            var entries = saved.Kind == JsonKind.Array ? saved : saved.TryGet("items", out var list) && list.Kind == JsonKind.Array ? list : JsonValue.FromArray(new JsonValue[0]);
            foreach (var entry in entries.Items)
            {
                string? id = entry.GetString("item");
                if (id == null || !entry.TryGet("amount", out var n) || n.Kind != JsonKind.Number) continue;
                if (!TryGetItem(id, out var item)) { unknown.Add(id); continue; }
                int amount = (int)Math.Max(0, Math.Min(int.MaxValue, n.AsNumber));
                if (amount == 0) continue;
                var stack = new ItemStack(item, amount);
                if (entry.TryGet("values", out var values) && values.Kind == JsonKind.Object)
                    foreach (var p in values.Properties)
                        if (Value.TryFromJson(p.Value, out var v)) stack.Properties[p.Key] = v;
                if (entry.TryGet("sockets", out var gems) && gems.Kind == JsonKind.Array)
                    foreach (var g in gems.Items)
                    {
                        if (g.Kind != JsonKind.String) continue;
                        if (TryGetItem(g.AsString, out var gem)) stack.Socketed.Add(gem);
                        else unknown.Add(g.AsString);
                    }
                int x = entry.TryGet("x", out var jx) && jx.Kind == JsonKind.Number ? (int)jx.AsNumber : -1;
                int y = entry.TryGet("y", out var jy) && jy.Kind == JsonKind.Number ? (int)jy.AsNumber : -1;
                if (!(x >= 0 && y >= 0 ? bag.PlaceAt(stack, x, y) : stack.IsCustom ? bag.AddStack(stack) : bag.Add(item, amount) == amount))
                    unknown.Add(id + " (no room)");
            }
            bag.Wealth.Clear();
            if (saved.Kind == JsonKind.Object && saved.TryGet("wealth", out var wealth) && wealth.Kind == JsonKind.Object)
                foreach (var w in wealth.Properties)
                    if (w.Value.Kind == JsonKind.Number) bag.Wealth[w.Key] = w.Value.AsNumber;
            bag.Hotbar.Clear();
            if (saved.Kind == JsonKind.Object && saved.TryGet("hotbar", out var hotbar) && hotbar.Kind == JsonKind.Array)
                foreach (var h in hotbar.Items) bag.Hotbar.Add(h.Kind == JsonKind.String ? h.AsString : "");
            Changed?.Invoke(bag);
            return unknown;
        }
    }
}
