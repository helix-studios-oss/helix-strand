using System;

namespace Strand.Modules.Locomotion
{
    /// <summary>How fast the character means to go on its feet.</summary>
    public enum Gait
    {
        Walking = 0,
        Running = 1,
        Sprinting = 2,
    }

    /// <summary>What decides where the body faces.</summary>
    public enum RotationMode
    {
        /// <summary>It faces where it goes.</summary>
        VelocityDirection = 0,
        /// <summary>It faces where the camera looks and moves sideways and backwards without turning.</summary>
        ViewDirection = 1,
        /// <summary>It faces where it aims, never further than a set angle from the view.</summary>
        Aiming = 2,
    }

    /// <summary>How the body is held.</summary>
    public enum LocomotionStance
    {
        Standing = 0,
        Crouching = 1,
        /// <summary>Lying face down (prone).</summary>
        Lying = 2,
    }

    /// <summary>The top speeds of one gait in one stance, in m/s: going forwards, sideways and backwards.</summary>
    [Serializable]
    public struct SpeedSet
    {
        public float Forward, Strafe, Backward;

        public SpeedSet(float forward, float strafe, float backward)
        {
            Forward = forward;
            Strafe = strafe;
            Backward = backward;
        }

        /// <summary>The top speed going at an angle from where the body faces (degrees): forwards at 0, sideways at 90, backwards at 180.</summary>
        public double At(double angleFromFacing)
        {
            double dot = Math.Cos(angleFromFacing * Math.PI / 180.0);
            return dot > 0.0 ? Strafe + (Forward - Strafe) * dot : Strafe + (Backward - Strafe) * -dot;
        }
    }

    public static class LocomotionMath
    {
        /// <summary>The shortest way from one heading to another, in degrees (-180 to 180).</summary>
        public static double DeltaAngle(double from, double to)
        {
            double delta = (to - from) % 360.0;
            if (delta > 180.0) delta -= 360.0;
            if (delta < -180.0) delta += 360.0;
            return delta;
        }

        public static double MoveTowards(double value, double target, double step)
        {
            if (Math.Abs(target - value) <= step) return target;
            return value + Math.Sign(target - value) * step;
        }

        public static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;

        /// <summary>The heading of a horizontal direction, in degrees (0 is +Z, 90 is +X).</summary>
        public static double Yaw(double x, double z) => Math.Atan2(x, z) * 180.0 / Math.PI;
    }

    /// <summary>What the player (or a script) wants: it may not be what happens.</summary>
    public struct LocomotionDesired
    {
        public Gait Gait;
        public LocomotionStance Stance;
        /// <summary>VelocityDirection or ViewDirection. Aiming is not asked for here: it comes from <see cref="Aim"/>.</summary>
        public RotationMode RotationMode;
        public bool Aim;

        public static LocomotionDesired Default => new LocomotionDesired { Gait = Gait.Running, Stance = LocomotionStance.Standing, RotationMode = RotationMode.VelocityDirection };
    }

    /// <summary>What the body is doing this tick, measured by the character.</summary>
    public struct LocomotionSenses
    {
        public bool Grounded;
        /// <summary>Speed over the ground, m/s.</summary>
        public double Speed;
        public bool HasMoveInput;
        /// <summary>Headings in degrees: where it moves (or wants to), where the camera looks, where the body faces.</summary>
        public double MoveYaw, ViewYaw, ActorYaw;
        /// <summary>The game allows a sprint right now (an overlay too heavy to run with).</summary>
        public bool SprintAllowed;
        /// <summary>Something else has the whole body (an action, a climb).</summary>
        public bool Taken;

        public static LocomotionSenses Standing => new LocomotionSenses { Grounded = true, SprintAllowed = true };
    }

    /// <summary>
    /// The locomotion state of one character, kept the way ALS and the Game Animation Sample keep it: what is
    /// desired (gait, rotation mode, aim) and what actually is, worked out every tick from the desire, the rules
    /// and what the body does. A sprint asked for while aiming, crouched, or going sideways facing the view
    /// becomes a run; the gait shown is the one the speed really reaches. It moves nothing: the character reads
    /// <see cref="MaxSpeed"/>, <see cref="TargetYaw"/> and <see cref="TurnRate"/>, and the animation reads the rest.
    /// </summary>
    public sealed class LocomotionModel
    {
        public LocomotionModel(LocomotionSettings? settings = null)
        {
            Settings = settings ?? new LocomotionSettings();
        }

        public LocomotionSettings Settings { get; set; }
        public LocomotionDesired Desired { get; private set; } = LocomotionDesired.Default;

