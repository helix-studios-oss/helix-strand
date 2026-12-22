#nullable enable
// Without Unity UI (com.unity.ugui) the window settings are unused.
#pragma warning disable CS0414
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Strand.Unity;
using Strand.Values;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.EventSystems;
using UnityEngine.UI;
#endif

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// The inventory window. It shows a bag as a list of slots or a grid of cells, with tabs per kind of item,
    /// a tooltip with each item's values, sockets, price and cooldown, the money and weight it carries, and an
    /// amount to move, buy, sell, split or drop. It also opens two bags side by side (a chest, a bank), a shop
    /// beside the client's bag, and the crafting window. Click an item to use it (or move, buy or sell it);
    /// drag it to place it, onto the hotbar, or out of the window to drop it; right-click it for its menu.
    /// Strand adds one to the scene the first time a window opens; add it yourself to change its settings.
    /// </summary>
    [AddComponentMenu("Strand/Inventory UI")]
    [DisallowMultipleComponent]
    public sealed class StrandInventoryUI : MonoBehaviour
    {
        [Tooltip("Columns of a list bag (grid bags use their own).")]
        [Min(1)]
        [SerializeField] int columns = 6;
        [Min(32)]
        [SerializeField] float slotSize = 64;
        [Tooltip("List bags show a tab for each kind of item they hold.")]
        [SerializeField] bool tabs = true;
        [Tooltip("Escape closes the window.")]
        [SerializeField] bool closeWithEscape = true;
        [SerializeField] int sortingOrder = 50;

        InventoryService? service;
        Bag? bag;
        Bag? other;
        WindowMode mode;
        string title = "";

        public bool IsOpen => bag != null;
        public WindowMode Mode => mode;

        /// <summary>The window in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandInventoryUI? Find(bool create)
        {
#if STRAND_UGUI
            var ui = FindAnyObjectByType<StrandInventoryUI>(FindObjectsInactive.Include);
            if (ui != null) return ui;
            return create ? new GameObject("Strand Inventory UI").AddComponent<StrandInventoryUI>() : null;
#else
            return null;
#endif
        }

        public void Show(InventoryService service, Bag bag, string title, Bag? other = null, WindowMode mode = WindowMode.Bag)
        {
            if (this.service != service)
            {
                if (this.service != null) this.service.Changed -= OnChanged;
                this.service = service;
                service.Changed += OnChanged;
            }
            this.bag = bag;
            this.other = mode == WindowMode.Craft ? null : other;
            this.mode = other == null && mode != WindowMode.Craft ? WindowMode.Bag : mode;
            this.title = title;
#if STRAND_UGUI
            amount = 1;
            tabOf.Clear();
            Build();
            titleText!.text = title;
            canvas!.gameObject.SetActive(true);
            Say(Hint(), StrandUI.Muted);
            Rebuild();
#endif
        }

        public void Hide()
        {
            bag = null;
            other = null;
#if STRAND_UGUI
            CloseMenu();
            HideTooltip();
            if (ghost != null) ghost.gameObject.SetActive(false);
            dragging = null;
            if (canvas != null) canvas.gameObject.SetActive(false);
#endif
        }

        /// <summary>Closes the window as the player does (Escape, the close button).</summary>
        public void CloseByPlayer()
        {
            Hide();
            service?.NotifyClosed();
        }

        void Update()
        {
            if (bag == null) return;
#if STRAND_UGUI
            if (closeWithEscape && StrandInput.WasPressedThisFrame("escape"))
            {
                if (menu != null && menu.gameObject.activeSelf) CloseMenu();
                else CloseByPlayer();
                return;
            }
            if (service != null)
                foreach (var (image, b, item) in cooldowns)
                    if (image != null) image.fillAmount = (float)service.CooldownRatio(b, item);
            if (tooltip != null && tooltip.gameObject.activeSelf) PlaceAtPointer(tooltip, new Vector2(18, -18));
#endif
        }

        void OnDestroy()
        {
            if (service != null) service.Changed -= OnChanged;
        }

        void OnChanged(Bag changed)
        {
#if STRAND_UGUI
            if (bag == null || (changed != bag && changed != other)) return;
            if (dragging != null) { pendingRebuild = true; return; }
            Rebuild();
#endif
        }

        /// <summary>Two letters for an item without an icon: "Old Key" → "OK".</summary>
        public static string Initials(string name)
        {
            var parts = name.Split(' ');
            if (parts.Length > 1 && parts[0].Length > 0 && parts[1].Length > 0) return (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)).ToUpperInvariant();
            return name.Length > 2 ? name.Substring(0, 2) : name;
        }

