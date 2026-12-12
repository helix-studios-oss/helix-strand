using System;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// A rider and its mount, from getting on to getting off: which phase they are in, on which side, how far
    /// along, and the wish to get off kept until the mount has stopped.
    /// </summary>
    public sealed class RidingSession
    {
        public RidePhase Phase { get; private set; }
        public MountSide Side { get; private set; }

        /// <summary>Seconds into the current phase.</summary>
        public double Elapsed { get; private set; }

        /// <summary>How long the phase lasts (0 while riding: it lasts until asked to end).</summary>
        public double Duration { get; private set; }

        /// <summary>0 .. 1 through getting on or getting off (0 otherwise).</summary>
        public double Progress => Duration > 0 ? MountMath.Clamp01(Elapsed / Duration) : 0;

        public bool IsActive => Phase != RidePhase.None;

        /// <summary>The rider asked to get off and the mount is still stopping.</summary>
        public bool DismountPending { get; private set; }

        /// <summary>The rider has the reins: riding, and not waiting to get off.</summary>
        public bool HasReins => Phase == RidePhase.Riding && !DismountPending;

        /// <summary>Fires with the old and the new phase.</summary>
        public event Action<RidePhase, RidePhase>? PhaseChanged;

        /// <summary>Starts getting on. False when someone is already on it.</summary>
        public bool BeginMount(MountSide side, double seconds)
        {
            if (Phase != RidePhase.None) return false;
            Side = side;
            DismountPending = false;
            Enter(RidePhase.Mounting, seconds);
            return true;
        }

        /// <summary>The rider wants off: remembered until <see cref="TryDismount"/> can start it. False when not riding.</summary>
        public bool RequestDismount()
        {
            if (Phase != RidePhase.Riding) return false;
            DismountPending = true;
            return true;
        }

        public void CancelDismount() => DismountPending = false;

        /// <summary>Starts getting off if it was asked for and the mount is slow enough and on the ground. True on the step it starts.</summary>
        public bool TryDismount(MountSide side, double seconds, double speed, bool airborne, double maxSpeed)
        {
            if (Phase != RidePhase.Riding || !DismountPending) return false;
            if (airborne || Math.Abs(speed) > maxSpeed) return false;
            Side = side;
            DismountPending = false;
            Enter(RidePhase.Dismounting, seconds);
            return true;
        }

        /// <summary>Advances the phase: getting on ends riding, getting off ends on the ground.</summary>
        public void Tick(double dt)
        {
            if (Phase == RidePhase.None || dt <= 0) return;
            Elapsed += dt;
            if (Phase == RidePhase.Mounting && Elapsed >= Duration) Enter(RidePhase.Riding, 0);
            else if (Phase == RidePhase.Dismounting && Elapsed >= Duration) Enter(RidePhase.None, 0);
        }

        /// <summary>Ends at once, whatever the phase (thrown off, the mount is gone).</summary>
        public void Abort()
        {
            DismountPending = false;
            if (Phase != RidePhase.None) Enter(RidePhase.None, 0);
        }

        void Enter(RidePhase phase, double seconds)
        {
            var from = Phase;
            Phase = phase;
            Elapsed = 0;
            Duration = phase == RidePhase.Mounting || phase == RidePhase.Dismounting ? Math.Max(0.01, seconds) : 0;
            PhaseChanged?.Invoke(from, phase);
        }
    }
}
