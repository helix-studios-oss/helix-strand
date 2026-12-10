using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Quests
{
    /// <summary>Node ids of the quest module (spec: modules/quest/spec/quest-v0.md).</summary>
    public static class QuestIds
    {
        public const string Start = "quest.quest.start@1";
        public const string Complete = "quest.quest.complete@1";
        public const string Fail = "quest.quest.fail@1";
        public const string Abandon = "quest.quest.abandon@1";
        public const string Reset = "quest.quest.reset@1";
        public const string Track = "quest.quest.track@1";
        public const string CompleteTask = "quest.task.complete@1";
        public const string FailTask = "quest.task.fail@1";
        public const string AddProgress = "quest.task.add-progress@1";
        public const string ToggleJournal = "quest.ui.toggle-journal@1";

        public const string QuestIs = "quest.quest.is@1";
        public const string TaskIs = "quest.task.is@1";
        public const string JournalIsOpen = "quest.ui.is-open@1";

        public const string State = "quest.quest.state@1";
        public const string Title = "quest.quest.title@1";
        public const string Progress = "quest.task.progress@1";
        public const string Required = "quest.task.required@1";

        public const string OnQuestChange = "quest.quest.on-change@1";
        public const string OnTaskChange = "quest.task.on-change@1";
        public const string OnTaskProgress = "quest.task.on-progress@1";

        /// <summary>Hint of quest id parameters: engines show a quest picker.</summary>
        public const string QuestHint = "quest";
        /// <summary>Hint of task id parameters: engines show the tasks of the quest in the sibling "quest" parameter.</summary>
        public const string TaskHint = "quest-task";
    }

    /// <summary>Adds the quest nodes to a catalog. Engines call it from their node provider.</summary>
    public static class QuestNodes
    {
        static readonly string[] QuestStates = { "inactive", "active", "completed", "failed", "abandoned" };
        static readonly string[] TaskStates = { "inactive", "active", "completed", "failed" };

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Instructions
            catalog.Add(NodeDescriptor.Instruction(QuestIds.Start, "Start quest", () => new QuestStep(QuestStep.Kind.Start), Quest())
                .WithDescription("Starts a quest and shows it in the tracker. Its tasks start with it, all together or the first one, as the quest says. Finishes with ok = false when the quest is already active, completed or failed; an abandoned quest starts over.")
                .WithIcon("scroll-text").WithSummary("Start the quest {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.Complete, "Complete quest", () => new QuestStep(QuestStep.Kind.Complete), Quest())
                .WithDescription("Completes an active quest, whatever its tasks say. Finishes with ok = false when the quest is not active.")
                .WithIcon("trophy").WithSummary("Complete the quest {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.Fail, "Fail quest", () => new QuestStep(QuestStep.Kind.Fail), Quest())
                .WithDescription("Fails an active quest. Finishes with ok = false when the quest is not active.")
                .WithIcon("circle-x").WithSummary("Fail the quest {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.Abandon, "Abandon quest", () => new QuestStep(QuestStep.Kind.Abandon), Quest())
                .WithDescription("Abandons an active quest, as when the player gives it up. It can be started again later.")
                .WithIcon("flag-off").WithSummary("Abandon the quest {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.Reset, "Reset quest", () => new QuestStep(QuestStep.Kind.Reset), Quest())
                .WithDescription("Makes a quest inactive again with no progress, as if it had never started.")
                .WithIcon("rotate-ccw").WithSummary("Reset the quest {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.Track, "Track quest", () => new QuestStep(QuestStep.Kind.Track), Quest(),
                    Enum("show", "show", "show", "hide").WithOptionLabel("show", "Show").WithOptionLabel("hide", "Hide"))
                .WithDescription("Shows a quest in the on-screen tracker, or hides it. Started quests are shown.")
                .WithIcon("pin").WithSummary("{show} {quest} in the tracker"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.CompleteTask, "Complete task", () => new QuestStep(QuestStep.Kind.CompleteTask), Quest(), Task())
                .WithDescription("Completes a task of an active quest. In an automatic quest, completing the last required task completes the quest. Finishes with ok = false when the quest is not active or the task is already done.")
                .WithIcon("square-check").WithSummary("Complete {task} of {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.FailTask, "Fail task", () => new QuestStep(QuestStep.Kind.FailTask), Quest(), Task())
                .WithDescription("Fails a task of an active quest. In an automatic quest, failing a required task fails the quest.")
                .WithIcon("square-x").WithSummary("Fail {task} of {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.AddProgress, "Add task progress", () => new QuestStep(QuestStep.Kind.AddProgress), Quest(), Task(),
                    Integer("amount", 1).WithDescription("How much to add. Negative takes progress back."))
                .WithDescription("Adds progress to an active task (\"collect 3 mushrooms\": add 1 per mushroom). Reaching the required amount completes the task. Finishes with ok = false when the task is not active.")
                .WithIcon("circle-plus").WithSummary("Add {amount} to {task} of {quest}"));
            catalog.Add(NodeDescriptor.Instruction(QuestIds.ToggleJournal, "Show or hide journal", () => new QuestStep(QuestStep.Kind.ToggleJournal),
                    Enum("mode", "toggle", "toggle", "open", "close").WithOptionLabel("toggle", "Show or hide").WithOptionLabel("open", "Open").WithOptionLabel("close", "Close"))
                .WithDescription("Opens or closes the quest journal, the window with every quest and its tasks. Bind it to a key.")
                .WithIcon("book-open").WithSummary("{mode} the quest journal"));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition(QuestIds.QuestIs, "Quest is", c => QuestNames.Of(Service(c).StateOf(QuestOf(c))) == c.Enum("state"),
                    Quest(), StateParam(QuestStates, "active"))
                .WithDescription("True when a quest is in a state: not started (inactive), active, completed, failed or abandoned.")
                .WithIcon("scroll-text").WithSummary("{quest} is {state}"));
            catalog.Add(NodeDescriptor.ForCondition(QuestIds.TaskIs, "Task is", c => QuestNames.Of(TaskOf(c).State) == c.Enum("state"),
                    Quest(), Task(), StateParam(TaskStates, "completed"))
                .WithDescription("True when a task of a quest is in a state: inactive, active, completed or failed.")
                .WithIcon("list-checks").WithSummary("{task} of {quest} is {state}"));
            catalog.Add(NodeDescriptor.ForCondition(QuestIds.JournalIsOpen, "Journal is open", c => Service(c).JournalOpen)
                .WithDescription("True while the quest journal is shown.")
                .WithIcon("book-open").WithSummary("The quest journal is open"));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal(QuestIds.State, "Quest state", ParamType.String, c => Value.FromText(QuestNames.Of(Service(c).StateOf(QuestOf(c)))), Quest())
                .WithDescription("The state of a quest: inactive, active, completed, failed or abandoned.")
                .WithIcon("scroll-text").WithSummary("state of {quest}"));
            catalog.Add(NodeDescriptor.ForSignal(QuestIds.Title, "Quest title", ParamType.String, c => Value.FromText(QuestOf(c).Title), Quest())
                .WithDescription("The title of a quest.")
                .WithIcon("type").WithSummary("title of {quest}"));
            catalog.Add(NodeDescriptor.ForSignal(QuestIds.Progress, "Task progress", ParamType.Number, c => Value.FromNumber(TaskOf(c).Count), Quest(), Task())
                .WithDescription("The progress of a task (2 of \"collect 3 mushrooms\").")
                .WithIcon("hash").WithSummary("progress of {task} of {quest}"));
            catalog.Add(NodeDescriptor.ForSignal(QuestIds.Required, "Task goal", ParamType.Number, c => Value.FromNumber(TaskOf(c).Definition.Required), Quest(), Task())
                .WithDescription("The progress that completes a task (3 for \"collect 3 mushrooms\").")
                .WithIcon("target").WithSummary("goal of {task} of {quest}"));

            // Triggers
            catalog.Add(NodeDescriptor.Trigger(QuestIds.OnQuestChange, "When a quest changes", TriggerQuest(),
                    TriggerState(QuestStates).WithOptionLabel("inactive", "is reset").WithOptionLabel("active", "starts").WithOptionLabel("completed", "is completed")
                        .WithOptionLabel("failed", "fails").WithOptionLabel("abandoned", "is abandoned"))
                .WithDescription("Fires when a quest starts, completes, fails, is abandoned or reset. Args: quest (id), title, state.")
                .WithIcon("scroll-text").WithSummary("When {quest} {state}"));
            catalog.Add(NodeDescriptor.Trigger(QuestIds.OnTaskChange, "When a task changes", TriggerQuest(), TriggerTask(),
                    TriggerState(TaskStates).WithOptionLabel("inactive", "is reset").WithOptionLabel("active", "starts").WithOptionLabel("completed", "is completed")
                        .WithOptionLabel("failed", "fails"))
                .WithDescription("Fires when a task starts, completes or fails. Args: quest, title, task, state, count, required.")
                .WithIcon("list-checks").WithSummary("When {task} of {quest} {state}"));
            catalog.Add(NodeDescriptor.Trigger(QuestIds.OnTaskProgress, "When a task makes progress", TriggerQuest(), TriggerTask())
                .WithDescription("Fires when the progress of a task changes. Args: quest, title, task, count, required.")
                .WithIcon("circle-plus").WithSummary("When {task} of {quest} makes progress"));
            return catalog;
        }

        static ParamDescriptor Quest() => String("quest", null).WithHint(QuestIds.QuestHint).WithDescription("The quest's id.");
        static ParamDescriptor Task() => String("task", null).WithHint(QuestIds.TaskHint).WithDescription("The task's id within the quest.");
        static ParamDescriptor TriggerQuest() => String("quest", "").WithHint(QuestIds.QuestHint).WithDescription("The quest's id. Empty means any quest.");
        static ParamDescriptor TriggerTask() => String("task", "").WithHint(QuestIds.TaskHint).WithDescription("The task's id. Empty means any task.");

        static ParamDescriptor StateParam(string[] states, string defaultState)
        {
            var p = Enum("state", defaultState, states);
            return p.WithOptionLabel("inactive", "not started");
        }

        static ParamDescriptor TriggerState(string[] states)
        {
            var all = new string[states.Length + 1];
            all[0] = "any";
            states.CopyTo(all, 1);
            return Enum("state", "any", all).WithOptionLabel("any", "changes");
        }

        internal static QuestService Service(NodeContext c) => QuestService.Of(c.Host);
        internal static QuestDefinition QuestOf(NodeContext c) => Service(c).RequireQuest(c.Text("quest"));

        internal static TaskProgress TaskOf(NodeContext c)
        {
            var service = Service(c);
            var quest = QuestOf(c);
            var task = service.RequireTask(quest, c.Text("task"));
            return service.Progress(quest).Task(task.Id)!;
        }
    }

    sealed class QuestStep : Instruction
    {
        public enum Kind { Start, Complete, Fail, Abandon, Reset, Track, CompleteTask, FailTask, AddProgress, ToggleJournal }

        readonly Kind kind;

        public QuestStep(Kind kind) { this.kind = kind; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = QuestNodes.Service(ctx);
            if (kind == Kind.ToggleJournal)
            {
                string mode = ctx.Enum("mode");
                if (mode == "open" || (mode == "toggle" && !service.JournalOpen)) service.OpenJournal();
                else service.CloseJournal();
                return Step.Next;
            }
            var quest = QuestNodes.QuestOf(ctx);
            bool ok;
            switch (kind)
            {
                case Kind.Start: ok = service.Start(quest); break;
                case Kind.Complete: ok = service.Complete(quest); break;
                case Kind.Fail: ok = service.Fail(quest); break;
                case Kind.Abandon: ok = service.Abandon(quest); break;
                case Kind.Reset: service.Reset(quest); ok = true; break;
                case Kind.Track: service.Track(quest, ctx.Enum("show") == "show"); ok = true; break;
                case Kind.CompleteTask: ok = service.CompleteTask(quest, service.RequireTask(quest, ctx.Text("task"))); break;
                case Kind.FailTask: ok = service.FailTask(quest, service.RequireTask(quest, ctx.Text("task"))); break;
                default:
                    long amount = ctx.Integer("amount");
                    ok = service.AddProgress(quest, service.RequireTask(quest, ctx.Text("task")), (int)System.Math.Max(int.MinValue, System.Math.Min(int.MaxValue, amount)));
                    break;
            }
            return ok ? Step.Next : Step.Fail;
        }
    }
}
