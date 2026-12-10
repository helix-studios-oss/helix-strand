#nullable enable
using Strand.Catalog;
using Strand.Modules.Save;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// The <c>inventory</c> module in Unity: adds its nodes, loads item assets from Resources, opens the
    /// inventory window and saves bags of objects with a Save State.
    /// </summary>
    public sealed class InventoryModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => InventoryNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            var service = InventoryService.Of(host);
            foreach (var asset in Resources.LoadAll<StrandItem>("")) Register(service, asset);
            service.FindMissing = Find;
            service.View = new WindowProxy(service);

            StrandSaveSystem.RegisterObjectPart("inventory",
                go =>
                {
                    var h = StrandRunner.Host;
                    return h != null && InventoryService.Of(h).TryGetBag(go, out var bag) ? InventoryService.Write(bag) : null;
                },
                (go, data) =>
                {
                    var s = InventoryService.Of(StrandRunner.EnsureHost());
                    foreach (var id in s.Read(s.BagOf(go), data))
                        Debug.LogWarning($"[Strand] {go.name}: the save has an item '{id}' that no item asset in a Resources folder has.", go);
                });
        }

        /// <summary>Adds an item asset to the catalog (once) and returns its definition.</summary>
        public static ItemDefinition Register(InventoryService service, StrandItem asset)
        {
            var definition = asset.ToDefinition();
            if (service.Items.TryGet(definition.Id, out var known))
            {
                if (known.Source is StrandItem other && other != asset)
                    Debug.LogWarning($"[Strand] Two items use the id '{definition.Id}': {other.name} and {asset.name}. Give each item its own id.", asset);
                return known;
            }
            return service.Items.Add(definition);
        }

        static ItemDefinition? Find(string id)
        {
            // An item asset loaded after Play started (a scene that references it) is found here.
            foreach (var asset in Resources.FindObjectsOfTypeAll<StrandItem>())
                if (asset.Id == id) return asset.ToDefinition();
            return null;
        }

        /// <summary>Finds or creates the scene's Strand Inventory UI when the window is first needed.</summary>
        sealed class WindowProxy : IInventoryView
        {
            readonly InventoryService service;

            public WindowProxy(InventoryService service) { this.service = service; }

            public void Open(Bag bag, string title)
            {
                var ui = StrandInventoryUI.Find(create: true);
                if (ui != null) ui.Show(service, bag, title);
                else Debug.LogWarning("[Strand] The inventory window needs the Unity UI package (com.unity.ugui).");
            }

            public void Close() => StrandInventoryUI.Find(create: false)?.Hide();
        }
    }
}
