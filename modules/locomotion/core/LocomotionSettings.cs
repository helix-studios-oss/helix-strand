using System;
using System.Collections.Generic;

namespace Strand.Modules.Locomotion
{
    /// <summary>
    /// The rules and numbers of one character's locomotion (meters, seconds, degrees). Engines fill it from the
    /// Inspector; the defaults are the values of ALS and the Game Animation Sample.
    /// </summary>
    [Serializable]
    public sealed class LocomotionSettings
    {
        /// <summary>A turn rate that means "at once".</summary>
        public const double Instant = 100000;

        /// <summary>The gait the character keeps when nothing asks for another (sprint input aside).</summary>
        public Gait DefaultGait = Gait.Running;
        /// <summary>The rotation mode it starts with: facing where it goes or where the camera looks.</summary>
        public RotationMode DefaultRotation = RotationMode.VelocityDirection;

        /// <summary>Above this speed (m/s) the character counts as moving.</summary>
        public float MovingSpeedThreshold = 0.5f;
        /// <summary>Facing the view, a sprint needs the movement within this many degrees of the view.</summary>
        public float ViewRelativeAngleForSprint = 50f;
        public bool SprintHasPriorityOverAiming;
        /// <summary>Facing the view, a sprint turns the body to where it goes.</summary>
        public bool RotateToVelocityWhenSprinting = true;
        public bool AllowAimingInAir = true;
        /// <summary>Aiming, the body may lag this many degrees behind the view before it snaps to it.</summary>
        public float AimingYawLimit = 90f;
        /// <summary>Degrees per second the body turns facing the view and aiming. Where it goes: 0 keeps the character's own turn.</summary>
        public float VelocityTurnRate, ViewTurnRate = 500f, AimingTurnRate = 900f;

        public SpeedSet StandingWalk = new SpeedSet(2f, 1.5f, 1f);
        public SpeedSet StandingRun = new SpeedSet(5f, 3.5f, 3f);
        public SpeedSet StandingSprint = new SpeedSet(7f, 3.5f, 3f);
        public SpeedSet CrouchingWalk = new SpeedSet(1.8f, 1.3f, 1f);
        public SpeedSet CrouchingRun = new SpeedSet(2.25f, 2f, 1.8f);
        public SpeedSet Lying = new SpeedSet(1.2f, 1f, 0.8f);

        /// <summary>The character's overlays, in order: poses laid over the legs (a rifle, a box, an injured arm).</summary>
        public List<OverlaySpec> Overlays = new List<OverlaySpec>();
        /// <summary>The overlay it starts with, by name. Empty: none.</summary>
        public string StartOverlay = "";
        /// <summary>Seconds an overlay takes to come in and to go out.</summary>
        public float OverlayBlendIn = 0.25f, OverlayBlendOut = 0.2f;
        /// <summary>Seconds the overlay weights take to follow the character from still to moving, and to crouching.</summary>
        public float OverlayStateBlend = 0.25f;
        /// <summary>Seconds the body has to be free before an overlay let go by an action comes back.</summary>
        public float OverlayReturnDelay = 0.45f;

        /// <summary>The speeds of a gait in a stance; a stance that lacks the gait gives its fastest.</summary>
        public SpeedSet SpeedsOf(LocomotionStance stance, Gait gait)
        {
            switch (stance)
            {
                case LocomotionStance.Standing:
                    return gait == Gait.Walking ? StandingWalk : gait == Gait.Running ? StandingRun : StandingSprint;
                case LocomotionStance.Crouching:
                    return gait == Gait.Walking ? CrouchingWalk : CrouchingRun;
                default:
                    return Lying;
            }
        }

        /// <summary>The overlay with this name (case ignored), or -1.</summary>
        public int IndexOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < Overlays.Count; i++)
                if (string.Equals(Overlays[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public LocomotionSettings Clone()
        {
            var copy = (LocomotionSettings)MemberwiseClone();
            copy.Overlays = new List<OverlaySpec>(Overlays.Count);
            foreach (var o in Overlays) copy.Overlays.Add(o.Clone());
            return copy;
        }
    }
}
