#nullable enable
using System;
using Strand.Catalog;
using Strand.Modules.Inventory;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// With the Inventory module installed: a gun's Ammo Item is an item in its holder's bag. Reloading takes it from
    /// the bag, guns with the same item share it, and picking more up refills them all.
    /// </summary>
    public sealed class AmmoFromBags : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host) => ShooterService.Of(host).AmmoSource = new Source(InventoryService.Of(host));

        sealed class Source : IAmmoSource
        {
            readonly InventoryService inventory;

            public Source(InventoryService inventory) => this.inventory = inventory;

            public int Count(object holder, string item) =>
                inventory.TryGetBag(holder, out var bag) && inventory.TryGetItem(item, out var def) ? bag.Count(def) : 0;

            public int Take(object holder, string item, int amount)
            {
                if (amount <= 0 || !inventory.TryGetBag(holder, out var bag) || !inventory.TryGetItem(item, out var def)) return 0;
                int n = Math.Min(amount, bag.Count(def));
                return n > 0 && inventory.Remove(bag, def, n) ? n : 0;
            }

            public int Give(object holder, string item, int amount) =>
                amount > 0 && inventory.TryGetItem(item, out var def) ? inventory.Add(inventory.BagOf(holder), def, amount) : 0;
        }
    }
}
