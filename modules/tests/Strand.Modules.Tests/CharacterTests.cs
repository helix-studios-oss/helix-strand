using System;
using System.Linq;
using Strand.Modules.Character;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class CharacterTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(CharacterNodes.AddTo);
    CharacterService Service => CharacterService.Of(w.Host);
    SimpleCharacterWorld World => (SimpleCharacterWorld)Service.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Obj(string name) => "{\"object\":\"" + name + "\"}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";
    static string Num(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

    SimpleCharacterWorld.Body Hero(double x = 0, double y = 0, double z = 0, bool player = true) =>
        World.Add("Hero", new Vec3(x, y, z), new CharacterSettings(), player);

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    static CharacterInput Input(double x = 0, double z = 0, bool jump = false, bool sprint = false, bool crouch = false) =>
        new CharacterInput(new Vec3(x, 0, z), jump, sprint, crouch);

    [Fact]
    public void ThePlayerWalksRunsAndTurns()
    {
        var hero = Hero();
        hero.Input = Input(z: 1);
        Run(1);
        var state = Service.Character("Hero");
        Assert.InRange(state.HorizontalSpeed, 4.49, 4.51);
        Assert.InRange(hero.Position.Z, 4.0, 4.5);
        Assert.True(state.Grounded);
        Assert.Equal(0, hero.Position.Y, 6);

        hero.Input = Input(x: 1, sprint: true);
        Run(1);
        Assert.True(state.Sprinting);
        Assert.InRange(state.HorizontalSpeed, 7.49, 7.51);
        Assert.InRange(hero.Forward.X, 0.99, 1.0);

        hero.Input = CharacterInput.None;
        Run(0.5);
        Assert.Equal(0, state.HorizontalSpeed, 6);
        Assert.False(state.IsMoving);
    }

    [Fact]
    public void AHeldJumpReachesTheJumpHeightAndATapGoesLower()
    {
        var hero = Hero();
        Run(0.1);
        hero.Input = Input(jump: true);
        double peak = 0;
        for (int i = 0; i < 90; i++) { Run(Dt); peak = Math.Max(peak, hero.Position.Y); }
        Assert.InRange(peak, 1.4, 1.55);
        Assert.True(Service.Character("Hero").Grounded);

        hero.Input = CharacterInput.None;
        Run(0.2);
        hero.Input = Input(jump: true);
        Run(Dt * 2);
        hero.Input = CharacterInput.None;
        double tap = 0;
        for (int i = 0; i < 90; i++) { Run(Dt); tap = Math.Max(tap, hero.Position.Y); }
        Assert.InRange(tap, 0.3, 0.9);
    }

    [Fact]
    public void JumpLandAndLeaveGroundFireOnTheCharactersOwnEvents()
    {
        w.On("Hero", CharacterIds.OnJump, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"jump air=\"," + Arg("air") + "]}}"));
        w.On("Hero", CharacterIds.OnLeaveGround, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[\"leave jumped=\"," + Arg("jumped") + "]}}"));
        w.On("Hero", CharacterIds.OnLand, "{}", LogNode("land"));
        w.On("Hero", CharacterIds.OnLand, "{\"height\":3}", LogNode("hard land"));
        w.On("Other", CharacterIds.OnJump, "{}", LogNode("wrong character"));
        var hero = Hero();
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-1, 0, 2), new Vec3(1, 4, 6)));
        Run(0.1);

        hero.Input = Input(jump: true);
        Run(1.5);
        Assert.Equal(new[] { "leave jumped=true", "jump air=false", "land" }, w.Log);

        // Walk off a 4 m block: leaves the ground without jumping, lands hard.
        w.Log.Clear();
        Service.Teleport("Hero", new Vec3(0, 4, 5.5), Vec3.Forward);
        hero.Input = Input(z: 1);
        Run(2);
        Assert.Equal(new[] { "leave jumped=false", "land", "hard land" }, w.Log);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void SmoothSpeedEasesInAndOutAndRoundTurns()
    {
        var hero = World.Add("Hero", Vec3.Zero, new CharacterSettings
        {
            WalkSpeed = 4, RunSpeed = 4, SmoothSpeed = true, Acceleration = 10, Deceleration = 4,
        }, true);
        var state = Service.Character("Hero");
        Run(0.1);
        hero.Input = Input(z: 1);
        Run(Dt);
        double first = state.HorizontalSpeed;
        Assert.InRange(first, 0.5, 0.7); // 4 * (1 - e^(-10/60)), fast at first
        Run(0.1);
        Assert.InRange(state.HorizontalSpeed, 2.3, 2.8);
        Run(1);
        Assert.InRange(state.HorizontalSpeed, 3.99, 4.0); // and gently at the end

        // A right angle at full speed eases round: after 0.1 s it still drifts forward.
        hero.Input = Input(x: 1);
        Run(0.1);
        Assert.True(state.Velocity.Z > 1, $"still drifting forward: {state.Velocity}");
        Assert.True(state.Velocity.X > 1, $"already turning: {state.Velocity}");

        // Letting go eases out, then stops dead below 0.1 m/s.
        hero.Input = CharacterInput.None;
        Run(0.5);
        Assert.InRange(state.HorizontalSpeed, 0.2, 1.0);
        Run(2);
        Assert.Equal(0, state.HorizontalSpeed, 9);
    }

    [Fact]
    public void TurnSmoothingEasesTheTurnAndFaceVelocityFollowsTheMotion()
    {
        var hero = World.Add("Hero", Vec3.Zero, new CharacterSettings { TurnSpeed = 1800, TurnSmoothing = 0.2 }, true);
        Run(0.1);
        hero.Input = Input(x: 1);
        Run(Dt);
        double first = Math.Atan2(hero.Forward.X, hero.Forward.Z) * 180 / Math.PI;
        Assert.InRange(first, 0.5, 15); // eases in: no snap
        Run(0.1);
        double later = Math.Atan2(hero.Forward.X, hero.Forward.Z) * 180 / Math.PI;
        Assert.InRange(later, 20, 60);
        // Let go mid-turn: it still finishes the turn.
        hero.Input = CharacterInput.None;
        Run(1);
        Assert.InRange(hero.Forward.X, 0.999, 1.0);

        // A Face from outside is kept: no pulling back to the old target.
        Service.Teleport("Hero", Vec3.Zero, new Vec3(0, 0, -1));
        Run(0.5);
        Assert.InRange(hero.Forward.Z, -1.0, -0.999);

        // With Face Velocity it turns toward where it goes, which lags behind the input.
        var other = World.Add("Other", new Vec3(10, 0, 0), new CharacterSettings
        {
            WalkSpeed = 4, RunSpeed = 4, SmoothSpeed = true, Acceleration = 10, Deceleration = 4,
            TurnSpeed = 1800, FaceVelocity = true,
        }, true);
        var state = Service.Character("Other");
        Run(0.1);
        other.Input = Input(z: 1);
        Run(1);
        other.Input = Input(x: 1);
        Run(0.1);
        var v = state.Velocity.Flat.Normalized;
        Assert.InRange(Vec3.Dot(other.Forward, v), 0.99, 1.000001);
        Assert.True(other.Forward.Z > 0.5, $"still mostly forward, as its speed: {other.Forward}");
    }

    [Fact]
    public void FullHeightJumpsAndTheJumpCooldown()
    {
        var hero = World.Add("Hero", Vec3.Zero, new CharacterSettings
        {
            Gravity = 9.81, FallMultiplier = 1, JumpHeight = 1.27, VariableJumpHeight = false,
            JumpCooldown = 0.1, AirJumps = 1, CoyoteTime = 0, JumpBuffer = 0,
        }, true);
        var state = Service.Character("Hero");
        Run(0.1);
        // A tap still goes the full height.
        hero.Input = Input(jump: true);
        Run(Dt);
        Assert.InRange(state.Velocity.Y, 4.8, 5.0); // 5 m/s (a jump force of 5), less a tick of gravity
        hero.Input = CharacterInput.None;
        double peak = 0;
        for (int i = 0; i < 30; i++) { Run(Dt); peak = Math.Max(peak, hero.Position.Y); }
        Assert.InRange(peak, 1.1, 1.27);

        // An air jump right after the first waits for the cooldown.
        Run(2);
        Assert.True(state.Grounded);
        hero.Input = Input(jump: true);
        Run(Dt);
        hero.Input = CharacterInput.None;
        Run(Dt);
        hero.Input = Input(jump: true); // 2 frames later: too soon, and no buffer remembers it
        Run(Dt);
        Assert.Equal(0, state.AirJumpsUsed);
        hero.Input = CharacterInput.None;
        Run(0.1);
        hero.Input = Input(jump: true);
        Run(Dt);
        Assert.Equal(1, state.AirJumpsUsed);
    }

    [Fact]
    public void CoyoteTimeAndTheJumpBufferForgiveLateAndEarlyPresses()
    {
        var hero = Hero(0, 4, 0);
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-5, 0, -5), new Vec3(5, 4, 0.5)));
        Run(0.1);
        var state = Service.Character("Hero");
        Assert.True(state.Grounded);

        // Walk off the edge and press jump just after.
        hero.Input = Input(z: 1);
        while (state.Grounded) Run(Dt);
        Run(0.05);
        hero.Input = Input(z: 1, jump: true);
        Run(Dt);
        Assert.True(state.Velocity.Y > 5, "a jump within coyote time");

        // Too late: no jump.
        hero.Input = CharacterInput.None;
        Run(2);
        Service.Teleport("Hero", new Vec3(0, 4, 0), Vec3.Forward);
        Run(0.1);
        hero.Input = Input(z: 1);
        while (state.Grounded) Run(Dt);
        Run(0.3);
        hero.Input = Input(z: 1, jump: true);
        Run(Dt);
        Assert.True(state.Velocity.Y < 0, $"no jump after coyote time: {hero.Position} {state.Velocity} air {state.AirTime}");

        // Buffer: press just before landing, the jump happens on landing.
        hero.Input = CharacterInput.None;
        Run(2);
        Service.Teleport("Hero", new Vec3(20, 1, 0), Vec3.Forward);
        while (hero.Position.Y > 0.15) Run(Dt);
        hero.Input = Input(jump: true);
        Run(0.1);
        Assert.True(state.Velocity.Y > 0 || hero.Position.Y > 0.05, "the buffered jump happened");
    }

    [Fact]
    public void AirJumpsComeBackOnLanding()
    {
        Hero();
        w.OnCommand("Hero", "double", Node(CharacterIds.SetJump, "{\"height\":1.5,\"airJumps\":1}"));
        w.Send("double");
        Run(0.1);
        Assert.True(Service.Jump("Hero", 0));
        Run(0.2);
        Assert.True(Service.Jump("Hero", 0));
        Run(0.1);
        Assert.False(Service.Jump("Hero", 0));
        Run(2);
        Assert.True(Service.Character("Hero").Grounded);
        Assert.Equal(0, Service.Character("Hero").AirJumpsUsed);
    }

    [Fact]
    public void FootstepsAlternateFeet()
    {
        w.On("Hero", CharacterIds.OnStep, "{}", LogSignal(Arg("foot")));
        var hero = Hero();
        hero.Input = Input(z: 1);
        Run(1.5);
        Assert.True(w.Log.Count >= 3, string.Join(",", w.Log));
        Assert.Equal("left", w.Log[0]);
        Assert.Equal("right", w.Log[1]);
    }

    [Fact]
    public void WallsStopItAndLowCeilingsKeepItCrouched()
    {
        var hero = Hero();
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-5, 0, 3), new Vec3(5, 3, 4)));
        hero.Input = Input(z: 1);
        Run(2);
        Assert.InRange(hero.Position.Z, 2.6, 2.66);
        Assert.Equal(0, Service.Character("Hero").HorizontalSpeed, 1);

        // A tunnel 1.3 m high: crouch to get in, and it stays crouched inside.
        World.Boxes.Clear();
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-5, 1.3, 3), new Vec3(5, 3, 8)));
        Service.Teleport("Hero", Vec3.Zero, Vec3.Forward);
        hero.Input = Input(z: 1, crouch: true);
        Run(3);
        var state = Service.Character("Hero");
        Assert.True(state.Crouching);
        Assert.InRange(state.HorizontalSpeed, 1.99, 2.01);
        Assert.True(hero.Position.Z > 4);
        hero.Input = Input();
        Run(0.2);
        Assert.True(state.Crouching, "no room to stand");
    }

    [Fact]
    public void WalkToArrivesOrFailsWhenStuck()
    {
        var hero = Hero(player: false);
        World.Add("Door", new Vec3(0, 0, 5));
        World.Add("Behind wall", new Vec3(10, 0, 4.7));
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(4, 0, -5), new Vec3(5, 3, 5)));
        w.OnCommand("Hero", "go", Node(CharacterIds.WalkTo, "{\"to\":" + Obj("Door") + "}") + "," + LogNode("arrived"));
        w.OnCommand("Hero", "stuck", Node(CharacterIds.WalkTo, "{\"to\":" + Obj("Behind wall") + "}") + "," + LogNode("gave up"));

        w.Send("go");
        Run(3);
        Assert.Equal(new[] { "arrived" }, w.Log);
        Assert.InRange(Vec3.FlatDistance(hero.Position, new Vec3(0, 0, 5)), 0, 0.31);

        w.Send("stuck");
        Run(6);
        Assert.Equal(new[] { "arrived", "gave up" }, w.Log);
        Assert.InRange(hero.Position.X, 3.6, 3.66);
    }

    [Fact]
    public void WalkToGivesUpWhenItsTimeRunsOut()
    {
        var hero = Hero(player: false);
        World.Add("Door", new Vec3(0, 0, 50));
        w.OnCommand("Hero", "go", Node(CharacterIds.WalkTo, "{\"to\":" + Obj("Door") + ",\"seconds\":1}") + "," + LogNode("gave up"));

        w.Send("go");
        Run(0.9);
        Assert.Empty(w.Log);
        Run(0.2);
        Assert.Equal(new[] { "gave up" }, w.Log);
        Run(1);
        var stopped = hero.Position;
        Run(1);
        Assert.InRange(Vec3.FlatDistance(hero.Position, stopped), 0, 0.01);
    }

    [Fact]
    public void DashLaunchPushAndTeleport()
    {
        var hero = Hero();
        World.Add("Bumper", new Vec3(0, 0, -1));
        World.Add("Checkpoint", new Vec3(30, 0, 0)).Forward = new Vec3(-1, 0, 0);
        w.OnCommand("Hero", "dash", Node(CharacterIds.Dash, "{\"distance\":4,\"seconds\":0.2}") + "," + LogNode("dashed"));
        w.OnCommand("Hero", "launch", Node(CharacterIds.Launch, "{\"height\":4}"));
        w.OnCommand("Hero", "push", Node(CharacterIds.Push, "{\"from\":" + Obj("Bumper") + ",\"force\":6,\"up\":5}"));
        w.OnCommand("Hero", "teleport", Node(CharacterIds.Teleport, "{\"to\":" + Obj("Checkpoint") + "}"));
        Run(0.1);

        w.Send("dash");
        Run(0.5);
        Assert.Equal(new[] { "dashed" }, w.Log);
        Assert.InRange(hero.Position.Z, 3.9, 4.6);
        Assert.Equal(0, hero.Position.Y, 6);

        w.Send("launch");
        double peak = 0;
        for (int i = 0; i < 120; i++) { Run(Dt); peak = Math.Max(peak, hero.Position.Y); }
        Assert.InRange(peak, 3.85, 4.05);

        double z = hero.Position.Z;
        w.Send("push");
        Run(0.2);
        Assert.True(hero.Position.Z > z + 0.8);
        Assert.True(hero.Position.Y > 0.2);

        w.Send("teleport");
        Assert.Equal(new Vec3(30, 0, 0), hero.Position);
        Assert.Equal(new Vec3(-1, 0, 0), hero.Forward);
        Assert.Equal(Vec3.Zero, Service.Character("Hero").Velocity);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void PlayerControlSpeedsAndGravityCanChange()
    {
        var hero = Hero();
        w.OnCommand("Hero", "cutscene", Node(CharacterIds.SetPlayer, "{\"on\":false}"));
        w.OnCommand("Hero", "slow", Node(CharacterIds.SetSpeeds, "{\"walk\":2,\"run\":3}") + "," + Node(CharacterIds.SetGravity, "{\"gravity\":5}"));
        w.OnCommand("Hero", "check", Node("core.control.if@1", "{\"conditions\":[" + Node(CharacterIds.IsPlayer) + "],\"then\":[" + LogNode("player") + "]}"));

        hero.Input = Input(z: 1);
        w.Send("cutscene");
        w.Send("check");
        Run(1);
        Assert.Equal(0, hero.Position.Z, 6);

        Service.Character("Hero").Player = true;
        w.Send("slow");
        Run(1);
        Assert.InRange(Service.Character("Hero").HorizontalSpeed, 1.99, 2.01);
        Assert.Equal(5, Service.Character("Hero").Settings.Gravity);
        Assert.DoesNotContain("player", w.Log);
    }

    [Fact]
    public void TheWorldCanTurnItSomewhereElseThanWhereItMoves()
    {
        var hero = Hero();
        hero.Facing = new Vec3(1, 0, 0);
        hero.Input = Input(z: 1);
        Run(1);
        Assert.InRange(hero.Position.Z, 4.0, 4.5);
        Assert.InRange(hero.Forward.X, 0.99, 1.0);

        // Standing still, it still turns to the given direction.
        hero.Input = CharacterInput.None;
        hero.Facing = new Vec3(0, 0, -1);
        Run(0.5);
        Assert.InRange(hero.Forward.Z, -1.0, -0.99);

        // Without one, it turns where it moves (and keeps its facing when it stops).
        hero.Facing = null;
        hero.Input = Input(x: -1);
        Run(0.5);
        Assert.InRange(hero.Forward.X, -1.0, -0.99);
    }

    [Fact]
    public void WalkToFollowsTheWorldsWaypoints()
    {
        var hero = Hero(player: false);
        World.Add("Door", new Vec3(0, 0, 10));
        // A wall in the way, and a path around it.
        World.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-3, 0, 4), new Vec3(3, 3, 5)));
        hero.Waypoints.Add(new Vec3(4, 0, 3));
        hero.Waypoints.Add(new Vec3(4, 0, 6));
        w.OnCommand("Hero", "go", Node(CharacterIds.WalkTo, "{\"to\":" + Obj("Door") + "}") + "," + LogNode("arrived"));

        w.Send("go");
        bool passedSide = false;
        for (int i = 0; i < 6 * 60; i++)
        {
            Run(Dt);
            if (hero.Position.Z > 4 && hero.Position.Z < 5) passedSide |= hero.Position.X > 3.3;
        }
        Assert.Equal(new[] { "arrived" }, w.Log);
        Assert.True(passedSide);
        Assert.InRange(Vec3.FlatDistance(hero.Position, new Vec3(0, 0, 10)), 0, 0.31);
    }

    [Fact]
    public void RagdollHoldsTheCharacterUntilItRecovers()
    {
        var hero = Hero();
        var rock = World.Add("Statue", Vec3.Zero, new CharacterSettings());
        rock.HasRagdoll = false;
        w.OnCommand("Hero", "faint", Node(CharacterIds.Ragdoll) + "," + LogNode("limp"));
        w.OnCommand("Hero", "up", Node(CharacterIds.Recover) + "," + LogNode("up"));
        w.OnCommand("Hero", "check", Node("core.control.if@1", "{\"conditions\":[" + Node(CharacterIds.IsRagdoll) + "],\"then\":[" + LogNode("is limp") + "]}"));
        w.OnCommand("Statue", "statue faint", Node(CharacterIds.Ragdoll) + "," + Node("core.control.else@1", "{\"then\":[" + LogNode("no ragdoll") + "]}"));
        Run(0.1);

        hero.Input = Input(z: 1);
        Run(0.5);
        w.Send("faint");
        w.Send("check");
        Assert.True(hero.Ragdoll);
        double z = hero.Position.Z;
        Run(1);
        Assert.Equal(z, hero.Position.Z, 6);

        w.Send("up");
        Assert.False(hero.Ragdoll);
        Assert.False(Service.Character("Hero").Ragdoll);
        Run(0.5);
        Assert.True(hero.Position.Z > z + 1);

        Assert.False(Service.Recover("Hero"));
        w.Send("statue faint");
        Assert.False(Service.Character("Statue").Ragdoll);
        Assert.Equal(new[] { "limp", "is limp", "up", "no ragdoll" }, w.Log);
    }

    [Fact]
    public void ANonCharacterGivesAClearError()
    {
        World.Add("Rock", Vec3.Zero);
        w.OnCommand("Rock", "jump", Node(CharacterIds.Jump));
        w.Send("jump");
        Assert.Single(w.Errors);
        Assert.Contains("Rock is not a character", w.Errors[0]);
    }
}
