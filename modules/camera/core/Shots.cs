using System;
using System.Collections.Generic;

namespace Strand.Modules.Camera
{
    /// <summary>How a shot places the camera (spec: modules/camera/spec/camera-v0.md, rule 1).</summary>
    public enum ShotKind
    {
        /// <summary>Stays where the shot's object is; aims at Look at, or along the object's forward.</summary>
        Fixed,
        /// <summary>Third person: behind and above Follow, turning with Follow's facing.</summary>
        Follow,
        /// <summary>Around Follow at a yaw and pitch that the player's look input turns; Side makes it an over-the-shoulder camera.</summary>
        Orbit,
        /// <summary>At Follow's eyes; the player's look input turns it.</summary>
        FirstPerson,
        /// <summary>Behind Follow, keeping Follow and Look at (an enemy) in view.</summary>
        LockOn,
        /// <summary>Stays where the shot's object is and turns to keep Look at (or Follow) in view.</summary>
        Track,
        /// <summary>Slides along a path to the point nearest to Follow and aims at it.</summary>
        Rail,
        /// <summary>Frames every target of a list, looking along the shot object's forward.</summary>
        Group,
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
    /// A shot's settings, as the engine describes it when the module first sees it. Instructions change the
    /// module's copy (<see cref="ShotState.Settings"/>), not the engine's.
    /// </summary>
    public sealed class ShotSettings
    {
        public ShotKind Kind = ShotKind.Follow;

        /// <summary>Among live shots the highest priority is shown; equal priorities: the one made live last.</summary>
        public int Priority = 10;

        /// <summary>Live from the start, without an Instruction.</summary>
        public bool StartLive = false;

        /// <summary>The object the shot follows (the player, a car). Null: the shot's own object.</summary>
        public object? Follow;

        /// <summary>What the shot aims at (Fixed, Track, Rail) or keeps in view (Lock-on). Null: nothing.</summary>
        public object? LookAt;

        /// <summary>Group: the objects to frame (Follow is added when set).</summary>
        public List<object> Targets = new List<object>();

        /// <summary>Rail: the path, in world space.</summary>
        public List<Vec3> Path = new List<Vec3>();

        /// <summary>Vertical field of view, degrees.</summary>
        public double Fov = 60;

        /// <summary>Roll, degrees (a tilted "Dutch" angle).</summary>
        public double Dutch = 0;

        /// <summary>Follow, Orbit, Lock-on: meters from the look point. Group: the closest it gets.</summary>
        public double Distance = 6;

        /// <summary>Follow and Lock-on: meters above the look point.</summary>
        public double Height = 1.5;

        /// <summary>Follow, Orbit, Lock-on: meters to the right (negative: left). Over-the-shoulder cameras use 0.5 to 1.</summary>
        public double Side = 0;

        /// <summary>The look point is this high above Follow's position (and above each target's).</summary>
        public double LookHeight = 1.4;

        /// <summary>First person: the eyes are this high above Follow's position.</summary>
        public double EyeHeight = 1.6;

        /// <summary>Seconds to catch up with a moving target (0 follows at once).</summary>
        public double Damping = 0.1;

        /// <summary>Track: seconds to turn toward the target (0 at once).</summary>
        public double AimDamping = 0.15;

        /// <summary>Orbit and First person: start angle around the target; 0 looks along +Z.</summary>
        public double Yaw = 0;

        /// <summary>Orbit and First person: start angle below the horizon (negative looks up).</summary>
        public double Pitch = 15;

        public double MinPitch = -40;
        public double MaxPitch = 75;

        /// <summary>Orbit and First person: the player's look input turns it.</summary>
        public bool UseInput = true;

        /// <summary>Multiplies the look input (degrees).</summary>
        public double LookSpeed = 1;

        /// <summary>Group: meters of room around the targets.</summary>
        public double Margin = 1;

        /// <summary>Follow, Orbit, Lock-on: move in front of solid things between the look point and the camera.</summary>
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
            ShotKind.Fixed => "fixed",
            ShotKind.Follow => "follow",
            ShotKind.Orbit => "orbit",
            ShotKind.FirstPerson => "first-person",
            ShotKind.LockOn => "lock-on",
            ShotKind.Track => "track",
            ShotKind.Rail => "rail",
            _ => "group",
        };

        public static bool TryParse(string text, out ShotKind kind)
        {
            foreach (ShotKind k in Enum.GetValues(typeof(ShotKind)))
                if (Name(k) == text) { kind = k; return true; }
            kind = ShotKind.Follow;
            return false;
        }
    }

    /// <summary>The player's look input this tick, in degrees: X turns right, Y turns up.</summary>
    public readonly struct LookInput
    {
        public LookInput(double x, double y) { X = x; Y = y; }
        public double X { get; }
        public double Y { get; }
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

        /// <summary>The player's look input this tick.</summary>
        LookInput Look { get; }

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

        public LookInput Look { get; set; } = LookInput.None;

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
