#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Quests
{
    /// <summary>
    /// A point of interest: shows this object on the quest compass, the on-screen indicators and the
    /// minimap. With a quest it shows while the quest is active (and tracked); with a task too, while that
    /// task is active. With no quest it always shows. "Show point of interest" overrides it from an Event.
    /// The compass, indicators and minimap appear by themselves; add them to the scene to change them.
    /// </summary>
    [AddComponentMenu("Strand/Quest Point")]
    public sealed class StrandQuestPoint : MonoBehaviour
    {
        [Tooltip("The quest's id. Empty: always shown.")]
        [SerializeField] string quest = "";
        [Tooltip("A task of the quest: shown only while it is active. Empty: while the quest is active.")]
        [SerializeField] string task = "";
        [Tooltip("Show it only while its quest is tracked on screen.")]
        [SerializeField] bool onlyTracked = true;
        [Tooltip("The text under the marker. Empty: the task's title, else the quest's, else the object's name.")]
        [SerializeField] string label = "";
        [SerializeField] Sprite? icon;
        [Tooltip("Leave it transparent for the task's or the quest's color.")]
        [SerializeField] Color color = Color.clear;
        [SerializeField] bool compass = true;
        [SerializeField] bool indicator = true;
        [SerializeField] bool minimap = true;
        [Tooltip("Meters above the object's pivot where the marker sits.")]
        [SerializeField] float height = 2.2f;
        [Tooltip("The indicator hides when the player is closer than this, in meters. 0: never.")]
        [Min(0)] [SerializeField] float hideWithin = 0f;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandQuestPoint> all = new List<StrandQuestPoint>();

        /// <summary>Every enabled point of interest.</summary>
        public static IReadOnlyList<StrandQuestPoint> All => all;

        public string Quest { get => quest; set => quest = value ?? ""; }
        public string Task { get => task; set => task = value ?? ""; }
        public bool OnlyTracked { get => onlyTracked; set => onlyTracked = value; }
        public Sprite? Icon { get => icon; set => icon = value; }
        public bool OnCompass { get => compass; set => compass = value; }
        public bool OnIndicator { get => indicator; set => indicator = value; }
        public bool OnMinimap { get => minimap; set => minimap = value; }
        public float HideWithin { get => hideWithin; set => hideWithin = Mathf.Max(0, value); }
        public Vector3 Position => transform.position + Vector3.up * height;

        public float Height { get => height; set => height = value; }
        public string LabelText { get => label; set => label = value ?? ""; }
        public Color ColorOverride { get => color; set => color = value; }

        void OnEnable()
        {
            all.Add(this);
            if (!Application.isPlaying) return;
            if (compass) StrandQuestCompass.Find(create: true);
            if (indicator) StrandQuestIndicators.Find(create: true);
            if (minimap) StrandQuestMinimap.Find(create: true);
        }

        void OnDisable() => all.Remove(this);

        static QuestService? Service => StrandRunner.Host is { } host ? QuestService.Of(host) : null;

        /// <summary>True when it should show now.</summary>
        public bool IsShown()
        {
            var service = Service;
            if (service != null && service.TryGetPoint(gameObject, out bool shown)) return shown;
            if (string.IsNullOrEmpty(quest)) return true;
            if (service == null || !service.TryGetQuest(quest, out var definition)) return false;
            var p = service.Progress(definition);
            if (p.State != QuestState.Active || (onlyTracked && !p.Tracked)) return false;
            if (string.IsNullOrEmpty(task)) return true;
            var t = p.Task(task);
            return t != null && t.State == TaskState.Active;
        }

        /// <summary>The text under the marker.</summary>
        public string Label
        {
            get
            {
                if (!string.IsNullOrEmpty(label)) return label;
                var definition = Definition();
                var t = definition != null && !string.IsNullOrEmpty(task) ? definition.Task(task) : null;
                return t?.Title ?? definition?.Title ?? name;
            }
        }

        /// <summary>Its color: its own, else its task's, else its quest's, else the accent.</summary>
        public Color Tint
        {
            get
            {
                if (color.a > 0) return color;
                var definition = Definition();
                var t = definition != null && !string.IsNullOrEmpty(task) ? definition.Task(task) : null;
                string hex = !string.IsNullOrEmpty(t?.Color) ? t!.Color : definition?.Color ?? "";
                return hex.Length > 0 && ColorUtility.TryParseHtmlString(hex, out var c) ? c : StrandUI.Accent;
            }
        }

        /// <summary>Its icon: its own, else its task's, else its quest's, or null.</summary>
        public Sprite? Glyph
        {
            get
            {
                if (icon != null) return icon;
                var definition = Definition();
                var t = definition != null && !string.IsNullOrEmpty(task) ? definition.Task(task) : null;
                return (t?.Icon as Sprite) ?? (definition?.Icon as Sprite);
            }
        }

        QuestDefinition? Definition()
        {
            if (string.IsNullOrEmpty(quest)) return null;
            var service = Service;
            return service != null && service.TryGetQuest(quest, out var definition) ? definition : null;
        }

        /// <summary>Where distances are measured from: the object tagged Player, else the main camera.</summary>
        public static Transform? Viewer()
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null) return player.transform;
            var cam = UnityEngine.Camera.main;
            return cam != null ? cam.transform : null;
        }
    }
}
