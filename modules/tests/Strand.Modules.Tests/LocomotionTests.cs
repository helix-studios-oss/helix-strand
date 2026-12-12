using System;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Locomotion;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

/// <summary>The Locomotion module (spec locomotion-v0): gaits, rotation modes, aiming and overlays.</summary>
public class LocomotionTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => LocomotionNodes.AddTo(CharacterNodes.AddTo(c)));
    LocomotionService Loco => LocomotionService.Of(w.Host);
    CharacterService Chars => CharacterService.Of(w.Host);
    SimpleCharacterWorld Bodies => (SimpleCharacterWorld)Chars.World;
    SimpleLocomotionWorld World => (SimpleLocomotionWorld)Loco.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    static CharacterInput Input(double x = 0, double z = 0, bool sprint = false, bool crouch = false) =>
        new CharacterInput(new Vec3(x, 0, z), false, sprint, crouch);

    SimpleCharacterWorld.Body Hero(Action<LocomotionSettings>? setUp = null)
    {
        var settings = new LocomotionSettings();
        settings.Overlays.Add(new OverlaySpec { Name = "Rifle", NoSprint = true });
        settings.Overlays.Add(new OverlaySpec { Name = "Box", WalkOnly = true });
        settings.Overlays.Add(new OverlaySpec { Name = "Torch" });
        setUp?.Invoke(settings);
        var body = Bodies.Add("Hero", Vec3.Zero, new CharacterSettings(), true);
        World.Settings["Hero"] = settings;
        _ = Loco;
        Run(0.1);
        return body;
    }

    double Speed => Chars.Character("Hero").HorizontalSpeed;

    [Fact]
    public void TheGaitSetsTheTopSpeedAndFollowsTheRealSpeed()
    {
        var hero = Hero();
        var loco = Loco.Get("Hero");
        hero.Input = Input(z: 1);
        Run(0.5);
        Assert.Equal(5, Speed, 2);
        Assert.Equal(Gait.Running, loco.Model.Gait);

        hero.Input = Input(z: 1, sprint: true);
        Run(0.5);
        Assert.Equal(7, Speed, 2);
        Assert.Equal(Gait.Sprinting, loco.Model.Gait);

        hero.Input = Input(z: 1);
        Loco.SetGait("Hero", Gait.Walking);
        Run(0.5);
        Assert.Equal(2, Speed, 2);
        Assert.Equal(Gait.Walking, loco.Model.Gait);

        // Crouched: the crouching speeds, and a sprint is only a run.
        Loco.SetGait("Hero", Gait.Running);
        hero.Input = Input(z: 1, sprint: true, crouch: true);
        Run(0.5);
        Assert.Equal(2.25, Speed, 2);
        Assert.Equal(Gait.Running, loco.Model.MaxAllowedGait);
    }

    [Fact]
    public void FacingTheViewItStrafesAndBacksUpSlowerWithoutTurning()
    {
        var hero = Hero();
        World.Views["Hero"] = new Vec3(0, 0, 1);
        Loco.SetRotation("Hero", RotationMode.ViewDirection);
        hero.Input = Input(x: 1);
        Run(0.6);
        Assert.Equal(3.5, Speed, 2);
        Assert.InRange(hero.Forward.Z, 0.99, 1.0);

        hero.Input = Input(z: -1);
        Run(0.6);
        Assert.Equal(3, Speed, 2);
        Assert.InRange(hero.Forward.Z, 0.99, 1.0);

        // Sideways it cannot sprint; forwards it sprints and turns to where it goes.
        hero.Input = Input(x: 1, sprint: true);
        Run(0.6);
        Assert.Equal(3.5, Speed, 2);
        hero.Input = Input(x: 0.2, z: 1, sprint: true);
        Run(0.6);
        Assert.Equal(7, Speed, 2);

        // The camera turns: moving, the body turns with it.
        World.Views["Hero"] = new Vec3(1, 0, 0);
        hero.Input = Input(x: 1);
        Run(0.6);
        Assert.InRange(hero.Forward.X, 0.99, 1.0);
    }

    [Fact]
    public void AimingFacesTheViewNoSprintAndFiresWhenItStartsAndStops()
    {
        var hero = Hero();
        w.On("Hero", LocomotionIds.OnAim, "{}", LogSignal(Arg("aiming")));
        World.Views["Hero"] = new Vec3(1, 0, 0);
        Loco.SetAim("Hero", true);
        Run(0.5);
        Assert.Equal(RotationMode.Aiming, Loco.Get("Hero").Model.RotationMode);
        Assert.InRange(hero.Forward.X, 0.99, 1.0); // more than 90° behind the view: it snaps

        hero.Input = Input(z: 1, sprint: true);
        Run(0.5);
        Assert.Equal(3.5, Speed, 2); // sideways to where it aims, and no sprint
        Assert.InRange(hero.Forward.X, 0.99, 1.0);

        // The aim input does it too, for the player.
        Loco.SetAim("Hero", false);
        World.Aiming.Add("Hero");
        Run(0.1);
        Assert.Equal(RotationMode.Aiming, Loco.Get("Hero").Model.RotationMode);
        World.Aiming.Remove("Hero");
        Run(0.1);
        Assert.Equal(RotationMode.VelocityDirection, Loco.Get("Hero").Model.RotationMode);
        Assert.Equal(new[] { "true", "false", "true", "false" }, w.Log.ToArray());
    }

    [Fact]
    public void AnOverlaySwapsThroughNothingAndItsRulesHoldTheGait()
    {
        var hero = Hero(s => s.StartOverlay = "Rifle");
        var loco = Loco.Get("Hero");
        Run(0.3);
        Assert.Equal("Rifle", loco.OverlayName);
        Assert.Equal(1, loco.Blend.Amount, 3);

        // A rifle: no sprint.
        hero.Input = Input(z: 1, sprint: true);
        Run(0.5);
        Assert.Equal(5, Speed, 2);

        // The box: it goes out first, then the box comes in; carrying it, it walks.
        Assert.True(Loco.SetOverlay("Hero", "box"));
        Run(0.1);
        Assert.Equal(0, loco.Blend.Shown);
        Assert.InRange(loco.Blend.Amount, 0.4, 0.6);
        Run(0.15);
        Assert.Equal(1, loco.Blend.Shown);
        Run(0.5);
        Assert.Equal(1, loco.Blend.Amount, 3);
        Assert.Equal(2, Speed, 2);

        Assert.False(Loco.SetOverlay("Hero", "Lute"));
        Loco.StepOverlay("Hero", 1);
        Assert.Equal("Torch", loco.OverlayName);
        Loco.StepOverlay("Hero", 1);
        Assert.Equal("", loco.OverlayName);
        Loco.StepOverlay("Hero", 1);
        Assert.Equal("Rifle", loco.OverlayName);
        Loco.StepOverlay("Hero", -1);
        Assert.Equal("", loco.OverlayName);
    }

    [Fact]
    public void AnActionLetsTheOverlayGoUntilTheBodyIsFree()
    {
        var hero = Hero(s => s.StartOverlay = "Torch");
        var settings = Bodies.Bodies["Hero"].Settings!;
        settings.Actions.Add(new ActionSpec { Id = "wave", Kind = ActionKind.Gesture, Duration = 0.5 });
        var loco = Loco.Get("Hero");
        Run(0.3);
        Assert.Equal(1, loco.Blend.Amount, 3);
        Assert.NotNull(Chars.Do("Hero", "wave"));
        Run(0.3);
        Assert.Equal(0, loco.Blend.Amount, 3);
        Run(0.3); // the wave ended 0.1 s ago: still away
        Assert.Equal(0, loco.Blend.Amount, 3);
        Run(0.7);
        Assert.Equal(1, loco.Blend.Amount, 3);
    }

    [Fact]
    public void NodesSetAndReadGaitRotationAndOverlay()
    {
        Hero();
        w.On("Hero", LocomotionIds.OnOverlayChange, "{\"overlay\":\"Box\"}", LogNode("box!"));
        w.On("Hero", LocomotionIds.OnOverlayChange, "{}", LogSignal(Arg("from")));
        w.On("Hero", LocomotionIds.OnGaitChange, "{\"gait\":\"walk\"}", LogNode("walking"));
        w.OnCommand("Hero", "go",
            Node(LocomotionIds.SetGait, "{\"gait\":\"walk\"}") + "," +
            Node(LocomotionIds.SetRotation, "{\"mode\":\"view\"}") + "," +
            Node(LocomotionIds.SetOverlay, "{\"overlay\":\"Rifle\"}") + "," +
            Node(LocomotionIds.SetOverlay, "{\"overlay\":\"Box\"}") + "," +
            LogSignal("{\"signal\":\"" + LocomotionIds.Overlay + "\",\"params\":{}}") + "," +
            Node(LocomotionIds.SetOverlay, "{\"overlay\":\"Harp\"}") + "," + LogNode("not reached"));
        Bodies.Bodies["Hero"].Input = Input(z: 1);
        Run(0.5); // running
        w.Send("go");
        Run(0.1);
        Assert.Contains("box!", w.Log);
        Assert.Equal(new[] { "", "Rifle" }, w.Log.Where(l => l == "" || l == "Rifle").ToArray());
        Assert.Contains("Box", w.Log);
        Assert.Contains("not reached", w.Log); // a failing Instruction does not stop the list
        var loco = Loco.Get("Hero");
        Assert.Equal(Gait.Walking, loco.BaseGait);
        Assert.Equal(RotationMode.ViewDirection, loco.Rotation);

        Run(0.5);
        Assert.Contains("walking", w.Log);
        w.OnCommand("Hero", "check",
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(LocomotionIds.GaitIs, "{\"gait\":\"walk\"}") + "," +
            Node(LocomotionIds.RotationIs, "{\"mode\":\"view\"}") + "," + Node(LocomotionIds.OverlayIs, "{\"overlay\":\"box\"}") + "]," +
            "\"then\":[" + LogNode("all true") + "]}}");
        w.Send("check");
        Run(Dt);
        Assert.True(w.Log.Contains("all true"), string.Join(" / ", w.Log) + " :: " + string.Join(" / ", w.Errors));
    }

    [Fact]
    public void ACharacterWithoutLocomotionFailsWithAClearError()
    {
        Bodies.Add("Rock", Vec3.Zero, new CharacterSettings());
        _ = Loco;
        Run(0.1);
        var ex = Assert.ThrowsAny<Exception>(() => Loco.Get("Rock"));
        Assert.Contains("Strand Locomotion", ex.Message);
        Assert.Null(Chars.Character("Rock").Locomotion);
    }
}
