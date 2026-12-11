using System;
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

    void Run(double seconds) => w.Tick(Math.Max(1, (int)Math.Round(seconds / Dt)), Dt);

    ShotSettings Fixed(string name, Vec3 at, int priority = 10, bool live = false)
    {
        var s = new ShotSettings { Kind = ShotKind.Fixed, Priority = priority, StartLive = live };
        world.AddShot(name, s, at);
        return s;
    }

    [Fact]
    public void TheLiveShotWithTheHighestPriorityIsShown()
    {
        Fixed("Wide", new Vec3(0, 5, -10), priority: 0, live: true);
        Fixed("Close", new Vec3(0, 2, -3), priority: 10);
        Fixed("Other", new Vec3(5, 2, -3), priority: 10);
        w.On("Camera", CameraIds.OnShotChange, "{}", LogSignal("{\"signal\":\"core.text.concat@1\",\"params\":{\"parts\":[" + Arg("from") + ",\" -> \"," + Arg("to") + "]}}"));
        Run(Dt);
        Assert.Equal("Wide", service.Current!.Object);
        Assert.Equal(new Vec3(0, 5, -10), world.Camera!.Value.Position);

        w.OnCommand("Camera", "close", Node(CameraIds.Activate, "{\"shot\":{\"object\":\"Close\"},\"blend\":\"cut\"}"));
        w.OnCommand("Camera", "other", Node(CameraIds.Activate, "{\"shot\":{\"object\":\"Other\"},\"blend\":\"cut\"}"));
        w.OnCommand("Camera", "release", Node(CameraIds.Release, "{\"shot\":{\"object\":\"Other\"},\"blend\":\"cut\"}"));
        w.Send("close");
        Run(Dt);
        Assert.Equal(new Vec3(0, 2, -3), world.Camera!.Value.Position);
        w.Send("other");
        Run(Dt);
        Assert.Equal("Other", service.Current!.Object); // same priority: the one made live last
        w.Send("release");
        Run(Dt);
        Assert.Equal("Close", service.Current!.Object);
        Assert.Equal(new[] { " -> Wide", "Wide -> Close", "Close -> Other", "Other -> Close" }, w.Log);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void ChangingShotBlendsWithTheCurveAndReportsTheEnd()
    {
        Fixed("A", new Vec3(0, 0, 0), live: true);
        Fixed("B", new Vec3(10, 0, 0), priority: 0);
        w.On("Camera", CameraIds.OnBlendEnd, "{}", LogNode("blend done"));
        w.OnCommand("Camera", "b", Node(CameraIds.Activate, "{\"shot\":{\"object\":\"B\"},\"blend\":\"linear\",\"duration\":1}") + "," +
                                   Node(CameraIds.SetPriority, "{\"shot\":{\"object\":\"B\"},\"priority\":20}"));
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
        Fixed("A", new Vec3(0, 0, 0), live: true);
        var b = Fixed("B", new Vec3(10, 0, 0), priority: 20);
        b.BlendIn = new Blend(4, BlendCurve.Linear);
        Run(Dt);
        service.Activate("B");
        Run(1);
        Assert.InRange(world.Camera!.Value.Position.X, 2, 3); // 1 s of 4
        service.BlendOverrides.Add(("B", "A", Blend.Cut));
        service.Release("B");
        Run(Dt);
        Assert.Equal(0, world.Camera!.Value.Position.X, 6);
        Assert.False(service.IsBlending);
    }

    [Fact]
    public void AFollowShotStaysBehindTheTargetAndCatchesUp()
    {
        world.AddShot("Cam", new ShotSettings { Kind = ShotKind.Follow, Follow = "Hero", Distance = 5, Height = 1, StartLive = true, Damping = 0.2 }, Vec3.Zero);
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
    public void OrbitTurnsWithLookInputKeepsPitchInRangeAndSwitchesShoulder()
    {
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.Orbit, Follow = "Hero", Distance = 4, Pitch = 0, Yaw = 0, Side = 0.6, StartLive = true, MaxPitch = 60 }, Vec3.Zero);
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
    public void AWallBetweenMovesTheCameraInAndItEasesBackOut()
    {
        world.AddShot("Orbit", new ShotSettings { Kind = ShotKind.Orbit, Follow = "Hero", Distance = 6, Pitch = 0, StartLive = true, WallRelease = 0.5 }, Vec3.Zero);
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
        world.AddShot("Lock", new ShotSettings { Kind = ShotKind.LockOn, Follow = "Hero", Distance = 4, Height = 1, StartLive = true }, Vec3.Zero);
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
    public void FixedTrackFirstPersonAndBounds()
    {
        world.Add("Statue", new Vec3(0, 0, 10));
        world.AddShot("Fixed", new ShotSettings { Kind = ShotKind.Fixed, LookAt = "Statue", LookHeight = 0, Priority = 4, StartLive = true }, new Vec3(0, 0, 0));
        Run(Dt);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, Vec3.Forward) > 0.9999);

        world.AddShot("Track", new ShotSettings { Kind = ShotKind.Track, Follow = "Hero", LookHeight = 0, AimDamping = 0, Priority = 5, StartLive = true }, new Vec3(0, 0, -5));
        world.Objects["Hero"].Position = new Vec3(5, 0, -5);
        service.Activate("Track", Blend.Cut);
        Run(Dt);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, new Vec3(1, 0, 0)) > 0.9999);

        world.AddShot("Eyes", new ShotSettings { Kind = ShotKind.FirstPerson, Follow = "Hero", EyeHeight = 1.7, Pitch = 0, Yaw = 90, Priority = 6, StartLive = true }, Vec3.Zero);
        service.Activate("Eyes", Blend.Cut);
        Run(Dt);
        Assert.Equal(new Vec3(5, 1.7, -5), world.Camera!.Value.Position);
        Assert.True(Vec3.Dot(world.Camera!.Value.Rotation.Forward, new Vec3(1, 0, 0)) > 0.9999);

        world.AddShot("Boxed", new ShotSettings { Kind = ShotKind.Follow, Follow = "Hero", Distance = 8, Height = 0, Priority = 7, Bounds = (new Vec3(-10, 0, -8), new Vec3(10, 10, 10)) }, Vec3.Zero);
        service.Activate("Boxed", Blend.Cut);
        Run(Dt);
        Assert.Equal(-8, world.Camera!.Value.Position.Z, 6);
    }

    [Fact]
    public void ARailFollowsTheTargetAlongItsPath()
    {
        var rail = new ShotSettings { Kind = ShotKind.Rail, Follow = "Hero", Damping = 0, StartLive = true };
        rail.Path.AddRange(new[] { new Vec3(0, 3, -5), new Vec3(10, 3, -5), new Vec3(10, 3, 5) });
        world.AddShot("Rail", rail, Vec3.Zero);
        world.Objects["Hero"].Position = new Vec3(4, 0, 0);
        Run(Dt);
        Assert.Equal(new Vec3(4, 3, -5), world.Camera!.Value.Position);
        world.Objects["Hero"].Position = new Vec3(20, 0, 2);
        Run(Dt);
        Assert.Equal(new Vec3(10, 3, 2), world.Camera!.Value.Position);
    }

    [Fact]
    public void AGroupShotFramesAllItsTargets()
    {
        world.Add("P1", new Vec3(-6, 0, 0));
        world.Add("P2", new Vec3(6, 0, 4));
        var group = new ShotSettings { Kind = ShotKind.Group, LookHeight = 0, Damping = 0, StartLive = true, Distance = 2 };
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
            simple.AddShot("A", new ShotSettings { Kind = ShotKind.Fixed, StartLive = true }, Vec3.Zero);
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
        Fixed("A", Vec3.Zero, live: true);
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
    public void ZoomWaitsUntilTheFieldOfViewArrives()
    {
        Fixed("A", Vec3.Zero, live: true);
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
        Fixed("A", Vec3.Zero, live: true);
        Fixed("B", new Vec3(1, 0, 0), priority: 0);
        w.On("B", CameraIds.OnLive, "{}", LogNode("B live"));
        w.On("B", CameraIds.OnNotLive, "{}", LogNode("B released"));
        w.OnCommand("B", "check",
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(CameraIds.IsLive, ShotParam("B")) + "],\"then\":[" + LogNode("is live") + "]}}," +
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(CameraIds.IsCurrent, ShotParam("B")) + "],\"then\":[" + LogNode("is shown") + "]}}," +
            LogSignal("{\"signal\":\"" + CameraIds.Current + "\",\"params\":{}}"));
        Run(Dt);
        service.Activate("B");
        w.Send("check");
        service.Release("B");
        Run(Dt);
        Assert.Equal(new[] { "B live", "is live", "A", "B released" }, w.Log);
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void AnObjectThatIsNotAShotIsAnError()
    {
        w.OnCommand("Hero", "go", Node(CameraIds.Activate, ShotParam("Hero")));
        w.Send("go");
        Run(Dt);
        Assert.Contains(w.Errors, e => e.Contains("not a camera shot"));
    }
}
