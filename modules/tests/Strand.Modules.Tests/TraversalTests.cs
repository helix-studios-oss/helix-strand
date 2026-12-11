using System;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Modules.Traversal;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class TraversalTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => TraversalNodes.AddTo(CharacterNodes.AddTo(c)));
    readonly TraversalService service;
    readonly SimpleCharacterWorld world;
    readonly SimpleTraversalWorld things;

    public TraversalTests()
    {
        service = TraversalService.Of(w.Host);
        world = (SimpleCharacterWorld)service.Characters.World;
        things = (SimpleTraversalWorld)service.World;
        w.On("Hero", TraversalIds.OnStart, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"grab \"," + Arg("kind") + "]}}"));
        w.On("Hero", TraversalIds.OnEnd, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"let go \"," + Arg("kind") + ",\" \"," + Arg("how") + "]}}"));
    }

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    SimpleCharacterWorld.Body Hero(double x, double y, double z) => world.Add("Hero", new Vec3(x, y, z), new CharacterSettings(), player: true);

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    static CharacterInput Input(double x = 0, double z = 0, bool jump = false, bool crouch = false) =>
        new CharacterInput(new Vec3(x, 0, z), jump, false, crouch);

    [Fact]
    public void WalkingIntoALadderClimbsItAndOutOnTop()
    {
        world.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-5, 0, 2), new Vec3(5, 4, 30)));
        things.Items.Add(new Traversable("Ladder", TraversalKind.Climb, new Vec3(0, 0, 2), new Vec3(0, 4, 2), new Vec3(0, 0, -1)));
        var hero = Hero(0, 0, 0);
        hero.Input = Input(z: 1);
        Run(0.6);
        Assert.NotNull(service.HoldOf("Hero"));
        Assert.Equal(new[] { "grab climb" }, w.Log);
        Run(3);
        Assert.Null(service.HoldOf("Hero"));
        Assert.Equal(new[] { "grab climb", "let go climb top" }, w.Log);
        hero.Input = CharacterInput.None;
        Run(0.3);
        Assert.Equal(4, hero.Position.Y, 3);
        Assert.True(hero.Position.Z > 2.3, hero.Position.ToString());
        Assert.True(service.Characters.Character("Hero").Grounded);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void JumpingOffALadderPushesAwayFromTheWall()
    {
        things.Items.Add(new Traversable("Ladder", TraversalKind.Climb, new Vec3(0, 0, 2), new Vec3(0, 6, 2), new Vec3(0, 0, -1)));
        var hero = Hero(0, 0, 1.2);
        hero.Input = Input(z: 1);
        Run(1);
        double y = hero.Position.Y;
        Assert.True(y > 1);
        hero.Input = Input(jump: true);
        Run(Dt * 2);
        Assert.Null(service.HoldOf("Hero"));
        Assert.Contains("let go climb jump", w.Log);
        var v = service.Characters.Character("Hero").Velocity;
        Assert.True(v.Z < -3 && v.Y > 0, v.ToString());
    }

    [Fact]
    public void FallingPastALedgeHangsShimmiesAndClimbsUp()
    {
        world.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-5, 0, 3), new Vec3(5, 3, 6)));
        things.Items.Add(new Traversable("Ledge", TraversalKind.Hang, new Vec3(-5, 3, 3), new Vec3(5, 3, 3), new Vec3(0, 0, -1)) { Speed = 1.5 });
        var hero = Hero(0, 4, 2.4);
        Run(1);
        var hold = service.HoldOf("Hero");
        Assert.NotNull(hold);
        Assert.Equal(1.2, hero.Position.Y, 3);
        Assert.Equal(2.55, hero.Position.Z, 3);

        hero.Input = Input(x: 1);
        Run(1);
        Assert.InRange(hero.Position.X, 1.4, 1.6);
        Assert.Equal(1.2, hero.Position.Y, 3);

        hero.Input = Input(z: 1);
        Run(Dt);
        Assert.Equal(new[] { "grab hang", "let go hang top" }, w.Log);
        hero.Input = CharacterInput.None;
        Run(0.3);
        Assert.Equal(3, hero.Position.Y, 3);
        Assert.True(service.Characters.Character("Hero").Grounded);
    }

    [Fact]
    public void DroppingFromALedgeDoesNotGrabItAgainAtOnce()
    {
        things.Items.Add(new Traversable("Ledge", TraversalKind.Hang, new Vec3(-5, 3, 3), new Vec3(5, 3, 3), new Vec3(0, 0, -1)));
        var hero = Hero(0, 4, 2.4);
        Run(0.6);
        Assert.NotNull(service.HoldOf("Hero"));
        hero.Input = Input(crouch: true);
        Run(1);
        Assert.Null(service.HoldOf("Hero"));
        Assert.Equal(new[] { "grab hang", "let go hang drop" }, w.Log);
        Assert.Equal(0, hero.Position.Y, 3);
    }

    [Fact]
    public void AZipLineCarriesTheCharacterToItsEnd()
    {
        things.Items.Add(new Traversable("Line", TraversalKind.Zipline, new Vec3(0, 6, 0), new Vec3(20, 3, 0), Vec3.Zero) { Speed = 10 });
        var hero = Hero(0.5, 4.3, 0);
        Run(0.1);
        Assert.NotNull(service.HoldOf("Hero"));
        Assert.InRange(hero.Forward.X, 0.99, 1);
        Run(3);
        Assert.Null(service.HoldOf("Hero"));
        Assert.Equal(new[] { "grab zipline", "let go zipline end" }, w.Log);
        Assert.True(hero.Position.X > 19.5, hero.Position.ToString());
        Assert.Equal(0, hero.Position.Y, 3);
    }

    [Fact]
    public void GrabLetGoAndIsTraversingNodes()
    {
        things.Items.Add(new Traversable("Ladder", TraversalKind.Climb, new Vec3(0, 0, 2), new Vec3(0, 4, 2), new Vec3(0, 0, -1)) { AutoGrab = false });
        world.Add("Rock", new Vec3(5, 0, 0));
        Hero(0, 0, 0);
        w.OnCommand("Hero", "grab", Node(TraversalIds.Grab, "{\"on\":{\"object\":\"Ladder\"}}"));
        w.OnCommand("Hero", "rock", Node(TraversalIds.Grab, "{\"on\":{\"object\":\"Rock\"}}"));
        w.OnCommand("Hero", "drop", Node(TraversalIds.LetGo));
        w.OnCommand("Hero", "check", Node("core.control.if@1", "{\"conditions\":[" + Node(TraversalIds.Is, "{\"kind\":\"climb\"}") + "],\"then\":[" + LogNode("climbing") + "]}"));
        Run(0.1);

        w.Send("rock");
        Assert.Null(service.HoldOf("Hero"));
        w.Send("grab");
        w.Send("check");
        Assert.Equal(new Vec3(0, 0, 2 - 0.4), world.Find("Hero")!.Position);
        w.Send("drop");
        w.Send("check");
        Assert.Equal(new[] { "grab climb", "climbing", "let go climb let-go" }, w.Log);
        Assert.Empty(w.Errors);
    }
}
