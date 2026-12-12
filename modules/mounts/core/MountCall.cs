using System;
using Strand.Modules.Character;

namespace Strand.Modules.Mounts
{
    public enum CallState
    {
        Idle,
        Coming,
        Arrived,
        GaveUp,
    }

    /// <summary>
    /// A mount called by its rider (a whistle): it comes at a canter (a gallop from far away), slows down close by
    /// and stops within reach. It gives up when it makes no way for a while (something is between them) or it
    /// takes too long.
    /// </summary>
    public sealed class MountCall
    {
        Vec3 mark;
        double sinceMark, elapsed;

        public MountCall(double arriveRadius = 2.4, double slowRadius = 7, double patience = 20, double stuckSeconds = 2.5) =>
            Configure(arriveRadius, slowRadius, patience, stuckSeconds);

        public double ArriveRadius { get; private set; }
        public double SlowRadius { get; private set; }
        public double Patience { get; private set; }
        public double StuckSeconds { get; private set; }

        public CallState State { get; private set; }
        public bool IsComing => State == CallState.Coming;

        public void Configure(double arriveRadius, double slowRadius, double patience, double stuckSeconds)
        {
            ArriveRadius = Math.Max(0.1, arriveRadius);
            SlowRadius = Math.Max(ArriveRadius + 0.1, slowRadius);
            Patience = Math.Max(0.5, patience);
            StuckSeconds = Math.Max(0.5, stuckSeconds);
        }

        public void Call(Vec3 from)
        {
            State = CallState.Coming;
            mark = from;
            sinceMark = 0;
            elapsed = 0;
        }

        public void Cancel() => State = CallState.Idle;

        /// <summary>What the mount does this step to get to <paramref name="caller"/>. Check <see cref="State"/> after: Arrived or GaveUp on the step it ends.</summary>
        public MountCommand Tick(Vec3 position, double heading, double speed, Vec3 caller, double dt)
        {
            if (State != CallState.Coming) return MountCommand.None;
            var to = (caller - position).Flat;
            double distance = to.Length;
            if (distance <= ArriveRadius)
            {
                State = CallState.Arrived;
                return MountCommand.None;
            }

            elapsed += dt;
            sinceMark += dt;
            if ((position - mark).Flat.Length >= 1)
            {
                mark = position;
                sinceMark = 0;
            }
            if (elapsed >= Patience || sinceMark >= StuckSeconds)
            {
                State = CallState.GaveUp;
                return MountCommand.None;
            }

            // Full ahead from afar, down to a walk where it stops.
            double push = distance >= SlowRadius ? 1 : MountMath.Lerp(0.3, 1, (distance - ArriveRadius) / (SlowRadius - ArriveRadius));
            return MountSteering.Toward(heading, to.Normalized * push, speed, distance > SlowRadius * 2.5);
        }
    }
}
