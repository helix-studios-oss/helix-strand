#nullable enable
// Without Unity UI (com.unity.ugui) the window settings are unused.
#pragma warning disable CS0414
using Strand.Unity;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// The inventory window: a grid with the items of a bag, their amounts, and the name and description
    /// of the one under the pointer. Clicking an item uses it. Strand adds one to the scene the first time
    /// a window opens; add it yourself to change its settings.
    /// </summary>
    [AddComponentMenu("Strand/Inventory UI")]
    [DisallowMultipleComponent]
    public sealed class StrandInventoryUI : MonoBehaviour
    {
        [Min(1)]
        [SerializeField] int columns = 6;
        [Min(40)]
        [SerializeField] float slotSize = 76;
        [Tooltip("Escape closes the window.")]
        [SerializeField] bool closeWithEscape = true;
        [SerializeField] int sortingOrder = 50;

        InventoryService? service;
        Bag? bag;

        public bool IsOpen => bag != null;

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

        public void Show(InventoryService service, Bag bag, string title)
        {
            if (this.service != service)
            {
                if (this.service != null) this.service.Changed -= OnChanged;
                this.service = service;
                service.Changed += OnChanged;
            }
            this.bag = bag;
#if STRAND_UGUI
            Build();
            titleText!.text = title;
            canvas!.gameObject.SetActive(true);
            Rebuild();
#endif
        }

        public void Hide()
        {
            bag = null;
#if STRAND_UGUI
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
            if (bag != null && closeWithEscape && StrandInput.WasPressedThisFrame("escape")) CloseByPlayer();
        }

        void OnDestroy()
        {
            if (service != null) service.Changed -= OnChanged;
        }

        void OnChanged(Bag changed)
        {
#if STRAND_UGUI
            if (changed == bag) Rebuild();
#endif
        }

#if STRAND_UGUI
        Canvas? canvas;
        RectTransform? window, grid;
        Text? titleText, detailName, detailText, emptyText;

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
            StrandUI.Panel(window, StrandUI.Surface);
            window.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // clicks inside do not close

            titleText = StrandUI.Text(StrandUI.Rect("Title", window, new Vector2(0, 1), new Vector2(24, -18), new Vector2(480, 34)), "", 24, StrandUI.TextColor, TextAnchor.MiddleLeft, bold: true);
            StrandUI.Button(StrandUI.Rect("Close", window, new Vector2(1, 1), new Vector2(-14, -14), new Vector2(38, 38)), "×", 24, StrandUI.Raised, CloseByPlayer);

            grid = StrandUI.Rect("Grid", window, new Vector2(0.5f, 1), new Vector2(0, -66), Vector2.zero);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(slotSize, slotSize);
            layout.spacing = new Vector2(8, 8);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columns;
            layout.childAlignment = TextAnchor.UpperCenter;

            emptyText = StrandUI.Text(StrandUI.Rect("Empty", window, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(400, 40)), "Nothing here.", 18, StrandUI.Muted, TextAnchor.MiddleCenter);
            detailName = StrandUI.Text(StrandUI.Rect("Item name", window, new Vector2(0, 0), new Vector2(24, 70), new Vector2(552, 28)), "", 19, StrandUI.Accent, TextAnchor.MiddleLeft, bold: true);
            detailText = StrandUI.Text(StrandUI.Rect("Item description", window, new Vector2(0, 0), new Vector2(24, 18), new Vector2(552, 50)), "", 15, StrandUI.Muted, TextAnchor.UpperLeft);
        }

        void Rebuild()
        {
            if (bag == null || grid == null || window == null) return;
            StrandUI.Clear(grid);
            int cells = bag.Slots > 0 ? bag.Slots : Mathf.Max(columns * 3, Mathf.CeilToInt(bag.Stacks.Count / (float)columns) * columns);
            int rows = Mathf.Min(6, Mathf.CeilToInt(cells / (float)columns));
            float gridWidth = columns * slotSize + (columns - 1) * 8;
            float gridHeight = rows * slotSize + (rows - 1) * 8;
            grid.sizeDelta = new Vector2(gridWidth, gridHeight);
            window.sizeDelta = new Vector2(Mathf.Max(420, gridWidth + 48), gridHeight + 66 + 120);
            ((RectTransform)detailName!.transform).sizeDelta = new Vector2(window.sizeDelta.x - 48, 28);
            ((RectTransform)detailText!.transform).sizeDelta = new Vector2(window.sizeDelta.x - 48, 50);

            for (int i = 0; i < Mathf.Min(cells, rows * columns); i++)
            {
                var cell = new GameObject("Slot " + (i + 1), typeof(RectTransform));
                var rect = (RectTransform)cell.transform;
                rect.SetParent(grid, false);
                var background = StrandUI.Panel(rect, StrandUI.Raised);
                if (i >= bag.Stacks.Count) { background.color = new Color(1, 1, 1, 0.05f); continue; }
                var stack = bag.Stacks[i];
                var item = stack.Item;

                var button = cell.AddComponent<Button>();
                button.targetGraphic = background;
                var colors = button.colors;
                colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
                button.colors = colors;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                var current = bag;
                button.onClick.AddListener(() => { if (service != null && current != null) service.Use(current, item); });

                if (item.Icon is Sprite sprite)
                {
                    var icon = StrandUI.Fill("Icon", rect, 10).gameObject.AddComponent<Image>();
                    icon.sprite = sprite;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                else
                {
                    StrandUI.Text(StrandUI.Fill("Initials", rect, 6), Initials(item.Name), 22, StrandUI.Accent, TextAnchor.MiddleCenter, bold: true);
                }
                if (stack.Amount > 1)
                    StrandUI.Text(StrandUI.Fill("Amount", rect, 6), stack.Amount.ToString(), 15, StrandUI.TextColor, TextAnchor.LowerRight, bold: true);

                var slot = cell.AddComponent<StrandInventorySlot>();
                slot.Entered = () => ShowDetails(item);
                slot.Exited = ClearDetails;
            }
            emptyText!.gameObject.SetActive(bag.IsEmpty);
            ClearDetails();
        }

        void ShowDetails(ItemDefinition item)
        {
            detailName!.text = item.Name;
            detailText!.text = string.IsNullOrEmpty(item.Description) ? "Click to use." : item.Description;
        }

        void ClearDetails()
        {
            detailName!.text = "";
            detailText!.text = bag != null && !bag.IsEmpty ? "Point at an item to see what it is. Click it to use it." : "";
        }

        static string Initials(string name)
        {
            var parts = name.Split(' ');
            if (parts.Length > 1 && parts[0].Length > 0 && parts[1].Length > 0) return (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)).ToUpperInvariant();
            return name.Length > 2 ? name.Substring(0, 2) : name;
        }
#endif
    }
}
