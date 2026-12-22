using System;
using System.Collections.Generic;

namespace Strand.Modules.Quests
{
    public enum QuestState { Inactive, Active, Completed, Failed, Abandoned }

    public enum TaskState { Inactive, Active, Completed, Failed }

    /// <summary>How the tasks of a quest (or the subtasks of a task) become active, and when they finish it.</summary>
    public enum TaskOrder
    {
        /// <summary>All start together; done when every required one is completed.</summary>
        Together,
        /// <summary>One at a time: the next starts when the one before it is done; done when every required one is completed.</summary>
        InOrder,
        /// <summary>All start together; done as soon as one of them is completed.</summary>
        Any,
        /// <summary>All start together; only an Event completes the quest or task.</summary>
        Manual,
    }

    public static class QuestNames
    {
        public static string Of(QuestState s) => s switch
        {
            QuestState.Inactive => "inactive",
            QuestState.Active => "active",
            QuestState.Completed => "completed",
            QuestState.Failed => "failed",
            _ => "abandoned",
        };

        public static string Of(TaskState s) => s switch
        {
            TaskState.Inactive => "inactive",
            TaskState.Active => "active",
            TaskState.Completed => "completed",
            _ => "failed",
        };

        public static bool TryParse(string text, out QuestState state)
        {
            foreach (QuestState s in Enum.GetValues(typeof(QuestState)))
                if (Of(s) == text) { state = s; return true; }
            state = QuestState.Inactive;
            return false;
        }

        public static bool TryParse(string text, out TaskState state)
        {
            foreach (TaskState s in Enum.GetValues(typeof(TaskState)))
                if (Of(s) == text) { state = s; return true; }
            state = TaskState.Inactive;
            return false;
        }
    }

    /// <summary>One step of a quest: "Talk to the guard", "Collect 3 mushrooms".</summary>
    public sealed class TaskDefinition
    {
        public TaskDefinition(string id, string title)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A task needs an id", nameof(id));
            Id = id;
            Title = string.IsNullOrEmpty(title) ? id : title;
        }

        public string Id { get; }
        public string Title { get; set; }
        public string Description { get; set; } = "";
        /// <summary>How much progress completes it (3 for "collect 3 mushrooms"). At least 1.</summary>
        public int Required { get; set; } = 1;
        /// <summary>An optional task does not have to be completed for the quest to be completed.</summary>
        public bool Optional { get; set; }
        /// <summary>The id of the task this one is a subtask of; empty for a task of the quest itself. The parent comes first in the list.</summary>
        public string Parent { get; set; } = "";
        /// <summary>How its subtasks become active and when they finish it (when it has subtasks).</summary>
        public TaskOrder Order { get; set; } = TaskOrder.Together;
        /// <summary>A hidden task is not shown until it is completed or failed: a secret objective.</summary>
        public bool Hidden { get; set; }
        /// <summary>A color for views, as #RRGGBB; empty for the default.</summary>
        public string Color { get; set; } = "";
        /// <summary>An engine icon for views (a Sprite in Unity), or null.</summary>
        public object? Icon { get; set; }
        /// <summary>A global number variable whose value is the task's progress while it is active (crystals, kills); empty for none.</summary>
        public string Variable { get; set; } = "";

