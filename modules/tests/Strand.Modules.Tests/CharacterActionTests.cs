using System;
using System.Linq;
using Strand.Modules.Character;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

/// <summary>Action Sets of the Character module (spec character-v0 §9).</summary>
public class CharacterActionTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(CharacterNodes.AddTo);
    CharacterService Service => CharacterService.Of(w.Host);
    SimpleCharacterWorld World => (SimpleCharacterWorld)Service.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Obj(string name) => "{\"object\":\"" + name + "\"}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    static CharacterInput Input(double x = 0, double z = 0, bool jump = false, bool sprint = false) =>
        new CharacterInput(new Vec3(x, 0, z), jump, sprint, false);

    static CharacterSettings WithActions()
    {
        var s = new CharacterSettings();
        s.Actions.Add(new ActionSpec { Id = "dodge", Kind = ActionKind.Dodge, Distance = 3, Duration = 0.5, InvulnerableFrom = 0.05, InvulnerableTo = 0.3, Cooldown = 0.3, Animation = "Dodge" });
        s.Actions.Add(new ActionSpec { Id = "roll", Kind = ActionKind.Roll, Distance = 4, Duration = 0.8, BackWithoutInput = false });
        s.Actions.Add(new ActionSpec { Id = "slide", Kind = ActionKind.Slide, Duration = 0.8, MinSpeed = 6, Speed = 9 });
        s.Actions.Add(new ActionSpec
        {
            Id = "open", Kind = ActionKind.Gesture, Duration = 1.2, Animation = "Open Lid",
            Moments = { new ActionMoment(0.6, "lid"), new ActionMoment(0.2, "reach") },
        });
        s.Actions.Add(new ActionSpec { Id = "wave", Kind = ActionKind.Gesture, Duration = 1, LockMovement = false });
        s.Actions.Add(new ActionSpec { Id = "yawn", Kind = ActionKind.Gesture, Duration = 2, Interruptible = true });
        s.Actions.Add(new ActionSpec { Id = "crouch", Kind = ActionKind.Stance, Stance = Stance.Crouched, NeedsGround = false });
        s.Actions.Add(new ActionSpec { Id = "prone", Kind = ActionKind.Stance, Stance = Stance.Prone });
        s.Actions.Add(new ActionSpec { Id = "stroll", Kind = ActionKind.WalkToggle, SpeedScale = 0.4 });
        return s;
    }

    SimpleCharacterWorld.Body Hero(bool player = true) => World.Add("Hero", Vec3.Zero, WithActions(), player);

    [Fact]
    public void ADodgeGoesItsDistanceWithoutTurningAndHitsMissInItsWindow()
    {
        var hero = Hero();
        Run(0.1);
        var state = Service.Character("Hero");

        // No direction held: back, keeping its facing.
        var run = Service.Press("Hero", "dodge");
        Assert.NotNull(run);
        Run(0.1);
        Assert.True(state.Invulnerable);
        Run(0.45);
        Assert.Null(state.Action);
        Assert.True(run!.Completed);
        Assert.InRange(hero.Position.Z, -3.1, -2.8);
        Assert.InRange(hero.Forward.Z, 0.99, 1.0);
        Assert.False(state.Invulnerable);

        // A direction held: that way.
        hero.Input = Input(x: 1);
        Run(0.3); // cooldown over, walking right
        double x = hero.Position.X;
        Assert.NotNull(Service.Press("Hero", "dodge"));
        Run(0.55);
        Assert.InRange(hero.Position.X - x, 2.9, 3.5);
    }

    [Fact]
    public void ADodgeIsOnCooldownAndAPressInTheAirIsBufferedUntilLanding()
    {
        var hero = Hero();
        Run(0.1);
        Assert.NotNull(Service.Press("Hero", "dodge"));
        Run(0.55);
        Assert.Null(Service.Do("Hero", "dodge")); // cooldown 0.3 s, ends 0.05 s after the dodge did

        Run(0.4);
        Service.Launch("Hero", 0.3, Vec3.Zero);
        Run(0.1);
        Assert.False(Service.Character("Hero").Grounded);
        Assert.Null(Service.Do("Hero", "dodge"));
        hero.Input = Input();
        // Pressed in the air within the buffer of landing: it dodges on landing. The jump of 0.3 m lasts about 0.28 s.
        Run(0.1);
        Assert.Null(Service.Press("Hero", "dodge"));
        Run(0.15);
        Assert.Equal("dodge", Service.Character("Hero").Action?.Id);
    }

    [Fact]
    public void ARollIsLowAndFacesWhereItRolls()
    {
        var hero = Hero();
        Run(0.1);
        var state = Service.Character("Hero");
        hero.Input = Input(x: -1);
        Run(Dt);
        Assert.NotNull(Service.Press("Hero", "roll"));
        Run(0.2);
        Assert.Equal(new CharacterSettings().CrouchHeight, state.Height, 6);
        Run(0.65);
        Assert.InRange(hero.Forward.X, -1.0, -0.95);
        Assert.Equal(new CharacterSettings().Height, state.Height, 6);
    }

    [Fact]
    public void ASlideNeedsARunAndEndsCrouched()
    {
        var hero = Hero();
        Run(0.1);
        var state = Service.Character("Hero");
        hero.Input = Input(z: 1);
        Run(0.5);
        Assert.Null(Service.Do("Hero", "slide")); // walking at 4.5 m/s is too slow

        hero.Input = Input(z: 1, sprint: true);
        Run(0.5);
        Assert.NotNull(Service.Do("Hero", "slide"));
        Run(Dt);
        Assert.InRange(state.HorizontalSpeed, 8.5, 9.0);
        Assert.Equal(new CharacterSettings().CrouchHeight, state.Height, 6);
        hero.Input = Input(z: 1);
        Run(0.85);
        Assert.Null(state.Action);
        Assert.True(state.Crouching);
        Assert.Equal(Stance.Crouched, state.Stance);
    }

    [Fact]
    public void CrouchWhileRunningSlides()
    {
        var hero = Hero();
        Run(0.1);
        hero.Input = new CharacterInput(new Vec3(0, 0, 1), false, true, false);
        Run(0.5);
        hero.Input = new CharacterInput(new Vec3(0, 0, 1), false, true, true);
        Run(Dt * 2);
        Assert.Equal("slide", Service.Character("Hero").Action?.Id);
    }

    [Fact]
    public void AGestureHoldsTheCharacterStillAndFiresItsMomentsInOrder()
    {
        var hero = Hero();
        w.On("Hero", CharacterIds.OnActionStart, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"start \"," + Arg("action") + "]}}"));
        w.On("Hero", CharacterIds.OnActionMoment, "{\"action\":\"open\"}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"moment \"," + Arg("moment") + "]}}"));
        w.On("Hero", CharacterIds.OnActionMoment, "{\"moment\":\"lid\"}", LogNode("lid opens"));
        w.On("Hero", CharacterIds.OnActionEnd, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"end \"," + Arg("action") + ",\" \"," + Arg("completed") + "]}}"));
        w.OnCommand("Hero", "open", Node(CharacterIds.Do, "{\"action\":\"open\"}") + "," + LogNode("opened"));
        Run(0.1);

        hero.Input = Input(z: 1);
        w.Send("open");
        Run(0.7);
        Assert.InRange(hero.Position.Z, 0, 0.01);
        Assert.Equal(new[] { "start open", "moment reach", "moment lid", "lid opens" }, w.Log);
        Run(0.6);
        Assert.Equal(new[] { "start open", "moment reach", "moment lid", "lid opens", "end open true", "opened" }, w.Log);
        Run(0.3);
        Assert.True(hero.Position.Z > 0.5, "walks again");
    }

    [Fact]
    public void AnUpperBodyGestureLetsItWalkAndStopCutsAGestureShort()
    {
        var hero = Hero();
        w.On("Hero", CharacterIds.OnActionEnd, "{\"action\":\"open\"}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"end \"," + Arg("completed") + "]}}"));
        w.OnCommand("Hero", "stop", Node(CharacterIds.StopAction, "{\"action\":\"open\"}"));
        Run(0.1);
        hero.Input = Input(z: 1);
        Assert.NotNull(Service.Do("Hero", "wave"));
        Run(0.5);
        Assert.True(hero.Position.Z > 1);
        Assert.True(Service.Character("Hero").IsDoing("wave"));
        Run(0.6);

        hero.Input = Input();
        Assert.NotNull(Service.Do("Hero", "open"));
        Run(0.2);
        w.Send("stop");
        Run(Dt);
        Assert.Equal(new[] { "end false" }, w.Log);
        Assert.Null(Service.Character("Hero").Action);
    }

    [Fact]
    public void StancesToggleProneIsSlowAndJumpGetsUpToACrouch()
    {
        var hero = Hero();
        Run(0.1);
        var state = Service.Character("Hero");
        Service.Press("Hero", "crouch");
        Run(0.1);
        Assert.Equal(Stance.Crouched, state.Stance);
        Assert.True(state.IsDoing("crouch"));
        Service.Press("Hero", "crouch");
        Run(0.1);
        Assert.Equal(Stance.Standing, state.Stance);

        Service.Press("Hero", "prone");
        hero.Input = Input(z: 1);
        Run(1);
        Assert.True(state.Prone);
        Assert.InRange(state.HorizontalSpeed, 0.99, 1.01);
        Assert.Equal(0.5, state.Height, 6);
        Assert.Null(Service.Do("Hero", "dodge")); // not while prone

        hero.Input = Input(jump: true);
        Run(0.1);
        Assert.Equal(Stance.Crouched, state.Stance);
        Assert.True(state.Grounded, "the jump got it up instead of jumping");
        hero.Input = Input();
        Run(0.1);
        Service.SetStance("Hero", Stance.Standing);
        Run(0.1);
        Assert.Equal(Stance.Standing, state.Stance);
    }

    [Fact]
    public void ProneCannotStandUpUnderALowCeiling()
    {
        var hero = Hero();
        Run(0.1);
        Service.SetStance("Hero", Stance.Prone);
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-2, 0.8, -2), new Vec3(2, 3, 2)));
        Service.SetStance("Hero", Stance.Standing);
        Assert.True(Service.Character("Hero").Prone);
    }

    [Fact]
    public void StrollWalksSlowerUntilPressedAgainAndRunningStillRuns()
    {
        var hero = Hero();
        Run(0.1);
        var state = Service.Character("Hero");
        Service.Press("Hero", "stroll");
        hero.Input = Input(z: 1);
        Run(1);
        Assert.InRange(state.HorizontalSpeed, 1.79, 1.81);
        hero.Input = Input(z: 1, sprint: true);
        Run(1);
        Assert.InRange(state.HorizontalSpeed, 7.49, 7.51);
        Service.Press("Hero", "stroll");
        hero.Input = Input(z: 1);
        Run(1);
        Assert.InRange(state.HorizontalSpeed, 4.49, 4.51);
    }

    [Fact]
    public void IdleGesturesPlayAfterStandingStillAndMovingStopsThem()
    {
        var settings = WithActions();
        settings.Idle = new IdleRule { After = 2, Gestures = { "yawn" }, Random = false };
        var hero = World.Add("Hero", Vec3.Zero, settings, true);
        w.OnCommand("Hero", "check", Node("core.debug.log@1", "{\"text\":{\"signal\":\"" + CharacterIds.CurrentAction + "\",\"params\":{}}}"));
        Run(1.5);
        Assert.Null(Service.Character("Hero").Action);
        Run(0.6);
        var run = Service.Character("Hero").Action;
        Assert.Equal("yawn", run?.Id);
        Assert.True(run!.Idle);
        w.Send("check");
        Run(Dt);
        Assert.Equal(new[] { "yawn" }, w.Log);

        hero.Input = Input(z: 1);
        Run(Dt);
        Assert.Null(Service.Character("Hero").Action);
        Assert.False(run.Completed);
        Run(0.3);
        Assert.True(hero.Position.Z > 0.2);
    }

    [Fact]
    public void FaceTurnsInPlaceAndPlayFacesFirst()
    {
        var hero = Hero(player: false);
        World.Add("Chest", new Vec3(3, 0, 0));
        w.OnCommand("Hero", "face", Node(CharacterIds.Face, "{\"to\":" + Obj("Chest") + "}") + "," + LogNode("faced"));
        w.OnCommand("Hero", "back", Node(CharacterIds.Play, "{\"animation\":\"Open\",\"seconds\":0.5,\"face\":" + Obj("Back") + "}") + "," + LogNode("played"));
        World.Add("Back", new Vec3(0, 0, -3));
        Run(0.1);
        w.Send("face");
        Run(0.5);
        Assert.Equal(new[] { "faced" }, w.Log);
        Assert.InRange(hero.Forward.X, 0.99, 1.0);
        Assert.InRange(hero.Position.X, -0.01, 0.01);

        w.Send("back");
        Run(0.1);
        Assert.True(Service.Character("Hero").Action == null, "still turning");
        Run(0.8);
        Assert.Equal(new[] { "faced", "played" }, w.Log);
        Assert.InRange(hero.Forward.Z, -1.0, -0.99);
    }

    [Fact]
    public void ConditionsSignalsAndFailures()
    {
        var hero = Hero();
        World.Add("Lamp", new Vec3(0, 2, 4));
        w.OnCommand("Hero", "nothing", Node(CharacterIds.Do, "{\"action\":\"fly\"}") + "," + LogNode("flew"));
        w.OnCommand("Hero", "stance", Node(CharacterIds.SetStance, "{\"stance\":\"prone\"}") + "," +
            Node("core.debug.log@1", "{\"text\":{\"signal\":\"" + CharacterIds.CurrentStance + "\",\"params\":{}}}"));
        w.OnCommand("Hero", "look", Node(CharacterIds.LookAt, "{\"target\":" + Obj("Lamp") + "}"));
        w.OnCommand("Hero", "idle", "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" +
            Node(CharacterIds.IsIdle, "{\"seconds\":0.5}") + "],\"then\":[" + LogNode("idle") + "]}}");
        Run(0.1);
        w.Send("nothing");
        w.Send("stance");
        w.Send("look");
        Run(0.6);
        w.Send("idle");
        Run(Dt);
        // An action it does not have: ok = false, and the list goes on.
        Assert.Equal(new[] { "flew", "prone", "idle" }, w.Log);
        Assert.Equal("Lamp", Service.Character("Hero").LookTarget);
    }

    [Fact]
    public void ALadderTakingControlEndsTheAction()
    {
        Hero();
        Run(0.1);
        var run = Service.Do("Hero", "open");
        Run(0.2);
        Assert.True(Service.TakeControl("Hero", "ladder"));
        Assert.True(run!.Ended);
        Assert.False(run.Completed);
        Assert.Null(Service.Do("Hero", "dodge"));
    }

    [Fact]
    public void AnotherModuleHoldsItSlowsItAndRefusesItsActions()
    {
        var hero = Hero();
        Run(0.1);
        var state = Service.Character("Hero");

        hero.Input = Input(z: 1);
        Run(1);
        double full = state.Velocity.Flat.Length;
        state.SpeedScale = 0.5;
        Run(1);
        Assert.InRange(state.Velocity.Flat.Length, full * 0.45, full * 0.55);
        state.SpeedScale = 1;

        // Busy: neither walks nor jumps, but a dash goes on.
        state.Busy = true;
        hero.Input = Input(z: 1, jump: true);
        Run(1);
        Assert.InRange(state.Velocity.Flat.Length, 0, 0.01);
        Assert.True(state.Grounded);
        double z = hero.Position.Z;
        state.Dash(new Vec3(0, 0, 1), 2, 0.2);
        Run(0.2);
        Assert.InRange(hero.Position.Z - z, 1.7, 2.3);
        state.Busy = false;
        hero.Input = Input();
        Run(1);

        state.Allow = spec => spec.Id != "dodge";
        Assert.Null(Service.Press("Hero", "dodge"));
        state.Allow = null;
        Assert.NotNull(Service.Press("Hero", "dodge"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADashEndsAtAWalkOrStopsDead(bool stops)
    {
        Hero();
        Run(0.1);
        var state = Service.Character("Hero");
        state.Dash(new Vec3(0, 0, 1), 4, 0.2, stops);
        int frames = 0;
        while (state.Velocity.Flat.Length > 19 && frames++ < 60) Run(Dt);
        Assert.InRange(frames, 10, 14);
        if (stops) Assert.InRange(state.Velocity.Flat.Length, 0, 0.01);
        else Assert.InRange(state.Velocity.Flat.Length, 0.5, state.Settings.WalkSpeed);
    }
}
