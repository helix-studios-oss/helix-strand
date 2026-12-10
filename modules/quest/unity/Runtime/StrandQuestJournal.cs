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
        RectTransform? list, details;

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
            StrandUI.Panel(window, StrandUI.Surface);
            window.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

            StrandUI.Text(StrandUI.Rect("Title", window, new Vector2(0, 1), new Vector2(24, -18), new Vector2(600, 34)), "Quests", 24, StrandUI.TextColor, TextAnchor.MiddleLeft, bold: true);
            StrandUI.Button(StrandUI.Rect("Close", window, new Vector2(1, 1), new Vector2(-14, -14), new Vector2(38, 38)), "×", 24, StrandUI.Raised, CloseByPlayer);

            list = StrandUI.Rect("List", window, new Vector2(0, 1), new Vector2(20, -66), new Vector2(260, 0));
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

            QuestProgress? current = null;
            int shown = 0;
            foreach (var group in new[] { QuestState.Active, QuestState.Completed, QuestState.Failed, QuestState.Abandoned })
            {
                if (group != QuestState.Active && !showFinished) continue;
                bool header = false;
                foreach (var p in service.Started)
                {
                    if (p.State != group) continue;
                    if (!header)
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
                    StrandUI.Button(item, p.Definition.Title + mark, 16, isSelected ? StrandUI.AccentDark : StrandUI.Raised,
                        () => { selected = quest.Definition.Id; Redraw(); }, TextAnchor.MiddleLeft);
                    shown++;
                }
            }
            if (shown == 0)
            {
                Label(list, "No quests yet.", 16, StrandUI.Muted);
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
            Label(details!, p.Definition.Title, 22, StrandUI.TextColor, bold: true);
            Label(details!, GroupName(p.State), 14, StateColor(p.State), bold: true);
            if (!string.IsNullOrEmpty(p.Definition.Description))
                Label(details!, p.Definition.Description, 16, StrandUI.Muted);
            foreach (var t in p.Tasks)
            {
                if (t.State == TaskState.Inactive && p.Definition.Order == TaskOrder.InOrder && p.State == QuestState.Active) continue;
                string text = t.Definition.Title;
                if (t.Definition.Required > 1) text += $"  {t.Count}/{t.Definition.Required}";
                if (t.Definition.Optional) text += "  (optional)";
                if (!string.IsNullOrEmpty(t.Definition.Description)) text += $"\n<size=13><color=#{ColorUtility.ToHtmlStringRGB(StrandUI.Muted)}>{t.Definition.Description}</color></size>";
                var row = Child("Task " + t.Definition.Id, details!);
                var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 10;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                var holder = Child("Check", row);
                var holderLayout = holder.gameObject.AddComponent<LayoutElement>();
                holderLayout.minWidth = holderLayout.preferredWidth = 16;
                holderLayout.minHeight = holderLayout.preferredHeight = 20;
                StrandUI.Panel(StrandUI.Rect("Box", holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16)),
                    t.State == TaskState.Completed ? StrandUI.Good : t.State == TaskState.Failed ? StrandUI.Bad : StrandUI.Raised);
                var label = StrandUI.Text(Child("Text", row), text, 17, t.State == TaskState.Active ? StrandUI.TextColor : StrandUI.Muted);
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            }
            if (p.State == QuestState.Active)
            {
                var track = Child("Track", details!);
                var trackLayout = track.gameObject.AddComponent<LayoutElement>();
                trackLayout.preferredHeight = 36;
                var quest = p.Definition;
                StrandUI.Button(track, p.Tracked ? "Stop tracking" : "Track on screen", 15, StrandUI.Raised,
                    () => service!.Track(quest, !service.Progress(quest).Tracked));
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
