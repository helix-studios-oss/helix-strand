#nullable enable
// Without Unity UI (com.unity.ugui) the window settings are unused.
#pragma warning disable CS0414
using Strand.Unity;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Quests
{
    /// <summary>
    /// The quest journal: every quest the player has started, with its description and tasks. The
    /// "Toggle journal" Instruction opens it. Strand adds one to the scene the first time it opens; add
    /// it yourself to change its settings.
    /// </summary>
    [AddComponentMenu("Strand/Quest Journal")]
    [DisallowMultipleComponent]
    public sealed class StrandQuestJournal : MonoBehaviour
    {
        [Tooltip("Escape closes the journal.")]
        [SerializeField] bool closeWithEscape = true;
        [Tooltip("List completed, failed and abandoned quests too.")]
        [SerializeField] bool showFinished = true;
        [SerializeField] int sortingOrder = 50;

        QuestService? service;
        string selected = "";
        bool open;
        int tab;
        static readonly string[] Tabs = { "Active", "Done", "Failed", "All" };

        public bool IsOpen => open;

        /// <summary>The journal in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandQuestJournal? Find(bool create)
        {
#if STRAND_UGUI
            var journal = FindAnyObjectByType<StrandQuestJournal>(FindObjectsInactive.Include);
            if (journal != null) return journal;
            return create ? new GameObject("Strand Quest Journal").AddComponent<StrandQuestJournal>() : null;
#else
            return null;
#endif
        }

        public void Show(QuestService quests)
        {
            if (service != quests)
            {
                if (service != null) service.Changed -= OnChanged;
                service = quests;
                service.Changed += OnChanged;
            }
            open = true;
#if STRAND_UGUI
            Build();
            canvas!.gameObject.SetActive(true);
            Redraw();
#endif
        }

        public void Hide()
        {
            open = false;
#if STRAND_UGUI
            if (canvas != null) canvas.gameObject.SetActive(false);
#endif
        }

        /// <summary>Closes the journal as the player does (Escape, the close button).</summary>
        public void CloseByPlayer()
        {
            Hide();
            service?.NotifyJournalClosed();
        }

        void Update()
        {
            if (open && closeWithEscape && StrandInput.WasPressedThisFrame("escape")) CloseByPlayer();
        }

        void OnDestroy()
        {
            if (service != null) service.Changed -= OnChanged;
        }

        void OnChanged(QuestProgress _)
        {
#if STRAND_UGUI
            if (open) Redraw();
#endif
        }

#if STRAND_UGUI
        Canvas? canvas;
        RectTransform? list, details, tabs;

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Quest Journal", sortingOrder, transform);
            var backdrop = StrandUI.Fill("Backdrop", canvas.transform);
            var dim = StrandUI.Panel(backdrop, new Color(0, 0, 0, 0.45f), roundedCorners: false);
            var backdropButton = backdrop.gameObject.AddComponent<Button>();
            backdropButton.targetGraphic = dim;
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(CloseByPlayer);

            var window = StrandUI.Rect("Window", canvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 520));
            var solid = StrandUI.Surface;
            solid.a = 1f; // in Linear color space even 95% lets the tracker and the world show through
            StrandUI.Panel(window, solid);
            window.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            StrandUI.Text(StrandUI.Rect("Title", window, new Vector2(0, 1), new Vector2(24, -18), new Vector2(600, 34)), "Quests", 24, StrandUI.TextColor, TextAnchor.MiddleLeft, bold: true);
            StrandUI.Button(StrandUI.Rect("Close", window, new Vector2(1, 1), new Vector2(-14, -14), new Vector2(38, 38)), "×", 24, StrandUI.Raised, CloseByPlayer);

            tabs = StrandUI.Rect("Tabs", window, new Vector2(0, 1), new Vector2(20, -62), new Vector2(260, 30));
            var tabRow = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabRow.spacing = 4;
            tabRow.childControlWidth = tabRow.childControlHeight = true;
            tabRow.childForceExpandWidth = tabRow.childForceExpandHeight = true;
            list = StrandUI.Rect("List", window, new Vector2(0, 1), new Vector2(20, -102), new Vector2(260, 0));
            StrandUI.Column(list, 6);
            var divider = StrandUI.Rect("Divider", window, new Vector2(0, 0.5f), new Vector2(296, -24), new Vector2(2, 420));
            StrandUI.Panel(divider, StrandUI.Raised, roundedCorners: false);
            details = StrandUI.Rect("Details", window, new Vector2(0, 1), new Vector2(316, -66), new Vector2(480, 0));
            StrandUI.Column(details, 10);
        }

        void Redraw()
        {
            if (service == null || list == null || details == null) return;
            StrandUI.Clear(list);
            StrandUI.Clear(details);
            StrandUI.Clear(tabs!);
            if (!showFinished) tab = 0;
            tabs!.gameObject.SetActive(showFinished);
            for (int i = 0; i < Tabs.Length && showFinished; i++)
            {
                int index = i;
                StrandUI.Button(Child("Tab " + Tabs[i], tabs), Tabs[i], 13, i == tab ? StrandUI.AccentDark : StrandUI.Raised, () => { tab = index; selected = ""; Redraw(); });
            }

            QuestProgress? current = null;
            int shown = 0;
            foreach (var group in new[] { QuestState.Active, QuestState.Completed, QuestState.Failed, QuestState.Abandoned })
            {
                if (tab == 0 && group != QuestState.Active) continue;
                if (tab == 1 && group != QuestState.Completed) continue;
                if (tab == 2 && group != QuestState.Failed) continue;
                bool header = false;
                foreach (var p in service.Started)
                {
                    if (p.State != group || p.Definition.Hidden) continue;
                    if (tab == 3 && !header)
                    {
                        Label(list, GroupName(group), 13, StrandUI.Muted, bold: true);
                        header = true;
                    }
                    var quest = p;
                    bool isSelected = p.Definition.Id == selected || (selected == "" && current == null);
                    if (isSelected) current = p;
                    var item = Child("Quest " + p.Definition.Id, list);
                    item.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
                    string mark = p.Tracked && p.State == QuestState.Active ? "  •" : "";
                    var button = StrandUI.Button(item, p.Definition.Title + mark, 16, isSelected ? StrandUI.AccentDark : StrandUI.Raised,
                        () => { selected = quest.Definition.Id; Redraw(); }, TextAnchor.MiddleLeft);
                    var buttonText = button.GetComponentInChildren<Text>();
                    if (buttonText != null) buttonText.color = StrandQuestTracker.ColorOf(p.Definition.Color, buttonText.color);
                    shown++;
                }
            }
            if (shown == 0)
            {
                Label(list, tab == 0 ? "No active quests." : tab == 3 ? "No quests yet." : "None yet.", 16, StrandUI.Muted);
                return;
            }
            if (current == null)
            {
                selected = "";
                Redraw();
                return;
            }
            Details(current);
        }

        void Details(QuestProgress p)
        {
            var title = Label(details!, p.Definition.Title, 22, StrandQuestTracker.ColorOf(p.Definition.Color, StrandUI.TextColor), bold: true);
            if (p.Definition.Icon is Sprite icon) StrandQuestTracker.Icon(title.rectTransform, icon);
            Label(details!, GroupName(p.State), 14, StateColor(p.State), bold: true);
            if (!string.IsNullOrEmpty(p.Definition.Description))
                Label(details!, p.Definition.Description, 16, StrandUI.Muted);
            int secret = 0;
            foreach (var t in p.Tasks)
            {
                if (!StrandQuestTracker.Visible(p, t))
                {
                    if (t.Definition.Hidden && !t.IsDone) secret++;
                    continue;
                }
                string parent = p.Definition.ParentOf(t.Definition);
                var order = parent == "" ? p.Definition.Order : p.Definition.Task(parent)!.Order;
                if (t.State == TaskState.Inactive && order == TaskOrder.InOrder && p.State == QuestState.Active) continue;
                string text = t.Definition.Title;
                if (t.Definition.Required > 1) text += $"  {t.Count}/{t.Definition.Required}";
                if (t.Definition.Optional) text += "  (optional)";
                if (!string.IsNullOrEmpty(t.Definition.Description)) text += $"\n<size=13><color=#{ColorUtility.ToHtmlStringRGB(StrandUI.Muted)}>{t.Definition.Description}</color></size>";
                var row = Child("Task " + t.Definition.Id, details!);
                var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(p.Definition.Depth(t.Definition) * 20, 0, 0, 0);
                layout.spacing = 10;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                var holder = Child("Check", row);
                var holderLayout = holder.gameObject.AddComponent<LayoutElement>();
                holderLayout.minWidth = holderLayout.preferredWidth = 16;
                holderLayout.minHeight = holderLayout.preferredHeight = 20;
                StrandUI.Panel(StrandUI.Rect("Box", holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16)),
                    t.State == TaskState.Completed ? StrandUI.Good : t.State == TaskState.Failed ? StrandUI.Bad : StrandQuestTracker.ColorOf(t.Definition.Color, StrandUI.Raised));
                var label = StrandUI.Text(Child("Text", row), text, 17, t.State == TaskState.Active ? StrandUI.TextColor : StrandUI.Muted);
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            }
            if (secret > 0) Label(details!, secret == 1 ? "1 hidden task left to discover." : secret + " hidden tasks left to discover.", 14, StrandUI.Muted);
            if (p.State == QuestState.Active)
            {
                var buttons = Child("Track", details!);
                buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
                var row = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
                row.spacing = 8;
                row.childControlWidth = row.childControlHeight = true;
                row.childForceExpandWidth = false;
                row.childForceExpandHeight = true;
                var quest = p.Definition;
                var track = Child("Toggle", buttons);
                track.gameObject.AddComponent<LayoutElement>().preferredWidth = 170;
                StrandUI.Button(track, p.Tracked ? "Stop tracking" : "Track on screen", 15, StrandUI.Raised,
                    () => service!.Track(quest, !service.Progress(quest).Tracked));
                var only = Child("Only", buttons);
                only.gameObject.AddComponent<LayoutElement>().preferredWidth = 170;
                StrandUI.Button(only, "Track only this", 15, StrandUI.Raised, () => service!.TrackOnly(quest));
            }
        }

        static string GroupName(QuestState s) => s switch
        {
            QuestState.Active => "Active",
            QuestState.Completed => "Completed",
            QuestState.Failed => "Failed",
            QuestState.Abandoned => "Abandoned",
            _ => "Not started",
        };

        static Color StateColor(QuestState s) => s switch
        {
            QuestState.Active => StrandUI.Accent,
            QuestState.Completed => StrandUI.Good,
            QuestState.Failed => StrandUI.Bad,
            _ => StrandUI.Muted,
        };

        static Text Label(Transform parent, string text, int size, Color color, bool bold = false) =>
            StrandUI.Text(Child("Label", parent), text, size, color, TextAnchor.UpperLeft, bold);

        static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }
#endif
    }
}
