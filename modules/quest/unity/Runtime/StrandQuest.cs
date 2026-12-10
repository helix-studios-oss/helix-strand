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
        }

        [Tooltip("What Events use to name this quest. Lowercase, no spaces: lost-ring. Keep it once Events use it.")]
        [SerializeField] string id = "";
        [SerializeField] string title = "";
        [TextArea(2, 6)]
        [SerializeField] string description = "";
        [SerializeField] List<Task> tasks = new List<Task>();
        [Tooltip("Together: all tasks are active at once. In order: each task becomes active when the one before it is done.")]
        [SerializeField] TaskOrder order = TaskOrder.Together;
        [Tooltip("The quest completes by itself when its required tasks are done, and fails when one of them fails. Turn it off to complete it from an Event (for example when the player hands it in).")]
        [SerializeField] bool completesByItself = true;

        public string Id => id;
        public string Title => string.IsNullOrEmpty(title) ? name : title;
        public string Description => description;
        public IReadOnlyList<Task> Tasks => tasks;
        public TaskOrder Order => order;
        public bool Automatic => completesByItself;

        public QuestDefinition ToDefinition()
        {
            var quest = new QuestDefinition(string.IsNullOrEmpty(id) ? IdFrom(name) : id, Title)
            {
                Description = description,
                Order = order,
                Automatic = completesByItself,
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
                });
            }
            return quest;
        }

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
        public void Configure(string questId, string questTitle, string questDescription, TaskOrder taskOrder, bool completesItself, IEnumerable<Task> questTasks)
        {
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
