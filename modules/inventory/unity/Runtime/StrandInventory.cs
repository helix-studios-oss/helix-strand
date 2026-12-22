#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Input;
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
        [Tooltip("How much weight it carries at most (its items' Weight). 0 means no limit.")]
        [Min(0f)]
        [SerializeField] float maxWeight = 0f;
        [SerializeField] List<Entry> startingItems = new List<Entry>();
        [Tooltip("Optional: rolled once when it wakes, into the bag (a chest's random contents).")]
        [SerializeField] StrandLootTable? loot = null;
        [Tooltip("A key or button that opens and closes this bag's window (the player's backpack). Empty: only Events open it.")]
        [StrandInput] [SerializeField] string openInput = "";
        [Tooltip("A grid of cells instead of a list of slots: items cover their Width × Height cells and are dragged where they fit.")]
        [SerializeField] bool grid = false;
        [Tooltip("The grid's size, in cells.")]
        [Min(1)] [SerializeField] int columns = 8;
        [Min(1)] [SerializeField] int rows = 5;
        [Tooltip("Money it starts with, in the currency's smallest coin.")]
        [Min(0f)] [SerializeField] float startingMoney = 0f;
        [Tooltip("The currency of its Starting Money. Empty: the game's first currency.")]
        [SerializeField] StrandCurrency? currency = null;

        bool openHeld;

        public string Title => title;
        public float MaxWeight { get => maxWeight; set => maxWeight = Mathf.Max(0f, value); }
        public StrandLootTable? Loot { get => loot; set => loot = value; }
        public string OpenInput { get => openInput; set => openInput = value; }
        public int Slots => slots;
        public bool Grid => grid;
        public int Columns => columns;
        public int Rows => rows;
        public float StartingMoney { get => startingMoney; set => startingMoney = Mathf.Max(0f, value); }
        public StrandCurrency? Currency { get => currency; set => currency = value; }

        /// <summary>Makes it a grid bag from code (demo builders, tests).</summary>
        public void ConfigureGrid(int gridColumns, int gridRows)
        {
            grid = true;
            columns = Mathf.Max(1, gridColumns);
            rows = Mathf.Max(1, gridRows);
        }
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
            var bag = service.SetUpBag(gameObject, slots, title, maxWeight);
            if (grid) service.SetUpGrid(bag, columns, rows);
            if (currency != null) InventoryModule.Register(service, currency);
            if (startingMoney > 0) bag.Wealth[service.Currency(currency != null ? currency.Id : "")] = startingMoney;
            foreach (var entry in startingItems)
            {
                if (entry.item == null || entry.amount <= 0) continue;
                var item = InventoryModule.Register(service, entry.item);
                service.Stock(bag, item, entry.amount);
            }
            if (loot != null)
                foreach (var (item, amount) in loot.Roll())
                    service.Stock(bag, InventoryModule.Register(service, item), amount);
        }

        void Update()
        {
            bool held = !string.IsNullOrEmpty(openInput) && InputBinding.IsHeld(openInput);
            if (held && !openHeld)
            {
                var service = InventoryService.Of(StrandRunner.EnsureHost());
                if (service.IsOpen && service.OpenBag == Bag) service.Close();
                else service.Open(Bag, string.IsNullOrEmpty(title) ? name : title);
            }
            openHeld = held;
        }

        void OnDestroy()
        {
            var host = StrandRunner.Host;
            if (host != null) InventoryService.Of(host).Forget(gameObject);
        }
    }
}
