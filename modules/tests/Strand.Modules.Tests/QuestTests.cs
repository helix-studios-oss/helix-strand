using System.Linq;
using Strand.Json;
using Strand.Modules.Quests;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class QuestTests
{
    readonly TestWorld world = new(QuestNodes.AddTo);
    QuestService Quests => QuestService.Of(world.Host);
    readonly QuestDefinition bridge;
    readonly QuestDefinition trail;

    public QuestTests()
    {
        bridge = Quests.Book.Add(new QuestDefinition("bridge", "Open the bridge")
            .WithTask("talk", "Talk to the guard")
            .WithTask("mushrooms", "Collect 3 mushrooms", required: 3)
            .WithTask("flower", "Find a blue flower", optional: true));
        trail = Quests.Book.Add(new QuestDefinition("trail", "Follow the trail") { Order = TaskOrder.InOrder }
            .WithTask("a", "First mark")
            .WithTask("b", "Second mark"));
    }

    static string Step(string id, string quest, string extra = "") =>
        "{\"type\":\"" + id + "\",\"params\":{\"quest\":\"" + quest + "\"" + extra + "}}";

    static string Task(string task) => ",\"task\":\"" + task + "\"";

    [Fact]
    public void TasksStartTogetherAndTheQuestCompletesWhenRequiredTasksAreDone()
    {
        Assert.True(Quests.Start(bridge));
        var p = Quests.Progress(bridge);
        Assert.All(p.Tasks, t => Assert.Equal(TaskState.Active, t.State));
        Assert.True(p.Tracked);
        Assert.False(Quests.Start(bridge)); // already active

        Quests.CompleteTask(bridge, bridge.Task("talk")!);
        Quests.AddProgress(bridge, bridge.Task("mushrooms")!, 2);
        Assert.Equal(QuestState.Active, p.State);
        Quests.AddProgress(bridge, bridge.Task("mushrooms")!, 5); // clamps at 3 and completes
        Assert.Equal(3, p.Task("mushrooms")!.Count);
        Assert.Equal(QuestState.Completed, p.State); // the optional flower is not needed
        Assert.Equal(TaskState.Inactive, p.Task("flower")!.State); // left unfinished
    }

    [Fact]
    public void InOrderTasksStartOneAfterTheOther()
    {
        Quests.Start(trail);
        var p = Quests.Progress(trail);
        Assert.Equal(new[] { TaskState.Active, TaskState.Inactive }, p.Tasks.Select(t => t.State));
        Assert.False(Quests.AddProgress(trail, trail.Task("b")!, 1)); // not active yet
        Quests.CompleteTask(trail, trail.Task("a")!);
        Assert.Equal(new[] { TaskState.Completed, TaskState.Active }, p.Tasks.Select(t => t.State));
        Quests.CompleteTask(trail, trail.Task("b")!);
        Assert.Equal(QuestState.Completed, p.State);
    }

    [Fact]
    public void FailingARequiredTaskFailsAnAutomaticQuest()
    {
        Quests.Start(bridge);
        Quests.FailTask(bridge, bridge.Task("flower")!); // optional: the quest goes on
        Assert.Equal(QuestState.Active, Quests.StateOf(bridge));
        Quests.FailTask(bridge, bridge.Task("talk")!);
        Assert.Equal(QuestState.Failed, Quests.StateOf(bridge));
        Assert.False(Quests.Start(bridge)); // failed quests do not start again…
        Quests.Reset(bridge); // …unless reset
        Assert.True(Quests.Start(bridge));
        Assert.Equal(0, Quests.Progress(bridge).Task("mushrooms")!.Count);
    }

    [Fact]
    public void InstructionsReportOkAndTriggersFilterByQuestTaskAndState()
    {
        world.On("Log", QuestIds.OnQuestChange, """{"quest":"bridge","state":"completed"}""", LogNode("bridge done"));
        world.On("Log", QuestIds.OnQuestChange, """{"quest":"","state":"active"}""",
            LogSignal("""{"signal":"core.text.concat@1","params":{"parts":["started ",{"signal":"core.args.param@1","params":{"name":"title"}}]}}"""));
        world.On("Log", QuestIds.OnTaskProgress, """{"quest":"bridge","task":"mushrooms"}""",
            LogSignal("""{"signal":"core.text.concat@1","params":{"parts":[{"signal":"core.args.param@1","params":{"name":"count"}},"/",{"signal":"core.args.param@1","params":{"name":"required"}}]}}"""));
        world.On("Log", QuestIds.OnTaskChange, """{"quest":"","task":"","state":"completed"}""",
            LogSignal("""{"signal":"core.text.concat@1","params":{"parts":["done ",{"signal":"core.args.param@1","params":{"name":"task"}}]}}"""));
        world.OnCommand("Guard", "talk",
            Step(QuestIds.Start, "bridge") + "," + Step(QuestIds.CompleteTask, "bridge", Task("talk")) + "," +
            Step(QuestIds.Start, "bridge") + "," + """{"type":"core.control.else@1","params":{"then":[""" + LogNode("already started") + "]}}");
        world.OnCommand("Hero", "pick", Step(QuestIds.AddProgress, "bridge", Task("mushrooms")));

        world.Send("talk");
        world.Send("pick");
        world.Send("pick");
        world.Send("pick");
        world.Send("pick"); // the task is done: ok = false, nothing happens
        Assert.Equal(new[] { "started Open the bridge", "done talk", "already started", "1/3", "2/3", "3/3", "done mushrooms", "bridge done" }, world.Log);
        Assert.Empty(world.Errors);
    }

    [Fact]
    public void ConditionsAndSignalsReadTheState()
    {
        world.OnCommand("Hero", "check",
            """{"type":"core.control.if@1","params":{"conditions":[{"type":"quest.quest.is@1","params":{"quest":"bridge","state":"inactive"}}],"then":[""" + LogNode("not started") + "]}}," +
            """{"type":"core.control.if@1","params":{"conditions":[{"type":"quest.task.is@1","params":{"quest":"bridge","task":"talk","state":"completed"}}],"then":[""" + LogNode("talked") + "]}}," +
            LogSignal("""{"signal":"quest.quest.state@1","params":{"quest":"bridge"}}""") + "," +
            LogSignal("""{"signal":"quest.task.progress@1","params":{"quest":"bridge","task":"mushrooms"}}""") + "," +
            LogSignal("""{"signal":"quest.task.required@1","params":{"quest":"bridge","task":"mushrooms"}}"""));
        world.Send("check");
        Quests.Start(bridge);
        Quests.CompleteTask(bridge, bridge.Task("talk")!);
        Quests.AddProgress(bridge, bridge.Task("mushrooms")!, 1);
        world.Send("check");
        Assert.Equal(new[] { "not started", "inactive", "0", "3", "talked", "active", "1", "3" }, world.Log);
    }

    [Fact]
    public void UnknownQuestsAndTasksAreClearErrors()
    {
        world.OnCommand("Hero", "a", Step(QuestIds.Start, "dragon"));
        world.OnCommand("Hero", "b", Step(QuestIds.CompleteTask, "bridge", Task("dance")));
        world.Send("a");
        world.Send("b");
        Assert.Equal(new[] { "There is no quest with the id 'dragon'", "The quest 'Open the bridge' has no task with the id 'dance'" }, world.Errors);
    }

    [Fact]
    public void ProgressIsSavedAndReadBackWithoutTriggers()
    {
        Quests.Start(bridge);
        Quests.AddProgress(bridge, bridge.Task("mushrooms")!, 2);
        Quests.Track(bridge, false);
        string json = Quests.Write().ToString();
        Assert.Equal("""{"bridge":{"state":"active","tracked":false,"tasks":{"talk":{"state":"active","count":0},"mushrooms":{"state":"active","count":2},"flower":{"state":"active","count":0}}}}""", json);

        world.On("Log", QuestIds.OnQuestChange, """{"quest":"","state":"any"}""", LogNode("changed"));
        Quests.Reset(bridge);
        world.Log.Clear();
        var unknown = Quests.Read(JsonValue.Parse(json.Replace("}}}}", "}}},\"ghost\":{\"state\":\"active\"}}")));
        Assert.Equal(new[] { "ghost" }, unknown);
        Assert.Empty(world.Log);
        Assert.Equal(2, Quests.Progress(bridge).Task("mushrooms")!.Count);
        Assert.Equal(QuestState.Active, Quests.StateOf(bridge));
        Assert.Single(Quests.Started);
    }

    sealed class FakeJournal : IQuestView
    {
        public int Opened, Closed;
        public void OpenJournal() => Opened++;
        public void CloseJournal() => Closed++;
    }

    [Fact]
    public void JournalToggles()
    {
        var view = new FakeJournal();
        Quests.View = view;
        world.OnCommand("Hero", "j", """{"type":"quest.ui.toggle-journal@1","params":{}}""");
        world.Send("j");
        Assert.True(Quests.JournalOpen);
        world.Send("j");
        Assert.False(Quests.JournalOpen);
        Assert.Equal((1, 1), (view.Opened, view.Closed));
    }
}
