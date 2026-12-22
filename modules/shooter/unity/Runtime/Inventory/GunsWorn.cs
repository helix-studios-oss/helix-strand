#nullable enable
using Strand.Catalog;
using Strand.Modules.Inventory;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// With the Inventory module installed: a gun whose Item goes in a slot of its holder's Strand Equipment is worn
    /// there (a pistol at the hip) while it isn't in its hands, and the holder can only take it while wearing it.
    /// </summary>
    public sealed class GunsWorn : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host)
        {
            var inventory = InventoryService.Of(host);
            host.Ticked += _ =>
            {
                foreach (var equipment in StrandEquipment.Active)
                {
                    if (equipment == null || !(equipment.GetComponent<StrandLoadout>() is StrandLoadout loadout)) continue;
                    loadout.CanTake ??= g => !Worn(inventory, equipment, g.Settings.Item, out bool wears) || wears;
                    foreach (var g in loadout.Guns)
                    {
                        if (g == null || !Worn(inventory, equipment, g.Settings.Item, out bool wears)) continue;
                        bool inHands = g.gameObject.activeSelf;
                        // Taken off while in its hands: put away.
                        if (inHands && !wears && loadout.Current == g) { loadout.PutAway(); inHands = false; }
                        // Put away, it slides from its hands to where it is worn.
                        equipment.SetHeld(g.Settings.Item, inHands, g.transform);
                    }
                }
            };
        }

        /// <summary>Whether the item goes in one of the equipment's slots (false: equipment has no say), and whether it is worn.</summary>
        static bool Worn(InventoryService inventory, StrandEquipment equipment, string item, out bool wears)
        {
            wears = false;
            if (string.IsNullOrEmpty(item) || !inventory.TryGetItem(item, out var def) || !(def.Source is StrandItem asset)
                || string.IsNullOrEmpty(asset.EquipSlot) || equipment.Find(asset.EquipSlot) == null) return false;
            wears = equipment.Wears(item);
            return true;
        }
    }
}
