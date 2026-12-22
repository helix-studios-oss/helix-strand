using System;
using System.Collections.Generic;

namespace Strand.Modules.Camera
{
    /// <summary>How a shot places the camera (spec: modules/camera/spec/camera-v0.md, rule 1).</summary>
    public enum ShotKind
    {
        /// <summary>Orbits around Follow at a yaw and pitch the player turns; Side makes it over-the-shoulder; zoom with the scroll wheel.</summary>
        ThirdPerson,
        /// <summary>At Follow's eyes; the player turns it; head bobbing, leaning and noise.</summary>
        FirstPerson,
        /// <summary>Behind and above Follow, turning with Follow's facing.</summary>
        Follow,
        /// <summary>Stays where the shot's object is; turns to Look at, or looks along the object's forward.</summary>
        Fixed,
        /// <summary>Behind Follow, keeping Follow and Look at (an enemy) in view.</summary>
        LockOn,
        /// <summary>Slides along a path to the point nearest to Follow and aims at it.</summary>
        Track,
        /// <summary>Frames every target of a list, looking along the shot object's forward.</summary>
        Group,
        /// <summary>Anchored to an object (or the shot's own position); the player can peek around within limits.</summary>
        Anchor,
        /// <summary>Moves along a path over a duration, like a camera dolly in a cutscene.</summary>
        Animation,
    }

    /// <summary>How a blend eases from one pose to the next.</summary>
    public enum BlendCurve { Cut, Linear, EaseInOut, EaseIn, EaseOut }

    /// <summary>A change of shot: how long it takes and how it eases.</summary>
    public readonly struct Blend : IEquatable<Blend>
    {
        public Blend(double duration, BlendCurve curve)
        {
            Duration = Math.Max(0, duration);
            Curve = curve;
        }

        public double Duration { get; }
        public BlendCurve Curve { get; }

        public static readonly Blend Cut = new Blend(0, BlendCurve.Cut);
        public static readonly Blend Default = new Blend(0.6, BlendCurve.EaseInOut);

        public bool IsCut => Curve == BlendCurve.Cut || Duration <= 0;

        /// <summary>The eased weight at <paramref name="t"/> (0..1).</summary>
        public static double Ease(BlendCurve curve, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            switch (curve)
            {
                case BlendCurve.Cut: return 1;
                case BlendCurve.EaseIn: return t * t;
                case BlendCurve.EaseOut: return 1 - (1 - t) * (1 - t);
                case BlendCurve.EaseInOut: return t * t * (3 - 2 * t);
                default: return t;
            }
        }

        public static string Name(BlendCurve curve) => curve switch
        {
            BlendCurve.Cut => "cut",
            BlendCurve.EaseInOut => "ease-in-out",
            BlendCurve.EaseIn => "ease-in",
            BlendCurve.EaseOut => "ease-out",
            _ => "linear",
        };

        public static bool TryParse(string text, out BlendCurve curve)
        {
            switch (text)
            {
                case "cut": curve = BlendCurve.Cut; return true;
                case "linear": curve = BlendCurve.Linear; return true;
                case "ease-in-out": curve = BlendCurve.EaseInOut; return true;
                case "ease-in": curve = BlendCurve.EaseIn; return true;
                case "ease-out": curve = BlendCurve.EaseOut; return true;
                default: curve = BlendCurve.Linear; return false;
            }
        }

        public bool Equals(Blend other) => Duration == other.Duration && Curve == other.Curve;
        public override bool Equals(object? obj) => obj is Blend b && Equals(b);
        public override int GetHashCode() => (Duration, Curve).GetHashCode();
    }

