using System;
using Strand.Modules.Character;

namespace Strand.Modules.Mounts
{
    /// <summary>A mount: how it moves, how riders get on and off, how it answers a call and how its animation is shown.</summary>
    public sealed class MountSettings
    {
        /// <summary>How it moves: gaits, turning, jumps and breath.</summary>
        public MountProfile Profile { get; set; } = new MountProfile();

        /// <summary>Its jump windows and gestures.</summary>
        public MountAnimationSettings Animation { get; set; } = new MountAnimationSettings();

        // ---- getting on and off

        public bool FromLeft { get; set; } = true;
        public bool FromRight { get; set; } = true;
        public bool FromBack { get; set; } = true;

        /// <summary>How close (meters, flat, from its root) a rider must stand to get on.</summary>
        public double Reach { get; set; } = 2.9;

        /// <summary>Moving faster than this (m/s) nobody gets on, and the rider waits to get off.</summary>
        public double StillSpeed { get; set; } = 0.6;

        /// <summary>Share of getting on spent moving from where the rider stood to where the animation starts.</summary>
        public double Settle { get; set; } = 0.2;

        /// <summary>Half the width of its body beside the saddle: getting off to a side ends clear of it.</summary>
        public double BodyHalfWidth { get; set; } = 0.34;

        // ---- called

        /// <summary>Riders can whistle for it while nobody is on it.</summary>
        public bool Callable { get; set; } = true;

        /// <summary>It stops this far from who called it.</summary>
        public double ArriveRadius { get; set; } = 2.6;

        /// <summary>From this far it slows down.</summary>
        public double SlowRadius { get; set; } = 7;

        /// <summary>Seconds it keeps trying.</summary>
        public double Patience { get; set; } = 20;

        /// <summary>Seconds without making a meter of way after which it gives up.</summary>
        public double StuckSeconds { get; set; } = 2.5;

        public bool Allows(MountSide side) => side switch
        {
            MountSide.Left => FromLeft,
            MountSide.Right => FromRight,
            _ => FromBack,
        };
    }

    /// <summary>A character that can ride: the ways its body takes getting on and off, its size against them and its whistle.</summary>
    public sealed class RiderSettings
    {
        readonly MountTrack?[] tracks = new MountTrack?[6];

        /// <summary>The size of this body against the one the tracks were measured with (1 = the same).</summary>
        public double TrackScale { get; set; } = 1;

        /// <summary>The radius of its body (getting off ends clear of the mount by this much).</summary>
        public double Radius { get; set; } = 0.28;

        /// <summary>How far (meters) a whistle carries.</summary>
        public double CallRange { get; set; } = 80;

        /// <summary>The way its body takes getting on from a side (or off to it), or null when none was measured.</summary>
        public MountTrack? MeasuredTrack(MountSide side, bool dismount) => tracks[Index(side, dismount)];

        /// <summary>The way it takes: the measured one, else a plain arc.</summary>
        public MountTrack Track(MountSide side, bool dismount) => tracks[Index(side, dismount)] ?? MountTrack.Default(side, dismount);

        public void SetTrack(MountSide side, bool dismount, MountTrack? track) => tracks[Index(side, dismount)] = track;

        static int Index(MountSide side, bool dismount) => Math.Max(0, Math.Min(2, (int)side)) * 2 + (dismount ? 1 : 0);
    }

    /// <summary>The buttons of a rider this tick (pressed this tick, not held).</summary>
    public readonly struct RiderButtons
    {
        public RiderButtons(bool mount, bool whistle)
        {
            Mount = mount;
            Whistle = whistle;
        }

        /// <summary>Get on the nearest free mount, or off the one it rides.</summary>
        public bool Mount { get; }

        /// <summary>Call the nearest free mount.</summary>
        public bool Whistle { get; }
    }

    /// <summary>
    /// Where a rider's body goes this step, in the seat's frame: x right, y up, z forward, the origin where its feet
    /// are once seated, level and facing where the mount heads.
    /// </summary>
    public readonly struct RiderPlacement
    {
        public RiderPlacement(Vec3 local, double yaw, double seatedPosition, double seatedRotation, double land)
        {
            Local = local;
            Yaw = yaw;
            SeatedPosition = seatedPosition;
            SeatedRotation = seatedRotation;
            Land = land;
        }

        public Vec3 Local { get; }

        /// <summary>Degrees the body faces from the seat's forward.</summary>
        public double Yaw { get; }

        /// <summary>0: on the level frame; 1: carried by the seat as it moves and tilts with the mount's back.</summary>
        public double SeatedPosition { get; }

        /// <summary>0: upright, facing <see cref="Yaw"/>; 1: turned like the seat.</summary>
        public double SeatedRotation { get; }

        /// <summary>0 .. 1: how much of the way down to the ground under it the body goes (the end of getting off).</summary>
        public double Land { get; }

        public static readonly RiderPlacement Seated = new RiderPlacement(Vec3.Zero, 0, 1, 1, 0);
    }

    /// <summary>What happened when a mount's body moved.</summary>
    public readonly struct MountMoveResult
    {
        public MountMoveResult(bool blocked, bool glancing)
        {
            Blocked = blocked;
            Glancing = glancing;
        }

        /// <summary>A wall head on: it stopped.</summary>
        public bool Blocked { get; }

        /// <summary>A glancing wall: it went along it, slowed to a walk.</summary>
        public bool Glancing { get; }
    }
}
