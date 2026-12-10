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
    }

    /// <summary>
    /// The inventory of one Host: known items, bags by owner, and the operations the nodes use. Every
    /// change goes through here so Triggers fire and views refresh. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class InventoryService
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
        public Bag SetUpBag(object owner, int slots, string name)
        {
            var bag = BagOf(owner);
            bag.Slots = Math.Max(0, slots);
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
            int n = Math.Min(Math.Min(amount, from.Count(item)), to.SpaceFor(item));
            if (n <= 0) return 0;
            from.Remove(item, n);
            Notify(from, InventoryIds.OnRemoved, item, n);
            to.Add(item, n);
            Notify(to, InventoryIds.OnAdded, item, n);
            return n;
        }

        /// <summary>Moves every item that fits. Returns true when the source ends up empty.</summary>
        public bool MoveAll(Bag from, Bag to)
        {
            if (from == to) return true;
            var items = new List<ItemDefinition>();
            foreach (var s in from.Stacks) if (!items.Contains(s.Item)) items.Add(s.Item);
            foreach (var item in items) Move(from, to, item, from.Count(item));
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
            if (bag.Count(item) <= 0) return false;
            if (item.ConsumeOnUse) Remove(bag, item, 1);
            Fire(InventoryIds.OnUsed, bag, item, 1);
            return true;
        }

        void Notify(Bag bag, string trigger, ItemDefinition item, int amount)
        {
            Changed?.Invoke(bag);
            Fire(trigger, bag, item, amount);
        }

        void Fire(string trigger, Bag bag, ItemDefinition item, int amount)
        {
            var parameters = new Dictionary<string, Value>
            {
                ["item"] = Value.FromText(item.Id),
                ["name"] = Value.FromText(item.Name),
                ["amount"] = Value.FromNumber(amount),
            };
            host.FireAll(trigger, (ev, t) => MatchesItem(t, item) && MatchesBag(ev, t, bag), _ => new RunArgs(null, bag.Owner, parameters));
        }

        static bool MatchesItem(CompiledNode trigger, ItemDefinition item) =>
            trigger.TryGetLiteral("item", out var v) && v.Kind == ValueKind.Text && (v.AsText.Length == 0 || v.AsText == item.Id);

        bool MatchesBag(EventInstance ev, CompiledNode trigger, Bag bag)
        {
            if (!trigger.TryGetLiteral("bag", out var v)) return false;
            var owner = host.ResolveObject(ev, RunArgs.Empty, v.Kind == ValueKind.Reference ? v.AsReference : null);
            return owner != null && owner.Equals(bag.Owner);
        }

        // ---- window

        public bool IsOpen => OpenBag != null;

        public void Open(Bag bag, string title)
        {
            OpenBag = bag;
            View?.Open(bag, string.IsNullOrEmpty(title) ? bag.Name : title);
        }

        public void Close()
        {
            if (OpenBag == null) return;
            OpenBag = null;
            View?.Close();
        }

        /// <summary>For views: call when the player closes the window themselves.</summary>
        public void NotifyClosed() => OpenBag = null;

        // ---- saving (strand.save "inventory" part, spec §6)

        /// <summary>The contents of a bag as JSON: <c>[{"item": "potion", "amount": 3}, …]</c>.</summary>
        public static JsonValue Write(Bag bag)
        {
            var items = new List<JsonValue>();
            foreach (var s in bag.Stacks)
                items.Add(JsonValue.FromObject(new[]
                {
                    new KeyValuePair<string, JsonValue>("item", JsonValue.FromString(s.Item.Id)),
                    new KeyValuePair<string, JsonValue>("amount", JsonValue.FromNumber(s.Amount)),
                }));
            return JsonValue.FromArray(items);
        }

        /// <summary>
        /// Replaces a bag's contents with saved ones, without firing Triggers (views refresh). Unknown
        /// items are skipped and returned, so the engine can warn about them.
        /// </summary>
        public List<string> Read(Bag bag, JsonValue saved)
        {
            var unknown = new List<string>();
            bag.Clear();
            foreach (var entry in saved.Items)
            {
                string? id = entry.GetString("item");
                if (id == null || !entry.TryGet("amount", out var n) || n.Kind != JsonKind.Number) continue;
                if (TryGetItem(id, out var item)) bag.Add(item, (int)Math.Max(0, Math.Min(int.MaxValue, n.AsNumber)));
                else unknown.Add(id);
            }
            Changed?.Invoke(bag);
            return unknown;
        }
    }
}
