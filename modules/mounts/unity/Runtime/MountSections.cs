#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Mounts
{
    // ---------------------------------------------------------------- mount

    /// <summary>The speed of each gait (the pace its animation walks at, so the hooves do not slide) and how fast it gets there.</summary>
    [Serializable]
    [StrandSection(Icon = "footprints", Title = "Gaits")]
    public sealed class MountGaitsSection
    {
        [Tooltip("Speeds in m/s. Full ahead it canters; sprinting it gallops while it has breath; calm it walks.")]
        [Min(0.2f)] public float walkSpeed = 1.6f;
        [Min(0.3f)] public float trotSpeed = 3.6f;
        [Min(0.4f)] public float canterSpeed = 6.5f;
        [Min(0.5f)] public float gallopSpeed = 10f;

        [Tooltip("Speed backing up, m/s (Reins control only).")]
        [Min(0f)] public float backSpeed = 1.2f;

        [Tooltip("Gaining speed and losing it, m/s².")]
        [Min(0.1f)] public float acceleration = 4.5f;
        [Min(0.1f)] public float braking = 8f;

        [Tooltip("Direction: it turns to where the stick points and goes there. Reins: forward and back are the throttle, sideways the reins (it can back up).")]
        public MountControl control = MountControl.Direction;
    }

    /// <summary>How fast it turns, standing and moving, and how it leans into turns.</summary>
    [Serializable]
    [StrandSection(Icon = "rotate-ccw", Title = "Turning")]
    public sealed class MountTurningSection
    {
        [Tooltip("Degrees per second turning on the spot from a stand.")]
        [Min(0f)] public float turnInPlace = 120f;

        [Tooltip("Degrees per second at a walk, and at a full gallop (in between it blends).")]
        [Min(1f)] public float turnSlow = 150f;
        [Min(1f)] public float turnFast = 65f;

        [Tooltip("Share of the turning kept in the air.")]
        [Range(0f, 1f)] public float airControl = 0.25f;

        [Tooltip("Seconds the lean into a turn takes to follow the reins (the Turn parameter of its animation).")]
        [Min(0f)] public float leanTime = 0.18f;
    }

    /// <summary>Its jumps and its breath for galloping.</summary>
    [Serializable]
    [StrandSection(Icon = "wind", Title = "Jump & Breath")]
    public sealed class MountJumpSection
    {
        [Tooltip("Height of a jump in meters (0: it does not jump).")]
        [Min(0f)] public float jumpHeight = 1.35f;

        [Tooltip("The pull that ends a jump, m/s².")]
        [Min(1f)] public float gravity = 22f;

        [Tooltip("Seconds of rest between two jumps.")]
        [Min(0f)] public float jumpCooldown = 0.35f;

        [Tooltip("Breath for galloping, and what a second of gallop costs.")]
        [Min(0f)] public float breath = 100f;
        [Min(0f)] public float gallopCost = 11f;

        [Tooltip("Breath it gets back per second, after this many seconds without galloping.")]
        [Min(0f)] public float regen = 16f;
        [Min(0f)] public float regenDelay = 1.2f;

        [Tooltip("Out of breath, it has to get this much back before it gallops again.")]
        [Min(0f)] public float recoverTo = 30f;
    }

    /// <summary>How its body keeps to the ground (tilting on slopes) and stops at walls.</summary>
    [Serializable]
    [StrandSection(Icon = "mountain", Title = "Ground & Walls")]
    public sealed class MountGroundSection
    {
        [Tooltip("What it stands on and runs into.")]
        public LayerMask solid = Physics.DefaultRaycastLayers;

        [Tooltip("Ahead of and behind its root: where its front and hind feet stand.")]
        [Min(0.1f)] public float frontProbe = 0.75f;
        [Min(0.1f)] public float rearProbe = 0.65f;

        [Tooltip("It steps up onto, and down from, things this high without leaving the ground.")]
        [Min(0.05f)] public float stepHeight = 0.55f;

        [Tooltip("The most it tilts on a slope, and the seconds tilting and keeping to the ground take.")]
        [Range(0f, 45f)] public float maxPitch = 28f;
        [Min(0f)] public float pitchTime = 0.12f;
        [Min(0f)] public float heightTime = 0.05f;

        [Tooltip("Height of its chest, how far ahead of (and behind) its root its body ends, and its radius: a wall there stops it.")]
        [Min(0.1f)] public float chestHeight = 1.05f;
        [Min(0.1f)] public float chestAhead = 0.9f;
        [Min(0.1f)] public float rumpBehind = 0.7f;
        [Min(0.05f)] public float bodyRadius = 0.4f;

        [Tooltip("How far ahead walls are looked for.")]
        [Min(0f)] public float skin = 0.35f;
    }

    /// <summary>The saddle, and where the rider's feet, knees and hands go.</summary>
    [Serializable]
    [StrandSection(Icon = "armchair", Title = "Seat")]
    public sealed class MountSeatSection
    {
        [Tooltip("The saddle: where the rider's hips go (forward = facing). Put it under the bone of its back so it moves with it.")]
        public Transform? seat;

        [Tooltip("Stirrups: forward is where the toes point, up the top of the foot.")]
        public Transform? leftFoot;
        public Transform? rightFoot;

        [Tooltip("Where the knees point (optional).")]
        public Transform? leftKnee;
        public Transform? rightKnee;

        [Tooltip("The reins: where the hands hold them (optional).")]
        public Transform? leftHand;
        public Transform? rightHand;

        [Tooltip("Seconds the feet and hands take to reach them, and to let go.")]
        [Min(0.05f)] public float limbSeconds = 0.3f;
    }

    /// <summary>From where riders get on and off, and when.</summary>
    [Serializable]
    [StrandSection(Icon = "log-in", Title = "Getting On & Off")]
    public sealed class MountBoardingSection
    {
        public bool fromLeft = true;
        public bool fromRight = true;
        public bool fromBack = true;

        [Tooltip("How close (meters from its root) a rider must stand to get on.")]
        [Min(0.5f)] public float reach = 2.9f;

        [Tooltip("Moving faster than this (m/s), nobody gets on, and the rider waits to get off.")]
        [Min(0f)] public float stillSpeed = 0.6f;

        [Tooltip("Share of getting on spent moving from where the rider stood to where its animation starts.")]
        [Range(0f, 0.6f)] public float settle = 0.2f;

        [Tooltip("Half the width of its body beside the saddle: getting off to a side ends clear of it.")]
        [Min(0f)] public float bodyHalfWidth = 0.34f;

        [Tooltip("What must not be where the rider's body starts from or ends up.")]
        public LayerMask obstacles = Physics.DefaultRaycastLayers;
    }

    /// <summary>Answering a rider's whistle.</summary>
    [Serializable]
    [StrandSection(Icon = "megaphone", Title = "Called")]
    public sealed class MountCallSection
    {
        [Tooltip("Riders can whistle for it while nobody is on it.")]
        public bool callable = true;

        [Tooltip("It stops this far from who called it, and slows down from this far.")]
        [Min(0.5f)] public float arriveRadius = 2.6f;
        [Min(1f)] public float slowRadius = 7f;

        [Tooltip("Seconds it keeps trying, and seconds without making a meter of way after which it gives up.")]
        [Min(1f)] public float patience = 20f;
        [Min(0.5f)] public float stuckSeconds = 2.5f;
    }

    /// <summary>Where a jump clip takes off and lands (shares of the clip) and how long it is.</summary>
    [Serializable]
    public sealed class StrandJumpWindow
    {
        [Range(0f, 1f)] public float takeOff;
        [Range(0f, 1f)] public float land;
        [Min(0.05f)] public float seconds;

        public StrandJumpWindow() { }

        public StrandJumpWindow(float takeOff, float land, float seconds)
        {
            this.takeOff = takeOff;
            this.land = land;
            this.seconds = seconds;
        }

        public JumpWindow Build() => new JumpWindow(takeOff, land, seconds);
    }

    /// <summary>
    /// Its Animator: one state per pose (prefix + Move, Jump, JumpSlow, Fall, Land, Neigh, Shake, Graze) picked from
    /// code, so the controller needs no transitions, and four float parameters (prefix + Speed, Turn, Rate, JumpTime).
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "film", Title = "Animation")]
    public sealed class MountAnimationSection
    {
        [Tooltip("Its Animator. Empty: the first one under it.")]
        public Animator? animator;

        [Tooltip("Put before every state and parameter name (MT_Move, MT_Speed…).")]
        public string prefix = "MT_";

        [Tooltip("Seconds of cross-fade between poses.")]
        [Min(0f)] public float blend = 0.15f;

        [Tooltip("A jump at speed, and one from a stand: where its clip leaves the ground and lands (measured from the clip's root).")]
        public StrandJumpWindow jump = new StrandJumpWindow(0.18f, 0.62f, 1.45f);
        public StrandJumpWindow jumpSlow = new StrandJumpWindow(0.2f, 0.65f, 1.33f);

        [Tooltip("Slower than this at take-off (m/s) it jumps from a stand.")]
        [Min(0f)] public float slowJumpBelow = 2.5f;

        [Tooltip("Seconds of the landing after a fall; falls shorter than the second number are not shown.")]
        [Min(0.05f)] public float landSeconds = 0.6f;
        [Min(0f)] public float fallAfter = 0.18f;

        [Tooltip("Seconds a neigh and a shake of the head last.")]
        [Min(0.1f)] public float neighSeconds = 1.7f;
        [Min(0.1f)] public float shakeSeconds = 2.6f;

        [Tooltip("Standing this long with nobody on it, it grazes (0: never).")]
        [Min(0f)] public float grazeAfter = 9f;
    }

    /// <summary>Hoof beats in step with its gait, a neigh when it answers a call, a snort when someone gets on, a thud on landing.</summary>
    [Serializable]
    [StrandSection(Icon = "volume-2", Title = "Sounds")]
    public sealed class MountSoundsSection
    {
        [Tooltip("Where they play. Empty: one is added while playing.")]
        public AudioSource? source;

        [Tooltip("Hoof beats: a walk has four to a stride, a trot two, a canter three, a gallop four.")]
        public AudioClip[] steps = new AudioClip[0];
        public AudioClip[] neighs = new AudioClip[0];
        public AudioClip? snort;

        [Range(0f, 1f)] public float stepVolume = 0.5f;
        [Range(0f, 1f)] public float voiceVolume = 0.8f;
    }

    // ---------------------------------------------------------------- rider

    /// <summary>How the rider's body gets on and off: the tracks measured from its animations.</summary>
    [Serializable]
    [StrandSection(Icon = "log-in", Title = "Getting On & Off")]
    public sealed class RiderTracksSection
    {
        [Tooltip("The ways its body takes getting on and off each side, measured from its clips (Measure in the Inspector). Empty: plain arcs.")]
        public StrandRiderTracks? tracks;

        [Tooltip("The size of this body against the one the tracks were measured with (1: the same).")]
        [Min(0.1f)] public float trackScale = 1f;

        [Tooltip("Where its hips are from its root while it sits (the mount puts them on the saddle). The tracks' own value wins when they have one.")]
        public Vector3 seatedHips = new Vector3(0f, 0.65f, 0f);

        [Tooltip("The radius of its body: getting off ends clear of the mount by this much.")]
        [Min(0.05f)] public float radius = 0.28f;
    }

    /// <summary>The player's buttons to get on and off and to whistle.</summary>
    [Serializable]
    [StrandSection(Icon = "gamepad-2", Title = "Player")]
    public sealed class RiderPlayerSection
    {
        [Tooltip("Reads the buttons below for the player's character. The stick drives the mount, sprint gallops, jump jumps and crouch keeps it to a walk.")]
        public bool enabled = true;

        [Tooltip("Gets on the nearest free mount within reach, or off the one it rides.")]
        [Strand.Modules.Input.StrandInput] public string mount = "<Keyboard>/e|<Gamepad>/buttonNorth";

        [Tooltip("Calls the nearest free mount.")]
        [Strand.Modules.Input.StrandInput] public string whistle = "<Keyboard>/u|<Gamepad>/dpad/up";

        [Tooltip("How far (meters) the whistle carries.")]
        [Min(1f)] public float callRange = 80f;

        [Tooltip("Played where the rider whistles.")]
        public AudioClip? whistleSound;
    }

    /// <summary>
    /// The rider's Animator: the same poses as the mount under its own prefix (RD_Move…, RD_Speed…), plus getting on
    /// and off each side (RD_Mount_Left, RD_Dismount_Right…) and a bool that is on while it rides.
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "film", Title = "Animation")]
    public sealed class RiderAnimationSection
    {
        [Tooltip("Put before every state and parameter name.")]
        public string prefix = "RD_";

        [Tooltip("A bool of the Animator, on from getting on until back on foot (states go back to the ground ones when it turns off).")]
        public string ridingBool = "RD_Riding";

        [Tooltip("Seconds of cross-fade between poses.")]
        [Min(0f)] public float blend = 0.15f;

        [Tooltip("Keeps the rider's bounce in step with the mount's stride: how hard it catches up, and the most it may speed up or slow down.")]
        [Min(0f)] public float phaseGain = 4f;
        [Range(0f, 1f)] public float phaseLimit = 0.5f;
    }

    /// <summary>Feet in the stirrups and hands on the reins (needs a humanoid with IK Pass on its base layer).</summary>
    [Serializable]
    [StrandSection(Icon = "hand", Title = "Hands & Feet")]
    public sealed class RiderLimbsSection
    {
        public bool feet = true;
        public bool hands = true;

        [Tooltip("How much the feet and hands follow (1: all the way).")]
        [Range(0f, 1f)] public float feetWeight = 1f;
        [Range(0f, 1f)] public float handsWeight = 0.8f;
    }
}
