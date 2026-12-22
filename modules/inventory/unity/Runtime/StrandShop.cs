#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// Makes this object's bag a shop: its Strand Inventory is the stock. Sets what it charges and pays, whether
    /// its stock runs out and what it buys. Open it with the "Open shop" Instruction (from a talk or an
    /// interaction); "Buy item" and "Sell item" trade without the window.
    /// </summary>
    [AddComponentMenu("Strand/Shop")]
    [RequireComponent(typeof(StrandInventory))]
    [DisallowMultipleComponent]
    public sealed class StrandShop : MonoBehaviour
    {
        [Tooltip("What it charges: an item's price times this. 1.5 sells at half again its worth.")]
        [Min(0f)] [SerializeField] float buyRate = 1f;
        [Tooltip("What it pays: an item's price times this.")]
        [Min(0f)] [SerializeField] float sellRate = 0.5f;
        [Tooltip("Its items never run out: buying takes nothing from its stock.")]
        [SerializeField] bool infiniteStock = false;
        [Tooltip("It pays from nothing. Off: it pays from its own money (Starting Money) and keeps what it earns.")]
        [SerializeField] bool infiniteMoney = true;
        [Tooltip("The kinds of items it buys (an item, or what items are a kind of). Empty: anything.")]
        [SerializeField] List<StrandItem> buys = new List<StrandItem>();

        public float BuyRate { get => buyRate; set { buyRate = Mathf.Max(0f, value); Apply(); } }
        public float SellRate { get => sellRate; set { sellRate = Mathf.Max(0f, value); Apply(); } }
        public bool InfiniteStock { get => infiniteStock; set { infiniteStock = value; Apply(); } }
        public bool InfiniteMoney { get => infiniteMoney; set { infiniteMoney = value; Apply(); } }
        public List<StrandItem> Buys => buys;

        /// <summary>Sets it up from code (demo builders, tests).</summary>
        public void Configure(float charges, float pays, bool neverRunsOut, bool unlimitedMoney, params StrandItem[] kinds)
        {
            buyRate = charges;
            sellRate = pays;
            infiniteStock = neverRunsOut;
            infiniteMoney = unlimitedMoney;
            buys = new List<StrandItem>(kinds);
        }

        void Awake() => Apply();

        void Apply()
        {
            if (!Application.isPlaying) return;
            var service = InventoryService.Of(StrandRunner.EnsureHost());
            var shop = service.SetUpShop(gameObject);
            shop.BuyRate = buyRate;
            shop.SellRate = sellRate;
            shop.InfiniteStock = infiniteStock;
            shop.InfiniteMoney = infiniteMoney;
            shop.Buys.Clear();
            foreach (var kind in buys)
                if (kind != null) shop.Buys.Add(InventoryModule.Register(service, kind).Id);
        }
    }
}
