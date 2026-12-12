#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>Which moves the character does. The jump button vaults, climbs onto and jumps to ledges; crouch slides, drops to hang and jumps down.</summary>
    [Serializable]
    [StrandSection(Icon = "person-standing", Title = "Moves")]
    public sealed class ParkourMoves
    {
        [Tooltip("Jump at a low, thin obstacle: a hand on it and over.")]
        public bool vault = true;
        [Tooltip("Jump at a low but deep obstacle: a long jump over it.")]
        public bool vaultOver = true;
        [Tooltip("Crouch while running at something at head height: slide under it.")]
        public bool slide = true;
        [Tooltip("Jump at a block about waist high: step onto it.")]
        public bool stepUp = true;
        [Tooltip("Jump at a block up to arm's reach: climb onto it.")]
        public bool climbUp = true;
        [Tooltip("Jump under a Strand Ledge: jump up and hang from it.")]
        public bool ledgeGrab = true;
        [Tooltip("Crouch at an edge with a Strand Ledge: lower yourself and hang from it.")]
        public bool dropToLedge = true;
        [Tooltip("Crouch at an edge with a drop: a controlled jump down.")]
        public bool jumpDown = true;

        [Tooltip("Sprinting at a low obstacle or a bar vaults or slides without a button.")]
        public bool autoWhenSprinting = true;
    }

    /// <summary>The sizes that decide each move, in meters from the feet. The defaults fit a 1.8 m humanoid.</summary>
    [Serializable]
    [StrandSection(Icon = "ruler", Title = "Sizes")]
    public sealed class ParkourSizes
    {
        [Tooltip("Vault: obstacles this high (from, to), and no thicker than Vault Depth.")]
        public Vector2 vault = new Vector2(0.45f, 1.25f);
        [Min(0f)] public float vaultDepth = 0.9f;
        [Tooltip("Thicker obstacles up to this height and depth get a long vault.")]
        public Vector2 vaultOver = new Vector2(1.1f, 2.6f);
        [Tooltip("Highest block it steps onto, and highest it climbs onto.")]
        [Min(0f)] public float stepUp = 1.05f;
        [Min(0f)] public float climbUp = 2.1f;
        [Tooltip("Ledges this high (from, to) are jumped up to.")]
        public Vector2 ledge = new Vector2(1.5f, 2.7f);
        [Tooltip("Free height under a bar for a slide (from, to).")]
        public Vector2 slideClearance = new Vector2(0.55f, 1.5f);
        [Tooltip("Drops a controlled jump down is offered for (from, to).")]
        public Vector2 jumpDown = new Vector2(0.9f, 4.5f);
        [Tooltip("Farthest the obstacle's face may be from the feet (running: plus Running Reach).")]
        [Min(0.1f)] public float reach = 1.1f;
        [Min(0f)] public float runningReach = 0.8f;
        [Tooltip("Sprinting, an automatic move starts this close.")]
        [Min(0f)] public float autoDistance = 1.2f;
    }

    /// <summary>How long each move takes. Arriving fast speeds vaults up.</summary>
    [Serializable]
    [StrandSection(Icon = "timer", Title = "Timing")]
    public sealed class ParkourTiming
    {
        [Min(0.1f)] public float vault = 0.75f;
        [Min(0.1f)] public float vaultOver = 0.9f;
        [Tooltip("Seconds still before a vault leaves the ground.")]
        [Min(0f)] public float takeOff = 0.1f;
        [Min(0.1f)] public float stepUp = 0.6f;
        [Min(0.1f)] public float climbUp = 1.1f;
        [Min(0.1f)] public float ledgeGrab = 0.5f;
        [Min(0.1f)] public float dropToLedge = 0.6f;
        [Tooltip("Slide speed (m/s) and how far past the bar it goes.")]
        [Min(0.5f)] public float slideSpeed = 4f;
        [Min(0.5f)] public float slideLength = 3f;
        [Tooltip("Speed it keeps after a vault or a slide.")]
        [Min(0f)] public float exitSpeed = 2.5f;
        [Tooltip("The body follows an arc over what it vaults and rises before it moves in when it climbs. Off when the clips lift the body themselves.")]
        public bool liftBody = true;
    }

    /// <summary>
    /// The Animator states each move plays (cross-faded), and the ones it holds while hanging from a ledge, climbing
    /// or riding a zip line (it goes back to what played before when it lets go). Empty or missing states are skipped.
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard", Title = "Animation")]
    public sealed class ParkourAnimation
    {
        public bool enabled = true;
        public string vault = "Vault";
        public string vaultOver = "Vault Over";
        public string slide = "Slide";
        public string stepUp = "Step Up";
        public string climbUp = "Climb Up";
        public string ledgeGrab = "Ledge Grab";
        public string dropToLedge = "Drop To Ledge";
        public string jumpDown = "Jump Down";
        [Tooltip("Seconds of the cross-fade.")]
        [Min(0f)] public float fade = 0.1f;
        [Tooltip("A float parameter set to how fast the move plays (1 = normal). Empty: none.")]
        public string speedParameter = "";

        [Tooltip("Played while it hangs from a ledge (a blend tree on Hold X shimmies).")]
        public string hang = "Hang";
        [Tooltip("Played while it climbs a ladder or a wall (Hold Y as the state's speed multiplier stops the clip when it stops).")]
        public string climb = "Climb";
        [Tooltip("Played while it rides a zip line.")]
        public string zipline = "Zipline";
        [Tooltip("A float parameter set while holding on to how fast it moves to its right, -1 to 1 of the traversable's speed. Empty: none.")]
        public string holdX = "HoldX";
        [Tooltip("A float parameter set while holding on to how fast it moves up, -1 to 1 of the traversable's speed. Empty: none.")]
        public string holdY = "HoldY";
    }

    /// <summary>What the probes see.</summary>
    [Serializable]
    [StrandSection(Icon = "scan", Title = "Probes")]
    public sealed class ParkourProbes
    {
        [Tooltip("The layers obstacles, ledges and the ground are on.")]
        public LayerMask layers = ~0;

        [Tooltip("Draws the last scan in the Scene view while playing.")]
        public bool drawScan = true;
    }
}