#if STRAND_UGUI
        const float Gap = 6;
        const float Pad = 14;
        const int VisibleRows = 5;

        sealed class Side
        {
            public Bag Bag = null!;
            public bool IsShop;
            public RectTransform Root = null!, Viewport = null!, Content = null!;
            public float Cell;
            public int Columns;
            public readonly List<ItemStack> Shown = new List<ItemStack>();
        }

        Canvas? canvas;
        RectTransform? window, body, menu, menuLayer;
        RectTransform? tooltip;
        Text? titleText, tooltipText, infoText, amountText, sortText;
        GameObject? takeAll;
        Image? ghost;
        readonly List<Side> sides = new List<Side>();
        readonly List<(Image Image, Bag Bag, ItemDefinition Item)> cooldowns = new List<(Image, Bag, ItemDefinition)>();
        readonly Dictionary<Bag, string> tabOf = new Dictionary<Bag, string>();
        int amount = 1;
        int sortIndex;
        static readonly string[] SortKeys = { "name", "kind", "price", "amount", "weight" };

        (Side Side, ItemStack Stack, Vector2Int Grab)? dragging;
        bool pendingRebuild;

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Inventory", sortingOrder, transform);
            var backdrop = StrandUI.Fill("Backdrop", canvas.transform);
            var dim = StrandUI.Panel(backdrop, new Color(0, 0, 0, 0.45f), roundedCorners: false);
            var backdropButton = backdrop.gameObject.AddComponent<Button>();
            backdropButton.targetGraphic = dim;
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(CloseByPlayer);

            window = StrandUI.Rect("Window", canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 480));
            var solid = StrandUI.Surface;
            solid.a = 1f;
            StrandUI.Panel(window, solid);
            window.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // clicks inside do not close

            titleText = StrandUI.Text(StrandUI.Rect("Title", window, new Vector2(0, 1), new Vector2(22, -14), new Vector2(600, 34)), "", 24, StrandUI.TextColor, TextAnchor.MiddleLeft, bold: true);
            StrandUI.Button(StrandUI.Rect("Close", window, new Vector2(1, 1), new Vector2(-12, -12), new Vector2(36, 36)), "×", 24, StrandUI.Raised, CloseByPlayer);

            body = StrandUI.Rect("Body", window, new Vector2(0, 1), new Vector2(0, -56), new Vector2(600, 360));

            // The bottom bar: amount, sort and what happened.
            var bar = StrandUI.Rect("Bar", window, new Vector2(0, 0), new Vector2(0, 0), new Vector2(600, 52));
            bar.anchorMax = new Vector2(1, 0);
            bar.sizeDelta = new Vector2(0, 52);
            StrandUI.Text(StrandUI.Rect("Amount label", bar, new Vector2(0, 0.5f), new Vector2(Pad + 8, 0), new Vector2(62, 30)), "Amount", 14, StrandUI.Muted, TextAnchor.MiddleLeft);
            StrandUI.Button(StrandUI.Rect("Less", bar, new Vector2(0, 0.5f), new Vector2(Pad + 72, 0), new Vector2(30, 30)), "−", 18, StrandUI.Raised, () => SetAmount(amount - 1));
            amountText = StrandUI.Text(StrandUI.Rect("Amount", bar, new Vector2(0, 0.5f), new Vector2(Pad + 104, 0), new Vector2(44, 30)), "1", 16, StrandUI.TextColor, TextAnchor.MiddleCenter, bold: true);
            StrandUI.Button(StrandUI.Rect("More", bar, new Vector2(0, 0.5f), new Vector2(Pad + 150, 0), new Vector2(30, 30)), "+", 18, StrandUI.Raised, () => SetAmount(amount + 1));
            StrandUI.Button(StrandUI.Rect("All", bar, new Vector2(0, 0.5f), new Vector2(Pad + 184, 0), new Vector2(44, 30)), "All", 14, StrandUI.Raised, () => SetAmount(amount >= 999 ? 1 : 999));
            var sort = StrandUI.Button(StrandUI.Rect("Sort", bar, new Vector2(0, 0.5f), new Vector2(Pad + 238, 0), new Vector2(118, 30)), "", 14, StrandUI.Raised, CycleSort);
            sortText = sort.GetComponentInChildren<Text>();
            infoText = StrandUI.Text(StrandUI.Rect("Info", bar, new Vector2(0, 0.5f), new Vector2(Pad + 366, 0), new Vector2(400, 40)), "", 14, StrandUI.Muted, TextAnchor.MiddleLeft);
            takeAll = StrandUI.Button(StrandUI.Rect("Take all", bar, new Vector2(1, 0.5f), new Vector2(-Pad - 8, 0), new Vector2(96, 30)), "Take all", 14, StrandUI.Accent, TakeAll).gameObject;
            SetAmount(1);
            UpdateSortLabel();

            // Over everything: the context menu, the tooltip and the dragged item.
            menuLayer = StrandUI.Fill("Menu layer", canvas.transform);
            var catcher = StrandUI.Panel(menuLayer, new Color(0, 0, 0, 0.001f), roundedCorners: false);
            var catchButton = menuLayer.gameObject.AddComponent<Button>();
            catchButton.targetGraphic = catcher;
            catchButton.transition = Selectable.Transition.None;
            catchButton.onClick.AddListener(CloseMenu);
            menuLayer.gameObject.SetActive(false);

            tooltip = StrandUI.Rect("Tooltip", canvas.transform, new Vector2(0, 1), Vector2.zero, new Vector2(290, 40));
            tooltip.anchorMin = tooltip.anchorMax = new Vector2(0.5f, 0.5f);
            tooltip.pivot = new Vector2(0, 1);
            var tip = StrandUI.Surface;
            tip.a = 1f;
            StrandUI.Panel(tooltip, tip).raycastTarget = false;
            var tipLayout = tooltip.gameObject.AddComponent<VerticalLayoutGroup>();
            tipLayout.padding = new RectOffset(14, 14, 12, 12);
            tipLayout.childControlWidth = tipLayout.childControlHeight = true;
            tipLayout.childForceExpandWidth = true;
            tipLayout.childForceExpandHeight = false;
            tooltip.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            tooltipText = StrandUI.Text(StrandUI.Rect("Text", tooltip, new Vector2(0, 1), Vector2.zero, new Vector2(262, 20)), "", 14, StrandUI.TextColor);
            tooltipText.lineSpacing = 1.1f;
            tooltip.gameObject.SetActive(false);

            ghost = StrandUI.Rect("Dragged", canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60)).gameObject.AddComponent<Image>();
            ghost.raycastTarget = false;
            ghost.preserveAspect = true;
            ghost.gameObject.SetActive(false);
        }

        // ---- layout

        void Rebuild()
        {
            if (bag == null || service == null || body == null || window == null) return;
            pendingRebuild = false;
            HideTooltip();
            CloseMenu();
            StrandUI.Clear(body);
            sides.Clear();
            cooldowns.Clear();

            float x = Pad + 8, height = 0;
            if (mode == WindowMode.Craft)
            {
                var recipes = MakeRecipes(x);
                x += recipes.x + Pad;
                height = Mathf.Max(height, recipes.y);
            }
            else if (other != null)
            {
                var left = MakeSide(other, mode == WindowMode.Shop, x);
                x += left.Root.sizeDelta.x + Pad;
                height = Mathf.Max(height, left.Root.sizeDelta.y);
            }
            var main = MakeSide(bag, false, x);
            x += main.Root.sizeDelta.x + Pad + 8;
            height = Mathf.Max(height, main.Root.sizeDelta.y);

            float width = Mathf.Max(x, 760);
            // Narrower than the bottom bar needs: center the content.
            if (width > x)
                foreach (RectTransform part in body) part.anchoredPosition += new Vector2((width - x) / 2, 0);
            body.sizeDelta = new Vector2(width, height);
            window.sizeDelta = new Vector2(width, height + 56 + 60);
            // Centered over the hotbar, so items can be dragged onto it.
            float lift = 0f;
            foreach (var hotbar in StrandHotbar.All) lift = Mathf.Max(lift, hotbar.Top);
            window.anchoredPosition = new Vector2(0, lift / 2);
            ((RectTransform)titleText!.transform).sizeDelta = new Vector2(width - 90, 34);
            titleText.text = title;
            bool transfer = mode == WindowMode.Transfer && other != null;
            takeAll!.SetActive(transfer);
            ((RectTransform)infoText!.transform).sizeDelta = new Vector2(width - Pad - 376 - (transfer ? 110 : 0), 40);
        }

        Side MakeSide(Bag shown, bool isShop, float x)
        {
            var s = new Side { Bag = shown, IsShop = isShop };
            bool grid = shown.IsGrid;
            if (grid)
            {
                s.Columns = shown.Columns;
                s.Cell = Mathf.Floor(Mathf.Min(slotSize, (380 - (shown.Rows - 1) * Gap) / shown.Rows, (500 - (shown.Columns - 1) * Gap) / shown.Columns));
            }
            else
            {
                s.Columns = columns;
                s.Cell = slotSize;
            }
            float areaWidth = s.Columns * s.Cell + (s.Columns - 1) * Gap;
            int rows = grid ? shown.Rows : VisibleRows;
            float viewHeight = rows * s.Cell + (rows - 1) * Gap;

            // Kinds to filter by (list bags).
            var kinds = new List<ItemDefinition>();
            if (tabs && !grid)
                foreach (var stack in shown.Stacks)
                {
                    var kind = service!.ParentOf(stack.Item);
                    if (kind != null && !kinds.Exists(k => k.Id == kind.Id)) kinds.Add(kind);
                }
            bool hasTabs = kinds.Count >= 1;
            if (!tabOf.TryGetValue(shown, out var tab) || (tab.Length > 0 && !kinds.Exists(k => k.Id == tab))) tab = "";

            float top = 30 + (hasTabs ? 34 : 0);
            s.Root = StrandUI.Rect(isShop ? "Shop" : shown == bag ? "Bag" : "Other bag", body!, new Vector2(0, 1), new Vector2(x, 0), new Vector2(areaWidth, top + viewHeight + 30));
            StrandUI.Text(StrandUI.Rect("Name", s.Root, new Vector2(0, 1), Vector2.zero, new Vector2(areaWidth, 26)), SideTitle(s), 17, StrandUI.Accent, TextAnchor.MiddleLeft, bold: true);

            if (hasTabs)
            {
                var row = StrandUI.Rect("Tabs", s.Root, new Vector2(0, 1), new Vector2(0, -30), new Vector2(areaWidth, 28));
                float tx = 0;
                AddTab(row, ref tx, "All", "", tab, shown);
                foreach (var kind in kinds) AddTab(row, ref tx, kind.Name, kind.Id, tab, shown);
            }

            s.Viewport = StrandUI.Rect("View", s.Root, new Vector2(0, 1), new Vector2(0, -top), new Vector2(areaWidth, viewHeight));
            s.Viewport.gameObject.AddComponent<RectMask2D>();
            var hit = StrandUI.Panel(s.Viewport, new Color(0, 0, 0, 0.001f), roundedCorners: false); // scroll wheel target
            hit.raycastTarget = true;
            s.Content = StrandUI.Rect("Cells", s.Viewport, new Vector2(0, 1), Vector2.zero, new Vector2(areaWidth, viewHeight));

            if (grid) FillGrid(s);
            else FillList(s, tab);

            if (s.Content.sizeDelta.y > viewHeight + 1)
            {
                var scroll = s.Viewport.gameObject.AddComponent<ScrollRect>();
                scroll.content = s.Content;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 30;
                scroll.viewport = s.Viewport;
            }

            StrandUI.Text(StrandUI.Rect("Footer", s.Root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(areaWidth, 26)), Footer(s), 14, StrandUI.Muted, TextAnchor.MiddleLeft);
            sides.Add(s);
            return s;
        }

        void AddTab(RectTransform row, ref float x, string label, string id, string current, Bag shown)
        {
            float w = Mathf.Max(44, label.Length * 8 + 22);
            var button = StrandUI.Button(StrandUI.Rect("Tab " + label, row, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(w, 26)), label, 13,
                id == current ? StrandUI.AccentDark : StrandUI.Raised, () => { tabOf[shown] = id; Rebuild(); });
            button.GetComponentInChildren<Text>().fontStyle = id == current ? FontStyle.Bold : FontStyle.Normal;
            x += w + 4;
        }

        string SideTitle(Side s)
        {
            if (s.IsShop) return s.Bag.Name;
            if (s.Bag == bag && (mode == WindowMode.Shop || mode == WindowMode.Transfer || mode == WindowMode.Craft)) return s.Bag.Name;
            return mode == WindowMode.Bag ? "" : s.Bag.Name;
        }

        void FillGrid(Side s)
        {
            var b = s.Bag;
            float step = s.Cell + Gap;
            s.Content.sizeDelta = new Vector2(b.Columns * step - Gap, b.Rows * step - Gap);
            for (int y = 0; y < b.Rows; y++)
                for (int x = 0; x < b.Columns; x++)
                {
                    var empty = StrandUI.Rect($"Cell {x},{y}", s.Content, new Vector2(0, 1), new Vector2(x * step, -y * step), new Vector2(s.Cell, s.Cell));
                    StrandUI.Panel(empty, new Color(1, 1, 1, 0.05f)).raycastTarget = false;
                }
            foreach (var stack in b.Stacks)
            {
                var size = new Vector2(stack.Item.Width * step - Gap, stack.Item.Height * step - Gap);
                var rect = StrandUI.Rect(stack.Item.Name, s.Content, new Vector2(0, 1), new Vector2(stack.X * step, -stack.Y * step), size);
                MakeItemCell(s, rect, stack);
                s.Shown.Add(stack);
            }
        }

        void FillList(Side s, string tab)
        {
            var b = s.Bag;
            foreach (var stack in b.Stacks)
                if (tab.Length == 0 || service!.IsKindOf(stack.Item, tab)) s.Shown.Add(stack);
            int cols = s.Columns;
            int cells = b.Slots > 0 && tab.Length == 0 ? Math.Max(b.Slots, s.Shown.Count) : Math.Max(cols * VisibleRows, (s.Shown.Count / cols + 1) * cols);
            int rows = (cells + cols - 1) / cols;
            float step = s.Cell + Gap;
            s.Content.sizeDelta = new Vector2(cols * step - Gap, rows * step - Gap);
            for (int i = 0; i < rows * cols; i++)
            {
                var rect = StrandUI.Rect("Slot " + (i + 1), s.Content, new Vector2(0, 1), new Vector2(i % cols * step, -(i / cols) * step), new Vector2(s.Cell, s.Cell));
                if (i < s.Shown.Count) MakeItemCell(s, rect, s.Shown[i]);
                else StrandUI.Panel(rect, i < cells ? new Color(1, 1, 1, 0.05f) : new Color(1, 1, 1, 0.015f)).raycastTarget = false;
            }
        }

        void MakeItemCell(Side s, RectTransform rect, ItemStack stack)
        {
            var item = stack.Item;
            var tint = item.Color.Length > 0 ? StrandUI.Hex(item.Color) : StrandUI.Raised;
            var background = StrandUI.Panel(rect, item.Color.Length > 0 ? Color.Lerp(StrandUI.Raised, tint, 0.32f) : StrandUI.Raised);
            if (item.Color.Length > 0)
            {
                var edge = StrandUI.Rect("Edge", rect, new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(0, 3));
                edge.anchorMin = new Vector2(0, 0);
                edge.anchorMax = new Vector2(1, 0);
                edge.sizeDelta = new Vector2(-10, 3);
                StrandUI.Panel(edge, tint, roundedCorners: false).raycastTarget = false;
            }
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;

            if (item.Icon is Sprite sprite)
            {
                var icon = StrandUI.Fill("Icon", rect, Mathf.Min(10, s.Cell * 0.14f)).gameObject.AddComponent<Image>();
                icon.sprite = sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            else StrandUI.Text(StrandUI.Fill("Initials", rect, 4), Initials(item.Name), Mathf.RoundToInt(Mathf.Clamp(s.Cell * 0.32f, 12, 24)), item.Color.Length > 0 ? Color.Lerp(tint, Color.white, 0.4f) : StrandUI.Accent, TextAnchor.MiddleCenter, bold: true);

            if (stack.Amount > 1)
                StrandUI.Text(StrandUI.Fill("Amount", rect, 5), stack.Amount.ToString(), 14, StrandUI.TextColor, TextAnchor.LowerRight, bold: true);

            var owner = s.Bag.Owner as GameObject;
            if (owner != null && owner.TryGetComponent<StrandEquipment>(out var equipment) && equipment.Wears(item.Id))
                StrandUI.Text(StrandUI.Fill("Worn", rect, 5), "E", 13, StrandUI.Good, TextAnchor.UpperLeft, bold: true);

            // Sockets: a dot each, filled when it holds something.
            for (int i = 0; i < item.Sockets; i++)
            {
                var dot = StrandUI.Rect("Socket", rect, new Vector2(0, 0), new Vector2(6 + i * 10, 6), new Vector2(8, 8));
                StrandUI.Panel(dot, i < stack.Socketed.Count ? (stack.Socketed[i].Color.Length > 0 ? StrandUI.Hex(stack.Socketed[i].Color) : StrandUI.Accent) : new Color(1, 1, 1, 0.22f)).raycastTarget = false;
            }

            if (mode == WindowMode.Shop && item.Price > 0)
            {
                var shop = other!;
                string price = s.IsShop ? service!.Format(service.CurrencyOf(item), service.BuyPrice(shop, stack)) : service!.Buys(shop, item) ? service.Format(service.CurrencyOf(item), service.SellPrice(shop, stack)) : "—";
                StrandUI.Text(StrandUI.Fill("Price", rect, 4), price, 11, s.IsShop ? StrandUI.Hex("#FCD34D") : StrandUI.Muted, TextAnchor.UpperRight, bold: true);
            }

            if (item.Cooldown > 0 || service!.CooldownLeft(s.Bag, item) > 0)
            {
                var wait = StrandUI.Panel(StrandUI.Fill("Cooldown", rect), new Color(0, 0, 0, 0.6f));
                wait.type = Image.Type.Filled;
                wait.fillMethod = Image.FillMethod.Radial360;
                wait.fillOrigin = (int)Image.Origin360.Top;
                wait.fillClockwise = false;
                wait.raycastTarget = false;
                wait.fillAmount = (float)service!.CooldownRatio(s.Bag, item);
                cooldowns.Add((wait, s.Bag, item));
            }

            var slot = rect.gameObject.AddComponent<StrandInventorySlot>();
            slot.Entered = () => { if (dragging == null) ShowTooltip(s, stack); };
            slot.Exited = HideTooltip;
            slot.RightClicked = () => OpenMenu(s, stack);
            slot.Clicked = shift => Click(s, stack, shift);
            slot.DragStarted = e => BeginDrag(s, stack, rect, e);
            slot.Dragged = e => { if (ghost != null) PlaceAtPointer((RectTransform)ghost.transform, Vector2.zero, e.position); };
            slot.DragEnded = EndDrag;
        }

        string Footer(Side s)
        {
            var parts = new List<string>();
            bool any = false;
            foreach (var c in service!.Currencies) { any = true; break; }
            if (!(s.IsShop && service.ShopOf(s.Bag).InfiniteMoney) && (any || s.Bag.Wealth.Count > 0))
            {
                var shown = new List<string>();
                foreach (var c in service.Currencies)
                    if (s.Bag.WealthOf(c.Id) > 0 || c.Id == service.DefaultCurrency) shown.Add(Money(c.Id, s.Bag.WealthOf(c.Id)));
                foreach (var w in s.Bag.Wealth)
                    if (!service.TryGetCurrency(w.Key, out _) && w.Value > 0) shown.Add(Money(w.Key, w.Value));
                if (shown.Count > 0) parts.Add(string.Join("   ", shown));
            }
            if (s.Bag.MaxWeight > 0)
            {
                bool heavy = s.Bag.Weight >= s.Bag.MaxWeight * 0.9;
                parts.Add($"<color={(heavy ? "#F87171" : "#A79FBF")}>Weight {s.Bag.Weight.ToString("0.#", CultureInfo.InvariantCulture)} / {s.Bag.MaxWeight.ToString("0.#", CultureInfo.InvariantCulture)}</color>");
            }
            if (s.Bag.IsGrid) parts.Add($"{s.Bag.Columns}×{s.Bag.Rows}");
            else if (s.Bag.Slots > 0) parts.Add($"{s.Bag.Stacks.Count}/{s.Bag.Slots} slots");
            return string.Join("    ", parts);
        }

        string Money(string currency, double value) => $"<color=#FCD34D><b>{service!.Format(currency, value)}</b></color>";

        // ---- crafting

        Vector2 MakeRecipes(float x)
        {
            float width = 420, rowHeight = 66, viewHeight = VisibleRows * slotSize + (VisibleRows - 1) * Gap;
            var root = StrandUI.Rect("Recipes", body!, new Vector2(0, 1), new Vector2(x, 0), new Vector2(width, viewHeight + 60));
            string station = service!.Station;
            StrandUI.Text(StrandUI.Rect("Name", root, new Vector2(0, 1), Vector2.zero, new Vector2(width, 26)),
                station.Length > 0 ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(station) : "Recipes", 17, StrandUI.Accent, TextAnchor.MiddleLeft, bold: true);
            var view = StrandUI.Rect("View", root, new Vector2(0, 1), new Vector2(0, -30), new Vector2(width, viewHeight));
            view.gameObject.AddComponent<RectMask2D>();
            StrandUI.Panel(view, new Color(0, 0, 0, 0.001f), roundedCorners: false);
            var content = StrandUI.Rect("Rows", view, new Vector2(0, 1), Vector2.zero, new Vector2(width, viewHeight));
            var recipes = service.RecipesAt(station);
            content.sizeDelta = new Vector2(width, Mathf.Max(viewHeight, recipes.Count * (rowHeight + Gap)));
            for (int i = 0; i < recipes.Count; i++)
            {
                var recipe = recipes[i];
                int times = Mathf.Max(1, Mathf.Min(amount, 99));
                bool can = service.Craft(bag!, recipe, times, dryRun: true);
                var row = StrandUI.Rect(recipe.Name, content, new Vector2(0, 1), new Vector2(0, -i * (rowHeight + Gap)), new Vector2(width, rowHeight));
                StrandUI.Panel(row, StrandUI.Raised);
                ItemDefinition? made = recipe.Results.Count > 0 && service.TryGetItem(recipe.Results[0].Item, out var r) ? r : null;
                var iconRect = StrandUI.Rect("Icon", row, new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(46, 46));
                if (made?.Icon is Sprite sprite)
                {
                    var icon = iconRect.gameObject.AddComponent<Image>();
                    icon.sprite = sprite;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                else if (made != null) StrandUI.Text(iconRect, Initials(made.Name), 18, StrandUI.Accent, TextAnchor.MiddleCenter, bold: true);
                string makes = recipe.Results.Count > 0 && recipe.Results[0].Amount * times > 1 ? $" ×{recipe.Results[0].Amount * times}" : "";
                StrandUI.Text(StrandUI.Rect("Title", row, new Vector2(0, 1), new Vector2(66, -8), new Vector2(width - 170, 22)), recipe.Name + makes, 16, StrandUI.TextColor, TextAnchor.MiddleLeft, bold: true);
                var needs = new List<string>();
                foreach (var (id, n) in recipe.Ingredients)
                {
                    string name = service.TryGetItem(id, out var ing) ? ing.Name : id;
                    int have = ing != null ? bag!.Count(ing) : 0;
                    needs.Add($"<color={(have >= n * times ? "#4ADE80" : "#F87171")}>{name} {have}/{n * times}</color>");
                }
                StrandUI.Text(StrandUI.Rect("Needs", row, new Vector2(0, 1), new Vector2(66, -32), new Vector2(width - 170, 30)), string.Join("  ", needs), 13, StrandUI.Muted, TextAnchor.UpperLeft);
                var make = StrandUI.Button(StrandUI.Rect("Make", row, new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(88, 36)), times > 1 ? $"Make ×{times}" : "Make", 14,
                    can ? StrandUI.AccentDark : new Color(1, 1, 1, 0.08f), () => Craft(recipe, times));
                make.GetComponentInChildren<Text>().color = can ? StrandUI.TextColor : StrandUI.Muted;
            }
            if (recipes.Count == 0)
                StrandUI.Text(StrandUI.Rect("None", content, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(width, 30)), "No recipes here.", 15, StrandUI.Muted, TextAnchor.MiddleCenter);
            if (content.sizeDelta.y > viewHeight + 1)
            {
                var scroll = view.gameObject.AddComponent<ScrollRect>();
                scroll.content = content;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 30;
                scroll.viewport = view;
            }
            return root.sizeDelta;
        }

        void Craft(RecipeDefinition recipe, int times)
        {
            if (service == null || bag == null) return;
            if (service.Craft(bag, recipe, times)) Say($"Made {recipe.Name}{(times > 1 ? " ×" + times : "")}.", StrandUI.Good);
            else Say(service.LastProblem, StrandUI.Bad);
            if (mode == WindowMode.Craft) Rebuild();
        }

        // ---- actions

        void Click(Side s, ItemStack stack, bool shift)
        {
            if (service == null || bag == null || dragging != null) return;
            CloseMenu();
            int n = shift ? stack.Amount : Mathf.Min(amount, stack.Amount);
            switch (mode)
            {
                case WindowMode.Transfer:
                    Move(s, stack, n);
                    break;
                case WindowMode.Shop:
                    if (s.IsShop) Buy(stack, shift ? Math.Max(1, stack.Amount) : amount);
                    else Sell(stack, n);
                    break;
                default:
                    if (s.Bag != bag) return;
                    Use(stack);
                    break;
            }
        }

        void Use(ItemStack stack)
        {
            var item = stack.Item;
            if (service!.CooldownLeft(bag!, item) > 0) { Say($"{item.Name} is not ready ({service.CooldownLeft(bag!, item):0.0} s).", StrandUI.Bad); return; }
            if (service.Use(bag!, item)) Say(EquipLabel(item, past: true) ?? $"Used {item.Name}.", StrandUI.Good);
        }

        void Move(Side s, ItemStack stack, int n)
        {
            var to = s.Bag == bag ? other : bag;
            if (to == null) return;
            var item = stack.Item;
            int moved = service!.MoveStack(s.Bag, stack, to, n);
            if (moved > 0) Say($"Moved {moved} {item.Name} to {to.Name}.", StrandUI.Good);
            else Say($"No room in {to.Name}.", StrandUI.Bad);
        }

        void Buy(ItemStack stack, int n)
        {
            var item = stack.Item;
            double price = service!.BuyPrice(other!, stack) * n;
            if (service.Buy(other!, bag!, stack, n)) Say($"Bought {n} {item.Name} for {service.Format(service.CurrencyOf(item), price)}.", StrandUI.Good);
            else Say(service.LastProblem, StrandUI.Bad);
        }

        void Sell(ItemStack stack, int n)
        {
            var item = stack.Item;
            double price = service!.SellPrice(other!, stack) * n;
            if (service.Sell(other!, bag!, stack, n)) Say($"Sold {n} {item.Name} for {service.Format(service.CurrencyOf(item), price)}.", StrandUI.Good);
            else Say(service.LastProblem, StrandUI.Bad);
        }

        void Drop(Side s, ItemStack stack, int n)
        {
            if (!(stack.Item.Source is StrandItem asset) || !(s.Bag.Owner is GameObject owner) || owner == null) { Say("That cannot be dropped here.", StrandUI.Bad); return; }
            var item = stack.Item;
            var taken = service!.TakeOut(s.Bag, stack, n);
            if (taken == null) return;
            StrandPickup.Drop(asset, taken.Amount, owner.transform.position + owner.transform.forward * 1.2f);
            Say($"Dropped {taken.Amount} {item.Name}.", StrandUI.Muted);
        }

        void Split(Side s, ItemStack stack, int n)
        {
            if (service!.Split(s.Bag, stack, n) == null) Say("No free slot to split into.", StrandUI.Bad);
        }

        // ---- drag and drop

        void BeginDrag(Side s, ItemStack stack, RectTransform rect, PointerEventData e)
        {
            if (ghost == null || service == null) return;
            CloseMenu();
            HideTooltip();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, null, out var local);
            float step = s.Cell + Gap;
            var grab = new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(local.x / step), 0, stack.Item.Width - 1), Mathf.Clamp(Mathf.FloorToInt(-local.y / step), 0, stack.Item.Height - 1));
            dragging = (s, stack, grab);
            ghost.sprite = stack.Item.Icon as Sprite;
            ghost.color = ghost.sprite != null ? new Color(1, 1, 1, 0.85f) : new Color(0.65f, 0.55f, 0.98f, 0.6f);
            var gr = (RectTransform)ghost.transform;
            gr.pivot = new Vector2((grab.x + 0.5f) / stack.Item.Width, 1 - (grab.y + 0.5f) / stack.Item.Height);
            gr.sizeDelta = rect.rect.size;
            ghost.gameObject.SetActive(true);
            ghost.transform.SetAsLastSibling();
            PlaceAtPointer(gr, Vector2.zero, e.position);
        }

        void EndDrag(PointerEventData e)
        {
            if (ghost != null) ghost.gameObject.SetActive(false);
            var drag = dragging;
            dragging = null;
            if (drag == null || service == null || bag == null) return;
            var (from, stack, grab) = drag.Value;
            var pos = e.position;
            try
            {
                if (!from.Bag.Contains(stack)) return;
                foreach (var to in sides)
                {
                    if (!RectTransformUtility.RectangleContainsScreenPoint(to.Viewport, pos, null)) continue;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(to.Content, pos, null, out var local);
                    float step = to.Cell + Gap;
                    int cx = Mathf.FloorToInt(local.x / step), cy = Mathf.FloorToInt(-local.y / step);
                    if (to == from)
                    {
                        if (to.Bag.IsGrid) service.MoveStack(to.Bag, stack, cx - grab.x, cy - grab.y);
                        else
                        {
                            int index = cy * to.Columns + cx;
                            var target = index >= 0 && index < to.Shown.Count ? to.Shown[index] : null;
                            service.MoveStack(to.Bag, stack, target != null ? IndexOf(to.Bag, target) : to.Bag.Stacks.Count);
                        }
                        return;
                    }
                    if (mode == WindowMode.Shop)
                    {
                        if (from.IsShop) Buy(stack, amount);
                        else Sell(stack, Mathf.Min(amount, stack.Amount));
                        return;
                    }
                    int moved = to.Bag.IsGrid
                        ? service.MoveStack(from.Bag, stack, to.Bag, stack.Amount, cx - grab.x, cy - grab.y)
                        : service.MoveStack(from.Bag, stack, to.Bag, stack.Amount);
                    if (moved == 0) Say($"No room in {to.Bag.Name}.", StrandUI.Bad);
                    return;
                }
                // Onto a hotbar slot.
                foreach (var hotbar in StrandHotbar.All)
                {
                    if (hotbar.Bag != from.Bag) continue;
                    int slot = hotbar.SlotAt(pos);
                    if (slot < 0) continue;
                    hotbar.Assign(slot, stack.Item.Id);
                    Say($"{stack.Item.Name} is on hotbar slot {slot + 1}.", StrandUI.Good);
                    return;
                }
                // Out of the window: drop it.
                if (window != null && !RectTransformUtility.RectangleContainsScreenPoint(window, pos, null) && from.Bag == bag && mode != WindowMode.Shop)
                    Drop(from, stack, stack.Amount);
            }
            finally
            {
                if (pendingRebuild) Rebuild();
            }
        }

        static int IndexOf(Bag b, ItemStack stack)
        {
            for (int i = 0; i < b.Stacks.Count; i++) if (b.Stacks[i] == stack) return i;
            return b.Stacks.Count;
        }

        // ---- the menu

        void OpenMenu(Side s, ItemStack stack)
        {
            if (service == null || bag == null || menuLayer == null || dragging != null) return;
            CloseMenu();
            HideTooltip();
            var item = stack.Item;
            int n = Mathf.Min(amount, stack.Amount);
            var entries = new List<(string Label, Action Act)>();
            if (mode == WindowMode.Shop)
            {
                if (s.IsShop)
                {
                    entries.Add(($"Buy {amount}", () => Buy(stack, amount)));
                    if (stack.Amount > 1 && !service.ShopOf(other!).InfiniteStock) entries.Add(($"Buy all ({stack.Amount})", () => Buy(stack, stack.Amount)));
                }
                else
                {
                    entries.Add(($"Sell {n}", () => Sell(stack, n)));
                    if (stack.Amount > 1) entries.Add(($"Sell all ({stack.Amount})", () => Sell(stack, stack.Amount)));
                }
            }
            if (mode == WindowMode.Transfer)
            {
                string where = s.Bag == bag ? other!.Name : bag.Name;
                entries.Add(($"Move {n} to {where}", () => Move(s, stack, n)));
                if (stack.Amount > 1) entries.Add(($"Move all to {where}", () => Move(s, stack, stack.Amount)));
            }
            if (!s.IsShop && s.Bag == bag)
            {
                entries.Add((EquipLabel(item, past: false) ?? "Use", () => Use(stack)));
                foreach (var hotbar in StrandHotbar.All)
                    if (hotbar.Bag == bag)
                    {
                        entries.Add(("Put on hotbar", () => { int slot = hotbar.FreeSlot(); hotbar.Assign(slot, item.Id); Say($"{item.Name} is on hotbar slot {slot + 1}.", StrandUI.Good); }));
                        break;
                    }
                // Sockets.
                int offers = 0;
                foreach (var host in bag.Stacks)
                    if (host != stack && offers < 3 && service.CanAttach(host, item))
                    {
                        var target = host;
                        entries.Add(($"Attach to {host.Item.Name}", () => { if (service.Attach(bag, target, item)) Say($"{item.Name} set in {target.Item.Name}.", StrandUI.Good); else Say(service.LastProblem, StrandUI.Bad); }));
                        offers++;
                    }
                for (int i = 0; i < stack.Socketed.Count; i++)
                {
                    int index = i;
                    var gem = stack.Socketed[i];
                    entries.Add(($"Take out {gem.Name}", () => { if (service.Detach(bag, stack, index)) Say($"{gem.Name} taken out.", StrandUI.Good); else Say(service.LastProblem, StrandUI.Bad); }));
                }
                if (service.CanDismantle(item))
                    entries.Add(($"Dismantle{(n > 1 ? " " + n : "")}", () => { if (service.Dismantle(bag, stack, n)) Say($"Dismantled {item.Name}.", StrandUI.Good); else Say(service.LastProblem, StrandUI.Bad); }));
            }
            if (!s.IsShop && stack.Amount > 1)
            {
                int part = amount < stack.Amount ? amount : stack.Amount / 2;
                entries.Add(($"Split {part}", () => Split(s, stack, part)));
            }
            if (s.Bag == bag && mode != WindowMode.Shop && item.Source is StrandItem)
            {
                entries.Add(($"Drop {n}", () => Drop(s, stack, n)));
                if (stack.Amount > n) entries.Add(($"Drop all ({stack.Amount})", () => Drop(s, stack, stack.Amount)));
            }
            if (entries.Count == 0) return;

            menuLayer.gameObject.SetActive(true);
            menuLayer.SetAsLastSibling();
            menu = StrandUI.Rect("Menu", menuLayer, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 10));
            menu.pivot = new Vector2(0, 1);
            var plate = StrandUI.Surface;
            plate.a = 1f;
            StrandUI.Panel(menu, plate);
            var column = StrandUI.Column(menu, 3, 6);
            StrandUI.Text(StrandUI.Rect("Item", menu, Vector2.zero, Vector2.zero, new Vector2(188, 24)), $"<b>{item.Name}</b>", 14, StrandUI.Accent, TextAnchor.MiddleLeft)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
            foreach (var (label, act) in entries)
            {
                var rect = StrandUI.Rect(label, menu, Vector2.zero, Vector2.zero, new Vector2(188, 30));
                rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
                StrandUI.Button(rect, label, 14, StrandUI.Raised, () => { CloseMenu(); act(); }, TextAnchor.MiddleLeft);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(menu);
            PlaceAtPointer(menu, new Vector2(4, -4));
        }

        void CloseMenu()
        {
            if (menu != null) Destroy(menu.gameObject);
            menu = null;
            if (menuLayer != null) menuLayer.gameObject.SetActive(false);
        }

        /// <summary>"Put on" / "Take off" for equipment of the bag's owner, null for other items.</summary>
        string? EquipLabel(ItemDefinition item, bool past)
        {
            if (!(item.Source is StrandItem asset) || string.IsNullOrEmpty(asset.EquipSlot) || !(bag?.Owner is GameObject owner) || owner == null) return null;
            if (!owner.TryGetComponent<StrandEquipment>(out var equipment) || equipment.Find(asset.EquipSlot) == null) return null;
            bool wears = equipment.Wears(item.Id);
            if (past) return wears ? $"Put on {item.Name}." : $"Took off {item.Name}.";
            return wears ? "Take off" : "Put on";
        }

        // ---- tooltip

        void ShowTooltip(Side s, ItemStack stack)
        {
            if (tooltip == null || tooltipText == null || service == null) return;
            tooltipText.text = TooltipText(s, stack);
            tooltip.gameObject.SetActive(true);
            tooltip.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tooltip);
            PlaceAtPointer(tooltip, new Vector2(18, -18));
        }

        void HideTooltip()
        {
            if (tooltip != null) tooltip.gameObject.SetActive(false);
        }

        string TooltipText(Side s, ItemStack stack)
        {
            var service = this.service!;
            var item = stack.Item;
            var sb = new StringBuilder();
            string color = item.Color.Length > 0 ? item.Color : "#A78BFA";
            sb.Append($"<size=18><b><color={color}>{item.Name}</color></b></size>");
            if (stack.Amount > 1) sb.Append($"  <color=#A79FBF>×{stack.Amount}</color>");
            string kind = service.KindName(item);
            if (kind.Length > 0) sb.Append($"\n<color=#A79FBF>{kind}</color>");
            if (item.Description.Length > 0) sb.Append("\n").Append(item.Description);

            var names = new List<string>(stack.Properties.Keys);
            foreach (var n in service.PropertyNames(item)) if (!names.Contains(n)) names.Add(n);
            foreach (var gem in stack.Socketed)
                foreach (var n in service.PropertyNames(gem))
                    if (!names.Contains(n) && service.PropertyOf(gem, n).Kind == ValueKind.Number) names.Add(n);
            if (names.Count > 0) sb.Append("\n");
            foreach (var n in names)
            {
                var v = service.ValueOf(stack, n);
                var plain = stack.Properties.TryGetValue(n, out var own) ? own : service.PropertyOf(item, n);
                string extra = v.Kind == ValueKind.Number && v.AsNumber != (plain.Kind == ValueKind.Number ? plain.AsNumber : 0)
                    ? $" <color=#4ADE80>(+{Num(v.AsNumber - (plain.Kind == ValueKind.Number ? plain.AsNumber : 0))})</color>" : "";
                sb.Append($"\n<color=#A79FBF>{Pretty(n)}</color>  {ValueText(v)}{extra}");
            }
            if (item.Sockets > 0)
            {
                var filled = new List<string>();
                foreach (var gem in stack.Socketed) filled.Add($"<color={(gem.Color.Length > 0 ? gem.Color : "#A78BFA")}>{gem.Name}</color>");
                for (int i = stack.Socketed.Count; i < item.Sockets; i++) filled.Add("<color=#A79FBF>empty</color>");
                sb.Append("\n\nSockets: ").Append(string.Join(", ", filled));
            }

            var facts = new List<string>();
            string currency = service.CurrencyOf(item);
            if (mode == WindowMode.Shop && other != null)
            {
                if (s.IsShop) facts.Add($"Price {Money(currency, service.BuyPrice(other, stack))}");
                else facts.Add(service.Buys(other, item) ? $"Sells for {Money(currency, service.SellPrice(other, stack))}" : "<color=#F87171>The shop does not buy this</color>");
            }
            else if (service.PriceOf(stack) > 0) facts.Add($"Worth {Money(currency, service.PriceOf(stack))}");
            if (item.Weight > 0) facts.Add($"Weight {Num(item.Weight)}{(stack.Amount > 1 ? $" (×{stack.Amount} = {Num(item.Weight * stack.Amount)})" : "")}");
            if (item.Cooldown > 0)
            {
                double left = service.CooldownLeft(s.Bag, item);
                facts.Add($"Cooldown {Num(item.Cooldown)} s{(left > 0 ? $" <color=#F87171>(ready in {left:0.0} s)</color>" : "")}");
            }
            if (item.Width * item.Height > 1 && s.Bag.IsGrid) facts.Add($"Size {item.Width}×{item.Height}");
            if (facts.Count > 0) sb.Append("\n\n").Append(string.Join("\n", facts));

            string hint = mode switch
            {
                WindowMode.Shop => s.IsShop ? "Click to buy, right-click for more." : "Click to sell, right-click for more.",
                WindowMode.Transfer => "Click to move it across, drag to place it.",
                _ => s.Bag == bag ? (EquipLabel(item, past: false) is string eq ? $"Click to {eq.ToLowerInvariant()}" : "Click to use") + ", right-click for more, drag to move." : "",
            };
            if (hint.Length > 0) sb.Append($"\n\n<size=12><color=#A79FBF>{hint}</color></size>");
            return sb.ToString();
        }

        static string Pretty(string name) => name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1).Replace('-', ' ').Replace('_', ' ') : name;
        static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string ValueText(Value v) => v.Kind switch
        {
            ValueKind.Number => Num(v.AsNumber),
            ValueKind.Bool => v.AsBool ? "yes" : "no",
            ValueKind.Text => v.AsText,
            _ => v.ToString(),
        };

        // ---- bits

        void SetAmount(int value)
        {
            amount = Mathf.Clamp(value, 1, 999);
            if (amountText != null) amountText.text = amount >= 999 ? "All" : amount.ToString();
            if (mode == WindowMode.Craft && bag != null) Rebuild();
        }

        void CycleSort()
        {
            if (service == null || bag == null) return;
            string key = SortKeys[sortIndex];
            if (!service.Sort(bag, key)) Say("It does not fit when sorted that way.", StrandUI.Bad);
            else Say($"Sorted by {key}.", StrandUI.Muted);
            sortIndex = (sortIndex + 1) % SortKeys.Length;
            UpdateSortLabel();
        }

        void UpdateSortLabel()
        {
            if (sortText != null) sortText.text = "Sort by " + SortKeys[sortIndex];
        }

        /// <summary>Moves everything the other bag holds, money too, into the shown one.</summary>
        void TakeAll()
        {
            if (bag == null || other == null || service == null) return;
            if (service.MoveAll(other, bag)) Say("Took everything.", StrandUI.Good);
            else Say("Took what fits. The rest stays.", StrandUI.Bad);
            Rebuild();
        }

        void Say(string text, Color color)
        {
            if (infoText == null) return;
            infoText.text = text;
            infoText.color = color;
        }

        string Hint() => mode switch
        {
            WindowMode.Shop => "Click the shop's items to buy, yours to sell.",
            WindowMode.Transfer => "Click an item to move it across, or drag it.",
            WindowMode.Craft => "Pick a recipe and press Make.",
            _ => "Click to use, right-click for more, drag to move or out of the window to drop.",
        };

        /// <summary>Puts a rect (pivot at its top left, or its own pivot) at the pointer, inside the screen.</summary>
        void PlaceAtPointer(RectTransform rect, Vector2 offset, Vector2? screen = null)
        {
            if (canvas == null) return;
            var at = screen ?? InputPointer();
            var root = (RectTransform)canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, at, null, out var local);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var size = rect.rect.size;
            var half = root.rect.size * 0.5f;
            var pos = local + offset;
            if (rect.pivot == new Vector2(0, 1))
            {
                if (pos.x + size.x > half.x) pos.x = local.x - offset.x - size.x;
                if (pos.y - size.y < -half.y) pos.y = Mathf.Min(half.y, -half.y + size.y);
            }
            rect.anchoredPosition = pos;
        }

        static Vector2 InputPointer() => Strand.Modules.Input.InputBinding.PointerPosition();
#endif
    }
}
