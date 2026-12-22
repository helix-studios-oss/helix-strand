#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// An item: what Events call it (its id), its name, icon and description, how many fit in one slot
    /// and free properties (price, heal, damage). Keep item assets in a Resources folder so Strand finds
    /// them while playing; the Inspector offers to move them there.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Item", fileName = "New Item", order = 20)]
    public sealed class StrandItem : ScriptableObject
    {
        [Tooltip("What Events use to name this item. Lowercase, no spaces: potion, old-key. Keep it once Events use it.")]
        [SerializeField] string id = "";
        [SerializeField] string displayName = "";
        [TextArea(2, 5)]
        [SerializeField] string description = "";
        [SerializeField] Sprite? icon = null;
        [Tooltip("How many fit in one slot. 0 means no limit.")]
        [SerializeField] int maxStack = 99;
        [Tooltip("Using the item takes one away (potions, food). Leave it off for keys and tools.")]
        [SerializeField] bool consumeOnUse = false;
        [Tooltip("Free values Events read with the Item property Signal: price, heal, damage…")]
        [SerializeField] List<StrandVariable> properties = new List<StrandVariable>();
        [Tooltip("How heavy one is: bags with a Max Weight take only what they can carry. 0: weightless.")]
        [Min(0f)] [SerializeField] float weight = 0f;
        [Tooltip("Its looks in the world: a model shown on the body while it is equipped.")]
        [SerializeField] GameObject? model = null;
        [Tooltip("The Strand Equipment slot it goes in (hip, back, head). Empty: it isn't worn.")]
        [SerializeField] string equipSlot = "";

        [Header("Kind")]
        [Tooltip("The item this one is a kind of (a sword is a weapon). It inherits that item's properties, and its icon, description, color and price when it leaves them empty.")]
        [SerializeField] StrandItem? parent = null;
        [Tooltip("Tints its name and cell in the inventory window. Clear (alpha 0): the default.")]
        [SerializeField] Color color = new Color(0, 0, 0, 0);

        [Header("Trade")]
        [Tooltip("What one is worth, in the smallest coin of its currency. Shops sell and buy at a share of it.")]
        [Min(0f)] [SerializeField] float price = 0f;
        [Tooltip("The currency of its price. Empty: the game's first Strand Currency.")]
        [SerializeField] StrandCurrency? currency = null;

        [Header("Grid bags")]
        [Tooltip("How many cells it covers across and down in a grid bag.")]
        [Min(1)] [SerializeField] int width = 1;
        [Min(1)] [SerializeField] int height = 1;

        [Header("Sockets")]
        [Tooltip("How many items (gems, runes, scopes) each copy holds. Their number properties add to its own.")]
        [Min(0)] [SerializeField] int sockets = 0;
        [Tooltip("What its sockets take: an item that gems are, or are a kind of. Empty: any item.")]
        [SerializeField] StrandItem? socketKind = null;

        [Header("Use")]
        [Tooltip("Seconds before it can be used again from the same bag. 0: no wait.")]
        [Min(0f)] [SerializeField] float cooldown = 0f;
        [Tooltip("Items with the same group share one cooldown (every potion). Empty: its own.")]
        [SerializeField] string cooldownGroup = "";

        [Header("Dismantle")]
        [Tooltip("What dismantling one gives back.")]
        [SerializeField] List<StrandInventory.Entry> parts = new List<StrandInventory.Entry>();

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public string Description => description;
        public Sprite? Icon => icon;
        public int MaxStack => maxStack;
        public bool ConsumeOnUse => consumeOnUse;
        public List<StrandVariable> Properties => properties;
        public GameObject? Model => model;
        public float Weight { get => weight; set => weight = Mathf.Max(0f, value); }
        public string EquipSlot => equipSlot;
        public StrandItem? Parent { get => parent; set => parent = value != this ? value : null; }
        public Color Color { get => color; set => color = value; }
        public float Price { get => price; set => price = Mathf.Max(0f, value); }
        public StrandCurrency? Currency { get => currency; set => currency = value; }
        public int Width { get => width; set => width = Mathf.Max(1, value); }
        public int Height { get => height; set => height = Mathf.Max(1, value); }
        public int Sockets { get => sockets; set => sockets = Mathf.Max(0, value); }
        public StrandItem? SocketKind { get => socketKind; set => socketKind = value; }
        public float Cooldown { get => cooldown; set => cooldown = Mathf.Max(0f, value); }
        public string CooldownGroup { get => cooldownGroup; set => cooldownGroup = value ?? ""; }
        public List<StrandInventory.Entry> Parts => parts;

        /// <summary>This item and the items it is a kind of, nearest first (stops at a loop).</summary>
        IEnumerable<StrandItem> Lineage()
        {
            var seen = new HashSet<StrandItem>();
            for (var at = this; at != null && seen.Add(at); at = at.parent) yield return at;
        }

        public ItemDefinition ToDefinition()
        {
            // Empty looks and price come from the item it is a kind of.
            Sprite? shownIcon = null;
            string text = "";
            Color tint = default;
            float worth = 0f;
            StrandCurrency? money = null;
            foreach (var at in Lineage())
            {
                if (shownIcon == null) shownIcon = at.icon;
                if (text.Length == 0) text = at.description;
                if (tint.a <= 0f) tint = at.color;
                if (worth <= 0f) worth = at.price;
                if (money == null) money = at.currency;
            }
            var item = new ItemDefinition(string.IsNullOrEmpty(id) ? IdFrom(name) : id, DisplayName)
            {
                Description = text,
                MaxStack = maxStack,
                ConsumeOnUse = consumeOnUse,
                Weight = weight,
                Icon = shownIcon,
                Source = this,
                Parent = parent != null && parent != this ? parent.Id : "",
                Color = tint.a > 0f ? "#" + ColorUtility.ToHtmlStringRGB(tint) : "",
                Price = worth,
                Currency = money != null ? money.Id : "",
                Width = Mathf.Max(1, width),
                Height = Mathf.Max(1, height),
                Sockets = Mathf.Max(0, sockets),
                SocketKind = socketKind != null ? socketKind.Id : "",
                Cooldown = cooldown,
                CooldownGroup = cooldownGroup ?? "",
            };
            foreach (var p in properties)
                if (!string.IsNullOrEmpty(p.name)) item.Properties[p.name] = p.ToValue();
            foreach (var part in parts)
                if (part.item != null && part.amount > 0) item.Parts.Add((part.item.Id, part.amount));
            return item;
        }

        /// <summary>Sets kind, trade, grid size, sockets and cooldown from code (demo builders, tests).</summary>
        public void ConfigureMore(StrandItem? kind = null, Color tint = default, float worth = 0f, int cellsWide = 1, int cellsHigh = 1,
            int socketCount = 0, StrandItem? socketsTake = null, float waitSeconds = 0f, string waitGroup = "", params (StrandItem item, int amount)[] dismantlesInto)
        {
            Parent = kind;
            color = tint;
            Price = worth;
            Width = cellsWide;
            Height = cellsHigh;
            Sockets = socketCount;
            socketKind = socketsTake;
            Cooldown = waitSeconds;
            cooldownGroup = waitGroup ?? "";
            parts = new List<StrandInventory.Entry>();
            foreach (var (item, amount) in dismantlesInto) parts.Add(new StrandInventory.Entry { item = item, amount = amount });
        }

        /// <summary>Sets the item up from code (demo builders, tests).</summary>
        public void Configure(string itemId, string itemName, string itemDescription, Sprite? itemIcon, int stack, bool consumedOnUse, params StrandVariable[] itemProperties)
        {
            id = itemId;
            displayName = itemName;
            description = itemDescription;
            icon = itemIcon;
            maxStack = stack;
            consumeOnUse = consumedOnUse;
            properties = new List<StrandVariable>(itemProperties);
        }

        /// <summary>Makes it equipment from code (demo builders, tests): the slot it goes in and the model shown there.</summary>
        public void ConfigureEquipment(string slot, GameObject? looks)
        {
            equipSlot = slot;
            model = looks;
        }

        /// <summary>An id made from a name: "Old Key" → "old-key".</summary>
        public static string IdFrom(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in text.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = IdFrom(name);
            if (maxStack < 0) maxStack = 0;
            if (parent == this) parent = null;
        }
    }
}
