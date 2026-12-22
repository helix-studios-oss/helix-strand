#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// A kind of money: gold, credits, souls. Amounts count its smallest coin; its coins only change how an
    /// amount is shown ("1g 20s 5c"). Keep it in a Resources folder. The first one Strand loads is the
    /// default, used where an Event leaves the currency empty.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Currency", fileName = "New Currency", order = 21)]
    public sealed class StrandCurrency : ScriptableObject
    {
        [Serializable]
        public sealed class CoinEntry
        {
            public string name = "Coin";
            [Tooltip("Short text after an amount: g, s, c. Empty: the name.")]
            public string symbol = "";
            [Tooltip("How many of the smallest coin one is worth. The smallest is 1.")]
            [Min(1)] public float value = 1;
            public Color color = Color.white;
            public Sprite? icon;
        }

        [Tooltip("What Events use to name this currency. Lowercase, no spaces: gold, credits.")]
        [SerializeField] string id = "";
        [SerializeField] string displayName = "";
        [Tooltip("Its coins, any order. Leave empty to show amounts as plain numbers.")]
        [SerializeField] List<CoinEntry> coins = new List<CoinEntry>();

        public string Id => string.IsNullOrEmpty(id) ? StrandItem.IdFrom(name) : id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public List<CoinEntry> Coins => coins;

        public CurrencyDefinition ToDefinition()
        {
            var c = new CurrencyDefinition(Id, DisplayName) { Source = this };
            foreach (var coin in coins)
                c.Coins.Add(new Coin(coin.name, coin.symbol ?? "", coin.value) { Color = "#" + ColorUtility.ToHtmlStringRGB(coin.color), Icon = coin.icon });
            return c;
        }

        /// <summary>Sets it up from code (demo builders, tests).</summary>
        public void Configure(string currencyId, string currencyName, params CoinEntry[] coinList)
        {
            id = currencyId;
            displayName = currencyName;
            coins = new List<CoinEntry>(coinList);
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = StrandItem.IdFrom(name);
        }
    }
}
