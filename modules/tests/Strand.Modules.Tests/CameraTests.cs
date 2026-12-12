using System;
using System.Collections.Generic;
using Strand.Modules.Camera;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class CameraTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => CameraNodes.AddTo(c));
    readonly CameraService service;
    readonly SimpleCameraWorld world;

    public CameraTests()
    {
        service = CameraService.Of(w.Host);
        world = (SimpleCameraWorld)service.World;
        world.Brain = "Camera";
        world.Add("Camera", Vec3.Zero);
        world.Add("Hero", Vec3.Zero);
    }

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";
    static string ShotParam(string shot) => "{\"shot\":{\"object\":\"" + shot + "\"}}";
    static string ChangeTo(string shot, string blend = "cut") => Node(CameraIds.Change, "{\"shot\":{\"object\":\"" + shot + "\"},\"blend\":\"" + blend + "\"}");

    void Run(double seconds) => w.Tick(Math.Max(1, (int)Math.Round(seconds / Dt)), Dt);

    ShotSettings Fixed(string name, Vec3 at, bool main = false)
    {
        var s = new ShotSettings { Kind = ShotKind.Fixed, IsMain = main };
        world.AddShot(name, s, at);
        return s;
    }

    [Fact]
    public void TheMainShotIsShownFirstAndChangeAndRevertGoBack()
    {
        Fixed("Close", new Vec3(0, 2, -3));
        Fixed("Wide", new Vec3(0, 5, -10), main: true);
        Fixed("Other", new Vec3(5, 2, -3));
        w.On("Camera", CameraIds.OnShotChange, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[" + Arg("from") + ",\" -> \"," + Arg("to") + "]}}"));
        w.OnCommand("Camera", "close", ChangeTo("Close"));
        w.OnCommand("Camera", "other", ChangeTo("Other"));
        w.OnCommand("Camera", "back", Node(CameraIds.Revert, "{\"blend\":\"cut\"}") + "," + LogNode("went back"));
        Run(Dt);
        Assert.Equal("Wide", service.Current!.Object);
        Assert.Equal(new Vec3(0, 5, -10), world.Camera!.Value.Position);

        w.Send("close");
        Run(Dt);
        Assert.Equal(new Vec3(0, 2, -3), world.Camera!.Value.Position);
        w.Send("other");
        w.Send("other"); // already shown: nothing happens
        Run(Dt);
        Assert.Equal("Other", service.Current!.Object);
        w.Send("back");
        Run(Dt);
        Assert.Equal("Close", service.Current!.Object);
        w.Send("back");
        Run(Dt);
        Assert.Equal("Wide", service.Current!.Object);
        Assert.False(service.Revert()); // nothing to go back to
        Assert.Equal(new[] { " -> Wide", "Wide -> Close", "Close -> Other", "Other -> Close", "went back", "Close -> Wide", "went back" }, w.Log);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void WithoutAMainShotTheFirstOneIsShownAndALostShotGoesBack()
    {
        Fixed("A", new Vec3(1, 0, 0));
        Fixed("B", new Vec3(2, 0, 0));
        Fixed("C", new Vec3(3, 0, 0));
        Run(Dt);
        Assert.Equal("A", service.Current!.Object);
        service.Change("B", Blend.Cut);
        service.Change("C", Blend.Cut);
        world.Objects["B"].Present = false; // B leaves the history
        world.Objects["C"].Present = false; // the shown shot is gone: back to the shot before (A, since B is gone)
        Run(Dt);
        Assert.Equal("A", service.Current!.Object);
        Assert.Empty(service.History);
    }

    [Fact]
    public void ChangingShotBlendsWithTheCurveAndReportsTheEnd()
    {
        Fixed("A", new Vec3(0, 0, 0), main: true);
        Fixed("B", new Vec3(10, 0, 0));
        w.On("Camera", CameraIds.OnBlendEnd, "{}", LogNode("blend done"));
        w.OnCommand("Camera", "b", Node(CameraIds.Change, "{\"shot\":{\"object\":\"B\"},\"blend\":\"linear\",\"duration\":1}"));
        Run(Dt);
        w.Send("b");
        Run(0.5);
        Assert.True(service.IsBlending);
        Assert.InRange(world.Camera!.Value.Position.X, 4.5, 5.5);
        Assert.Empty(w.Log);
        Run(0.55);
        Assert.False(service.IsBlending);
        Assert.Equal(10, world.Camera!.Value.Position.X, 6);
        Assert.Equal(new[] { "blend done" }, w.Log);
    }

    [Fact]
    public void BlendOverridesAndTheShotsBlendInComeBeforeTheDefault()
    {
        Fixed("A", new Vec3(0, 0, 0), main: true);
        var b = Fixed("B", new Vec3(10, 0, 0));
        b.BlendIn = new Blend(4, BlendCurve.Linear);
        Run(Dt);
        service.Change("B");
        Run(1);
        Assert.InRange(world.Camera!.Value.Position.X, 2, 3); // 1 s of 4
        service.BlendOverrides.Add(("B", "A", Blend.Cut));
        Assert.True(service.Revert());
        Run(Dt);
        Assert.Equal(0, world.Camera!.Value.Position.X, 6);
        Assert.False(service.IsBlending);
    }

    [Fact]
    public void AFollowShotStaysBehindTheTargetAndCatchesUp()
    {
        world.AddShot("Cam", new ShotSettings { Kind = ShotKind.Follow, Follow = "Hero", Distance = 5, Height = 1, Damping = 0.2 }, Vec3.Zero);
        Run(Dt);
        var p = world.Camera!.Value.Position;
        Assert.Equal(-5, p.Z, 3);
        Assert.Equal(2.4, p.Y, 3);
        world.Objects["Hero"].Rotation = Quat.Euler(0, 90, 0); // faces +X: the camera goes to -X
        world.Objects["Hero"].Position = new Vec3(0, 0, 4);
        Run(Dt);
        Assert.True(world.Camera!.Value.Position.Z < -3, "it lags behind");
        Run(2);
        p = world.Camera!.Value.Position;
        Assert.Equal(-5, p.X, 2);
        Assert.Equal(4, p.Z, 2);
        var toHero = (new Vec3(0, 1.4, 4) - p).Normalized;
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, toHero) > 0.999);
    }

    [Fact]
    public void ThirdPersonTurnsWithLookInputKeepsPitchInRangeAndSwitchesShoulder()
    {
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Distance = 4, Pitch = 0, Yaw = 0, Side = 0.6, MaxPitch = 60 }, Vec3.Zero);
        Run(Dt);
        var p = world.Camera!.Value.Position;
        Assert.Equal(0.6, p.X, 3);
        Assert.Equal(-4, p.Z, 3);
        world.Look = new LookInput(90, 0);
        Run(Dt);
        world.Look = LookInput.None;
        Assert.Equal(90, service.Shot("Orbit").Yaw, 6);
        Assert.Equal(-4, world.Camera!.Value.Position.X, 3);
        world.Look = new LookInput(0, -500); // pull down hard: looks down at most 60°
        Run(Dt);
        world.Look = LookInput.None;
        Assert.Equal(60, service.Shot("Orbit").Pitch, 6);
        w.OnCommand("Hero", "swap", Node(CameraIds.SwitchShoulder, ShotParam("Orbit")) + "," +
                                    Node(CameraIds.Orbit, "{\"shot\":{\"object\":\"Orbit\"},\"yaw\":0,\"pitch\":0}"));
        w.Send("swap");
        Run(Dt);
        Assert.Equal(-0.6, world.Camera!.Value.Position.X, 3);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void SensitivityAndMaxYawLimitTheTurn()
    {
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Yaw = 10, Pitch = 0, MaxYaw = 45, SensitivityX = 2, SensitivityY = 0.5 }, Vec3.Zero);
        world.Look = new LookInput(10, 10);
        Run(Dt);
        Assert.Equal(30, service.Shot("Orbit").Yaw, 6);
        Assert.Equal(-5, service.Shot("Orbit").Pitch, 6);
        world.Look = new LookInput(100, 0);
        Run(Dt);
        Assert.Equal(55, service.Shot("Orbit").Yaw, 6); // 10 + 45
        world.Look = new LookInput(-400, 0);
        Run(Dt);
        Assert.Equal(-35, service.Shot("Orbit").Yaw, 6); // 10 - 45
    }

    [Fact]
    public void ZoomInputAndSetZoomMoveTheCameraInAndOut()
    {
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Distance = 6, MinDistance = 2, Pitch = 0, ZoomSmooth = 0, ZoomSensitivity = 0.25 }, Vec3.Zero);
        Run(Dt);
        Assert.Equal(-6, world.Camera!.Value.Position.Z, 3);
        world.Look = new LookInput(0, 0, 2); // two notches in: level 0.5
        Run(Dt);
        world.Look = LookInput.None;
        Assert.Equal(-4, world.Camera!.Value.Position.Z, 3);
        w.OnCommand("Hero", "close", Node(CameraIds.SetZoomLevel, "{\"shot\":{\"object\":\"Orbit\"},\"level\":0}"));
        w.OnCommand("Hero", "out", Node(CameraIds.SetZoomLevel, "{\"shot\":{\"object\":\"Orbit\"},\"level\":0.25,\"mode\":\"by\"}"));
        w.Send("close");
        Run(Dt);
        Assert.Equal(-2, world.Camera!.Value.Position.Z, 3);
        w.Send("out");
        Run(Dt);
        Assert.Equal(-3, world.Camera!.Value.Position.Z, 3);
        service.Shot("Orbit").Settings.ZoomSmooth = 0.2; // eases
        service.SetZoomLevel("Orbit", 1, false);
        Run(Dt);
        Assert.InRange(world.Camera!.Value.Position.Z, -3.5, -3.01);
        Run(2);
        Assert.Equal(-6, world.Camera!.Value.Position.Z, 2);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void AutoAlignTurnsBackBehindTheTargetAfterADelay()
    {
        world.Objects["Hero"].Rotation = Quat.Euler(0, 90, 0);
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Yaw = 0, Pitch = 10, AutoAlign = true, AlignDelay = 0.5, AlignSmooth = 0.05 }, Vec3.Zero);
        world.Look = new LookInput(0, 0);
        Run(0.3);
        Assert.Equal(0, service.Shot("Orbit").Yaw, 6); // still waiting
        Run(1);
        Assert.Equal(90, service.Shot("Orbit").Yaw, 1);
        Assert.Equal(10, service.Shot("Orbit").Pitch, 1);
    }

    [Fact]
    public void ChangingBetweenShotsThePlayerTurnsKeepsTheView()
    {
        world.AddShot("Main", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Yaw = 0, Pitch = 20, IsMain = true }, Vec3.Zero);
        world.AddShot("Aim", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Yaw = 0, Pitch = 0, Distance = 2, Side = 0.8 }, Vec3.Zero);
        world.AddShot("Still", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Yaw = 0, Pitch = 0, MatchView = false }, Vec3.Zero);
        world.Look = new LookInput(120, 0);
        Run(Dt);
        world.Look = LookInput.None;
        service.Change("Aim", Blend.Cut);
        Run(Dt);
        Assert.Equal(120, service.Shot("Aim").Yaw, 3);
        Assert.Equal(20, service.Shot("Aim").Pitch, 3);
        service.Change("Still", Blend.Cut);
        Run(Dt);
        Assert.Equal(0, service.Shot("Still").Yaw, 6);
    }

    [Fact]
    public void AWallBetweenMovesTheCameraInAndItEasesBackOut()
    {
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.ThirdPerson, Follow = "Hero", Distance = 6, Pitch = 0, WallRelease = 0.5 }, Vec3.Zero);
        world.Walls.Add((new Vec3(-5, 0, -3.5), new Vec3(5, 5, -3)));
        Run(Dt);
        double z = world.Camera!.Value.Position.Z;
        Assert.InRange(z, -3.3, -2.5);
        world.Walls.Clear();
        Run(0.1);
        Assert.True(world.Camera!.Value.Position.Z < z - 0.2, "eases out");
        Assert.True(world.Camera!.Value.Position.Z > -5.9, "not at once");
        Run(1);
        Assert.Equal(-6, world.Camera!.Value.Position.Z, 3);
    }

    [Fact]
    public void LockOnKeepsTheEnemyAndThePlayerInView()
    {
        world.Add("Enemy", new Vec3(10, 0, 0));
        world.AddShot("Lock", new ShotSettings { Kind = ShotKind.LockOn, Follow = "Hero", Distance = 4, Height = 1 }, Vec3.Zero);
        w.OnCommand("Hero", "lock", Node(CameraIds.SetLookAt, "{\"shot\":{\"object\":\"Lock\"},\"target\":{\"object\":\"Enemy\"}}"));
        w.Send("lock");
        Run(Dt);
        var pose = world.Camera!.Value;
        Assert.Equal(-4, pose.Position.X, 3); // behind the player, away from the enemy
        foreach (var target in new[] { new Vec3(0, 1.4, 0), new Vec3(10, 1.4, 0) })
            Assert.True(Vec3.Dot(pose.Rotation.Forward, (target - pose.Position).Normalized) > Math.Cos(30 * Math.PI / 180));
        w.OnCommand("Hero", "unlock", Node(CameraIds.ClearLookAt, ShotParam("Lock")));
        w.Send("unlock");
        Run(2);
        Assert.Equal(-4, world.Camera!.Value.Position.Z, 2); // behind the player's facing (+Z)
    }

    [Fact]
    public void FixedFirstPersonAndBounds()
    {
        world.Add("Statue", new Vec3(0, 0, 10));
        world.AddShot("Fixed", new ShotSettings { Kind = ShotKind.Fixed, LookAt = "Statue", LookHeight = 0, IsMain = true }, new Vec3(0, 0, 0));
        Run(Dt);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, Vec3.Forward) > 0.9999);

        world.Objects["Hero"].Position = new Vec3(5, 0, -5);
        world.AddShot("Eyes", new ShotSettings { Kind = ShotKind.FirstPerson, Follow = "Hero", EyeHeight = 1.7, Pitch = 0, Yaw = 90, MatchView = false }, Vec3.Zero);
        service.Change("Eyes", Blend.Cut);
        Run(Dt);
        Assert.Equal(new Vec3(5, 1.7, -5), world.Camera!.Value.Position);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, new Vec3(1, 0, 0)) > 0.9999);

        world.AddShot("Boxed", new ShotSettings { Kind = ShotKind.Follow, Follow = "Hero", Distance = 8, Height = 0, Bounds = (new Vec3(-10, 0, -8), new Vec3(10, 10, 10)) }, Vec3.Zero);
        service.Change("Boxed", Blend.Cut);
        Run(Dt);
        Assert.Equal(-8, world.Camera!.Value.Position.Z, 6);
    }

    [Fact]
    public void FirstPersonHeadBobsWhileWalkingAndLeansWhenStrafing()
    {
        world.AddShot("Eyes", new ShotSettings { Kind = ShotKind.FirstPerson, Follow = "Hero", EyeHeight = 1.6, Pitch = 0, BobAmount = 0.05, LeanAngle = 4 }, Vec3.Zero);
        Run(Dt);
        double low = double.MaxValue, high = double.MinValue;
        for (int i = 1; i <= 120; i++)
        {
            world.Objects["Hero"].Position = new Vec3(0, 0, i * 5 * Dt); // walks forward at 5 m/s
            Run(Dt);
            low = Math.Min(low, world.Camera!.Value.Position.Y);
            high = Math.Max(high, world.Camera!.Value.Position.Y);
        }
        Assert.InRange(high - low, 0.06, 0.11);
        Run(1); // stands still: the bob fades
        Assert.Equal(1.6, world.Camera!.Value.Position.Y, 3);

        var start = world.Objects["Hero"].Position;
        for (int i = 1; i <= 60; i++)
        {
            world.Objects["Hero"].Position = start + new Vec3(i * 5 * Dt, 0, 0); // strafes right
            Run(Dt);
        }
        Assert.True(world.Camera!.Value.Rotation.Right.Y < -Math.Sin(2 * Math.PI / 180), "leans into the strafe: its right side goes down");
    }

    [Fact]
    public void NoiseDriftsTheViewALittle()
    {
        world.AddShot("Hand", new ShotSettings { Kind = ShotKind.Fixed, NoiseAngle = 2, NoiseFrequency = 1 }, Vec3.Zero);
        double most = 0;
        for (int i = 0; i < 180; i++)
        {
            Run(Dt);
            double angle = Math.Acos(Math.Min(1, Vec3.Dot(world.Camera!.Value.Rotation.Forward, Vec3.Forward))) * 180 / Math.PI;
            most = Math.Max(most, angle);
        }
        Assert.InRange(most, 0.2, 2.9);
    }

    [Fact]
    public void ATrackFollowsTheTargetAlongItsPath()
    {
        var track = new ShotSettings { Kind = ShotKind.Track, Follow = "Hero", Damping = 0 };
        track.Path.AddRange(new[] { new Vec3(0, 3, -5), new Vec3(10, 3, -5), new Vec3(10, 3, 5) });
        world.AddShot("Track", track, Vec3.Zero);
        world.Objects["Hero"].Position = new Vec3(4, 0, 0);
        Run(Dt);
        Assert.Equal(new Vec3(4, 3, -5), world.Camera!.Value.Position);
        world.Objects["Hero"].Position = new Vec3(20, 0, 2);
        Run(Dt);
        Assert.Equal(new Vec3(10, 3, 2), world.Camera!.Value.Position);
    }

    [Fact]
    public void AnAnimationShotMovesAlongItsPathAndReportsTheEnd()
    {
        Fixed("Main", new Vec3(0, 5, 0), main: true);
        var dolly = new ShotSettings { Kind = ShotKind.Animation, Duration = 1, PathCurve = BlendCurve.Linear };
        dolly.Path.AddRange(new[] { new Vec3(0, 2, 0), new Vec3(10, 2, 0) });
        world.AddShot("Dolly", dolly, Vec3.Zero);
        w.On("Dolly", CameraIds.OnAnimationEnd, "{}", LogNode("cut!") + "," + Node(CameraIds.Revert, "{\"blend\":\"cut\"}"));
        Run(Dt);
        w.OnCommand("Hero", "roll", ChangeTo("Dolly"));
        w.Send("roll");
        Run(0.5);
        Assert.InRange(world.Camera!.Value.Position.X, 4.5, 5.5);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, new Vec3(1, 0, 0)) > 0.999, "looks along the path");
        Assert.Empty(w.Log);
        Run(0.6);
        Run(Dt);
        Assert.Equal(new[] { "cut!" }, w.Log);
        Assert.Equal("Main", service.Current!.Object);
        Assert.Equal(new Vec3(0, 5, 0), world.Camera!.Value.Position);
        w.Send("roll"); // starts over
        Run(Dt);
        Assert.InRange(world.Camera!.Value.Position.X, 0, 0.5);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void AnAnchorShotPeeksWithinLimitsAndSpringsBack()
    {
        world.AddShot("Post", new ShotSettings { Kind = ShotKind.Anchor, Yaw = 0, Pitch = 0, MaxYaw = 30, AutoAlign = true, AlignDelay = 0.5, AlignSmooth = 0.05 }, new Vec3(0, 2, 0));
        world.Look = new LookInput(90, 0);
        Run(Dt);
        world.Look = LookInput.None;
        Assert.Equal(new Vec3(0, 2, 0), world.Camera!.Value.Position);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, Quat.Euler(0, 30, 0).Forward) > 0.9999);
        Run(1.5);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, Vec3.Forward) > 0.9999);

        world.Objects["Hero"].Rotation = Quat.Euler(0, 90, 0);
        world.AddShot("Shoulder", new ShotSettings { Kind = ShotKind.Anchor, Follow = "Hero", Distance = 1, Height = 1.6, Side = 0.5, Pitch = 0, Damping = 0 }, Vec3.Zero);
        service.Change("Shoulder", Blend.Cut);
        Run(Dt);
        var p = world.Camera!.Value.Position; // anchored behind the hero's right shoulder, looking where the hero faces
        Assert.Equal(-1, p.X, 3);
        Assert.Equal(1.6, p.Y, 3);
        Assert.Equal(-0.5, p.Z, 3);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, new Vec3(1, 0, 0)) > 0.9999);
    }

    [Fact]
    public void AGroupShotFramesAllItsTargets()
    {
        world.Add("P1", new Vec3(-6, 0, 0));
        world.Add("P2", new Vec3(6, 0, 4));
        var group = new ShotSettings { Kind = ShotKind.Group, LookHeight = 0, Damping = 0, Distance = 2 };
        group.Targets.Add("P1");
        world.AddShot("Group", group, Vec3.Zero, Quat.Euler(30, 0, 0));
        w.OnCommand("Hero", "add", Node(CameraIds.SetLookAt, "{\"shot\":{\"object\":\"Group\"},\"target\":{\"object\":\"P2\"}}"));
        w.Send("add");
        Run(Dt);
        var pose = world.Camera!.Value;
        double half = 30 * Math.PI / 180; // fov 60
        foreach (var p in new[] { new Vec3(-6, 0, 0), new Vec3(6, 0, 4) })
            Assert.True(Vec3.Dot(pose.Rotation.Forward, (p - pose.Position).Normalized) > Math.Cos(half), p.ToString());
        Assert.True(Vec3.Dot(pose.Rotation.Forward, Quat.Euler(30, 0, 0).Forward) > 0.9999);
    }

    [Fact]
    public void ShakeIsRepeatableAndFadesOut()
    {
        double[] Record(int seed)
        {
            var other = new TestWorld(c => CameraNodes.AddTo(c));
            var s = CameraService.Of(other.Host);
            s.Seed = seed;
            var simple = (SimpleCameraWorld)s.World;
            simple.AddShot("A", new ShotSettings { Kind = ShotKind.Fixed }, Vec3.Zero);
            other.OnCommand("A", "boom", Node(CameraIds.Shake, "{\"preset\":\"explosion\"}"));
            other.Tick(1, Dt);
            other.Send("boom");
            var xs = new double[30];
            for (int i = 0; i < xs.Length; i++)
            {
                other.Tick(1, Dt);
                xs[i] = simple.Camera!.Value.Position.X;
            }
            other.Tick(120, Dt);
            Assert.Equal(0, s.Trauma);
            Assert.Equal(Vec3.Zero, simple.Camera!.Value.Position);
            return xs;
        }
        var a = Record(7);
        Assert.Equal(a, Record(7));
        Assert.NotEqual(a, Record(8));
        Assert.Contains(a, x => Math.Abs(x) > 0.05);
    }

    [Fact]
    public void KickTurnsUpAndRecovers()
    {
        Fixed("A", Vec3.Zero);
        w.OnCommand("A", "kick", Node(CameraIds.Kick, "{\"pitch\":5,\"fov\":4,\"recover\":0.2}"));
        Run(Dt);
        w.Send("kick");
        Run(Dt);
        Assert.True(world.Camera!.Value.Rotation.Forward.Y > 0.05);
        Assert.True(world.Camera!.Value.Fov > 62);
        Run(0.5);
        Assert.Equal(60, world.Camera!.Value.Fov, 2);
        Assert.Equal(0, world.Camera!.Value.Rotation.Forward.Y, 3);
    }

    [Fact]
    public void FieldOfViewWaitsUntilItArrives()
    {
        Fixed("A", Vec3.Zero);
        w.OnCommand("A", "zoom", Node(CameraIds.Zoom, "{\"shot\":{\"object\":\"A\"},\"fov\":30,\"duration\":0.5,\"curve\":\"linear\"}") + "," + LogNode("zoomed"));
        Run(Dt);
        w.Send("zoom");
        Run(0.25);
        Assert.InRange(world.Camera!.Value.Fov, 43, 47);
        Assert.Empty(w.Log);
        Run(0.3);
        Assert.Equal(30, world.Camera!.Value.Fov, 6);
        Assert.Equal(new[] { "zoomed" }, w.Log);
    }

    [Fact]
    public void ShotTriggersAndConditions()
    {
        Fixed("A", Vec3.Zero, main: true);
        Fixed("B", new Vec3(1, 0, 0));
        w.On("A", CameraIds.OnActivate, "{}", LogNode("A shown"));
        w.On("A", CameraIds.OnDeactivate, "{}", LogNode("A hidden"));
        w.On("B", CameraIds.OnActivate, "{}", LogNode("B shown"));
        w.On("B", CameraIds.OnDeactivate, "{}", LogNode("B hidden"));
        w.OnCommand("B", "check",
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(CameraIds.IsCurrent, ShotParam("B")) + "],\"then\":[" + LogNode("B is shown") + "]}}," +
            LogSignal("{\"signal\":\"" + CameraIds.Current + "\",\"params\":{}}"));
        Run(Dt);
        service.Change("B");
        w.Send("check");
        service.Revert();
        w.Send("check");
        Run(Dt);
        Assert.Equal(new[] { "A shown", "A hidden", "B shown", "B is shown", "B", "B hidden", "A shown", "A" }, w.Log);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void AnObjectThatIsNotAShotIsAnError()
    {
        w.OnCommand("Hero", "go", ChangeTo("Hero"));
        w.Send("go");
        Run(Dt);
        Assert.Contains(w.Errors, e => e.Contains("not a camera shot"));
    }
}