    /// <summary>Where the camera is, where it looks and how wide it sees.</summary>
    public readonly struct CameraPose
    {
        public CameraPose(Vec3 position, Quat rotation, double fov)
        {
            Position = position;
            Rotation = rotation;
            Fov = fov;
        }

        public Vec3 Position { get; }
        public Quat Rotation { get; }

        /// <summary>Vertical field of view, in degrees.</summary>
        public double Fov { get; }

        public static CameraPose Lerp(CameraPose a, CameraPose b, double t) =>
            new CameraPose(Vec3.Lerp(a.Position, b.Position, t), Quat.Slerp(a.Rotation, b.Rotation, t), a.Fov + (b.Fov - a.Fov) * t);

        public override string ToString() => Position + " " + Rotation + " fov " + Fov.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A shot's settings, as the engine describes it. Instructions change the module's copy
    /// (<see cref="ShotState.Settings"/>); engines may refresh the values they bind to variables every tick
    /// (<see cref="ICameraWorld.Sync"/>).
    /// </summary>
    public sealed class ShotSettings
    {
        public ShotKind Kind = ShotKind.ThirdPerson;

        /// <summary>The shot the camera shows first, without an Instruction.</summary>
        public bool IsMain = false;

        // ---- targets

        /// <summary>The object the shot follows (the player, a car); Anchor: the object it is anchored to. Null: the shot's own object.</summary>
        public object? Follow;

        /// <summary>What the shot aims at (Fixed, Track, Animation, Anchor) or keeps in view (Lock-on). Null: nothing.</summary>
        public object? LookAt;

        /// <summary>Group: the objects to frame (Follow is added when set).</summary>
        public List<object> Targets = new List<object>();

        /// <summary>Track and Animation: the path, in world space.</summary>
        public List<Vec3> Path = new List<Vec3>();

        // ---- viewport

        /// <summary>Vertical field of view, degrees.</summary>
        public double Fov = 60;

        /// <summary>Roll, degrees (a tilted "Dutch" angle).</summary>
        public double Dutch = 0;

        // ---- distance and offsets

        /// <summary>Third person, Follow, Lock-on, Anchor: meters from the look point. Group: the closest it gets.</summary>
        public double Distance = 5;

        /// <summary>Follow and Lock-on: meters above the look point.</summary>
        public double Height = 1.5;

        /// <summary>Third person, Follow, Lock-on: meters to the right (negative: left). Over-the-shoulder cameras use 0.5 to 1.</summary>
        public double Side = 0;

        /// <summary>The look point (the pivot) is this high above Follow's position (and above each target's).</summary>
        public double LookHeight = 1.4;

        /// <summary>First person: the eyes are this high above Follow's position.</summary>
        public double EyeHeight = 1.6;

        /// <summary>Seconds to catch up with a moving target (0 follows at once).</summary>
        public double Damping = 0.1;

        /// <summary>Fixed, Track, Animation, Anchor: seconds to turn toward Look at (0 at once).</summary>
        public double AimDamping = 0.15;

        // ---- orbit and look input

        /// <summary>Third person, First person, Anchor: start angle; 0 looks along +Z (Anchor: offset from the object's facing).</summary>
        public double Yaw = 0;

        /// <summary>Start angle below the horizon (negative looks up).</summary>
        public double Pitch = 15;

        public double MinPitch = -40;
        public double MaxPitch = 75;

        /// <summary>
        /// Third person: when set, the camera slides on a curve through three rings around Follow instead of a
        /// sphere at <see cref="Distance"/>: Min Pitch is on the bottom ring, Max Pitch on the top one. The zoom
        /// scales it by the zoomed distance over Distance.
        /// </summary>
        public OrbitRings? Rings;

        /// <summary>When set, the yaw stays within this many degrees of the start yaw (Anchor: of the object's facing).</summary>
        public double? MaxYaw;

        /// <summary>The player's look input turns it (Third person, First person, Anchor).</summary>
        public bool UseInput = true;

        /// <summary>Third person and First person: when it becomes current, it starts facing where the camera faces, so changing between shots the player turns keeps the view.</summary>
        public bool MatchView = true;

        /// <summary>Multiplies the look input, left-right and up-down.</summary>
        public double SensitivityX = 1;
        public double SensitivityY = 1;

        /// <summary>Third person: after <see cref="AlignDelay"/> seconds without look input, turns back behind Follow over <see cref="AlignSmooth"/> seconds. Anchor: back to the facing.</summary>
        public bool AutoAlign = false;
        public double AlignDelay = 3;
        public double AlignSmooth = 1;

        // ---- zoom (Third person, Lock-on)

        /// <summary>How far out the camera is, 0 (at <see cref="MinDistance"/>) to 1 (at <see cref="Distance"/>).</summary>
        public double ZoomLevel = 1;

        /// <summary>The closest the zoom gets, meters.</summary>
        public double MinDistance = 1;

        /// <summary>Seconds the zoom takes to catch up.</summary>
        public double ZoomSmooth = 0.1;

        /// <summary>Zoom level per unit of zoom input (a scroll notch).</summary>
        public double ZoomSensitivity = 0.1;

        /// <summary>The player's zoom input changes the zoom level.</summary>
        public bool UseZoomInput = true;

        // ---- aiming (Third person, First person): while the player holds the aim button

        /// <summary>Third person: meters from the pivot while aiming; null keeps the distance.</summary>
        public double? AimDistance;

        /// <summary>Third person: meters to the side while aiming, on the shoulder the shot is on; null keeps the side.</summary>
        public double? AimSide;

        /// <summary>Field of view while aiming; null keeps it.</summary>
        public double? AimFov;

        /// <summary>Look speed while aiming (1: the same).</summary>
        public double AimSensitivity = 1;

        /// <summary>Seconds aiming takes to come in and to go back.</summary>
        public double AimSmooth = 0.1;

        // ---- first person feel

        /// <summary>Meters the head bobs up and down at a run (0: none).</summary>
        public double BobAmount = 0;

        /// <summary>Steps per meter walked (two bobs per step cycle).</summary>
        public double BobFrequency = 0.9;

        /// <summary>Degrees the head leans when strafing (0: none).</summary>
        public double LeanAngle = 0;

        /// <summary>Degrees of slow handheld drift (0: none). Any kind.</summary>
        public double NoiseAngle = 0;

        /// <summary>How fast the handheld drift moves, per second.</summary>
        public double NoiseFrequency = 0.4;

        // ---- group

        /// <summary>Group: meters of room around the targets.</summary>
        public double Margin = 1;

        // ---- animation

        /// <summary>Animation: seconds to travel the path.</summary>
        public double Duration = 4;

        /// <summary>Animation: how it eases along the path.</summary>
        public BlendCurve PathCurve = BlendCurve.EaseInOut;

        /// <summary>Animation: starts over at the end.</summary>
        public bool Loop = false;

        // ---- clipping

        /// <summary>Third person, Follow, Lock-on: move in front of solid things between the look point and the camera.</summary>
        public bool AvoidWalls = true;

        /// <summary>Radius of the camera when it avoids walls.</summary>
        public double WallRadius = 0.2;

        /// <summary>Seconds to ease back out after a wall stops blocking.</summary>
        public double WallRelease = 0.3;

        /// <summary>When set, the camera position stays inside this box.</summary>
        public (Vec3 Min, Vec3 Max)? Bounds;

        /// <summary>The blend used to change to this shot, unless the Instruction gives one.</summary>
        public Blend? BlendIn;

        public ShotSettings Clone()
        {
            var copy = (ShotSettings)MemberwiseClone();
            copy.Targets = new List<object>(Targets);
            copy.Path = new List<Vec3>(Path);
            return copy;
        }

        public static string Name(ShotKind kind) => kind switch
        {
            ShotKind.ThirdPerson => "third-person",
            ShotKind.FirstPerson => "first-person",
            ShotKind.Follow => "follow",
            ShotKind.Fixed => "fixed",
            ShotKind.LockOn => "lock-on",
            ShotKind.Track => "track",
            ShotKind.Group => "group",
            ShotKind.Anchor => "anchor",
            _ => "animation",
        };

        public static bool TryParse(string text, out ShotKind kind)
        {
            foreach (ShotKind k in Enum.GetValues(typeof(ShotKind)))
                if (Name(k) == text) { kind = k; return true; }
            kind = ShotKind.ThirdPerson;
            return false;
        }
    }

    /// <summary>A ring of a third person orbit: meters above Follow's position, and meters away from it.</summary>
    public readonly struct OrbitRing
    {
        public OrbitRing(double height, double radius) { Height = height; Radius = radius; }
        public double Height { get; }
        public double Radius { get; }
    }

    /// <summary>Three rings that shape a third person orbit, like a crane: the camera slides on a curve through them.</summary>
    public readonly struct OrbitRings
    {
        public OrbitRings(OrbitRing top, OrbitRing middle, OrbitRing bottom) { Top = top; Middle = middle; Bottom = bottom; }
        public OrbitRing Top { get; }
        public OrbitRing Middle { get; }
        public OrbitRing Bottom { get; }

        /// <summary>The point of the curve at <paramref name="t"/>: 0 on the bottom ring, 0.5 on the middle one, 1 on the top one.</summary>
        public OrbitRing At(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            // The parabola through the three rings (at t 0, 0.5 and 1).
            double b = (1 - t) * (1 - 2 * t), m = 4 * t * (1 - t), u = t * (2 * t - 1);
            return new OrbitRing(b * Bottom.Height + m * Middle.Height + u * Top.Height, Math.Max(0, b * Bottom.Radius + m * Middle.Radius + u * Top.Radius));
        }

        /// <summary>Where a pitch puts the camera on the curve: Min Pitch at the bottom, Max Pitch at the top.</summary>
        public static double T(double pitch, double minPitch, double maxPitch) =>
            maxPitch - minPitch < 1e-6 ? 0.5 : Math.Max(0, Math.Min(1, (pitch - minPitch) / (maxPitch - minPitch)));
    }

    /// <summary>The player's look input this tick: X turns right and Y up (degrees), Zoom moves in (scroll notches).</summary>
    public readonly struct LookInput
    {
        public LookInput(double x, double y, double zoom = 0, bool aim = false) { X = x; Y = y; Zoom = zoom; Aim = aim; }
        public double X { get; }
        public double Y { get; }
        public double Zoom { get; }

        /// <summary>The player holds the aim button (see <see cref="ShotSettings.AimFov"/>).</summary>
        public bool Aim { get; }

        public bool IsNone => X == 0 && Y == 0 && Zoom == 0 && !Aim;
        public static readonly LookInput None = new LookInput(0, 0);
    }

    /// <summary>What the module needs from an engine.</summary>
    public interface ICameraWorld
    {
        /// <summary>The shots in the scene now.</summary>
        IEnumerable<object> Shots { get; }

        /// <summary>The settings a shot starts with, or null when the object is not a shot.</summary>
        ShotSettings? Describe(object obj);

        bool IsPresent(object obj);

        /// <summary>Where an object is and how it is turned.</summary>
        bool TryGetPose(object obj, out Vec3 position, out Quat rotation);

        /// <summary>
        /// Casts a sphere of <paramref name="radius"/> from <paramref name="from"/> to <paramref name="to"/> and
        /// returns how far it goes before it touches something solid, or null when the way is clear. It
        /// ignores <paramref name="ignore"/> and its parts.
        /// </summary>
        double? Cast(Vec3 from, Vec3 to, double radius, object? ignore);

        /// <summary>The player's look and zoom input this tick for a shot (each shot picks its own controls).</summary>
        LookInput ReadLook(object shot);

        /// <summary>Called every tick for each shot before it is placed: refreshes values the engine binds to variables.</summary>
        void Sync(object shot, ShotSettings settings);

        /// <summary>Width over height of the screen.</summary>
        double Aspect { get; }

        /// <summary>The object whose Events hear the brain's Triggers (the real camera), or null for every Event.</summary>
        object? Brain { get; }

        /// <summary>Places the real camera. <paramref name="focus"/> is the point the shown shot looks at (engines may hide what is between).</summary>
        void Apply(CameraPose pose, Vec3 focus);
    }

    /// <summary>
    /// A world without an engine, for tests and the MCP simulator: objects are names with a position and a
    /// rotation, walls are boxes.
    /// </summary>
    public sealed class SimpleCameraWorld : ICameraWorld
    {
        public sealed class Body
        {
            public Vec3 Position;
            public Quat Rotation = Quat.Identity;
            public bool Present = true;
        }

        public Dictionary<object, Body> Objects { get; } = new Dictionary<object, Body>();

        /// <summary>Shots, in the order they were added. Each one also needs a <see cref="Body"/> (added for you by <see cref="AddShot"/>).</summary>
        public Dictionary<object, ShotSettings> ShotSettings { get; } = new Dictionary<object, ShotSettings>();

        readonly List<object> shotOrder = new List<object>();

        public List<(Vec3 Min, Vec3 Max)> Walls { get; } = new List<(Vec3, Vec3)>();

        /// <summary>The look input every shot reads.</summary>
        public LookInput Look { get; set; } = LookInput.None;

        public LookInput ReadLook(object shot) => Look;

        public void Sync(object shot, ShotSettings settings) { }

        public double Aspect { get; set; } = 16.0 / 9.0;

        public object? Brain { get; set; }

        /// <summary>Where objects that are not in <see cref="Objects"/> are (a host's characters or agents), or null when they are nowhere.</summary>
        public Func<object, (Vec3 Position, Quat Rotation)?>? Locate { get; set; }

        /// <summary>The last pose given to <see cref="Apply"/>.</summary>
        public CameraPose? Camera { get; private set; }

        public Body Add(object obj, Vec3 position, Quat? rotation = null)
        {
            var body = new Body { Position = position, Rotation = rotation ?? Quat.Identity };
            Objects[obj] = body;
            return body;
        }

        public Body AddShot(object obj, ShotSettings settings, Vec3 position, Quat? rotation = null)
        {
            ShotSettings[obj] = settings;
            if (!shotOrder.Contains(obj)) shotOrder.Add(obj);
            return Add(obj, position, rotation);
        }

        public IEnumerable<object> Shots
        {
            get
            {
                foreach (var obj in shotOrder)
                    if (IsPresent(obj)) yield return obj;
            }
        }

        public ShotSettings? Describe(object obj) => ShotSettings.TryGetValue(obj, out var s) ? s : null;

        public bool IsPresent(object obj) => Objects.TryGetValue(obj, out var b) ? b.Present : Locate?.Invoke(obj) != null;

        public bool TryGetPose(object obj, out Vec3 position, out Quat rotation)
        {
            if (Objects.TryGetValue(obj, out var b))
            {
                position = b.Position;
                rotation = b.Rotation;
                return b.Present;
            }
            if (Locate?.Invoke(obj) is (Vec3 p, Quat r))
            {
                position = p;
                rotation = r;
                return true;
            }
            position = Vec3.Zero;
            rotation = Quat.Identity;
            return false;
        }

        public double? Cast(Vec3 from, Vec3 to, double radius, object? ignore)
        {
            var d = to - from;
            double length = d.Length;
            if (length < 1e-9) return null;
            var dir = d * (1 / length);
            double? best = null;
            foreach (var (min, max) in Walls)
            {
                var r = new Vec3(radius, radius, radius);
                if (RayBox(from, dir, min - r, max + r, out double t) && t <= length && (best == null || t < best)) best = t;
            }
            return best;
        }

        static bool RayBox(Vec3 o, Vec3 d, Vec3 min, Vec3 max, out double t)
        {
            double t0 = 0, t1 = double.MaxValue;
            t = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                double oa = axis == 0 ? o.X : axis == 1 ? o.Y : o.Z;
                double da = axis == 0 ? d.X : axis == 1 ? d.Y : d.Z;
                double lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
                double hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
                if (Math.Abs(da) < 1e-12)
                {
                    if (oa < lo || oa > hi) return false;
                    continue;
                }
                double a = (lo - oa) / da, b = (hi - oa) / da;
                if (a > b) (a, b) = (b, a);
                t0 = Math.Max(t0, a);
                t1 = Math.Min(t1, b);
                if (t0 > t1) return false;
            }
            if (t0 <= 0) return false; // starts inside: the look point is in the wall, ignore it
            t = t0;
            return true;
        }

        public void Apply(CameraPose pose, Vec3 focus) => Camera = pose;
    }
}
