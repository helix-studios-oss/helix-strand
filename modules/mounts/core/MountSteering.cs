using System;
using Strand.Modules.Character;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// Turns what a driver wants into a <see cref="MountCommand"/>: two ways of reading a stick (the profile picks
    /// one) and the same maths for a mount that goes somewhere by itself.
    /// </summary>
    public static class MountSteering
    {
        /// <summary>Under this the stick is at rest.</summary>
        public const double DeadZone = 0.12;

        /// <summary>Degrees off the heading at which the reins are pulled all the way.</summary>
        public const double FullSteerAngle = 50;

        /// <summary>
        /// Go where <paramref name="wanted"/> points (world, flat, length 0..1): the mount turns to it as it goes.
        /// Pointing well to the side or behind it slows down so the turn is tight; from a stand it turns on the spot
        /// first.
        /// </summary>
        public static MountCommand Toward(double heading, Vec3 wanted, double speed, bool sprint = false, bool calm = false, bool jump = false)
        {
            var flat = wanted.Flat;
            double push = Math.Min(1, flat.Length);
            if (push < DeadZone) return new MountCommand(0, 0, false, calm, jump);

            double off = MountMath.DeltaAngle(heading, MountMath.YawOf(flat));
            double steer = MountMath.Clamp(off / FullSteerAngle, -1, 1);
            double away = Math.Abs(off);
            if (Math.Abs(speed) < 0.5 && away > 75) return new MountCommand(0, steer, false, calm, jump);

            // 1 up to 35 degrees off, down to 0.35 pointing straight behind.
            double aligned = away <= 35 ? 1 : MountMath.Lerp(1, 0.35, MountMath.Clamp01((away - 35) / 110));
            return new MountCommand(push * aligned, steer, sprint && away < 60, calm, jump);
        }

        /// <summary>
        /// Throttle and reins: the part of <paramref name="wanted"/> (world, flat) along the heading is the throttle
        /// (behind it: back up), the part across it the reins.
        /// </summary>
        public static MountCommand Reins(double heading, Vec3 wanted, bool sprint = false, bool calm = false, bool jump = false)
        {
            var flat = wanted.Flat;
            if (flat.Length < DeadZone) return new MountCommand(0, 0, false, calm, jump);
            var forward = MountMath.Direction(heading);
            var right = new Vec3(forward.Z, 0, -forward.X);
            double throttle = Vec3.Dot(flat, forward);
            if (Math.Abs(throttle) < DeadZone) throttle = 0;
            return new MountCommand(throttle, Vec3.Dot(flat, right), sprint && throttle > 0, calm, jump);
        }

        /// <summary>The command for a stick read the way the profile says.</summary>
        public static MountCommand Read(MountControl control, double heading, Vec3 wanted, double speed, bool sprint, bool calm, bool jump) =>
            control == MountControl.Reins ? Reins(heading, wanted, sprint, calm, jump) : Toward(heading, wanted, speed, sprint, calm, jump);
    }

    /// <summary>
    /// Keeps a cycle in step with another (the rider's bounce with the mount's stride): the follower plays a little
    /// faster while it is behind and a little slower while it is ahead.
    /// </summary>
    public static class PhaseLock
    {
        /// <summary>How far the leader is ahead of the follower, in cycles: -0.5 .. 0.5 (the short way round).</summary>
        public static double Error(double leader, double follower)
        {
            double error = MountMath.Repeat(leader - follower, 1);
            return error > 0.5 ? error - 1 : error;
        }

        /// <summary>The speed the follower plays at: <paramref name="gain"/> is how hard it catches up, <paramref name="limit"/> the most it may differ from the base rate.</summary>
        public static double Rate(double leader, double follower, double baseRate = 1, double gain = 4, double limit = 0.5)
        {
            double correction = MountMath.Clamp(Error(leader, follower) * gain, -Math.Abs(limit), Math.Abs(limit));
            return Math.Max(0, baseRate + correction);
        }
    }
}
