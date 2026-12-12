using System;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Interaction;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

/// <summary>The Interaction module (spec interaction-v0).</summary>
public class InteractionTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => InteractionNodes.AddTo(CharacterNodes.AddTo(c)));
    InteractionService Service => InteractionService.Of(w.Host);
    CharacterService Chars => CharacterService.Of(w.Host);
    SimpleCharacterWorld Bodies => (SimpleCharacterWorld)Chars.World;
    SimpleInteractionWorld World => (SimpleInteractionWorld)Service.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    static CharacterInput Input(double x = 0, double z = 0, bool jump = false) => new CharacterInput(new Vec3(x, 0, z), jump, false, false);

    SimpleCharacterWorld.Body Hero()
    {
        var body = Bodies.Add("Hero", Vec3.Zero, new CharacterSettings(), true);
        World.Interactors.Add("Hero");
        _ = Service;
        Run(0.1);
        return body;
    }

    Interactive Add(string name, InteractionKind kind, Vec3 at, Vec3? forward = null)
    {
        var item = new Interactive(name, kind, at, forward ?? new Vec3(0, 0, 1));
        World.Items.Add(item);
        return item;
    }

    [Fact]
    public void AButtonIsFocusedWalkedToReachedAndUsed()
    {
        var hero = Hero();
        Add("Button", InteractionKind.Button, new Vec3(0.3, 1, 1.5));
        w.On("Hero", InteractionIds.OnFocus, "{}", LogSignal(Arg("verb")));
        w.On("Button", InteractionIds.OnUse, "{}", LogNode("pressed"));
        w.On("Hero", InteractionIds.OnEnd, "{}", LogSignal(Arg("how")));
        Run(0.1);
        Assert.Equal("Button", Service.Get("Hero").Focus?.Object);
        Assert.Equal(new[] { "Press" }, w.Log.ToArray());

        var run = Service.Interact("Hero");
        Assert.NotNull(run);
        Assert.Equal(InteractionPhase.Approaching, run!.Phase);
        Assert.Equal(InteractionHand.Right, run.Hand);
        Run(0.4);
        Assert.InRange((hero.Position - InteractionService.StandPoint(run.Item)).Flat.Length, 0, 0.3);
        Run(0.6);
        Assert.Contains("pressed", w.Log);
        Assert.Equal(InteractionService.ActionId, Chars.Character("Hero").Action?.Id); // held still while it reaches
        Run(1);
        Assert.True(run.Ended);
        Assert.Equal("done", run.How);
        Assert.Contains("done", w.Log);
        Assert.Null(Chars.Character("Hero").Action);
    }

    [Fact]
    public void ASwitchFlipsEachUseAndFromScripts()
    {
        Hero();
        var lever = Add("Lever", InteractionKind.Switch, new Vec3(0, 1, 0.8));
        lever.Approach = 0;
        w.On("Lever", InteractionIds.OnUse, "{}", LogSignal(Arg("on")));
        Run(0.1);
        Assert.NotNull(Service.Interact("Hero"));
        Run(2);
        Assert.NotNull(Service.Interact("Hero"));
        Run(2);
        Assert.Equal(new[] { "true", "false" }, w.Log.ToArray());
        w.OnCommand("Lever", "on", Node(InteractionIds.SetSwitch, "{\"switch\":{\"object\":\"Lever\"},\"on\":true}") + "," +
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(InteractionIds.IsOn, "{\"switch\":{\"object\":\"Lever\"}}") + "],\"then\":[" + LogNode("is on") + "]}}");
        w.Send("on");
        Run(Dt);
        Assert.True(lever.On);
        Assert.Contains("is on", w.Log);
    }

    [Fact]
    public void PickedUpThingsAreCarriedAndPutDownWithTheSameButton()
    {
        var hero = Hero();
        Add("Apple", InteractionKind.Pick, new Vec3(0, 0.8, 1.2));
        Add("Pear", InteractionKind.Pick, new Vec3(0.5, 0.8, 1.4));
        w.On("Hero", InteractionIds.OnEnd, "{\"kind\":\"pick\"}", LogSignal(Arg("how")));
        Run(0.1);
        var run = Service.Interact("Hero", "Apple");
        Assert.NotNull(run);
        Run(2.5);
        var who = Service.Get("Hero");
        Assert.Equal("Apple", who.Carrying?.Object);
        Assert.Equal("Hero", World.Carried["Apple"].carrier);
        Assert.Null(who.Focus); // hands full: the pear is not offered
        Assert.Null(Service.Interact("Hero", "Pear"));

        var drop = Service.Interact("Hero");
        Assert.Equal("dropped", drop?.How);
        Assert.Null(who.Carrying);
        Assert.Null(World.Carried["Apple"].carrier);
        Assert.Equal(new[] { "done", "dropped" }, w.Log.ToArray());
        Run(0.1);
        Assert.NotNull(who.Focus);
    }

    [Fact]
    public void ASeatHoldsTheCharacterUntilJumpStandsItUp()
    {
        var hero = Hero();
        var bench = Add("Bench", InteractionKind.Seat, new Vec3(0, 0, 1), new Vec3(0, 0, -1));
        Run(0.1);
        var run = Service.Interact("Hero");
        Assert.NotNull(run);
        Run(0.2);
        Assert.Equal(InteractionPhase.Holding, run!.Phase);
        Assert.Same(Service, Chars.Character("Hero").Controller);
        Assert.Equal(1, hero.Position.Z, 3);
        Assert.InRange(hero.Forward.Z, -1.0, -0.99);

        hero.Input = Input(z: 1);
        Run(0.5);
        Assert.Equal(1, hero.Position.Z, 3); // seated: the stick does nothing
        hero.Input = Input(jump: true);
        Run(0.1);
        Assert.True(run.Ended);
        Assert.Equal("released", run.How);
        Assert.Null(Chars.Character("Hero").Controller);
        Assert.InRange(hero.Position.Z, 0.35, 0.45);
    }

    [Fact]
    public void CoverHidesAndCrouchesUntilTheCharacterPullsBack()
    {
        var hero = Hero();
        var wall = Add("Low Wall", InteractionKind.Cover, new Vec3(0, 0, 0.8));
        wall.Crouch = true;
        w.OnCommand("Hero", "check", "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(InteractionIds.IsHidden) + "],\"then\":[" + LogNode("hidden") + "]}}");
        Run(0.1);
        Assert.NotNull(Service.Interact("Hero"));
        Run(0.2);
        var state = Chars.Character("Hero");
        Assert.True(state.Crouching);
        w.Send("check");
        Run(Dt);
        Assert.Contains("hidden", w.Log);

        hero.Input = Input(z: -1);
        Run(0.1);
        Assert.False(Service.Get("Hero").Hidden);
        Assert.Null(state.Controller);
        Run(0.2);
        Assert.False(state.Crouching);
    }

    [Fact]
    public void PushingMovesTheCrateWithTheCharacterAlongItsAxis()
    {
        var hero = Hero();
        var crate = Add("Crate", InteractionKind.Push, new Vec3(0, 0.5, 1.2));
        crate.Approach = 0.8;
        Run(0.1);
        var run = Service.Interact("Hero");
        Assert.NotNull(run);
        Run(1);
        Assert.Equal(InteractionPhase.Holding, run!.Phase);
        double z = hero.Position.Z, crateZ = crate.Position.Z;
        hero.Input = Input(x: 1, z: 1);
        Run(1);
        Assert.InRange(hero.Position.Z - z, 0.8, 0.9); // 1.2 m/s times the forward part of the stick (0.707)
        Assert.Equal(hero.Position.Z - z, crate.Position.Z - crateZ, 3);
        Assert.Equal(0, hero.Position.X, 3); // only along its axis
        Assert.Same(run, Service.Interact("Hero")); // the button lets go
        Assert.True(run.Ended);
    }

    [Fact]
    public void DisabledBusyAndVanishedInteractivesFailOrEnd()
    {
        var hero = Hero();
        var chest = Add("Chest", InteractionKind.Use, new Vec3(0, 0.5, 3), new Vec3(0, 0, 1));
        chest.Range = 4;
        chest.Enabled = false;
        Run(0.1);
        Assert.Null(Service.Get("Hero").Focus);
        Assert.Null(Service.Interact("Hero", "Chest"));

        w.OnCommand("Hero", "open", Node(InteractionIds.SetEnabled, "{\"interactive\":{\"object\":\"Chest\"},\"enabled\":true}") + "," +
            Node(InteractionIds.Interact, "{\"with\":{\"object\":\"Chest\"}}") + "," + LogNode("opened"));
        w.On("Hero", InteractionIds.OnEnd, "{}", LogSignal(Arg("how")));
        w.Send("open");
        Run(0.3);
        Assert.Null(Service.Interact("Hero")); // busy walking there
        World.Items.Remove(chest);
        Run(0.1);
        Assert.Equal(new[] { "gone", "opened" }, w.Log.ToArray());
        Assert.Null(Chars.Character("Hero").Walk);
    }
}