        public bool Grounded { get; private set; } = true;
        public LocomotionStance Stance { get; private set; }
        public RotationMode RotationMode { get; private set; }
        /// <summary>The fastest gait the rules allow right now.</summary>
        public Gait MaxAllowedGait { get; private set; } = Gait.Running;
        /// <summary>The gait the character is really in: by its speed, never above the allowed one.</summary>
        public Gait Gait { get; private set; } = Gait.Walking;
        public bool Moving { get; private set; }
        /// <summary>The top speed for this tick, m/s: by stance, allowed gait and the way it goes against where it faces.</summary>
        public double MaxSpeed { get; private set; }
        /// <summary>Where the body should face (degrees) and how fast it may turn there (degrees per second).</summary>
        public double TargetYaw { get; private set; }
        public double TurnRate { get; private set; }
        /// <summary>The view against the body, in degrees: to the right is positive. What the spine twists by when aiming.</summary>
        public double ViewYawOffset { get; private set; }
        /// <summary>The body turns to where it goes: the rotation mode asks for it, or a sprint does while facing the view.</summary>
        public bool FacesVelocity { get; private set; } = true;
        /// <summary>Something changed this tick (a gait, a stance, a rotation mode, moving or not).</summary>
        public bool Changed { get; private set; }

        public bool CanSprint(in LocomotionSenses senses, LocomotionStance stance, RotationMode rotation)
        {
            if (!senses.SprintAllowed || !senses.HasMoveInput || stance != LocomotionStance.Standing) return false;
            if (rotation == RotationMode.Aiming && !Settings.SprintHasPriorityOverAiming) return false;
            if (rotation == RotationMode.VelocityDirection) return true;
            // Facing the view it can only sprint more or less forwards.
            return Math.Abs(LocomotionMath.DeltaAngle(senses.ViewYaw, senses.MoveYaw)) < Settings.ViewRelativeAngleForSprint;
        }

        public void Tick(in LocomotionDesired desired, in LocomotionSenses senses)
        {
            var s = Settings;
            Desired = desired;
            LocomotionStance stance = desired.Stance;

            // The rotation mode: aiming wins over what is asked for, unless a sprint has the priority.
            RotationMode rotation = desired.RotationMode == RotationMode.ViewDirection ? RotationMode.ViewDirection : RotationMode.VelocityDirection;
            bool mayAim = desired.Aim && !senses.Taken && (senses.Grounded || s.AllowAimingInAir);
            if (mayAim)
            {
                bool sprintWins = s.SprintHasPriorityOverAiming && desired.Gait == Gait.Sprinting && CanSprint(senses, stance, rotation);
                if (!sprintWins) rotation = RotationMode.Aiming;
            }

            // The gait: the fastest the rules allow, and the one the speed really reaches.
            Gait allowed = desired.Gait;
            if (allowed == Gait.Sprinting && !CanSprint(senses, stance, rotation)) allowed = Gait.Running;
            if (stance == LocomotionStance.Lying) allowed = Gait.Walking;
            SpeedSet walk = s.SpeedsOf(stance, Gait.Walking), run = s.SpeedsOf(stance, Gait.Running);
            Gait actual = senses.Speed < walk.Forward + 0.1 ? Gait.Walking : senses.Speed < run.Forward + 0.1 ? Gait.Running : Gait.Sprinting;
            if (actual > allowed) actual = allowed;

            bool moving = senses.Speed > s.MovingSpeedThreshold;
            Changed = senses.Grounded != Grounded || stance != Stance || rotation != RotationMode || allowed != MaxAllowedGait || actual != Gait || moving != Moving;
            Grounded = senses.Grounded;
            Stance = stance;
            RotationMode = rotation;
            MaxAllowedGait = allowed;
            Gait = actual;
            Moving = moving;

            // Where it faces. Where it goes; the view (but a sprint turns it to where it goes); aiming, the view,
            // and never left more than the limit behind it.
            ViewYawOffset = LocomotionMath.DeltaAngle(senses.ActorYaw, senses.ViewYaw);
            bool toVelocity = rotation == RotationMode.VelocityDirection ||
                              rotation == RotationMode.ViewDirection && allowed == Gait.Sprinting && desired.Gait == Gait.Sprinting && s.RotateToVelocityWhenSprinting;
            FacesVelocity = toVelocity;
            if (rotation == RotationMode.Aiming)
            {
                TargetYaw = senses.ViewYaw;
                TurnRate = Math.Abs(ViewYawOffset) > s.AimingYawLimit ? LocomotionSettings.Instant : s.AimingTurnRate;
            }
            else if (toVelocity)
            {
                TargetYaw = senses.HasMoveInput ? senses.MoveYaw : senses.ActorYaw;
                TurnRate = s.VelocityTurnRate;
            }
            else
            {
                // Facing the view: it turns with the camera while it moves, and stands as it is while it does not.
                TargetYaw = senses.HasMoveInput ? senses.ViewYaw : senses.ActorYaw;
                TurnRate = s.ViewTurnRate;
            }

            // How fast it may go: forwards when it faces where it goes, by the angle when it faces the view.
            double against = toVelocity ? 0 : LocomotionMath.DeltaAngle(senses.ActorYaw, senses.MoveYaw);
            MaxSpeed = s.SpeedsOf(stance, allowed).At(against);
        }
    }
}
