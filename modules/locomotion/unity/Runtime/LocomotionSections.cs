#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>Walk, run and sprint: the gait it keeps and the top speeds of each, forwards, sideways and backwards.</summary>
    [Serializable]
    [StrandSection(Icon = "footprints", Title = "Gaits")]
    public sealed class LocomotionGaits
    {
        public enum BaseGait { Walk, Run }

        [Tooltip("The gait it keeps when the sprint input is not held. Set gait changes it while playing.")]
        public BaseGait gait = BaseGait.Run;

        [Tooltip("Top speeds in m/s going forwards, sideways and backwards (sideways and backwards count when it faces the camera or aims).")]
        public SpeedSet walk = new SpeedSet(2f, 1.5f, 1f);
        public SpeedSet run = new SpeedSet(5f, 3.5f, 3f);
        public SpeedSet sprint = new SpeedSet(7f, 3.5f, 3f);
        public SpeedSet crouchedWalk = new SpeedSet(1.8f, 1.3f, 1f);
        public SpeedSet crouchedRun = new SpeedSet(2.25f, 2f, 1.8f);
        public SpeedSet prone = new SpeedSet(1.2f, 1f, 0.8f);

        [Tooltip("Above this speed (m/s) it counts as moving: overlays take their moving weights.")]
        [Min(0f)] public float movingAbove = 0.5f;
    }

    /// <summary>Where the body faces: where it goes, or where the camera looks (strafing).</summary>
    [Serializable]
    [StrandSection(Icon = "compass", Title = "Rotation")]
    public sealed class LocomotionRotation
    {
        public enum Mode { WhereItGoes, WhereTheCameraLooks }

        [Tooltip("Where it goes, or where the camera looks: it then walks sideways and backwards without turning.")]
        public Mode mode = Mode.WhereItGoes;

        [Tooltip("Switches between the two while the player controls it. Empty: only Set rotation mode.")]
        [StrandInput] public string toggleInput = "";

        [Tooltip("Degrees per second it turns to where it goes. 0: the Strand Character's own turn.")]
        [Min(0f)] public float turnWhereItGoes = 0f;

        [Tooltip("Degrees per second it turns with the camera.")]
        [Min(0f)] public float turnWithCamera = 500f;

        [Tooltip("Facing the camera, a sprint turns it to where it goes.")]
        public bool sprintTurnsToVelocity = true;

        [Tooltip("Facing the camera, it can only sprint within this many degrees of the view.")]
        [Range(0f, 180f)] public float sprintAngle = 50f;
    }

    /// <summary>Aiming: the body faces the view, turning fast, and the overlay takes its aimed pose.</summary>
    [Serializable]
    [StrandSection(Icon = "crosshair", Title = "Aiming")]
    public sealed class LocomotionAiming
    {
        [Tooltip("Held, the player aims. Empty: only the Aim Instruction.")]
        [StrandInput] public string input = "<Mouse>/rightButton|<Gamepad>/leftTrigger";

        [Tooltip("Degrees per second it turns to the view while aiming.")]
        [Min(0f)] public float turn = 900f;

        [Tooltip("The body may lag this many degrees behind the view; further, it snaps to it.")]
        [Range(0f, 180f)] public float yawLimit = 90f;

        public bool allowInAir = true;

        [Tooltip("Sprinting wins over aiming (it stops aiming to sprint). Off: it cannot sprint while aiming.")]
        public bool sprintWins = false;

        [Tooltip("Seconds the overlay takes to go to and from its aimed pose.")]
        [Min(0.01f)] public float poseBlend = 0.2f;
    }

    /// <summary>Poses laid over the locomotion (a rifle, a box, an injured arm), from Strand Overlay assets.</summary>
    [Serializable]
    [StrandSection(Icon = "layers", Title = "Overlays")]
    public sealed class LocomotionOverlays
    {
        [Tooltip("The overlays it can hold (Assets > Create > Strand > Locomotion Overlay). Set overlay picks one by name.")]
        public List<StrandOverlay?> list = new List<StrandOverlay?>();

        [Tooltip("The overlay it starts with, by name. Empty: none.")]
        public string startWith = "";

        [Tooltip("Goes to the next overlay of the list while the player controls it. Empty: only Instructions.")]
        [StrandInput] public string nextInput = "";

        [Tooltip("Seconds an overlay takes to come in and to go out.")]
        [Min(0f)] public float blendIn = 0.25f;
        [Min(0f)] public float blendOut = 0.2f;

        [Tooltip("Seconds the weights take to follow the character from still to moving and to crouched.")]
        [Min(0f)] public float stateBlend = 0.25f;

        [Tooltip("Seconds the body must be free before an overlay let go by an action comes back (between the moves of a combo it stays away).")]
        [Min(0f)] public float returnDelay = 0.45f;

        [Tooltip("The humanoid to pose. Empty: the Strand Character's Animator.")]
        public Animator? animator;
    }

    /// <summary>Animator parameters for gait, rotation mode, aiming and overlay. Those the controller lacks are skipped.</summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard", Title = "Animator Parameters")]
    public sealed class LocomotionAnimator
    {
        public bool enabled = false;

        [Tooltip("0 walk, 1 run, 2 sprint (int or float).")]
        public string gait = "Gait";

        [Tooltip("0 where it goes, 1 where the camera looks, 2 aiming (int or float).")]
        public string rotationMode = "RotationMode";

        [Tooltip("Bool (or float 1/0).")]
        public string aiming = "Aiming";

        [Tooltip("The overlay's place in the list, -1 for none (int or float).")]
        public string overlay = "Overlay";

        [Tooltip("The view against the body, in degrees (float): what the spine twists by when aiming.")]
        public string viewYaw = "ViewYaw";

        [Tooltip("How far up it aims, in degrees (float).")]
        public string aimPitch = "AimPitch";
    }
}