        public override string ToString() => Title;
    }

    /// <summary>What a quest is: its id (what Events use), title, description and tasks. Engines build these from assets.</summary>
    public sealed class QuestDefinition
    {
        public QuestDefinition(string id, string title)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A quest needs an id", nameof(id));
            Id = id;
            Title = string.IsNullOrEmpty(title) ? id : title;
        }

        public string Id { get; }
        public string Title { get; set; }
        public string Description { get; set; } = "";
        public List<TaskDefinition> Tasks { get; } = new List<TaskDefinition>();
        public TaskOrder Order { get; set; } = TaskOrder.Together;
        /// <summary>A hidden quest runs like any other but views never show it: bookkeeping quests.</summary>
        public bool Hidden { get; set; }
        /// <summary>A color for views, as #RRGGBB; empty for the default.</summary>
        public string Color { get; set; } = "";
        /// <summary>An engine icon for views (a Sprite in Unity), or null.</summary>
        public object? Icon { get; set; }
        /// <summary>
        /// When true (the default) the quest completes by itself when its required tasks are completed,
        /// and fails when one of them fails.
        /// </summary>
        public bool Automatic { get; set; } = true;
        /// <summary>The engine asset this definition was built from, if any.</summary>
        public object? Source { get; set; }

        public TaskDefinition? Task(string id)
        {
            foreach (var t in Tasks) if (t.Id == id) return t;
            return null;
        }

        public QuestDefinition WithTask(string id, string title, int required = 1, bool optional = false, string parent = "", TaskOrder order = TaskOrder.Together)
        {
            Tasks.Add(new TaskDefinition(id, title) { Required = Math.Max(1, required), Optional = optional, Parent = parent ?? "", Order = order });
            return this;
        }

        /// <summary>The parent of a task: its Parent when that task comes before it in the list, else "" (the quest). This keeps the tree free of loops.</summary>
        public string ParentOf(TaskDefinition task)
        {
            if (string.IsNullOrEmpty(task.Parent)) return "";
            foreach (var t in Tasks)
            {
                if (t == task) return "";
                if (t.Id == task.Parent) return t.Id;
            }
            return "";
        }

        /// <summary>How deep a task sits in the tree: 0 for a task of the quest.</summary>
        public int Depth(TaskDefinition task)
        {
            int depth = 0;
            for (string parent = ParentOf(task); parent != "" && depth < Tasks.Count; parent = ParentOf(Task(parent)!)) depth++;
            return depth;
        }

        /// <summary>True when another task names this one as its parent.</summary>
        public bool HasSubtasks(TaskDefinition task)
        {
            foreach (var t in Tasks) if (t != task && ParentOf(t) == task.Id) return true;
            return false;
        }

        public override string ToString() => Title;
    }

    /// <summary>The quests a game knows, by id.</summary>
    public sealed class QuestBook
    {
        readonly Dictionary<string, QuestDefinition> quests = new Dictionary<string, QuestDefinition>(StringComparer.Ordinal);

        public IEnumerable<QuestDefinition> All => quests.Values;
        public int Count => quests.Count;

        public QuestDefinition Add(QuestDefinition quest)
        {
            quests[quest.Id] = quest ?? throw new ArgumentNullException(nameof(quest));
            return quest;
        }

        public bool TryGet(string id, out QuestDefinition quest) => quests.TryGetValue(id ?? "", out quest!);

        public void Clear() => quests.Clear();
    }

    /// <summary>Where a player is in one task.</summary>
    public sealed class TaskProgress
    {
        internal TaskProgress(TaskDefinition definition) { Definition = definition; }

        public TaskDefinition Definition { get; }
        public TaskState State { get; internal set; }
        public int Count { get; internal set; }
        public bool IsDone => State == TaskState.Completed || State == TaskState.Failed;
    }

    /// <summary>Where a player is in one quest: its state, its tasks and whether it is shown in the tracker.</summary>
    public sealed class QuestProgress
    {
        internal QuestProgress(QuestDefinition definition)
        {
            Definition = definition;
            Tasks = new TaskProgress[definition.Tasks.Count];
            for (int i = 0; i < Tasks.Length; i++) Tasks[i] = new TaskProgress(definition.Tasks[i]);
        }

        public QuestDefinition Definition { get; }
        public QuestState State { get; internal set; }
        public TaskProgress[] Tasks { get; }
        public bool Tracked { get; internal set; }
        /// <summary>Increases each time the quest changes, so views can tell when to redraw.</summary>
        public int Version { get; internal set; }

        public TaskProgress? Task(string id)
        {
            foreach (var t in Tasks) if (t.Definition.Id == id) return t;
            return null;
        }
    }
}
