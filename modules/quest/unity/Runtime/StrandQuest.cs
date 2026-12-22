#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Quests
{
    /// <summary>
    /// A quest: what Events call it (its id), its title and description, and its tasks. Keep quest
    /// assets in a Resources folder so Strand finds them while playing; the Inspector offers to move them there.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Quest", fileName = "New Quest", order = 21)]
    public sealed class StrandQuest : ScriptableObject
    {
        [Serializable]
        public sealed class Task
        {
            [Tooltip("What Events use to name this task. Lowercase, no spaces: talk-to-guard.")]
            public string id = "";
            public string title = "";
            [TextArea(1, 3)]
            public string description = "";
            [Tooltip("How much progress completes the task: 3 for \"Pick 3 mushrooms\". 1 for a single step.")]
            [Min(1)] public int required = 1;
            [Tooltip("Optional tasks show in the journal but the quest completes without them.")]
            public bool optional = false;
            [Tooltip("The id of the task this one is a step of (it has to come before it in the list). Empty: a task of the quest itself.")]
            public string parent = "";
            [Tooltip("When it has subtasks: Together (all at once, every required one), In order (one after another), Any (the first one completed is enough) or Manual (an Event completes it).")]
            public TaskOrder subtasks = TaskOrder.Together;
            [Tooltip("Not shown until it is completed or failed: a secret objective, a creature not yet discovered.")]
            public bool hidden = false;
            [Tooltip("A global number variable whose value is the progress while the task is active (crystals, kills). Empty: none.")]
            public string variable = "";
            [Tooltip("Leave it transparent for the default color.")]
            public Color color = Color.clear;
            public Sprite? icon;
        }

        [Tooltip("What Events use to name this quest. Lowercase, no spaces: lost-ring. Keep it once Events use it.")]
        [SerializeField] string id = "";
        [SerializeField] string title = "";
        [TextArea(2, 6)]
        [SerializeField] string description = "";
        [SerializeField] List<Task> tasks = new List<Task>();
        [Tooltip("Together: all tasks are active at once. In order: each task becomes active when the one before it is done. Any: the first task completed completes the quest. Manual: only an Event completes it.")]
        [SerializeField] TaskOrder order = TaskOrder.Together;
        [Tooltip("The quest completes by itself when its required tasks are done, and fails when one of them fails. Turn it off to complete it from an Event (for example when the player hands it in).")]
        [SerializeField] bool completesByItself = true;
        [Tooltip("Never shown in the tracker or the journal: a quest Events use for bookkeeping.")]
        [SerializeField] bool hidden = false;
        [Tooltip("Leave it transparent for the default color.")]
        [SerializeField] Color color = Color.clear;
        [SerializeField] Sprite? icon;

        public string Id => id;
        public string Title => string.IsNullOrEmpty(title) ? name : title;
        public string Description => description;
        public IReadOnlyList<Task> Tasks => tasks;
        public TaskOrder Order => order;
        public bool Automatic => completesByItself;
        public bool Hidden => hidden;
        public Color Color => color;
        public Sprite? Icon => icon;

        public QuestDefinition ToDefinition()
        {
            var quest = new QuestDefinition(string.IsNullOrEmpty(id) ? IdFrom(name) : id, Title)
            {
                Description = description,
                Order = order,
                Automatic = completesByItself,
                Hidden = hidden,
                Color = HexOf(color),
                Icon = icon != null ? icon : null,
                Source = this,
            };
            foreach (var t in tasks)
            {
                string taskId = string.IsNullOrEmpty(t.id) ? IdFrom(t.title) : t.id;
                if (string.IsNullOrEmpty(taskId) || quest.Task(taskId) != null) continue;
                quest.Tasks.Add(new TaskDefinition(taskId, string.IsNullOrEmpty(t.title) ? taskId : t.title)
                {
                    Description = t.description,
                    Required = Mathf.Max(1, t.required),
                    Optional = t.optional,
                    Parent = t.parent ?? "",
                    Order = t.subtasks,
                    Hidden = t.hidden,
                    Variable = (t.variable ?? "").Trim(),
                    Color = HexOf(t.color),
                    Icon = t.icon != null ? t.icon : null,
                });
            }
            return quest;
        }

        static string HexOf(Color c) => c.a > 0 ? "#" + ColorUtility.ToHtmlStringRGB(c) : "";

        /// <summary>An id made from a name: "Lost Ring" → "lost-ring".</summary>
        public static string IdFrom(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in (text ?? "").Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }

        /// <summary>Sets the quest up from code (demo builders, tests).</summary>
        public void Configure(string questId, string questTitle, string questDescription, TaskOrder taskOrder, bool completesItself, IEnumerable<Task> questTasks,
            bool hiddenQuest = false, Color questColor = default, Sprite? questIcon = null)
        {
            hidden = hiddenQuest;
            color = questColor;
            icon = questIcon;
            id = questId;
            title = questTitle;
            description = questDescription;
            order = taskOrder;
            completesByItself = completesItself;
            tasks = new List<Task>(questTasks);
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = IdFrom(name);
            foreach (var t in tasks)
            {
                if (string.IsNullOrEmpty(t.id) && !string.IsNullOrEmpty(t.title)) t.id = IdFrom(t.title);
                if (t.required < 1) t.required = 1;
            }
        }
    }
}
