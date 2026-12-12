using System;
using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Traversal
{
    /// <summary>What a character does with the obstacle or the edge in front of it.</summary>
    public enum ParkourMove
    {
        None = 0,
        /// <summary>A hand on a low, thin obstacle and over it.</summary>
        Vault = 1,
        /// <summary>A long jump over a low but deep obstacle.</summary>
        VaultOver = 2,
        /// <summary>A running slide under something at head height.</summary>
        Slide = 3,
        /// <summary>Onto a block about waist high.</summary>
        StepUp = 4,
        /// <summary>Onto a block up to arm's reach.</summary>
        ClimbUp = 5,
        /// <summary>A jump up to a ledge (a Hang traversable) and hanging from it.</summary>
        LedgeGrab = 6,
        /// <summary>From standing on a ledge down to hanging from it.</summary>
        DropToLedge = 7,
        /// <summary>A controlled jump down from an edge.</summary>
        JumpDown = 8,
    }

    /// <summary>A level designer's hint on an obstacle; Auto lets its shape decide.</summary>
    public enum SurfaceHint
    {
        Auto = 0,
        Vault = 1,
        VaultOver = 2,
        Slide = 3,
        /// <summary>Climbed onto, never vaulted.</summary>
        Climb = 4,
        /// <summary>No parkour on this one.</summary>
        Blocked = 5,
    }

    /// <summary>The button that asked for the move.</summary>
    public enum ParkourButton
    {
        None = 0,
        Jump = 1,
        Crouch = 2,
    }

    /// <summary>The sizes that decide each move (meters, from the feet). Defaults fit a 1.8 m humanoid.</summary>
    public sealed class ParkourRules
    {
        /// <summary>Least facing (dot of the walking direction and the face) for any move at an obstacle.</summary>
        public double MinFacing { get; set; } = 0.6;
        /// <summary>Farthest the front face may be from the feet.</summary>
        public double MaxDistance { get; set; } = 1.1;
        /// <summary>Running, the button is pressed earlier: this much more reach.</summary>
        public double RunningExtraReach { get; set; } = 0.8;

        public double VaultMinHeight { get; set; } = 0.45;
        public double VaultMaxHeight { get; set; } = 1.25;
        /// <summary>Thicker than this a vault becomes a long jump over (or a climb).</summary>
        public double VaultMaxDepth { get; set; } = 0.9;
        public double VaultOverMaxHeight { get; set; } = 1.1;
        public double VaultOverMaxDepth { get; set; } = 2.6;
        /// <summary>Lowest the landing behind an obstacle may be (a vault is not a jump off a cliff).</summary>
        public double MaxLandingDrop { get; set; } = 2;

        public double StepUpMaxHeight { get; set; } = 1.05;
        public double ClimbUpMaxHeight { get; set; } = 2.1;

        /// <summary>Range of ledge heights the character jumps up and hangs from.</summary>
        public double LedgeMinHeight { get; set; } = 1.5;
        public double LedgeMaxHeight { get; set; } = 2.7;

        /// <summary>Free height under an obstacle for a slide.</summary>
        public double SlideMinClearance { get; set; } = 0.55;
        public double SlideMaxClearance { get; set; } = 1.5;

        /// <summary>Range of drops a controlled jump down is offered for.</summary>
        public double JumpDownMinHeight { get; set; } = 0.9;
        public double JumpDownMaxHeight { get; set; } = 4.5;

        /// <summary>Sprinting, a vault or slide starts by itself this close to the obstacle.</summary>
        public double AutoDistance { get; set; } = 1.2;
        /// <summary>Sprinting, the obstacle must be this straight ahead (dot) for an automatic move.</summary>
        public double AutoMinFacing { get; set; } = 0.85;
    }

    /// <summary>A character's parkour: the rules, how long each move takes and what starts by itself.</summary>
    public sealed class ParkourSettings
    {
        public ParkourRules Rules { get; set; } = new ParkourRules();

        /// <summary>Which moves it does; the rest are never chosen.</summary>
        public HashSet<ParkourMove> Moves { get; } = new HashSet<ParkourMove>
        {
            ParkourMove.Vault, ParkourMove.VaultOver, ParkourMove.Slide, ParkourMove.StepUp, ParkourMove.ClimbUp,
            ParkourMove.LedgeGrab, ParkourMove.DropToLedge, ParkourMove.JumpDown,
        };

        /// <summary>Sprinting at a low obstacle or a bar vaults or slides without a button.</summary>
        public bool AutoWhenSprinting { get; set; } = true;

        /// <summary>
        /// The body follows an arc over what it vaults and climbs. Off when the move's animation lifts the body
        /// itself (its root stays low).
        /// </summary>
        public bool LiftBody { get; set; } = true;

        public double VaultSeconds { get; set; } = 0.75;
        public double VaultOverSeconds { get; set; } = 0.9;
        /// <summary>Seconds standing still before a vault leaves the ground (the take-off).</summary>
        public double VaultDelay { get; set; } = 0.1;
        public double StepUpSeconds { get; set; } = 0.6;
        public double ClimbUpSeconds { get; set; } = 1.1;
        public double GrabSeconds { get; set; } = 0.5;
        public double DropSeconds { get; set; } = 0.6;
        /// <summary>Meters per second of a slide, and how far it goes past the obstacle.</summary>
        public double SlideSpeed { get; set; } = 4;
        public double SlideLength { get; set; } = 3;
        public double JumpDownSpeed { get; set; } = 2.5;
        public double JumpDownSeconds { get; set; } = 0.3;
        /// <summary>Speed it keeps going at after a vault or a slide.</summary>
        public double ExitSpeed { get; set; } = 2.5;
        /// <summary>Meters past the back of a vaulted obstacle where the feet land.</summary>
        public double LandOffset { get; set; } = 0.55;
        /// <summary>Running faster than this speeds the move up, up to <see cref="MaxPlaybackScale"/> times.</summary>
        public double ClipSpeed { get; set; } = 3.5;
        public double MaxPlaybackScale { get; set; } = 1.5;
    }

    /// <summary>
    /// What the probes found in front of the character (heights from the feet). The scanner fills it from the
    /// engine's ray casts; <see cref="ParkourSelector"/> decides the move from it.
    /// </summary>
    public struct ObstacleScan
    {
        /// <summary>Something in front, close enough to be an obstacle.</summary>
        public bool Found;
        /// <summary>Horizontal distance from the feet to its front face.</summary>
        public double Distance;
        /// <summary>1 = walking straight at it, 0 = along it.</summary>
        public double Facing;
        /// <summary>Its top above the feet; negative when no top was found within reach (a tall wall).</summary>
        public double TopHeight;
        /// <summary>Thickness along the walking direction; <see cref="double.MaxValue"/> when longer than the probe.</summary>
        public double Depth;
        public bool LandingFound;
        public double LandingHeight;
        /// <summary>A standing body fits on its top.</summary>
        public bool RoomOnTop;
        /// <summary>The ledge (a Hang traversable) on its top edge, or null.</summary>
        public Traversable? Ledge;
        /// <summary>Only the probes at head height hit: something to slide under.</summary>
        public bool HighOnly;
        /// <summary>Free height under it (for a slide).</summary>
        public double Clearance;
        /// <summary>Room to come out of a slide on the other side.</summary>
        public bool ExitFound;
        public SurfaceHint Hint;
        /// <summary>Standing at an edge: no ground right in front of the feet.</summary>
        public bool EdgeAhead;
        /// <summary>How far down the ground below that edge is; <see cref="double.MaxValue"/> when out of reach.</summary>
        public double DropHeight;
        /// <summary>The ledge under the feet to hang from, or null.</summary>
        public Traversable? DropLedge;

        // Points the moves need (world space).
        public Vec3 Front;
        /// <summary>Horizontal, into the obstacle.</summary>
        public Vec3 Inward;
        public Vec3 Top;
        public Vec3 Landing;
        public Vec3 SlideExit;

        public static ObstacleScan Empty => new ObstacleScan { TopHeight = -1, Depth = double.MaxValue, DropHeight = double.MaxValue };
    }

    /// <summary>
    /// Decides the parkour move for what the probes found and the button pressed. Jump: a vault, a long jump
    /// over, a step or climb onto, or a jump to a ledge. Crouch: a slide under something while running, hanging
    /// from the ledge under the feet, or a controlled jump down from an edge.
    /// </summary>
    public static class ParkourSelector
    {
        public static ParkourMove Choose(in ObstacleScan scan, ParkourButton button, bool running, ParkourRules rules) => button switch
        {
            ParkourButton.Jump => OnJump(scan, running, rules),
            ParkourButton.Crouch => OnCrouch(scan, running, rules),
            _ => ParkourMove.None,
        };

        static bool InFront(in ObstacleScan s, bool running, ParkourRules r) =>
            s.Found && s.Facing >= r.MinFacing && s.Distance <= r.MaxDistance + (running ? r.RunningExtraReach : 0);

        static ParkourMove OnJump(in ObstacleScan s, bool running, ParkourRules r)
        {
            if (!InFront(s, running, r) || s.HighOnly || s.Hint == SurfaceHint.Blocked || s.Hint == SurfaceHint.Slide) return ParkourMove.None;
            double height = s.TopHeight;
            if (height < 0) return ParkourMove.None;
            if (s.Ledge != null && height >= r.LedgeMinHeight && height <= r.LedgeMaxHeight) return ParkourMove.LedgeGrab;
            if (height < r.VaultMinHeight) return ParkourMove.None;

            bool landing = s.LandingFound && s.LandingHeight >= -r.MaxLandingDrop;
            if (height <= r.VaultMaxHeight && landing && s.Hint != SurfaceHint.Climb)
            {
                bool thin = s.Depth <= r.VaultMaxDepth;
                if (s.Hint == SurfaceHint.Vault || (thin && s.Hint != SurfaceHint.VaultOver)) return ParkourMove.Vault;
                if (height <= r.VaultOverMaxHeight && (s.Hint == SurfaceHint.VaultOver || s.Depth <= r.VaultOverMaxDepth))
                    return ParkourMove.VaultOver;
            }

            if (!s.RoomOnTop) return ParkourMove.None;
            if (height <= r.StepUpMaxHeight) return ParkourMove.StepUp;
            if (height <= r.ClimbUpMaxHeight) return ParkourMove.ClimbUp;
            return ParkourMove.None;
        }

        static ParkourMove OnCrouch(in ObstacleScan s, bool running, ParkourRules r)
        {
            if (s.EdgeAhead)
            {
                if (s.DropLedge != null) return ParkourMove.DropToLedge;
                if (s.DropHeight >= r.JumpDownMinHeight && s.DropHeight <= r.JumpDownMaxHeight) return ParkourMove.JumpDown;
                return ParkourMove.None;
            }
            if (!running || !InFront(s, running, r) || s.Hint == SurfaceHint.Blocked) return ParkourMove.None;
            bool under = s.HighOnly || s.Hint == SurfaceHint.Slide;
            if (under && s.ExitFound && s.Clearance >= r.SlideMinClearance && s.Clearance <= r.SlideMaxClearance) return ParkourMove.Slide;
            return ParkourMove.None;
        }

        /// <summary>
        /// The move a sprint starts by itself: a vault or a long jump over a low obstacle, or a slide under a bar,
        /// when it is straight ahead and close. Never a climb or a drop.
        /// </summary>
        public static ParkourMove ChooseAutomatic(in ObstacleScan scan, ParkourRules rules)
        {
            if (!scan.Found || scan.Facing < rules.AutoMinFacing || scan.Distance > rules.AutoDistance) return ParkourMove.None;
            var jump = Choose(scan, ParkourButton.Jump, true, rules);
            if (jump == ParkourMove.Vault || jump == ParkourMove.VaultOver) return jump;
            var ahead = scan;
            ahead.EdgeAhead = false; // an edge further on is not this move's business
            return Choose(ahead, ParkourButton.Crouch, true, rules) == ParkourMove.Slide ? ParkourMove.Slide : ParkourMove.None;
        }

        /// <summary>How much faster a move plays when the character arrives fast (never slower, at most <paramref name="max"/>).</summary>
        public static double PlaybackScale(double speed, double clipSpeed, double max)
        {
            if (clipSpeed <= 0.01 || max <= 1) return 1;
            double scale = speed / clipSpeed;
            return scale < 1 ? 1 : scale > max ? max : scale;
        }

        public static string Name(ParkourMove move) => move switch
        {
            ParkourMove.Vault => "vault",
            ParkourMove.VaultOver => "vault-over",
            ParkourMove.Slide => "slide",
            ParkourMove.StepUp => "step-up",
            ParkourMove.ClimbUp => "climb-up",
            ParkourMove.LedgeGrab => "ledge-grab",
            ParkourMove.DropToLedge => "drop-to-ledge",
            ParkourMove.JumpDown => "jump-down",
            _ => "",
        };
    }

    /// <summary>A ray hit, as the engine reports it.</summary>
    public struct ProbeHit
    {
        public Vec3 Point;
        public Vec3 Normal;
        public double Distance;
        public SurfaceHint Hint;
    }

    /// <summary>What parkour needs from the engine: who does it, with what settings, and rays and room checks that ignore the character.</summary>
    public interface IParkourWorld
    {
        /// <summary>True when the character does parkour (Unity: a Strand Parkour next to its Strand Character).</summary>
        bool HasParkour(object character);

        ParkourSettings SettingsOf(object character);

        /// <summary>The nearest solid hit along a ray, ignoring the character's own colliders.</summary>
        bool Cast(object character, Vec3 origin, Vec3 direction, double length, out ProbeHit hit);

        /// <summary>True when a standing body of that size fits with its feet there.</summary>
        bool Fits(object character, Vec3 feet, double radius, double height);
    }
}
