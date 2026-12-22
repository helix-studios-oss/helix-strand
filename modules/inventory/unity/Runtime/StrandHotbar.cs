#nullable enable
// Without Unity UI (com.unity.ugui) the bar is not drawn; its keys still work.
#pragma warning disable CS0414
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// Quick slots at the bottom of the screen for a bag's items: each key uses the item on its slot. Drag an
    /// item from the inventory window onto a slot (or use "Put on hotbar") to place it. Shows how many the bag
    /// still holds and the item's cooldown.
    /// </summary>
    [AddComponentMenu("Strand/Hotbar")]
    [DisallowMultipleComponent]
    public sealed class StrandHotbar : MonoBehaviour
    {
        [Tooltip("The object whose bag the hotbar uses. Empty: this object.")]
        [SerializeField] GameObject? bagOwner = null;
        [Tooltip("One key or button per slot.")]
        [StrandInput] [SerializeField] List<string> keys = new List<string> { "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/5" };
        [Tooltip("Items on the slots at the start (when the bag's hotbar is still empty).")]
        [SerializeField] List<StrandItem> startingItems = new List<StrandItem>();
        [SerializeField] bool show = true;
        [Min(32)] [SerializeField] float slotSize = 56;
        [Tooltip("Its distance from the bottom of the screen: above on-screen messages.")]
        [Min(0f)] [SerializeField] float bottom = 64f;
        [SerializeField] int sortingOrder = 34;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandHotbar> all = new List<StrandHotbar>();

        /// <summary>The hotbars in the scene (the inventory window drops items on them).</summary>
        public static IReadOnlyList<StrandHotbar> All => all;

        /// <summary>How high its top edge is from the bottom of the screen, 0 while hidden (the window keeps above it).</summary>
        public float Top => show && isActiveAndEnabled ? bottom + slotSize + 20 : 0f;

        readonly List<bool> held = new List<bool>();
        InventoryService? service;

        public int SlotCount => keys.Count;
        public List<string> Keys => keys;
        public GameObject Owner => bagOwner != null ? bagOwner : gameObject;
        public Bag Bag => (service ??= InventoryService.Of(StrandRunner.EnsureHost())).BagOf(Owner);

        /// <summary>Sets it up from code (demo builders, tests).</summary>
        public void Configure(GameObject? owner, string[] slotKeys, params StrandItem[] items)
        {
            bagOwner = owner;
            keys = new List<string>(slotKeys);
            startingItems = new List<StrandItem>(items);
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void Start()
        {
            service = InventoryService.Of(StrandRunner.EnsureHost());
            var bag = Bag;
            bool empty = true;
            foreach (var h in bag.Hotbar) if (h.Length > 0) empty = false;
            if (empty)
                for (int i = 0; i < startingItems.Count && i < keys.Count; i++)
                    if (startingItems[i] != null) service.SetHotbar(bag, i, InventoryModule.Register(service, startingItems[i]).Id);
            service.Changed += OnChanged;
#if STRAND_UGUI
            if (show) Build();
            Refresh();
#endif
        }

        void OnDestroy()
        {
            if (service != null) service.Changed -= OnChanged;
        }

        void OnChanged(Bag changed)
        {
#if STRAND_UGUI
            if (changed == Bag) Refresh();
#endif
        }

        void Update()
        {
            if (service == null) return;
            while (held.Count < keys.Count) held.Add(false);
            bool windowOpen = service.IsOpen;
            for (int i = 0; i < keys.Count; i++)
            {
                bool now = !string.IsNullOrEmpty(keys[i]) && InputBinding.IsHeld(keys[i]);
                if (now && !held[i] && !windowOpen) service.UseHotbar(Bag, i);
                held[i] = now;
            }
#if STRAND_UGUI
            // Cooldowns run down every frame.
            for (int i = 0; i < cells.Count; i++)
            {
                var item = service.HotbarItem(Bag, i);
                cells[i].Cooldown.fillAmount = item != null ? (float)service.CooldownRatio(Bag, item) : 0f;
            }
#endif
        }

        /// <summary>The slot under a screen point, or -1.</summary>
        public int SlotAt(Vector2 screenPoint)
        {
#if STRAND_UGUI
            for (int i = 0; i < cells.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(cells[i].Rect, screenPoint, null)) return i;
#endif
            return -1;
        }

        /// <summary>Puts an item on a slot (the inventory window calls it when one is dropped there).</summary>
        public void Assign(int slot, string itemId)
        {
            if (service == null || slot < 0 || slot >= keys.Count) return;
            service.SetHotbar(Bag, slot, itemId);
        }

        /// <summary>The first empty slot, else the first slot.</summary>
        public int FreeSlot()
        {
            var bag = Bag;
            for (int i = 0; i < keys.Count; i++) if (i >= bag.Hotbar.Count || bag.Hotbar[i].Length == 0) return i;
            return 0;
        }

#if STRAND_UGUI
        sealed class Cell
        {
            public RectTransform Rect = null!;
            public Image Icon = null!;
            public Text Initials = null!, Amount = null!;
            public Image Cooldown = null!;
            public Image Background = null!;
        }

        readonly List<Cell> cells = new List<Cell>();

        void Build()
        {
            var canvas = StrandUI.Canvas("Hotbar", sortingOrder, transform);
            float gap = 8;
            float width = keys.Count * slotSize + (keys.Count - 1) * gap + 20;
            var bar = StrandUI.Rect("Bar", canvas.transform, new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(width, slotSize + 20));
            var plate = StrandUI.Surface;
            plate.a = 0.9f;
            StrandUI.Panel(bar, plate);
            for (int i = 0; i < keys.Count; i++)
            {
                var rect = StrandUI.Rect("Slot " + (i + 1), bar, new Vector2(0, 0.5f), new Vector2(10 + i * (slotSize + gap), 0), new Vector2(slotSize, slotSize));
                var cell = new Cell { Rect = rect, Background = StrandUI.Panel(rect, StrandUI.Raised) };
                cell.Icon = StrandUI.Fill("Icon", rect, 8).gameObject.AddComponent<Image>();
                cell.Icon.preserveAspect = true;
                cell.Icon.raycastTarget = false;
                cell.Initials = StrandUI.Text(StrandUI.Fill("Initials", rect, 4), "", 18, StrandUI.Accent, TextAnchor.MiddleCenter, bold: true);
                cell.Cooldown = StrandUI.Panel(StrandUI.Fill("Cooldown", rect), new Color(0, 0, 0, 0.62f));
                cell.Cooldown.type = Image.Type.Filled;
                cell.Cooldown.fillMethod = Image.FillMethod.Radial360;
                cell.Cooldown.fillOrigin = (int)Image.Origin360.Top;
                cell.Cooldown.fillClockwise = false;
                cell.Cooldown.fillAmount = 0;
                cell.Cooldown.raycastTarget = false;
                cell.Amount = StrandUI.Text(StrandUI.Fill("Amount", rect, 4), "", 14, StrandUI.TextColor, TextAnchor.LowerRight, bold: true);
                StrandUI.Text(StrandUI.Fill("Key", rect, 4), InputBinding.Describe(keys[i]), 12, StrandUI.Muted, TextAnchor.UpperLeft, bold: true);
                cells.Add(cell);
            }
        }

        void Refresh()
        {
            if (service == null) return;
            var bag = Bag;
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                var item = service.HotbarItem(bag, i);
                int count = item != null ? bag.Count(item) : 0;
                var sprite = item?.Icon as Sprite;
                cell.Icon.enabled = sprite != null;
                cell.Icon.sprite = sprite;
                cell.Icon.color = count > 0 ? Color.white : new Color(1, 1, 1, 0.3f);
                cell.Initials.text = item != null && sprite == null ? StrandInventoryUI.Initials(item.Name) : "";
                cell.Amount.text = item != null && (count != 1 || item.ConsumeOnUse) ? count.ToString() : "";
                cell.Amount.color = count > 0 ? StrandUI.TextColor : StrandUI.Bad;
                cell.Background.color = item != null ? StrandUI.Raised : new Color(1, 1, 1, 0.06f);
            }
        }
#endif
    }
}
