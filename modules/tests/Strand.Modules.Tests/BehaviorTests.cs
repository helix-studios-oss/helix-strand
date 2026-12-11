using System.Linq;
using Strand.Modules.Behavior;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class BehaviorTests
{
    readonly TestWorld w = new(BehaviorNodes.AddTo);
    BehaviorService Service => BehaviorService.Of(w.Host);
    SimpleWorld World => (SimpleWorld)Service.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string SetState(string state, string agent = "null") => Node(BehaviorIds.SetState, "{\"agent\":" + agent + ",\"state\":\"" + state + "\"}");
    static string Obj(string name) => "{\"object\":\"" + name + "\"}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";
    static string Wait(double seconds) => Node("core.control.wait-seconds@1", "{\"seconds\":" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}");
    static string If(string condition, string then) => Node("core.control.if@1", "{\"conditions\":[" + condition + "],\"then\":[" + then + "]}");

    [Fact]
    public void StatesFireTheirTriggersInOrder()
    {
        w.On("Guard", BehaviorIds.OnExit, "{\"state\":\"\"}",
            LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"exit \"," + Arg("state") + ",\" to \"," + Arg("next") + "]}}"));
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"\"}",
            LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"enter \"," + Arg("state") + ",\" from \"," + Arg("previous") + "]}}"));
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"chase\"}", LogNode("chasing"));
        w.On("Other", BehaviorIds.OnEnter, "{\"state\":\"\"}", LogNode("wrong agent"));
        w.OnCommand("Guard", "patrol", SetState("patrol"));
        w.OnCommand("Guard", "chase", SetState("chase"));

        w.Send("patrol");
        w.Send("chase");

        Assert.Equal(new[] { "enter patrol from ", "exit patrol to chase", "enter chase from patrol", "chasing" }, w.Log);
        Assert.Equal("chase", Service.Agent("Guard").State);
        Assert.Equal("patrol", Service.Agent("Guard").Previous);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void LeavingAStateStopsItsRuns()
    {
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"patrol\"}", LogNode("patrol 1") + "," + Wait(1) + "," + LogNode("patrol 2"));
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"alert\"}", LogNode("alert") + "," + Wait(1) + "," + LogNode("alert done"));
        w.OnCommand("Guard", "start", SetState("patrol"));
        w.OnCommand("Guard", "alert", SetState("alert"));

        w.Send("start");
        w.Tick(3);
        w.Send("alert");
        w.Tick(20);

        Assert.Equal(new[] { "patrol 1", "alert", "alert done" }, w.Log);
    }

    [Fact]
    public void AStateCanEndItselfAndTheRestOfItsRunDoesNotRun()
    {
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"patrol\"}", SetState("search") + "," + LogNode("after"));
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"search\"}", LogNode("searching"));
        w.OnCommand("Guard", "start", SetState("patrol"));

        w.Send("start");

        Assert.Equal(new[] { "searching" }, w.Log);
        Assert.Equal("search", Service.Agent("Guard").State);
    }

    [Fact]
    public void WhileInStateRepeatsUntilTheStateEnds()
    {
        w.On("Guard", BehaviorIds.WhileIn, "{\"state\":\"patrol\"}", LogNode("tick"));
        w.On("Guard", BehaviorIds.WhileIn, "{\"state\":\"patrol\",\"every\":0.5}", LogNode("half"));
        w.OnCommand("Guard", "start", SetState("patrol"));
        w.OnCommand("Guard", "rest", SetState("rest"));

        w.Send("start");
        w.Tick(10);
        w.Send("rest");
        w.Tick(10);

        Assert.Equal(10, w.Log.Count(l => l == "tick"));
        Assert.Equal(2, w.Log.Count(l => l == "half"));
    }

    [Fact]
    public void ChangingToTheSameStateFailsUnlessRestarted()
    {
        w.OnCommand("Guard", "again", SetState("patrol") + "," + SetState("patrol") + "," +
            Node(BehaviorIds.SetState, "{\"state\":\"patrol\",\"again\":true}"));
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"patrol\"}", LogNode("enter"));
        w.OnCommand("Guard", "back", SetState("chase") + "," + Node(BehaviorIds.Back));

        w.Send("again");
        Assert.Equal(new[] { "enter", "enter" }, w.Log);
        w.Send("back");
        Assert.Equal("patrol", Service.Agent("Guard").State);
    }

    [Fact]
    public void AStartStateIsEnteredOnTheFirstTick()
    {
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"patrol\"}", LogNode("patrolling"));
        Service.Agent("Guard").StartState = "patrol";
        Assert.Empty(w.Log);
        w.Tick();
        Assert.Equal(new[] { "patrolling" }, w.Log);
    }

    [Fact]
    public void EndlessStateLoopsAreAnError()
    {
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"a\"}", SetState("b"));
        w.On("Guard", BehaviorIds.OnEnter, "{\"state\":\"b\"}", SetState("a"));
        w.OnCommand("Guard", "start", SetState("a"));
        w.Send("start");
        Assert.NotEmpty(w.Errors);
    }

    [Fact]
    public void SightNeedsRangeAngleAndAClearView()
    {
        World["Guard"].Position = new Point3(0, 0, 0);
        World["Guard"].Forward = Point3.Forward;
        World["Player"].Tag = "Player";
        bool wall = false;
        World.LineOfSight = (viewer, target) => !wall;

        World["Player"].Position = new Point3(0, 0, 10);
        Assert.True(Service.CanSee("Guard", "Player"));
        World["Player"].Position = new Point3(0, 0, 20);
        Assert.False(Service.CanSee("Guard", "Player"));
        Assert.True(Service.CanSee("Guard", "Player", range: 25));
        World["Player"].Position = new Point3(0, 0, -5);
        Assert.False(Service.CanSee("Guard", "Player"));
        Assert.True(Service.CanSee("Guard", "Player", angle: 360));
        World["Player"].Position = new Point3(5, 0, 5); // 45° to the right
        Assert.True(Service.CanSee("Guard", "Player"));
        Assert.False(Service.CanSee("Guard", "Player", angle: 80));
        wall = true;
        Assert.False(Service.CanSee("Guard", "Player"));
        Assert.Equal(new Point3(5, 0, 5), Service.LastSeen("Guard", "Player"));
    }

    [Fact]
    public void SightTriggersFireWhenTheViewChanges()
    {
        World["Guard"].Position = new Point3(0, 0, 0);
        World["Player"].Tag = "Player";
        World["Player"].Position = new Point3(0, 0, 30);
        w.On("Guard", BehaviorIds.OnSee, "{\"tag\":\"Player\"}", LogNode("seen"));
        w.On("Guard", BehaviorIds.OnLoseSight, "{\"tag\":\"Player\"}", LogSignal(Arg("position")));

        w.Tick(3);
        Assert.Empty(w.Log);
        World["Player"].Position = new Point3(0, 0, 8);
        w.Tick(3);
        Assert.Equal(new[] { "seen" }, w.Log);
        World["Player"].Position = new Point3(0, 0, -8);
        w.Tick(3);
        Assert.Equal(2, w.Log.Count);
        Assert.Contains("8", w.Log[1]);
    }

    [Fact]
    public void NoisesAreHeardWithinTheirRadius()
    {
        World["Guard"].Position = new Point3(0, 0, 0);
        World["Cook"].Position = new Point3(30, 0, 0);
        World["Player"].Position = new Point3(5, 0, 0);
        w.On("Guard", BehaviorIds.OnHear, "{\"kind\":\"\"}", LogNode("guard heard"));
        w.On("Guard", BehaviorIds.OnHear, "{\"kind\":\"bell\"}", LogNode("guard heard a bell"));
        w.On("Cook", BehaviorIds.OnHear, "{\"kind\":\"\"}", LogNode("cook heard"));
        w.On("Player", BehaviorIds.OnHear, "{\"kind\":\"\"}", LogNode("player heard"));
        w.OnCommand("Player", "whistle", Node(BehaviorIds.MakeNoise, "{\"at\":null,\"radius\":10,\"kind\":\"whistle\"}") + "," + LogNode("made"));

        w.Send("whistle");

        Assert.Equal(new[] { "guard heard", "made" }, w.Log);
        Assert.Equal(new Point3(5, 0, 0), Service.Agent("Guard").LastHeard);
        Assert.Equal("whistle", Service.Agent("Guard").LastHeardKind);
        Assert.Null(Service.Agent("Cook").LastHeard);
    }

    [Fact]
    public void MoveToWalksToAPointAndFollowsAnObject()
    {
        w.OnCommand("Guard", "go", Node(BehaviorIds.MoveToPosition, "{\"position\":[10,0,0],\"speed\":5,\"stop\":0}") + "," + LogNode("there"));
        w.Send("go");
        Assert.True(Service.IsMoving("Guard"));
        w.Tick(19);
        Assert.Empty(w.Log);
        w.Tick(2);
        Assert.Equal(new[] { "there" }, w.Log);
        Assert.Equal(10, World["Guard"].Position.X, 3);
        Assert.False(Service.IsMoving("Guard"));

        World["Player"].Position = new Point3(10, 0, 10);
        w.OnCommand("Guard", "chase", Node(BehaviorIds.MoveTo, "{\"target\":" + Obj("Player") + ",\"speed\":5,\"stop\":1}") + "," + LogNode("caught"));
        w.Send("chase");
        w.Tick(10);
        World["Player"].Position = new Point3(20, 0, 10);
        w.Tick(30);
        Assert.Equal(new[] { "there", "caught" }, w.Log);
        Assert.Equal(1, Point3.FlatDistance(World["Guard"].Position, World["Player"].Position), 3);
    }

    [Fact]
    public void ANewMovementOrStopEndsTheOldOne()
    {
        w.OnCommand("Guard", "go", Node(BehaviorIds.First, "{\"options\":[" + Node(BehaviorIds.MoveToPosition, "{\"position\":[100,0,0]}") + "," + LogNode("failed") + "]}"));
        w.OnCommand("Guard", "stop", Node(BehaviorIds.Stop));
        w.Send("go");
        w.Tick(5);
        w.Send("stop");
        w.Tick(2);
        Assert.False(Service.IsMoving("Guard"));
        Assert.Contains("failed", w.Log);
    }

    [Fact]
    public void AnAgentThatCannotMoveGivesUp()
    {
        w.OnCommand("Guard", "go", Node(BehaviorIds.First, "{\"options\":[" +
            Node(BehaviorIds.MoveToPosition, "{\"position\":[10,0,0],\"speed\":0}") + "," + LogNode("gave up") + "]}"));
        w.Send("go");
        w.Tick(15);
        Assert.Empty(w.Log);
        w.Tick(10);
        Assert.Equal(new[] { "gave up" }, w.Log);
    }

    [Fact]
    public void PatrolVisitsTheStopsInOrder()
    {
        World["Route"].Stops = new() { new Point3(0, 0, 0), new Point3(4, 0, 0), new Point3(4, 0, 4) };
        World["Guard"].Position = new Point3(3.9, 0, 0);
        w.OnCommand("Guard", "patrol", Node(BehaviorIds.Patrol, "{\"route\":" + Obj("Route") + ",\"speed\":10,\"wait\":0,\"mode\":\"once\"}") + "," + LogNode("done"));
        w.Send("patrol");
        w.Tick(20);
        Assert.Equal(new[] { "done" }, w.Log);
        Assert.InRange(World["Guard"].Position.Z, 3.69, 4.01);

        World["Guard"].Position = new Point3(0, 0, 0);
        int visits = 0;
        w.OnCommand("Guard", "loop", Node(BehaviorIds.Patrol, "{\"route\":" + Obj("Route") + ",\"speed\":10,\"wait\":0.5}"));
        w.Send("loop");
        bool atStart = true;
        for (int i = 0; i < 200; i++)
        {
            w.Tick();
            bool near = Point3.FlatDistance(World["Guard"].Position, Point3.Zero) < 0.5;
            if (near && !atStart) visits++;
            atStart = near;
        }
        Assert.True(visits >= 3, $"returned to the first stop {visits} times");
        Assert.True(Service.IsMoving("Guard"));
    }

    [Fact]
    public void FleeAndWander()
    {
        World["Hen"].Position = new Point3(1, 0, 0);
        World["Fox"].Position = new Point3(0, 0, 0);
        w.OnCommand("Hen", "flee", Node(BehaviorIds.Flee, "{\"threat\":" + Obj("Fox") + ",\"speed\":5,\"distance\":6}") + "," + LogNode("safe"));
        w.Send("flee");
        w.Tick(20);
        Assert.Equal(new[] { "safe" }, w.Log);
        Assert.InRange(World["Hen"].Position.X, 5.9, 7);

        var home = World["Hen"].Position;
        w.OnCommand("Hen", "wander", Node(BehaviorIds.Wander, "{\"radius\":3,\"speed\":3,\"wait\":0.2,\"seconds\":10}") + "," + LogNode("rested"));
        w.Send("wander");
        double farthest = 0;
        for (int i = 0; i < 99; i++)
        {
            w.Tick();
            farthest = System.Math.Max(farthest, Point3.FlatDistance(home, World["Hen"].Position));
        }
        Assert.Equal(new[] { "safe" }, w.Log);
        w.Tick(2);
        Assert.Equal(new[] { "safe", "rested" }, w.Log);
        Assert.InRange(farthest, 0.5, 3.01);
    }

    [Fact]
    public void TurnToFaceRotatesAtItsSpeed()
    {
        World["Guard"].Forward = Point3.Forward;
        World["Door"].Position = new Point3(5, 0, 0);
        w.OnCommand("Guard", "look", Node(BehaviorIds.Face, "{\"target\":" + Obj("Door") + ",\"speed\":90}") + "," + LogNode("facing"));
        w.Send("look");
        w.Tick(5);
        Assert.Empty(w.Log);
        w.Tick(6);
        Assert.Equal(new[] { "facing" }, w.Log);
        Assert.Equal(1, World["Guard"].Forward.X, 3);
    }

    [Fact]
    public void TheBestOptionWins()
    {
        w.Host.Variables.Set(Strand.Runtime.VariableScope.Global, "hunger", Strand.Values.Value.FromNumber(3));
        string hunger = "{\"signal\":\"core.variables.get@1\",\"params\":{\"scope\":\"global\",\"name\":\"hunger\"}}";
        string options = "{\"options\":[" +
            Node(BehaviorIds.Option, "{\"name\":\"eat\",\"score\":" + hunger + ",\"then\":[" + LogNode("eat") + "]}") + "," +
            Node(BehaviorIds.Option, "{\"name\":\"sleep\",\"score\":5,\"then\":[" + LogNode("sleep") + "]}") + "," +
            Node(BehaviorIds.Option, "{\"name\":\"fight\",\"score\":100,\"when\":[" + Node("core.logic.false@1") + "],\"then\":[" + LogNode("fight") + "]}") +
            "]}";
        w.OnCommand("Hen", "decide", Node(BehaviorIds.Best, options));
        w.Send("decide");
        w.Host.Variables.Set(Strand.Runtime.VariableScope.Global, "hunger", Strand.Values.Value.FromNumber(9));
        w.Send("decide");
        Assert.Equal(new[] { "sleep", "eat" }, w.Log);
        Assert.Equal("eat", Service.Agent("Hen").LastDecision);
    }

    [Fact]
    public void TryInOrderStopsAtTheFirstThatWorks()
    {
        string options = "{\"options\":[" +
            Node(BehaviorIds.Option, "{\"name\":\"a\",\"when\":[" + Node("core.logic.false@1") + "],\"then\":[" + LogNode("a") + "]}") + "," +
            Node(BehaviorIds.Option, "{\"name\":\"b\",\"then\":[" + LogNode("b") + "," + Node(BehaviorIds.Back) + "]}") + "," +
            Node(BehaviorIds.Option, "{\"name\":\"c\",\"then\":[" + LogNode("c") + "]}") + "," +
            Node(BehaviorIds.Option, "{\"name\":\"d\",\"then\":[" + LogNode("d") + "]}") +
            "]}";
        w.OnCommand("Hen", "try", Node(BehaviorIds.First, options) + "," + LogNode("end"));
        w.Send("try");
        Assert.Equal(new[] { "b", "c", "end" }, w.Log);
    }
}
