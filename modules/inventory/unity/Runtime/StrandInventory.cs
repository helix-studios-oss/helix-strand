#nullable enable
using System;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// A bag on this object: the player's backpack, a chest, a shop. Sets its title, how many stacks fit
    /// and what it starts with. Objects without this component still get an empty bag with no limit when
    /// an Instruction uses them. Add a Save State to keep its items in save files.
    /// </summary>
    [AddComponentMenu("Strand/Inventory")]
    [DisallowMultipleComponent]
    public sealed class StrandInventory : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public StrandItem? item;
            [Min(1)] public int amount = 1;
        }

        [Tooltip("Shown at the top of the inventory window. Empty uses the object's name.")]
        [SerializeField] string title = "";
        [Tooltip("How many stacks fit. 0 means no limit.")]
        [Min(0)]
        [SerializeField] int slots = 0;
        [SerializeField] List<Entry> startingItems = new List<Entry>();

        public string Title => title;
        public int Slots => slots;
        public List<Entry> StartingItems => startingItems;

        /// <summary>Sets the inventory up from code (demo builders, tests). Starting items apply when the object wakes.</summary>
        public void Configure(string windowTitle, int slotCount, params (StrandItem item, int amount)[] items)
        {
            title = windowTitle;
            slots = Math.Max(0, slotCount);
            startingItems = new List<Entry>();
            foreach (var (item, amount) in items) startingItems.Add(new Entry { item = item, amount = amount });
        }

        /// <summary>The bag while playing.</summary>
        public Bag Bag => InventoryService.Of(StrandRunner.EnsureHost()).BagOf(gameObject);

        void Awake()
        {
            var service = InventoryService.Of(StrandRunner.EnsureHost());
            var bag = service.SetUpBag(gameObject, slots, title);
            foreach (var entry in startingItems)
            {
                if (entry.item == null || entry.amount <= 0) continue;
                var item = InventoryModule.Register(service, entry.item);
                service.Stock(bag, item, entry.amount);
            }
        }

        void OnDestroy()
        {
            var host = StrandRunner.Host;
            if (host != null) InventoryService.Of(host).Forget(gameObject);
        }
    }
}
