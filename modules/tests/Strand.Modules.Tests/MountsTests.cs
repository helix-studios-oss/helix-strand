using System;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Mounts;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

/// <summary>The Mounts module (spec mounts-v0).</summary>
public class MountsTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => MountsNodes.AddTo(CharacterNodes.AddTo(c)));
    MountsService Service => MountsService.Of(w.Host);
    CharacterService Chars => CharacterService.Of(w.Host);
    SimpleCharacterWorld Bodies => (SimpleCharacterWorld)Chars.World;
    SimpleMountsWorld World => (SimpleMountsWorld)Service.World;

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    /// <summary>The hero standing left of a horse that faces +Z.</summary>
    MountState Stable(Vec3? hero = null, MountSettings? settings = null)
    {
        Bodies.Add("Hero", hero ?? new Vec3(-0.9, 0, 0.4), new CharacterSettings(), player: true);
        Bodies.Bodies["Hero"].Forward = new Vec3(1, 0, 0);
        World.Add("Horse", Vec3.Zero, 0, settings);
        Run(Dt);
        return Service.Mount("Horse");
    }

    void Hold(Vec3 move, bool sprint = false, bool jump = false, bool crouch = false) =>
        Bodies.Bodies["Hero"].Input = new CharacterInput(move, jump, sprint, crouch);

    Vec3 HeroAt => Bodies.Bodies["Hero"].Position;
    Vec3 HorseAt => World.Bodies["Horse"].Position;

    // ---- the model

    [Fact]
    public void AGaitIsKeptALittlePastItsBorder()
    {
        var p = new MountProfile();
        Assert.Equal(Gait.Idle, p.GaitAt(0.1, Gait.Idle));
        Assert.Equal(Gait.Walk, p.GaitAt(0.5, Gait.Idle));
        double border = (p.WalkSpeed + p.TrotSpeed) / 2;
        Assert.Equal(Gait.Walk, p.GaitAt(border + 0.05, Gait.Walk));     // within the slack
        Assert.Equal(Gait.Trot, p.GaitAt(border + 0.3, Gait.Walk));
        Assert.Equal(Gait.Trot, p.GaitAt(border - 0.05, Gait.Trot));     // and back down only past it
        Assert.Equal(Gait.Gallop, p.GaitAt(12, Gait.Idle));
        Assert.Equal(Gait.Walk, p.GaitAt(-1.2, Gait.Idle));              // backing up walks
    }

    [Fact]
    public void ItCantersAtFullThrottleGallopsOnItsBreathAndRunsOut()
    {
        var p = new MountProfile { StaminaMax = 20, GallopCost = 10, RecoverTo = 10, RegenDelay = 0.5, StaminaRegen = 20 };
        var m = new MountLocomotion(p);
        bool? exhausted = null;
        m.ExhaustedChanged += e => exhausted = e;
        for (int i = 0; i < 180; i++) m.Tick(new MountCommand(1, 0), true, Dt);
        Assert.Equal(p.CanterSpeed, m.Speed, 3);
        Assert.Equal(Gait.Canter, m.Gait);
        for (int i = 0; i < 180 && !m.Exhausted; i++) m.Tick(new MountCommand(1, 0, sprint: true), true, Dt);
        Assert.True(m.Exhausted);
        Assert.True(exhausted);
        Assert.Equal(0, m.Stamina, 3);
        for (int i = 0; i < 60; i++) m.Tick(new MountCommand(1, 0, sprint: true), true, Dt);
        Assert.False(m.Sprinting);                                       // out of breath it cannot gallop
        Assert.True(m.Speed <= p.CanterSpeed + 1e-6);
        for (int i = 0; i < 120 && m.Exhausted; i++) m.Tick(new MountCommand(1, 0), true, Dt);
        Assert.False(m.Exhausted);
        Assert.False(exhausted);
    }

    [Fact]
    public void ItTurnsOnTheSpotFasterThanAtAGallopAndLeansIntoTheTurn()
    {
        var standing = new MountLocomotion(new MountProfile());
        standing.Tick(new MountCommand(0, 1), true, 0.5);
        Assert.Equal(60, standing.Heading, 3);                           // 120 degrees a second on the spot
        Assert.True(standing.Lean > 0.9);
        var galloping = new MountLocomotion(new MountProfile { Acceleration = 100 });
        galloping.Tick(new MountCommand(1, 0, sprint: true), true, 1);
        double before = galloping.Heading;
        galloping.Tick(new MountCommand(1, 1, sprint: true), true, 0.5);
        Assert.Equal(32.5, galloping.Heading - before, 3);               // 65 degrees a second at a gallop
    }

    [Fact]
    public void AJumpRisesToItsHeightAndLandsAfterItsTime()
    {
        var p = new MountProfile();
        var m = new MountLocomotion(p);
        int jumps = 0, lands = 0;
        m.Jumped += () => jumps++;
        m.Landed += _ => lands++;
        double y = 0, top = 0, air = 0;
        var step = m.Tick(new MountCommand(0, 0, jump: true), true, Dt);
        y += step.Vertical;
        while (m.Airborne && air < 3)
        {
            air += Dt;
            step = m.Tick(MountCommand.None, y <= 0 && m.VerticalVelocity <= 0, Dt);
            y += step.Vertical;
            top = Math.Max(top, y);
            if (y < 0) y = 0;
        }
        Assert.Equal(1, jumps);
        Assert.Equal(1, lands);
        Assert.InRange(top, p.JumpHeight - 0.02, p.JumpHeight + 0.02);
        Assert.InRange(air, p.JumpSeconds - 0.05, p.JumpSeconds + 0.05);
        m.Tick(new MountCommand(0, 0, jump: true), true, Dt);
        Assert.False(m.Airborne);                                        // rests between jumps
    }

    [Fact]
    public void TheStickTurnsOnTheSpotFromAStandAndReinsBackUp()
    {
        var behind = MountSteering.Toward(0, new Vec3(0, 0, -1), 0);
        Assert.Equal(0, behind.Throttle);
        Assert.Equal(1, behind.Steer, 3);                                // straight behind: the reins all the way
        var ahead = MountSteering.Toward(0, new Vec3(0, 0, 1), 3, sprint: true);
        Assert.Equal(1, ahead.Throttle, 6);
        Assert.True(ahead.Sprint);
        var back = MountSteering.Reins(0, new Vec3(0, 0, -1));
        Assert.Equal(-1, back.Throttle, 6);
        Assert.Equal(0, MountSteering.Toward(0, new Vec3(0.05, 0, 0.05), 0).Throttle);   // under the dead zone
    }

    [Fact]
    public void ThePhaseLockCatchesUpTheShortWayRound()
    {
        Assert.Equal(0.1, PhaseLock.Error(0.6, 0.5), 6);
        Assert.Equal(-0.2, PhaseLock.Error(0.9, 0.1), 6);                // the leader is behind, round the end
        Assert.Equal(1.4, PhaseLock.Rate(0.6, 0.5), 6);
        Assert.Equal(1.5, PhaseLock.Rate(0.9, 0.5), 6);                  // capped
    }

    [Fact]
    public void ARideGetsOffOnlyOnceTheMountStopped()
    {
        var s = new RidingSession();
        var phases = new System.Collections.Generic.List<RidePhase>();
        s.PhaseChanged += (_, to) => phases.Add(to);
        Assert.True(s.BeginMount(MountSide.Left, 1));
        Assert.False(s.BeginMount(MountSide.Right, 1));
        s.Tick(1.01);
        Assert.Equal(RidePhase.Riding, s.Phase);
        Assert.True(s.RequestDismount());
        Assert.False(s.HasReins);
        Assert.False(s.TryDismount(MountSide.Left, 1, 3, false, 0.6));
        Assert.True(s.TryDismount(MountSide.Right, 1, 0.2, false, 0.6));
        Assert.Equal(MountSide.Right, s.Side);
        s.Tick(1.01);
        Assert.Equal(new[] { RidePhase.Mounting, RidePhase.Riding, RidePhase.Dismounting, RidePhase.None }, phases);
    }

    [Fact]
    public void ATrackSamplesItsPointsAndTheArcEndsOnTheSeat()
    {
        var arc = MountTrack.Arc(new Vec3(-0.5, -0.8, 0), 90, 1.5);
        Assert.Equal(new Vec3(-0.5, -0.8, 0), arc.Start);
        Assert.Equal(Vec3.Zero, arc.End);
        Assert.Equal(90, arc.StartYaw);
        arc.Sample(1, 2, out var end, out double yaw);
        Assert.Equal(0, end.Length, 6);
        Assert.Equal(0, yaw, 6);
        var off = MountTrack.Arc(new Vec3(0.5, -0.8, 0), -90, 1, reversed: true);
        Assert.Equal(Vec3.Zero, off.Start);
        Assert.Equal(1, MountTrack.Settle(0, 0.2));
        Assert.Equal(0, MountTrack.Settle(0.2, 0.2));
        var starts = new[] { new Vec3(-1, 0, 0), new Vec3(1, 0, 0), new Vec3(0, 0, -2) };
        Assert.True(MountSidePicker.Nearest(new Vec3(0.8, 0, 0.3), starts, new[] { true, true, true }, out var side));
        Assert.Equal(MountSide.Right, side);
        Assert.True(MountSidePicker.Nearest(new Vec3(0.8, 0, 0.3), starts, new[] { true, false, true }, out side));
        Assert.Equal(MountSide.Left, side);
        Assert.True(MountSidePicker.ForDismount(MountSide.Left, new[] { false, false, true }, out side));
        Assert.Equal(MountSide.Back, side);
        Assert.False(MountSidePicker.ForDismount(MountSide.Left, new[] { false, false, false }, out _));
    }

    [Fact]
    public void ACalledMountComesAndGivesUpWhenStuck()
    {
        var call = new MountCall(2.4, 7, 20, 2.5);
        call.Call(new Vec3(0, 0, -30));
        var far = call.Tick(new Vec3(0, 0, -30), 0, 0, Vec3.Zero, Dt);
        Assert.Equal(1, far.Throttle, 6);
        Assert.True(far.Sprint);                                         // a gallop from far away
        var near = call.Tick(new Vec3(0, 0, -5), 0, 3, Vec3.Zero, Dt);
        Assert.True(near.Throttle < 1 && near.Throttle > 0.3);
        call.Tick(new Vec3(0, 0, -2), 0, 1, Vec3.Zero, Dt);
        Assert.Equal(CallState.Arrived, call.State);
        call.Call(new Vec3(0, 0, -30));
        for (int i = 0; i < 200; i++) call.Tick(new Vec3(0, 0, -30), 0, 0, Vec3.Zero, Dt);
        Assert.Equal(CallState.GaveUp, call.State);
    }

    [Fact]
    public void TheAnimationKeepsAJumpOnItsArcAndGrazesWhenLeftAlone()
    {
        var model = new MountLocomotion(new MountProfile());
        var poses = new MountPoses(new MountAnimationSettings { GrazeAfter = 1 });
        model.Jumped += () => poses.OnJumped(model);
        model.Landed += _ => poses.OnLanded();
        double y = 0;
        y += model.Tick(new MountCommand(0, 0, jump: true), true, Dt).Vertical;
        poses.Tick(model, Dt);
        Assert.Equal(MountPose.JumpSlow, poses.Pose);
        double take = poses.Settings.JumpSlow.TakeOff, land = poses.Settings.JumpSlow.Land;
        Assert.True(poses.JumpTime >= take && poses.JumpTime < land);
        while (model.Airborne)
        {
            y += model.Tick(MountCommand.None, y <= 0 && model.VerticalVelocity <= 0, Dt).Vertical;
            if (y < 0) y = 0;
            poses.Tick(model, Dt);
        }
        Assert.InRange(poses.JumpTime, land - 0.03, land + 0.03);
        for (int i = 0; i < 36; i++)
        {
            model.Tick(MountCommand.None, true, Dt);
            poses.Tick(model, Dt);
        }
        Assert.Equal(MountPose.Move, poses.Pose);                        // the landing played out
        for (int i = 0; i < 70; i++)
        {
            model.Tick(MountCommand.None, true, Dt);
            poses.Tick(model, Dt);
        }
        Assert.Equal(MountPose.Graze, poses.Pose);
        Assert.True(poses.Gesture(MountPose.Neigh, model));
        Assert.True(poses.Gesturing);
    }

    // ---- riding

    [Fact]
    public void AHeroGetsOnFromTheNearestSideAndRidesTheMount()
    {
        var horse = Stable();
        w.On("Hero", MountsIds.OnMount, "{}", LogNode("hero seated"));
        w.On("Horse", MountsIds.OnMount, "{}", LogNode("horse ridden"));
        Assert.True(Service.GetOn("Hero"));
        Assert.Equal(RidePhase.Mounting, horse.Phase);
        Assert.Equal(MountSide.Left, horse.Side);
        Assert.Same(Service, Chars.Character("Hero").Controller);
        Assert.False(Service.GetOn("Hero"));
        Run(1.7);
        Assert.Equal(RidePhase.Riding, horse.Phase);
        Assert.Contains("hero seated", w.Log);
        Assert.Contains("horse ridden", w.Log);
        var seat = World.SeatRoot("Horse", "Hero");
        Assert.True((HeroAt - seat).Length < 1e-6);                     // on the saddle

        Hold(new Vec3(0, 0, 1), sprint: true);
        Run(3);
        Assert.Equal(Gait.Gallop, horse.Model.Gait);
        Assert.True(HorseAt.Z > 15);
        Assert.True((HeroAt - World.SeatRoot("Horse", "Hero")).Length < 1e-6);  // carried along
        Assert.Equal(new[] { RidePhase.Mounting, RidePhase.Riding }, World.Shown.Select(s => s.Phase));
    }

    [Fact]
    public void GettingOffWaitsForTheMountToStopAndGivesTheBodyBack()
    {
        var horse = Stable();
        Service.GetOn("Hero");
        Run(1.7);
        Hold(new Vec3(0, 0, 1));
        Run(1.5);
        w.On("Hero", MountsIds.OnDismount, "{}", "{\"type\":\"core.debug.log@1\",\"params\":{\"text\":{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"how\"}}}}");
        Assert.True(Service.GetOff("Hero"));
        Run(0.1);
        Assert.Equal(RidePhase.Riding, horse.Phase);                     // still moving: the rider lost the reins and it slows down
        Assert.True(horse.Session.DismountPending);
        Run(2);
        Assert.Equal(RidePhase.None, horse.Phase);
        Assert.Null(Chars.Character("Hero").Controller);
        Assert.Null(Service.MountOf("Hero"));
        Assert.Contains("got-off", w.Log);
        Assert.True(HeroAt.Y < 0.01);                                    // on the ground
        var local = MountMath.Rotate(HeroAt - HorseAt, -horse.Model.Heading);
        Assert.True(local.X < -0.6);                                     // beside it, on the left, clear of its body
    }

    [Fact]
    public void ABlockedSideGetsOnFromAnotherAndABoxedInMountRefuses()
    {
        var horse = Stable();
        Bodies.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-2, 0, -1), new Vec3(-0.6, 3, 1.5)));   // a wall on its left
        Bodies.Bodies["Hero"].Position = new Vec3(0, 0, -2.2);                                         // behind it
        Assert.True(Service.GetOn("Hero"));
        Assert.Equal(MountSide.Back, horse.Side);
        Service.ThrowOff("Hero");
        Bodies.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(0.6, 0, -1), new Vec3(2, 3, 1.5)));
        Bodies.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-1, 0, -3), new Vec3(1, 3, -1.2)));
        Bodies.Bodies["Hero"].Position = new Vec3(0, 0, 2.5);
        Assert.False(Service.GetOn("Hero"));
    }

    [Fact]
    public void AMountTooFarOrMovingCannotBeMounted()
    {
        var horse = Stable(new Vec3(-6, 0, 0));
        Assert.False(Service.GetOn("Hero"));
        Bodies.Bodies["Hero"].Position = new Vec3(-0.9, 0, 0.4);
        Service.Jump("Horse");
        Run(0.1);
        Assert.True(horse.Model.Airborne);
        Assert.False(Service.GetOn("Hero"));
    }

    [Fact]
    public void AWhistleBringsTheNearestFreeMount()
    {
        Bodies.Add("Hero", new Vec3(0, 0, 30), new CharacterSettings(), player: true);
        World.Add("Horse", Vec3.Zero, 90);
        World.Add("Far Horse", new Vec3(0, 0, 200));
        w.On("Hero", MountsIds.OnCall, "{\"state\":\"arrived\"}", LogNode("it came"));
        World.Buttons = rider => new RiderButtons(false, true);
        Run(Dt);
        World.Buttons = null;
        Assert.DoesNotContain("it came", w.Log);                         // "coming" does not match "arrived"
        var horse = Service.Mount("Horse");
        Assert.True(horse.IsCalled);
        Assert.Equal(MountPose.Neigh, horse.Poses.Pose);                 // it answers first
        Assert.False(Service.Mount("Far Horse").IsCalled);
        Run(12);
        Assert.Contains("it came", w.Log);
        Assert.True((HorseAt - HeroAt).Flat.Length <= horse.Settings.ArriveRadius + 0.5);
        Assert.Equal(CallState.Arrived, horse.Call.State);
    }

    [Fact]
    public void TheMountButtonGetsOnAndOffAndCrouchKeepsItToAWalk()
    {
        var horse = Stable();
        World.Buttons = rider => new RiderButtons(true, false);
        Run(Dt);
        World.Buttons = null;
        Assert.Equal(RidePhase.Mounting, horse.Phase);
        Run(1.7);
        Hold(new Vec3(0, 0, 1), crouch: true);
        Run(Dt);
        Hold(new Vec3(0, 0, 1));
        Run(2);
        Assert.True(horse.Calm);
        Assert.Equal(horse.Model.Profile.WalkSpeed, horse.Model.Speed, 3);
        Hold(Vec3.Zero);
        World.Buttons = rider => new RiderButtons(true, false);
        Run(Dt);
        World.Buttons = null;
        Run(2);
        Assert.Equal(RidePhase.None, horse.Phase);
    }

    [Fact]
    public void AWallStopsTheMount()
    {
        var horse = Stable();
        Bodies.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(-3, 0, 6), new Vec3(3, 3, 7)));
        Service.GetOn("Hero");
        Run(1.7);
        Hold(new Vec3(0, 0, 1));
        Run(4);
        Assert.True(HorseAt.Z < 6 - 0.9);
        Assert.True(horse.Model.Speed < 1);
    }

    [Fact]
    public void ThrowOffEndsTheRideAndDropsTheRiderLimp()
    {
        var horse = Stable();
        w.On("Horse", MountsIds.OnDismount, "{}", "{\"type\":\"core.debug.log@1\",\"params\":{\"text\":{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"how\"}}}}");
        Service.GetOn("Hero");
        Run(1.7);
        w.OnCommand("Horse", "buck", "{\"type\":\"" + MountsIds.ThrowOff + "\",\"params\":{}}");
        w.Send("buck");
        Run(Dt);
        Assert.Equal(RidePhase.None, horse.Phase);
        Assert.Contains("thrown", w.Log);
        Assert.True(Chars.Character("Hero").Ragdoll);
        Assert.True(horse.IsFree);
    }

    [Fact]
    public void TheNodesAskAndAnswer()
    {
        var horse = Stable();
        w.OnCommand("Hero", "ride", "{\"type\":\"" + MountsIds.GetOn + "\",\"params\":{\"mount\":{\"object\":\"Horse\"}}}");
        w.OnCommand("Hero", "check",
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[{\"type\":\"" + MountsIds.RiderIs + "\",\"params\":{\"state\":\"riding\"}}]," +
            "\"then\":[" + LogNode("riding") + "]}}," +
            LogSignal("{\"signal\":\"" + MountsIds.GaitOf + "\",\"params\":{\"mount\":{\"object\":\"Horse\"}}}") + "," +
            LogSignal("{\"signal\":\"" + MountsIds.Breath + "\",\"params\":{\"mount\":{\"object\":\"Horse\"}}}"));
        w.Send("ride");
        Run(1.7);
        Hold(new Vec3(0, 0, 1));
        Run(2);
        w.Send("check");
        Run(Dt);
        Assert.Empty(w.Errors);
        Assert.Contains("riding", w.Log);
        Assert.Contains("canter", w.Log);
        Assert.Contains("1", w.Log);
        Assert.False(horse.IsFree);
    }
}
