using System;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Traversal;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class ParkourTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => TraversalNodes.AddTo(CharacterNodes.AddTo(c)));
    readonly TraversalService service;
    readonly SimpleCharacterWorld world;
    readonly SimpleTraversalWorld things;
    readonly SimpleParkourWorld parkour;

    public ParkourTests()
    {
        service = TraversalService.Of(w.Host);
        world = (SimpleCharacterWorld)service.Characters.World;
        things = (SimpleTraversalWorld)service.World;
        parkour = new SimpleParkourWorld(world);
        service.Parkour = parkour;
        w.On("Hero", TraversalIds.OnParkour, "{\"when\":\"any\"}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[" + Arg("move") + ",\" \"," + Arg("when") + "]}}"));
        w.On("Hero", TraversalIds.OnStart, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"grab \"," + Arg("kind") + "]}}"));
    }

    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    SimpleCharacterWorld.Body Hero(double x, double y, double z, bool withParkour = true)
    {
        var body = world.Add("Hero", new Vec3(x, y, z), new CharacterSettings(), player: true);
        if (withParkour) parkour.Settings["Hero"] = new ParkourSettings();
        return body;
    }

    void Box(double x0, double y0, double z0, double x1, double y1, double z1) =>
        world.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(x0, y0, z0), new Vec3(x1, y1, z1)));

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    static CharacterInput Input(double z = 0, bool jump = false, bool crouch = false, bool sprint = false) =>
        new CharacterInput(new Vec3(0, 0, z), jump, sprint, crouch);

    [Fact]
    public void JumpAtALowThinWallVaultsOverIt()
    {
        Box(-3, 0, 2, 3, 1, 2.3);
        var hero = Hero(0, 0, 1.1);
        hero.Input = Input(z: 1);
        Run(0.1);
        hero.Input = Input(z: 1, jump: true);
        Run(Dt * 2);
        Assert.Equal("vault", service.ParkourOf("Hero")?.Name);
        double peak = 0;
        for (int i = 0; i < 60 && service.ParkourOf("Hero") != null; i++)
        {
            Run(Dt);
            peak = Math.Max(peak, hero.Position.Y);
        }
        Assert.Null(service.ParkourOf("Hero"));
        Assert.True(peak > 1, "the body clears the wall: " + peak);
        Assert.Equal(new[] { "vault start", "vault end" }, w.Log);
        Assert.True(hero.Position.Z > 2.6, hero.Position.ToString());
        Assert.Equal(0, hero.Position.Y, 3);
        Assert.True(service.Characters.Character("Hero").Velocity.Z > 2, "it keeps going");
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void JumpAtAWaistHighBlockStepsOntoIt()
    {
        Box(-3, 0, 1.5, 3, 0.9, 8);
        var hero = Hero(0, 0, 0.6);
        Run(0.1);
        hero.Input = Input(jump: true);
        Run(1);
        Assert.Equal(new[] { "step-up start", "step-up end" }, w.Log);
        hero.Input = CharacterInput.None;
        Run(0.2);
        Assert.Equal(0.9, hero.Position.Y, 2);
        Assert.True(hero.Position.Z > 1.6, hero.Position.ToString());
        Assert.True(service.Characters.Character("Hero").Grounded);
    }

    [Fact]
    public void WithoutParkourTheJumpIsAJump()
    {
        Box(-3, 0, 1.5, 3, 0.9, 8);
        var hero = Hero(0, 0, 0.6, withParkour: false);
        Run(0.1);
        hero.Input = Input(jump: true);
        Run(Dt * 3);
        Assert.Null(service.ParkourOf("Hero"));
        Assert.True(service.Characters.Character("Hero").Velocity.Y > 0);
        Assert.Empty(w.Log);
    }

    [Fact]
    public void SprintingAtABarSlidesUnderItByItself()
    {
        Box(-3, 1.0, 4, 3, 1.3, 4.2);
        var hero = Hero(0, 0, 0);
        hero.Input = Input(z: 1, sprint: true);
        Run(1.2);
        Assert.Contains("slide start", w.Log);
        Run(1.5);
        Assert.Contains("slide end", w.Log);
        Assert.True(hero.Position.Z > 4.2, hero.Position.ToString());
        Assert.Equal(0, hero.Position.Y, 3);
    }

    [Fact]
    public void JumpUnderAHighLedgeJumpsUpAndHangsFromIt()
    {
        Box(-3, 0, 2, 3, 2.2, 6);
        things.Items.Add(new Traversable("Ledge", TraversalKind.Hang, new Vec3(-3, 2.2, 2), new Vec3(3, 2.2, 2), new Vec3(0, 0, -1)));
        var hero = Hero(0, 0, 1.2);
        Run(0.1);
        hero.Input = Input(jump: true);
        Run(1);
        Assert.Equal(new[] { "ledge-grab start", "grab hang", "ledge-grab end" }, w.Log);
        Assert.Equal("Ledge", service.HoldOf("Hero")?.On.Object);
        Assert.Equal(2.2 - 1.8, hero.Position.Y, 3);
    }

    [Fact]
    public void CrouchAtAnEdgeLowersToHangFromTheLedgeUnderTheFeet()
    {
        Box(-3, 0, -5, 3, 3, 3);
        things.Items.Add(new Traversable("Ledge", TraversalKind.Hang, new Vec3(-3, 3, 3), new Vec3(3, 3, 3), new Vec3(0, 0, 1)) { AutoGrab = false });
        var hero = Hero(0, 3, 2.6);
        Run(0.1);
        hero.Input = Input(crouch: true);
        Run(1);
        Assert.Equal(new[] { "drop-to-ledge start", "grab hang", "drop-to-ledge end" }, w.Log);
        Assert.NotNull(service.HoldOf("Hero"));
        Assert.True(hero.Position.Z > 3, hero.Position.ToString());
    }

    [Fact]
    public void DoParkourMakesACharacterJumpDownFromAnEdge()
    {
        Box(-3, 0, -5, 3, 2, 3);
        var hero = Hero(0, 2, 2.6);
        hero.Player = false;
        w.OnCommand("Hero", "down",
            "{\"type\":\"traversal.action.parkour@1\",\"params\":{\"button\":\"crouch\"}},{\"type\":\"core.debug.log@1\",\"params\":{\"text\":\"down\"}}");
        Run(0.2);
        w.Send("down");
        Run(1.5);
        Assert.Equal(new[] { "jump-down start", "jump-down end", "down" }, w.Log.Take(3).ToArray());
        Assert.Equal(0, hero.Position.Y, 2);
        Assert.True(hero.Position.Z > 3.2, hero.Position.ToString());
    }
}
