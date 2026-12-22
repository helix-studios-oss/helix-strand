#nullable enable
// Without Unity UI (com.unity.ugui) the window settings are unused.
#pragma warning disable CS0414
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Quests
{
    /// <summary>
    /// The quest tracker: the tracked quests and their tasks in a corner of the screen, and a banner when
    /// a quest starts, completes or fails. Strand adds one when the first quest is tracked; add it to the
    /// scene yourself to change its settings, or turn <see cref="show"/> off to hide it.
    /// </summary>
    [AddComponentMenu("Strand/Quest Tracker")]
    [DisallowMultipleComponent]
    public sealed class StrandQuestTracker : MonoBehaviour
    {
        [Tooltip("Show tracked quests on screen.")]
        [SerializeField] bool show = true;
        [Tooltip("Show a banner when a quest starts, completes or fails.")]
        [SerializeField] bool banners = true;
        [Min(1)]
        [SerializeField] float bannerSeconds = 3f;
        [Min(160)]
        [SerializeField] float width = 320f;
        [SerializeField] int sortingOrder = 40;

        QuestService? service;
        readonly Dictionary<string, QuestState> known = new Dictionary<string, QuestState>();
        bool quiet;

        /// <summary>The tracker in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandQuestTracker? Find(bool create)
        {
#if STRAND_UGUI
            var tracker = FindAnyObjectByType<StrandQuestTracker>(FindObjectsInactive.Include);
            if (tracker != null) return tracker;
            return create ? new GameObject("Strand Quest Tracker").AddComponent<StrandQuestTracker>() : null;
#else
            return null;
#endif
        }

        /// <summary>Follows the quests of a service. Calling it again with the same service does nothing.</summary>
        public void Attach(QuestService quests)
        {
            if (service == quests) return;
            if (service != null) service.Changed -= OnChanged;
            service = quests;
            service.Changed += OnChanged;
            known.Clear();
            foreach (var p in quests.Started) known[p.Definition.Id] = p.State;
            Redraw();
        }

        /// <summary>Runs an action without banners (loading a save).</summary>
        public void Quietly(System.Action action)
        {
            quiet = true;
            try { action(); }
            finally { quiet = false; }
        }

        void OnDestroy()
        {
            if (service != null) service.Changed -= OnChanged;
        }

        void OnChanged(QuestProgress progress)
        {
            string id = progress.Definition.Id;
            known.TryGetValue(id, out var before);
            known[id] = progress.State;
            if (!quiet && banners && before != progress.State && !progress.Definition.Hidden)
            {
                if (progress.State == QuestState.Active || progress.State == QuestState.Completed || progress.State == QuestState.Failed)
                    Banner(progress.State, progress.Definition.Title);
            }
            Redraw();
        }

#if STRAND_UGUI
        Canvas? canvas;
        RectTransform? list;
        CanvasGroup? banner;
        Text? bannerLabel, bannerTitle;
        float bannerUntil;

        void Build()
        {
            if (canvas != null) return;
            canvas = StrandUI.Canvas("Quest Tracker", sortingOrder, transform);
            list = StrandUI.Rect("Quests", canvas.transform, new Vector2(1, 1), new Vector2(-20, -20), new Vector2(width, 0));
            StrandUI.Column(list, 10);

            var b = StrandUI.Rect("Banner", canvas.transform, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(460, 74));
            StrandUI.Panel(b, StrandUI.Surface);
            banner = b.gameObject.AddComponent<CanvasGroup>();
            banner.blocksRaycasts = false;
            banner.alpha = 0;
            bannerLabel = StrandUI.Text(StrandUI.Rect("Label", b, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(440, 20)), "", 14, StrandUI.Accent, TextAnchor.MiddleCenter, bold: true);
            bannerTitle = StrandUI.Text(StrandUI.Rect("Title", b, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(440, 34)), "", 24, StrandUI.TextColor, TextAnchor.MiddleCenter, bold: true);
        }

        void Banner(QuestState state, string title)
        {
            Build();
            // Under the compass, when there is one.
            var compass = StrandQuestCompass.Find(create: false);
            ((RectTransform)banner!.transform).anchoredPosition = new Vector2(0, compass != null && compass.isActiveAndEnabled ? -12 - compass.Bottom : -28);
            bannerLabel!.text = state == QuestState.Active ? "NEW QUEST" : state == QuestState.Completed ? "QUEST COMPLETE" : "QUEST FAILED";
            bannerLabel.color = state == QuestState.Active ? StrandUI.Accent : state == QuestState.Completed ? StrandUI.Good : StrandUI.Bad;
            bannerTitle!.text = title;
            bannerUntil = Time.unscaledTime + bannerSeconds;
        }

        void Update()
        {
            if (banner == null) return;
            float left = bannerUntil - Time.unscaledTime;
            banner.alpha = Mathf.Clamp01(left / 0.4f) * Mathf.Clamp01((bannerSeconds - left) / 0.2f + 0.01f);
        }

        void Redraw()
        {
            if (service == null) return;
            Build();
            StrandUI.Clear(list!);
            if (!show) return;
            foreach (var p in service.Started)
            {
                if (!p.Tracked || p.State != QuestState.Active || p.Definition.Hidden) continue;
                var card = Child("Quest " + p.Definition.Id, list!);
                StrandUI.Panel(card, StrandUI.Surface);
                StrandUI.Column(card, 6, 12);
                var title = StrandUI.Text(Child("Title", card), p.Definition.Title, 18, ColorOf(p.Definition.Color, StrandUI.Accent), TextAnchor.UpperLeft, bold: true);
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (p.Definition.Icon is Sprite icon) Icon(title.rectTransform, icon);
                foreach (var t in p.Tasks)
                {
                    if (t.State == TaskState.Inactive || !Visible(p, t)) continue;
                    TaskRow(card, t, p.Definition.Depth(t.Definition));
                }
            }
        }

        static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>A hidden task shows once it is done, and only under shown parents.</summary>
        internal static bool Visible(QuestProgress p, TaskProgress t)
        {
            if (t.Definition.Hidden && !t.IsDone) return false;
            string parent = p.Definition.ParentOf(t.Definition);
            return parent == "" || Visible(p, p.Task(parent)!);
        }

        internal static Color ColorOf(string hex, Color fallback) => hex.Length > 0 && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

        /// <summary>A small icon at the left of a title, which moves the text right.</summary>
        internal static void Icon(RectTransform title, Sprite sprite)
        {
            var image = StrandUI.Rect("Icon", title, new Vector2(0, 1), new Vector2(0, -1), new Vector2(20, 20)).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var text = title.GetComponent<Text>();
            text.text = "      " + text.text;
        }

        static void TaskRow(Transform parent, TaskProgress t, int depth)
        {
            var row = Child("Task " + t.Definition.Id, parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(depth * 16, 0, 0, 0);
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var holder = Child("Check", row);
            var holderLayout = holder.gameObject.AddComponent<LayoutElement>();
            holderLayout.minWidth = holderLayout.preferredWidth = 14;
            holderLayout.minHeight = holderLayout.preferredHeight = 18;
            var box = StrandUI.Rect("Box", holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));
            Color boxColor = t.State == TaskState.Completed ? StrandUI.Good : t.State == TaskState.Failed ? StrandUI.Bad : ColorOf(t.Definition.Color, StrandUI.Raised);
            StrandUI.Panel(box, boxColor);

            string text = t.Definition.Title;
            if (t.Definition.Required > 1) text += $"  {t.Count}/{t.Definition.Required}";
            if (t.Definition.Optional) text += "  (optional)";
            Color color = t.State == TaskState.Active ? StrandUI.TextColor : StrandUI.Muted;
            var label = StrandUI.Text(Child("Text", row), text, 15, color);
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        }
#else
        void Banner(QuestState state, string title) { }
        void Redraw() { }
#endif
    }
}
