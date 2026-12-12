using System;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// How one kind of mount moves: the speed of each gait, how it picks up speed and turns, how it jumps and how
    /// long it can gallop. Plain numbers: the same profile drives a horse, a wolf or a lizard.
    /// </summary>
    public sealed class MountProfile
    {
        /// <summary>Speed of each gait in m/s (the pace its animation walks at, so the hooves do not slide).</summary>
        public double WalkSpeed { get; set; } = 1.6;
        public double TrotSpeed { get; set; } = 3.6;
        public double CanterSpeed { get; set; } = 6.5;
        public double GallopSpeed { get; set; } = 10;

        /// <summary>Speed backing up, m/s.</summary>
        public double BackSpeed { get; set; } = 1.2;

        /// <summary>Gaining speed and losing it, m/s².</summary>
        public double Acceleration { get; set; } = 4.5;
        public double Braking { get; set; } = 8;

        /// <summary>Turning, degrees per second: standing on the spot, at a walk and at a full gallop.</summary>
        public double TurnInPlaceRate { get; set; } = 120;
        public double TurnRateSlow { get; set; } = 150;
        public double TurnRateFast { get; set; } = 65;

        /// <summary>Share of the turning kept while in the air.</summary>
        public double AirControl { get; set; } = 0.25;

        /// <summary>Seconds the lean into a turn takes to follow the reins.</summary>
        public double LeanTime { get; set; } = 0.18;

        /// <summary>Height of a jump in meters, the pull that ends it in m/s² and the rest between two jumps in seconds.</summary>
        public double JumpHeight { get; set; } = 1.35;
        public double Gravity { get; set; } = 22;
        public double JumpCooldown { get; set; } = 0.35;

        /// <summary>Breath for galloping: how much, what a second of gallop costs, how it comes back and after how long.</summary>
        public double StaminaMax { get; set; } = 100;
        public double GallopCost { get; set; } = 11;
        public double StaminaRegen { get; set; } = 16;
        public double RegenDelay { get; set; } = 1.2;

        /// <summary>Out of breath it has to get this much back before it gallops again.</summary>
        public double RecoverTo { get; set; } = 30;

        /// <summary>How the stick is read.</summary>
        public MountControl Control { get; set; } = MountControl.Direction;

        /// <summary>Below this the mount is standing, m/s.</summary>
        public const double StandingSpeed = 0.15;

        public MountProfile Clone() => (MountProfile)MemberwiseClone();

        /// <summary>The numbers made safe (no negative speed, gaits in order).</summary>
        public MountProfile Validated()
        {
            WalkSpeed = Math.Max(0.2, WalkSpeed);
            TrotSpeed = Math.Max(WalkSpeed + 0.1, TrotSpeed);
            CanterSpeed = Math.Max(TrotSpeed + 0.1, CanterSpeed);
            GallopSpeed = Math.Max(CanterSpeed + 0.1, GallopSpeed);
            BackSpeed = Math.Max(0, BackSpeed);
            Acceleration = Math.Max(0.1, Acceleration);
            Braking = Math.Max(0.1, Braking);
            TurnInPlaceRate = Math.Max(0, TurnInPlaceRate);
            TurnRateSlow = Math.Max(1, TurnRateSlow);
            TurnRateFast = Math.Max(1, TurnRateFast);
            AirControl = MountMath.Clamp01(AirControl);
            LeanTime = Math.Max(0, LeanTime);
            JumpHeight = Math.Max(0, JumpHeight);
            Gravity = Math.Max(1, Gravity);
            JumpCooldown = Math.Max(0, JumpCooldown);
            StaminaMax = Math.Max(0, StaminaMax);
            GallopCost = Math.Max(0, GallopCost);
            StaminaRegen = Math.Max(0, StaminaRegen);
            RegenDelay = Math.Max(0, RegenDelay);
            RecoverTo = Math.Min(StaminaMax, Math.Max(0, RecoverTo));
            return this;
        }

        public double SpeedOf(Gait gait) => gait switch
        {
            Gait.Walk => WalkSpeed,
            Gait.Trot => TrotSpeed,
            Gait.Canter => CanterSpeed,
            Gait.Gallop => GallopSpeed,
            _ => 0,
        };

        /// <summary>
        /// The gait for a speed (m/s, either way). A gait is kept a little past the border with its neighbors, so a
        /// speed on a border does not flicker between two.
        /// </summary>
        public Gait GaitAt(double speed, Gait current)
        {
            speed = Math.Abs(speed);
            var gait = current;
            while (gait < Gait.Gallop && speed > Border(gait) + Slack(gait)) gait++;
            while (gait > Gait.Idle && speed < Border(gait - 1) - Slack(gait - 1)) gait--;
            return gait;
        }

        // The speed half way between a gait and the next one up.
        double Border(Gait lower) => lower == Gait.Idle ? StandingSpeed : (SpeedOf(lower) + SpeedOf(lower + 1)) * 0.5;

        double Slack(Gait lower) => lower == Gait.Idle ? 0.03 : (SpeedOf(lower + 1) - SpeedOf(lower)) * 0.08;

        /// <summary>The speed asked for by a throttle (m/s, signed): a walk when calm, a gallop when sprinting, else a canter.</summary>
        public double Cruise(double throttle, bool sprint, bool calm)
        {
            if (throttle < 0) return throttle * BackSpeed;
            double top = sprint ? GallopSpeed : calm ? WalkSpeed : CanterSpeed;
            return throttle * top;
        }

        /// <summary>Speed off the ground at the start of a jump, m/s.</summary>
        public double JumpSpeed => Math.Sqrt(2 * Gravity * JumpHeight);

        /// <summary>Seconds a jump lasts over flat ground.</summary>
        public double JumpSeconds => Gravity > 0 ? 2 * JumpSpeed / Gravity : 0;
    }
}
