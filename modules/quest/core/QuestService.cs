using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Quests
{
    /// <summary>The engine's quest journal window. The tracker needs no interface: it listens to <see cref="QuestService.Changed"/>.</summary>
    public interface IQuestView
    {
        void OpenJournal();
        void CloseJournal();
    }

    /// <summary>
    /// The quests of one Host: known quests, the player's progress in each, and the operations the
    /// nodes use. Every change goes through here so Triggers fire and views refresh. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class QuestService
    {
        readonly Host host;
        readonly Dictionary<string, QuestProgress> progress = new Dictionary<string, QuestProgress>(StringComparer.Ordinal);
        readonly List<QuestProgress> order = new List<QuestProgress>();

        QuestService(Host host) { this.host = host; }

        public static QuestService Of(Host host) => host.Service(h => new QuestService(h));

        public Host Host => host;
        public QuestBook Book { get; } = new QuestBook();

        /// <summary>Asked for an id the book does not have (an engine can load it then). May return null.</summary>
        public Func<string, QuestDefinition?>? FindMissing { get; set; }

        /// <summary>When true, unknown quest and task ids make plain ones instead of errors (simulators, tests).</summary>
        public bool CreateUnknown { get; set; }

        public IQuestView? View { get; set; }
        public bool JournalOpen { get; private set; }

        /// <summary>Raised after a quest changes, for views.</summary>
        public event Action<QuestProgress>? Changed;

        /// <summary>Quests the player has seen (started at least once), in the order they were first started.</summary>
        public IReadOnlyList<QuestProgress> Started => order;

        // ---- lookups

        public bool TryGetQuest(string id, out QuestDefinition quest)
        {
            if (Book.TryGet(id, out quest)) return true;
            var found = FindMissing?.Invoke(id);
            if (found == null && CreateUnknown && !string.IsNullOrEmpty(id)) found = new QuestDefinition(id, id);
            if (found == null) return false;
            quest = Book.Add(found);
            return true;
        }

        public QuestDefinition RequireQuest(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new StrandException(ErrorCodes.InvalidValue, "No quest was chosen");
            if (TryGetQuest(id, out var quest)) return quest;
            throw new StrandException(ErrorCodes.InvalidValue, $"There is no quest with the id '{id}'");
        }

        public TaskDefinition RequireTask(QuestDefinition quest, string id)
        {
            if (string.IsNullOrEmpty(id)) throw new StrandException(ErrorCodes.InvalidValue, $"No task of '{quest.Title}' was chosen");
            var task = quest.Task(id);
            if (task != null) return task;
            if (CreateUnknown && !progress.ContainsKey(quest.Id))
            {
                quest.WithTask(id, id);
                return quest.Tasks[quest.Tasks.Count - 1];
            }
            throw new StrandException(ErrorCodes.InvalidValue, $"The quest '{quest.Title}' has no task with the id '{id}'");
        }

        /// <summary>The player's progress in a quest (inactive until started).</summary>
        public QuestProgress Progress(QuestDefinition quest)
        {
            if (!progress.TryGetValue(quest.Id, out var p))
            {
                p = new QuestProgress(quest);
                progress[quest.Id] = p;
            }
            return p;
        }

        public QuestState StateOf(QuestDefinition quest) => progress.TryGetValue(quest.Id, out var p) ? p.State : QuestState.Inactive;

        // ---- quest changes

        /// <summary>Starts a quest that is not active, completed or failed (an abandoned one starts over). Returns false otherwise.</summary>
        public bool Start(QuestDefinition quest)
        {
            var p = Progress(quest);
            if (p.State == QuestState.Active || p.State == QuestState.Completed || p.State == QuestState.Failed) return false;
            foreach (var t in p.Tasks) { t.State = TaskState.Inactive; t.Count = 0; }
            if (!order.Contains(p)) order.Add(p);
            p.Tracked = true;
            SetState(p, QuestState.Active);
            ActivateTasks(p);
            Settle(p);
            return true;
        }

        public bool Complete(QuestDefinition quest) => Finish(quest, QuestState.Completed);

        public bool Fail(QuestDefinition quest) => Finish(quest, QuestState.Failed);

        public bool Abandon(QuestDefinition quest) => Finish(quest, QuestState.Abandoned);

        bool Finish(QuestDefinition quest, QuestState state)
        {
            var p = Progress(quest);
            if (p.State != QuestState.Active) return false;
            if (state != QuestState.Completed) p.Tracked = false;
            SetState(p, state);
            return true;
        }

        /// <summary>Makes a quest inactive again, with no progress, as if it had never started.</summary>
        public void Reset(QuestDefinition quest)
        {
            var p = Progress(quest);
            p.Tracked = false;
            foreach (var t in p.Tasks) { t.State = TaskState.Inactive; t.Count = 0; }
            order.Remove(p);
            if (p.State != QuestState.Inactive) SetState(p, QuestState.Inactive);
            else Touch(p);
        }

        public void Track(QuestDefinition quest, bool tracked)
        {
            var p = Progress(quest);
            if (p.Tracked == tracked) return;
            p.Tracked = tracked;
            Touch(p);
        }

        // ---- task changes

        /// <summary>Completes a task of an active quest. Returns false when the quest is not active or the task is already done.</summary>
        public bool CompleteTask(QuestDefinition quest, TaskDefinition task)
        {
            var p = Progress(quest);
            var t = p.Task(task.Id)!;
            if (p.State != QuestState.Active || t.IsDone) return false;
            t.Count = task.Required;
            SetTaskState(p, t, TaskState.Completed);
            Settle(p);
            return true;
        }

        /// <summary>Fails a task of an active quest. In an automatic quest, failing a required task fails the quest.</summary>
        public bool FailTask(QuestDefinition quest, TaskDefinition task)
        {
            var p = Progress(quest);
            var t = p.Task(task.Id)!;
            if (p.State != QuestState.Active || t.IsDone) return false;
            SetTaskState(p, t, TaskState.Failed);
            if (quest.Automatic && !task.Optional && p.State == QuestState.Active) SetState(p, QuestState.Failed);
            else Settle(p);
            return true;
        }

        /// <summary>
        /// Adds progress to an active task (a negative amount takes it back, never below 0). Reaching the
        /// required amount completes the task. Returns false when the task is not active.
        /// </summary>
        public bool AddProgress(QuestDefinition quest, TaskDefinition task, int amount)
        {
            var p = Progress(quest);
            var t = p.Task(task.Id)!;
            if (p.State != QuestState.Active || t.State != TaskState.Active) return false;
            int count = (int)Math.Max(0, Math.Min(task.Required, (long)t.Count + amount));
            if (count == t.Count) return true;
            t.Count = count;
            Touch(p);
            Fire(QuestIds.OnTaskProgress, p, t, null);
            if (t.Count >= task.Required && t.State == TaskState.Active && p.State == QuestState.Active)
            {
                SetTaskState(p, t, TaskState.Completed);
                Settle(p);
            }
            return true;
        }

        void ActivateTasks(QuestProgress p)
        {
            foreach (var t in p.Tasks)
            {
                if (t.State != TaskState.Inactive) continue;
                SetTaskState(p, t, TaskState.Active);
                if (p.Definition.Order == TaskOrder.InOrder) break;
            }
        }

        /// <summary>After a task finishes: starts the next one (in order) and completes an automatic quest that is done.</summary>
        void Settle(QuestProgress p)
        {
            if (p.State != QuestState.Active) return;
            if (p.Definition.Order == TaskOrder.InOrder)
            {
                bool anyActive = false;
                foreach (var t in p.Tasks) if (t.State == TaskState.Active) anyActive = true;
                if (!anyActive) ActivateTasks(p);
            }
            if (!p.Definition.Automatic || p.Tasks.Length == 0 || p.State != QuestState.Active) return;
            foreach (var t in p.Tasks)
                if (!t.Definition.Optional && t.State != TaskState.Completed) return;
            SetState(p, QuestState.Completed);
        }

        void SetState(QuestProgress p, QuestState state)
        {
            p.State = state;
            if (state != QuestState.Active)
                foreach (var t in p.Tasks)
                    if (t.State == TaskState.Active) t.State = TaskState.Inactive; // left unfinished
            Touch(p);
            Fire(QuestIds.OnQuestChange, p, null, QuestNames.Of(state));
        }

        void SetTaskState(QuestProgress p, TaskProgress t, TaskState state)
        {
            t.State = state;
            Touch(p);
            Fire(QuestIds.OnTaskChange, p, t, QuestNames.Of(state));
        }

        void Touch(QuestProgress p)
        {
            p.Version++;
            Changed?.Invoke(p);
        }

        void Fire(string trigger, QuestProgress p, TaskProgress? t, string? state)
        {
            var parameters = new Dictionary<string, Value>
            {
                ["quest"] = Value.FromText(p.Definition.Id),
                ["title"] = Value.FromText(p.Definition.Title),
                ["state"] = Value.FromText(state ?? QuestNames.Of(t != null ? t.State : TaskState.Active)),
            };
            if (t != null)
            {
                parameters["task"] = Value.FromText(t.Definition.Id);
                parameters["count"] = Value.FromNumber(t.Count);
                parameters["required"] = Value.FromNumber(t.Definition.Required);
            }
            host.FireAll(trigger, (ev, node) => Matches(node, "quest", p.Definition.Id) && (t == null || Matches(node, "task", t.Definition.Id)) &&
                                                (state == null || Matches(node, "state", state, "any")),
                _ => new RunArgs(null, null, parameters));
        }

        static bool Matches(CompiledNode trigger, string param, string value, string any = "")
        {
            if (!trigger.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text) return false;
            return v.AsText == any || v.AsText == value;
        }

        // ---- journal

        public void OpenJournal()
        {
            JournalOpen = true;
            View?.OpenJournal();
        }

        public void CloseJournal()
        {
            if (!JournalOpen) return;
            JournalOpen = false;
            View?.CloseJournal();
        }

        /// <summary>For views: call when the player closes the journal themselves.</summary>
        public void NotifyJournalClosed() => JournalOpen = false;

        // ---- saving (strand.save "quests" part, spec §6)

        /// <summary>
        /// Every started quest: <c>{"find-key": {"state": "active", "tracked": true, "tasks": {"talk": {"state": "completed", "count": 1}}}}</c>.
        /// </summary>
        public JsonValue Write()
        {
            var quests = new List<KeyValuePair<string, JsonValue>>();
            foreach (var p in order)
            {
                var tasks = new List<KeyValuePair<string, JsonValue>>();
                foreach (var t in p.Tasks)
                    tasks.Add(P(t.Definition.Id, JsonValue.FromObject(new[]
                    {
                        P("state", JsonValue.FromString(QuestNames.Of(t.State))),
                        P("count", JsonValue.FromNumber(t.Count)),
                    })));
                quests.Add(P(p.Definition.Id, JsonValue.FromObject(new[]
                {
                    P("state", JsonValue.FromString(QuestNames.Of(p.State))),
                    P("tracked", JsonValue.FromBool(p.Tracked)),
                    P("tasks", JsonValue.FromObject(tasks)),
                })));
            }
            return JsonValue.FromObject(quests);
        }

        /// <summary>Replaces all progress with saved progress, without firing Triggers (views refresh). Returns unknown quest ids.</summary>
        public List<string> Read(JsonValue saved)
        {
            var unknown = new List<string>();
            foreach (var p in progress.Values)
            {
                p.State = QuestState.Inactive;
                p.Tracked = false;
                foreach (var t in p.Tasks) { t.State = TaskState.Inactive; t.Count = 0; }
            }
            order.Clear();
            foreach (var entry in saved.Properties)
            {
                if (!TryGetQuest(entry.Key, out var quest)) { unknown.Add(entry.Key); continue; }
                var p = Progress(quest);
                if (QuestNames.TryParse(entry.Value.GetString("state") ?? "", out QuestState state)) p.State = state;
                p.Tracked = entry.Value.GetBool("tracked", false);
                if (entry.Value.TryGet("tasks", out var tasks))
                    foreach (var te in tasks.Properties)
                    {
                        var t = p.Task(te.Key);
                        if (t == null) continue;
                        if (QuestNames.TryParse(te.Value.GetString("state") ?? "", out TaskState ts)) t.State = ts;
                        if (te.Value.TryGet("count", out var c) && c.Kind == JsonKind.Number)
                            t.Count = (int)Math.Max(0, Math.Min(t.Definition.Required, c.AsNumber));
                    }
                order.Add(p);
            }
            foreach (var p in progress.Values) Touch(p);
            return unknown;
        }

        static KeyValuePair<string, JsonValue> P(string k, JsonValue v) => new KeyValuePair<string, JsonValue>(k, v);
    }
}
