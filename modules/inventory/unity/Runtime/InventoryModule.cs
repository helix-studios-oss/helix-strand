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
        public void AddNodes(NodeCatalog catalog)
        {
            InventoryNodes.AddTo(catalog);
            EquipmentNodes.AddTo(catalog);
        }

        public void SetUp(Host host)
        {
            var service = InventoryService.Of(host);
            // Currencies first: the first one loaded is the default.
            var currencies = new System.Collections.Generic.List<StrandCurrency>(Resources.LoadAll<StrandCurrency>(""));
            currencies.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var currency in currencies) Register(service, currency);
            foreach (var asset in Resources.LoadAll<StrandItem>("")) Register(service, asset);
            foreach (var recipe in Resources.LoadAll<StrandRecipe>("")) Register(service, recipe);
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
            StrandSaveSystem.RegisterObjectPart("equipment",
                go => go.TryGetComponent<StrandEquipment>(out var equipment) ? equipment.Write() : null,
                (go, data) => { if (go.TryGetComponent<StrandEquipment>(out var equipment)) equipment.Read(data); });
        }

        /// <summary>Adds an item asset to the catalog (once) and returns its definition. The items it names (its kind, parts) come too.</summary>
        public static ItemDefinition Register(InventoryService service, StrandItem asset)
        {
            var definition = asset.ToDefinition();
            if (service.Items.TryGet(definition.Id, out var known))
            {
                if (known.Source is StrandItem other && other != asset)
                    Debug.LogWarning($"[Strand] Two items use the id '{definition.Id}': {other.name} and {asset.name}. Give each item its own id.", asset);
                return known;
            }
            service.Items.Add(definition);
            if (asset.Parent != null) Register(service, asset.Parent);
            if (asset.SocketKind != null) Register(service, asset.SocketKind);
            if (asset.Currency != null) Register(service, asset.Currency);
            foreach (var part in asset.Parts) if (part.item != null) Register(service, part.item);
            return definition;
        }

        /// <summary>Adds a currency asset (once).</summary>
        public static CurrencyDefinition Register(InventoryService service, StrandCurrency asset)
        {
            if (service.TryGetCurrency(asset.Id, out var known) && known.Id == asset.Id) return known;
            return service.AddCurrency(asset.ToDefinition());
        }

        /// <summary>Adds a recipe asset (once), with the items it names.</summary>
        public static RecipeDefinition Register(InventoryService service, StrandRecipe asset)
        {
            if (service.TryGetRecipe(asset.Id, out var known)) return known;
            foreach (var e in asset.Ingredients) if (e.item != null) Register(service, e.item);
            foreach (var e in asset.Results) if (e.item != null) Register(service, e.item);
            return service.AddRecipe(asset.ToDefinition());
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

            public void OpenWith(Bag bag, Bag? other, WindowMode mode, string title)
            {
                var ui = StrandInventoryUI.Find(create: true);
                if (ui != null) ui.Show(service, bag, title, other, mode);
                else Debug.LogWarning("[Strand] The inventory window needs the Unity UI package (com.unity.ugui).");
            }

            public void Close() => StrandInventoryUI.Find(create: false)?.Hide();
        }
    }
}
