using System;
using System.Collections.Generic;

namespace Strand.Modules.Quests
{
    public enum QuestState { Inactive, Active, Completed, Failed, Abandoned }

    public enum TaskState { Inactive, Active, Completed, Failed }

    /// <summary>How the tasks of a quest become active.</summary>
    public enum TaskOrder
    {
        /// <summary>All tasks start with the quest.</summary>
        Together,
        /// <summary>One task at a time: the next starts when the one before it is completed.</summary>
        InOrder,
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

        public QuestDefinition WithTask(string id, string title, int required = 1, bool optional = false)
        {
            Tasks.Add(new TaskDefinition(id, title) { Required = Math.Max(1, required), Optional = optional });
            return this;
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
