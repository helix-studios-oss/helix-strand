using System;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// How a mount moves, with no engine in it: from what its driver asks for it works out its speed, its heading,
    /// its gait, its breath and its jumps. Whoever owns its body in the world moves it by what <see cref="Tick"/>
    /// returns and tells it whether there is ground under it.
    /// </summary>
    public sealed class MountLocomotion
    {
        MountProfile profile;
        double sinceSprint;
        double sinceLanding = 999;
        bool jumped;

        public MountLocomotion(MountProfile? profile, double heading = 0)
        {
            this.profile = (profile ?? new MountProfile()).Clone().Validated();
            Heading = MountMath.WrapAngle(heading);
            Stamina = this.profile.StaminaMax;
        }

        /// <summary>The numbers it moves by (a validated copy). Setting it keeps the speed, the heading and the breath.</summary>
        public MountProfile Profile
        {
            get => profile;
            set
            {
                profile = (value ?? new MountProfile()).Clone().Validated();
                Stamina = Math.Min(Stamina, profile.StaminaMax);
            }
        }

        /// <summary>Speed along the heading in m/s (negative backing up).</summary>
        public double Speed { get; private set; }

        /// <summary>Where it faces, in degrees (0 = +Z, 90 = +X).</summary>
        public double Heading { get; private set; }

        /// <summary>Speed up (positive) or down while in the air, m/s.</summary>
        public double VerticalVelocity { get; private set; }

        public Gait Gait { get; private set; }
        public double Stamina { get; private set; }
        public double StaminaShare => profile.StaminaMax > 0 ? Stamina / profile.StaminaMax : 1;

        /// <summary>Out of breath: it will not gallop until it gets some back.</summary>
        public bool Exhausted { get; private set; }

        /// <summary>Galloping on its breath right now.</summary>
        public bool Sprinting { get; private set; }

        /// <summary>Off the ground (jumping or falling).</summary>
        public bool Airborne { get; private set; }

        /// <summary>In the air because it jumped (not because the ground ended).</summary>
        public bool Jumping => Airborne && jumped;

        public double AirTime { get; private set; }

        /// <summary>0 at take-off .. 1 where a jump over flat ground lands (it can pass 1 landing lower down).</summary>
        public double JumpProgress => Jumping && profile.JumpSeconds > 0 ? AirTime / profile.JumpSeconds : 0;

        /// <summary>-1 .. 1: how much it leans into the turn (or turns on the spot), smoothed, for its animation.</summary>
        public double Lean { get; private set; }

        public event Action<Gait, Gait>? GaitChanged;
        public event Action? Jumped;

        /// <summary>Fires on landing with the speed it came down at, m/s.</summary>
        public event Action<double>? Landed;

        public event Action<bool>? ExhaustedChanged;

        /// <summary>Puts it somewhere else facing another way, standing still.</summary>
        public void Teleport(double heading)
        {
            Heading = MountMath.WrapAngle(heading);
            Stop();
            Airborne = false;
            jumped = false;
            VerticalVelocity = 0;
            AirTime = 0;
        }

        /// <summary>Loses all its speed at once (a wall).</summary>
        public void Stop()
        {
            Speed = 0;
            Sprinting = false;
            SetGait(profile.GaitAt(0, Gait));
        }

        /// <summary>Caps the speed, either way (brushing along a wall).</summary>
        public void LimitSpeed(double max)
        {
            max = Math.Abs(max);
            if (Speed > max) Speed = max;
            else if (Speed < -max) Speed = -max;
        }

        /// <summary>Gets all its breath back.</summary>
        public void Refill()
        {
            Stamina = profile.StaminaMax;
            if (!Exhausted) return;
            Exhausted = false;
            ExhaustedChanged?.Invoke(false);
        }

        /// <summary>
        /// One step. <paramref name="grounded"/>: there is ground right under it. Returns what it moved; in the air
        /// the height is in the step, on the ground whoever owns the body keeps it on the ground.
        /// </summary>
        public MountStep Tick(MountCommand command, bool grounded, double dt)
        {
            if (dt <= 0) return default;

            // ---- speed
            bool sprint = command.Sprint && command.Throttle > 0.1 && !Exhausted && !Airborne;
            if (!Airborne)
            {
                double target = profile.Cruise(command.Throttle, sprint, command.Calm);
                bool gaining = Math.Abs(target) > Math.Abs(Speed) && target * Speed >= 0;
                Speed = MountMath.MoveTowards(Speed, target, (gaining ? profile.Acceleration : profile.Braking) * dt);
            }

            double pace = Math.Abs(Speed);
            Sprinting = sprint && pace > profile.CanterSpeed + 0.05;
            Breathe(dt);

            // ---- heading
            double rate;
            if (pace < MountProfile.StandingSpeed) rate = profile.TurnInPlaceRate;
            else
            {
                double share = MountMath.Clamp01((pace - profile.WalkSpeed) / Math.Max(0.01, profile.GallopSpeed - profile.WalkSpeed));
                rate = MountMath.Lerp(profile.TurnRateSlow, profile.TurnRateFast, share);
            }
            if (Airborne) rate *= profile.AirControl;
            double yaw = command.Steer * rate * dt;
            // Backing up, the reins still turn the head the way they are pulled.
            Heading = MountMath.WrapAngle(Heading + yaw);
            Lean = MountMath.Damp(Lean, command.Steer, profile.LeanTime, dt);

            // ---- air
            sinceLanding += dt;
            double vertical = 0;
            if (!Airborne)
            {
                if (command.Jump && grounded && profile.JumpHeight > 0 && sinceLanding >= profile.JumpCooldown)
                {
                    Airborne = true;
                    jumped = true;
                    AirTime = 0;
                    VerticalVelocity = profile.JumpSpeed;
                    Jumped?.Invoke();
                }
                else if (!grounded)
                {
                    // The ground ended under it.
                    Airborne = true;
                    jumped = false;
                    AirTime = 0;
                    VerticalVelocity = 0;
                }
            }
            else if (grounded && VerticalVelocity <= 0)
            {
                double impact = -VerticalVelocity;
                Airborne = false;
                jumped = false;
                VerticalVelocity = 0;
                sinceLanding = 0;
                Landed?.Invoke(impact);
            }

            if (Airborne)
            {
                AirTime += dt;
                // The mean of the speed before and after: the arc comes out the same at any frame rate.
                double before = VerticalVelocity;
                VerticalVelocity -= profile.Gravity * dt;
                vertical = (before + VerticalVelocity) * 0.5 * dt;
            }
            else SetGait(profile.GaitAt(Speed, Gait));

            return new MountStep(Speed * dt, yaw, vertical);
        }

        void Breathe(double dt)
        {
            if (Sprinting)
            {
                sinceSprint = 0;
                Stamina = Math.Max(0, Stamina - profile.GallopCost * dt);
                if (Stamina <= 0 && !Exhausted && profile.GallopCost > 0)
                {
                    Exhausted = true;
                    ExhaustedChanged?.Invoke(true);
                }
                return;
            }
            sinceSprint += dt;
            if (sinceSprint >= profile.RegenDelay) Stamina = Math.Min(profile.StaminaMax, Stamina + profile.StaminaRegen * dt);
            if (Exhausted && Stamina >= profile.RecoverTo)
            {
                Exhausted = false;
                ExhaustedChanged?.Invoke(false);
            }
        }

        void SetGait(Gait gait)
        {
            if (gait == Gait) return;
            var from = Gait;
            Gait = gait;
            GaitChanged?.Invoke(from, gait);
        }
    }
}
