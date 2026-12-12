using System;
using Strand.Modules.Character;

namespace Strand.Modules.Mounts
{
    /// <summary>How a mount moves its legs, slowest to fastest. Which one it is on comes from its speed.</summary>
    public enum Gait
    {
        Idle = 0,
        Walk = 1,
        Trot = 2,
        Canter = 3,
        Gallop = 4,
    }

    /// <summary>From where a rider gets on, or to where it gets off.</summary>
    public enum MountSide
    {
        Left = 0,
        Right = 1,
        Back = 2,
    }

    /// <summary>Where a rider is with its mount.</summary>
    public enum RidePhase
    {
        None,
        Mounting,
        Riding,
        Dismounting,
    }

    /// <summary>How the stick is read while riding.</summary>
    public enum MountControl
    {
        /// <summary>The mount turns to where the stick points and goes there (the stick is already turned by the camera).</summary>
        Direction,

        /// <summary>Forward and back are the throttle, sideways the reins: backing up is possible.</summary>
        Reins,
    }

    /// <summary>What a mount's body is doing, as its animation sees it. Its rider plays the same.</summary>
    public enum MountPose
    {
        /// <summary>Standing, walking, galloping, turning: one blend by speed and turn.</summary>
        Move = 0,
        Jump = 1,
        /// <summary>A jump from a stand or a walk.</summary>
        JumpSlow = 2,
        Fall = 3,
        Land = 4,
        Neigh = 5,
        Shake = 6,
        Graze = 7,
    }

    /// <summary>What whoever drives a mount (a rider, a call, a script) wants of it for one step.</summary>
    public readonly struct MountCommand
    {
        public MountCommand(double throttle, double steer, bool sprint = false, bool calm = false, bool jump = false)
        {
            Throttle = MountMath.Clamp(throttle, -1, 1);
            Steer = MountMath.Clamp(steer, -1, 1);
            Sprint = sprint;
            Calm = calm;
            Jump = jump;
        }

        /// <summary>-1 (back up) .. 1 (full ahead).</summary>
        public double Throttle { get; }

        /// <summary>-1 (left) .. 1 (right).</summary>
        public double Steer { get; }

        /// <summary>Gallop while there is breath for it.</summary>
        public bool Sprint { get; }

        /// <summary>Keep to a walk.</summary>
        public bool Calm { get; }

        /// <summary>True on the step the jump is asked for.</summary>
        public bool Jump { get; }

        public static MountCommand None => default;

        public bool IsIdle => Math.Abs(Throttle) < 1e-4 && Math.Abs(Steer) < 1e-4 && !Jump;
    }

    /// <summary>What a mount moved in one step, for whoever moves its body in the world.</summary>
    public readonly struct MountStep
    {
        public MountStep(double forward, double yaw, double vertical)
        {
            Forward = forward;
            Yaw = yaw;
            Vertical = vertical;
        }

        /// <summary>Meters along its heading (negative backing up).</summary>
        public double Forward { get; }

        /// <summary>Degrees it turned (positive to the right).</summary>
        public double Yaw { get; }

        /// <summary>Meters up or down while in the air (0 on the ground: the ground decides).</summary>
        public double Vertical { get; }
    }

    /// <summary>Where a jump animation takes off and lands (shares of the clip) and how long the clip is.</summary>
    public readonly struct JumpWindow
    {
        public JumpWindow(double takeOff, double land, double seconds)
        {
            TakeOff = MountMath.Clamp01(takeOff);
            Land = Math.Max(TakeOff, MountMath.Clamp01(land));
            Seconds = Math.Max(0.05, seconds);
        }

        public double TakeOff { get; }
        public double Land { get; }
        public double Seconds { get; }

        /// <summary>The clip's time (share) for a jump <paramref name="progress"/> (0 take-off .. 1 landing) through its flight.</summary>
        public double InFlight(double progress) => MountMath.Lerp(TakeOff, Land, MountMath.Clamp01(progress));

        /// <summary>Seconds from the landing to the end of the clip.</summary>
        public double Recovery => Math.Max(0.05, (1 - Land) * Seconds);
    }

    /// <summary>Angles and easing used by mounts. Yaw is in degrees, 0 = +Z, 90 = +X.</summary>
    public static class MountMath
    {
        public static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
        public static double Clamp01(double v) => Clamp(v, 0, 1);
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public static double MoveTowards(double current, double target, double maxDelta) =>
            Math.Abs(target - current) <= maxDelta ? target : current + Math.Sign(target - current) * maxDelta;

        public static double Repeat(double value, double length) => value - Math.Floor(value / length) * length;

        /// <summary>Shortest signed difference between two angles, in (-180, 180].</summary>
        public static double DeltaAngle(double from, double to)
        {
            double delta = Repeat(to - from, 360);
            return delta > 180 ? delta - 360 : delta;
        }

        public static double WrapAngle(double angle) => DeltaAngle(0, angle);

        public static double LerpAngle(double a, double b, double t) => a + DeltaAngle(a, b) * t;

        public static double SmoothStep01(double t)
        {
            t = Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Frame-rate independent exponential smoothing with a time constant.</summary>
        public static double Damp(double current, double target, double time, double dt)
        {
            if (time <= 1e-5) return target;
            if (dt <= 0) return current;
            return target + (current - target) * Math.Exp(-dt / time);
        }

        /// <summary>The yaw a flat direction points at.</summary>
        public static double YawOf(Vec3 direction) => Math.Atan2(direction.X, direction.Z) * 180 / Math.PI;

        /// <summary>The flat direction of a yaw.</summary>
        public static Vec3 Direction(double yaw)
        {
            double r = yaw * Math.PI / 180;
            return new Vec3(Math.Sin(r), 0, Math.Cos(r));
        }

        /// <summary>A vector turned by a yaw about the vertical.</summary>
        public static Vec3 Rotate(Vec3 v, double yaw)
        {
            double r = yaw * Math.PI / 180, s = Math.Sin(r), c = Math.Cos(r);
            return new Vec3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;
    }
}
