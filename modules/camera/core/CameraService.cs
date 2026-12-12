using System;
using System.Collections.Generic;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Camera
{
    /// <summary>A shot as the module runs it: its settings (which Instructions change) and where it is now.</summary>
    public sealed class ShotState
    {
        internal ShotState(object obj, ShotSettings settings)
        {
            Object = obj;
            Settings = settings;
            Yaw = settings.Yaw;
            Pitch = settings.Pitch;
            Fov = settings.Fov;
        }

        public object Object { get; }
        public ShotSettings Settings { get; }

        public bool Live { get; internal set; }
        internal long LiveOrder;
        internal Blend? NextBlend;

        /// <summary>Orbit and First person: the angles the player turned it to.</summary>
        public double Yaw { get; internal set; }
        public double Pitch { get; internal set; }

        /// <summary>The field of view now (Zoom changes it over time).</summary>
        public double Fov { get; internal set; }

        /// <summary>Where this shot would put the camera, from the last tick it was live.</summary>
        public CameraPose Pose { get; internal set; }

        /// <summary>The point it looks at.</summary>
        public Vec3 Focus { get; internal set; }

        internal bool Placed;
        internal Vec3 SmoothFocus;
        internal Vec3 SmoothPosition;
        internal Quat SmoothAim = Quat.Identity;
        internal double Wall = double.MaxValue;
        internal double RailAlong;

        internal double ZoomFrom, ZoomTo, ZoomStart, ZoomDuration;
        internal BlendCurve ZoomCurve;
        internal int ZoomToken;
        internal bool Zooming;
    }

    /// <summary>
    /// The camera brain of one Host: it keeps the shots, picks the one to show, blends between them, adds
    /// shake and kick, and gives the pose to the engine every tick (after the on-tick Triggers). Get it with
    /// <see cref="Of"/>. Spec: modules/camera/spec/camera-v0.md.
    /// </summary>
    public sealed class CameraService
    {
        readonly Host host;
        readonly Dictionary<object, ShotState> shots = new Dictionary<object, ShotState>();
        readonly List<ShotState> order = new List<ShotState>();
        readonly Dictionary<EventInstance, object?[]> ownerOf = new Dictionary<EventInstance, object?[]>();
        readonly List<object> seen = new List<object>();
        long liveCounter;

        CameraService(Host host)
        {
            this.host = host;
            host.Ticked += Tick;
        }

        public static CameraService Of(Host host) => host.Service(h => new CameraService(h));

        /// <summary>The engine. Defaults to a <see cref="SimpleCameraWorld"/>.</summary>
        public ICameraWorld World { get; set; } = new SimpleCameraWorld();

        /// <summary>The blend used when neither the Instruction, an override nor the shot gives one.</summary>
        public Blend DefaultBlend { get; set; } = Blend.Default;

        /// <summary>Blends for a change from one shot to another; null From or To means any shot. The first match wins.</summary>
        public List<(object? From, object? To, Blend Blend)> BlendOverrides { get; } = new List<(object?, object?, Blend)>();

        /// <summary>Seed of the shake noise, so a run replays the same shake.</summary>
        public int Seed { get; set; } = 1;

        /// <summary>The shot the brain shows (or blends to), or null.</summary>
        public ShotState? Current { get; private set; }

        public bool IsBlending => blending;

        /// <summary>The pose of the shots and blends, before shake and kick.</summary>
        public CameraPose Pose { get; private set; }

        /// <summary>The pose given to the engine: <see cref="Pose"/> with shake and kick.</summary>
        public CameraPose Final { get; private set; }

        /// <summary>True once the brain has shown a shot.</summary>
        public bool HasPose { get; private set; }

        public double Trauma { get; private set; }

        public IReadOnlyList<ShotState> Shots => order;

        /// <summary>Raised when the brain changes to another shot: the old one (or null) and the new one.</summary>
        public event Action<ShotState?, ShotState>? ShotChanged;

        // ---- shots

        /// <summary>The state of a shot. Fails with a clear error when the object is not one.</summary>
        public ShotState Shot(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (shots.TryGetValue(obj, out var state)) return state;
            var settings = World.Describe(obj)
                ?? throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} is not a camera shot. Add a Strand Shot to it.");
            state = new ShotState(obj, settings.Clone());
            shots.Add(obj, state);
            order.Add(state);
            if (settings.StartLive)
            {
                state.Live = true;
                state.LiveOrder = ++liveCounter;
            }
            return state;
        }

        public bool TryGetShot(object obj, out ShotState state) => shots.TryGetValue(obj, out state!);

        /// <summary>Makes a shot live and first among the shots of its priority. <paramref name="blend"/>: how to change to it (null: the usual).</summary>
        public void Activate(object obj, Blend? blend = null)
        {
            var s = Shot(obj);
            bool was = s.Live;
            s.Live = true;
            s.LiveOrder = ++liveCounter;
            s.NextBlend = blend;
            if (!was) FireOwn(s.Object, CameraIds.OnLive);
            Choose();
        }

        /// <summary>Makes a shot no longer live. <paramref name="blend"/>: how to change to the next shot (null: the usual).</summary>
        public bool Release(object obj, Blend? blend = null)
        {
            var s = Shot(obj);
            if (!s.Live) return false;
            s.Live = false;
            bool wasCurrent = Current == s;
            FireOwn(s.Object, CameraIds.OnNotLive);
            Choose(wasCurrent ? blend : null);
            return true;
        }

        public void SetPriority(object obj, int priority)
        {
            Shot(obj).Settings.Priority = priority;
            Choose();
        }

        /// <summary>Starts changing a shot's field of view. Returns a token for <see cref="IsZooming"/>.</summary>
        public int Zoom(object obj, double fov, double duration, BlendCurve curve)
        {
            var s = Shot(obj);
            fov = Math.Max(1, Math.Min(179, fov));
            s.ZoomToken++;
            if (duration <= 0 || curve == BlendCurve.Cut)
            {
                s.Fov = fov;
                s.Zooming = false;
                return s.ZoomToken;
            }
            s.ZoomFrom = s.Fov;
            s.ZoomTo = fov;
            s.ZoomStart = host.Time;
            s.ZoomDuration = duration;
            s.ZoomCurve = curve;
            s.Zooming = true;
            return s.ZoomToken;
        }

        /// <summary>True while the zoom that returned <paramref name="token"/> is still going.</summary>
        public bool IsZooming(object obj, int token) => shots.TryGetValue(obj, out var s) && s.Zooming && s.ZoomToken == token;

        /// <summary>Stops a zoom where it is.</summary>
        public void StopZoom(object obj, int token)
        {
            if (IsZooming(obj, token)) shots[obj].Zooming = false;
        }

        /// <summary>Turns an Orbit or First person shot to an angle (or by one, when <paramref name="relative"/>).</summary>
        public void Orbit(object obj, double yaw, double pitch, bool relative)
        {
            var s = Shot(obj);
            s.Yaw = relative ? s.Yaw + yaw : yaw;
            s.Pitch = Clamp(relative ? s.Pitch + pitch : pitch, s.Settings.MinPitch, s.Settings.MaxPitch);
        }

        /// <summary>Puts the shot's Side on the other shoulder.</summary>
        public void SwitchShoulder(object obj) => Shot(obj).Settings.Side *= -1;

        // ---- shake and kick

        double amplitude = 0.3, angle = 3, frequency = 15, decay = 1, noiseTime;
        double kickPitch, kickYaw, kickFov, kickRecover = 0.25;

        /// <summary>Adds trauma (0..1; summed, at most 1). The other values replace the current shake's.</summary>
        public void Shake(double trauma, double amplitude, double angle, double frequency, double decay)
        {
            Trauma = Clamp(Trauma + Math.Max(0, trauma), 0, 1);
            this.amplitude = Math.Max(0, amplitude);
            this.angle = Math.Max(0, angle);
            this.frequency = Math.Max(0.1, frequency);
            this.decay = Math.Max(0.01, decay);
        }

        public void StopShake() => Trauma = 0;

        /// <summary>A recoil: turns the camera up (and sideways) and widens it, then eases back in <paramref name="recover"/> seconds.</summary>
        public void Kick(double pitch, double yaw, double fov, double recover)
        {
            kickPitch += pitch;
            kickYaw += yaw;
            kickFov += fov;
            kickRecover = Math.Max(0.02, recover);
        }

        // ---- choosing and blending

        bool blending;
        CameraPose blendFrom;
        double blendStart;
        Blend blend;

        void Choose(Blend? leaving = null)
        {
            ShotState? best = null;
            foreach (var s in order)
                if (s.Live && (best == null || s.Settings.Priority > best.Settings.Priority ||
                               (s.Settings.Priority == best.Settings.Priority && s.LiveOrder > best.LiveOrder)))
                    best = s;
            if (best == Current) return;
            if (best == null)
            {
                Current = null;
                blending = false;
                return;
            }
            var previous = Current;
            Current = best;
            var b = best.NextBlend ?? leaving ?? Override(previous?.Object, best.Object) ?? best.Settings.BlendIn ?? DefaultBlend;
            best.NextBlend = null;
            if (HasPose && !b.IsCut)
            {
                blendFrom = Pose;
                blendStart = host.Time;
                blend = b;
                blending = true;
            }
            else blending = false;
            ShotChanged?.Invoke(previous, best);
            FireBrain(CameraIds.OnShotChange, best.Object, new Dictionary<string, Value>
            {
                ["from"] = Value.FromText(previous != null ? host.NameOf(previous.Object) : ""),
                ["to"] = Value.FromText(host.NameOf(best.Object)),
            });
        }

        Blend? Override(object? from, object to)
        {
            foreach (var (f, t, b) in BlendOverrides)
                if ((f == null || Equals(f, from)) && (t == null || Equals(t, to))) return b;
            return null;
        }

        // ---- every tick

        void Tick(double dt)
        {
            dt = Math.Max(0, Math.Min(0.1, dt));
            seen.Clear();
            foreach (var obj in World.Shots) seen.Add(obj);
            foreach (var obj in seen) Shot(obj);
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var s = order[i];
                if (World.IsPresent(s.Object)) continue;
                order.RemoveAt(i);
                shots.Remove(s.Object);
                if (Current == s) Current = null;
            }
            Choose();

            var look = World.Look;
            foreach (var s in order)
            {
                UpdateZoom(s);
                if (s.Live) Place(s, dt, s == Current ? look : LookInput.None);
                else s.Placed = false;
            }

            if (Current == null) return;
            var pose = Current.Pose;
            if (blending)
            {
                double t = blend.Duration <= 0 ? 1 : (host.Time - blendStart) / blend.Duration;
                if (t >= 1)
                {
                    blending = false;
                    FireBrain(CameraIds.OnBlendEnd, Current.Object, new Dictionary<string, Value>
                    {
                        ["shot"] = Value.FromText(host.NameOf(Current.Object)),
                    });
                }
                else pose = CameraPose.Lerp(blendFrom, pose, Blend.Ease(blend.Curve, t));
            }
            Pose = pose;
            HasPose = true;
            Final = Effects(pose, dt);
            World.Apply(Final, Current.Focus);
        }

        void UpdateZoom(ShotState s)
        {
            if (!s.Zooming) return;
            double t = (host.Time - s.ZoomStart) / s.ZoomDuration;
            if (t >= 1)
            {
                s.Fov = s.ZoomTo;
                s.Zooming = false;
            }
            else s.Fov = s.ZoomFrom + (s.ZoomTo - s.ZoomFrom) * Blend.Ease(s.ZoomCurve, t);
        }

        CameraPose Effects(CameraPose pose, double dt)
        {
            var position = pose.Position;
            var rotation = pose.Rotation;
            double fov = pose.Fov;
            if (Trauma > 0)
            {
                noiseTime += dt * frequency;
                double k = Trauma * Trauma;
                position += (rotation.Right * Noise(0) + rotation.Up * Noise(1)) * (amplitude * k);
                rotation *= Quat.Euler(Noise(2) * angle * k, Noise(3) * angle * k, Noise(4) * angle * k);
                Trauma = Math.Max(0, Trauma - decay * dt);
            }
            if (kickPitch != 0 || kickYaw != 0 || kickFov != 0)
            {
                rotation *= Quat.Euler(-kickPitch, kickYaw, 0);
                fov += kickFov;
                double keep = Math.Exp(-4 * dt / kickRecover);
                kickPitch = Small(kickPitch * keep);
                kickYaw = Small(kickYaw * keep);
                kickFov = Small(kickFov * keep);
            }
            return new CameraPose(position, rotation, Clamp(fov, 1, 179));
        }

        static double Small(double v) => Math.Abs(v) < 1e-3 ? 0 : v;

        /// <summary>Smooth value noise in -1..1, one curve per channel.</summary>
        double Noise(int channel)
        {
            double t = noiseTime;
            long i = (long)Math.Floor(t);
            double f = t - i;
            double a = Hash(i, channel), b = Hash(i + 1, channel);
            double s = f * f * (3 - 2 * f);
            return a + (b - a) * s;
        }

        double Hash(long i, int channel)
        {
            unchecked
            {
                ulong h = (ulong)i * 0x9E3779B97F4A7C15UL ^ (ulong)(channel + 1) * 0xC2B2AE3D27D4EB4FUL ^ (ulong)Seed * 0x165667B19E3779F9UL;
                h ^= h >> 33;
                h *= 0xFF51AFD7ED558CCDUL;
                h ^= h >> 33;
                h *= 0xC4CEB9FE1A85EC53UL;
                h ^= h >> 33;
                return (h >> 11) * (1.0 / (1UL << 53)) * 2 - 1;
            }
        }

        // ---- where each kind of shot puts the camera

        void Place(ShotState s, double dt, LookInput look)
        {
            var set = s.Settings;
            World.TryGetPose(s.Object, out var own, out var ownRotation);
            object? followObj = set.Follow;
            bool hasFollow = followObj != null && World.TryGetPose(followObj, out _, out _);
            Vec3 followPos = own;
            Quat followRot = ownRotation;
            if (hasFollow) World.TryGetPose(followObj!, out followPos, out followRot);
            var focusGoal = followPos + Vec3.Up * set.LookHeight;
            bool first = !s.Placed;
            double k = first ? 1 : Smooth(set.Damping, dt);

            if (set.UseInput && (set.Kind == ShotKind.Orbit || set.Kind == ShotKind.FirstPerson))
            {
                s.Yaw += look.X * set.LookSpeed;
                s.Pitch = Clamp(s.Pitch - look.Y * set.LookSpeed, set.MinPitch, set.MaxPitch);
            }

            Vec3 position, focus;
            Quat rotation;
            switch (set.Kind)
            {
                case ShotKind.Fixed:
                {
                    position = own;
                    if (TryLookPoint(set.LookAt, set.LookHeight, out var at))
                    {
                        focus = at;
                        rotation = Quat.LookRotation(at - position);
                    }
                    else
                    {
                        rotation = ownRotation;
                        focus = position + rotation.Forward * set.Distance;
                    }
                    break;
                }
                case ShotKind.Track:
                {
                    position = own;
                    if (!TryLookPoint(set.LookAt, set.LookHeight, out focus)) focus = hasFollow ? focusGoal : own + ownRotation.Forward;
                    var aim = Quat.LookRotation(focus - position);
                    s.SmoothAim = first ? aim : Quat.Slerp(s.SmoothAim, aim, Smooth(set.AimDamping, dt));
                    rotation = s.SmoothAim;
                    break;
                }
                case ShotKind.Follow:
                {
                    s.SmoothFocus = first ? focusGoal : Vec3.Lerp(s.SmoothFocus, focusGoal, k);
                    focus = s.SmoothFocus;
                    var turn = Quat.Euler(0, followRot.Yaw, 0);
                    var pivot = focus + turn.Right * set.Side;
                    var goal = pivot - turn.Forward * set.Distance + Vec3.Up * set.Height;
                    s.SmoothPosition = first ? goal : Vec3.Lerp(s.SmoothPosition, goal, k);
                    position = AvoidWalls(s, pivot, s.SmoothPosition, followObj, dt, first);
                    rotation = Quat.LookRotation(pivot - position);
                    focus = pivot;
                    break;
                }
                case ShotKind.Orbit:
                {
                    s.SmoothFocus = first ? focusGoal : Vec3.Lerp(s.SmoothFocus, focusGoal, k);
                    rotation = Quat.Euler(s.Pitch, s.Yaw, 0);
                    var pivot = s.SmoothFocus + rotation.Right * set.Side;
                    focus = pivot;
                    position = AvoidWalls(s, pivot, pivot - rotation.Forward * set.Distance, followObj, dt, first);
                    break;
                }
                case ShotKind.FirstPerson:
                {
                    position = followPos + Vec3.Up * set.EyeHeight;
                    rotation = Quat.Euler(s.Pitch, s.Yaw, 0);
                    focus = position + rotation.Forward * 10;
                    break;
                }
                case ShotKind.LockOn:
                {
                    s.SmoothFocus = first ? focusGoal : Vec3.Lerp(s.SmoothFocus, focusGoal, k);
                    var me = s.SmoothFocus;
                    Vec3 away;
                    Vec3 aimAt;
                    if (TryLookPoint(set.LookAt, set.LookHeight, out var enemy) && (me - enemy).Flat.Length > 0.05)
                    {
                        away = (me - enemy).Flat.Normalized;
                        aimAt = Vec3.Lerp(me, enemy, 0.5);
                    }
                    else
                    {
                        away = -Quat.Euler(0, followRot.Yaw, 0).Forward;
                        aimAt = me;
                    }
                    var facing = Quat.LookRotation(-away);
                    var pivot = me + facing.Right * set.Side;
                    var goal = pivot + away * set.Distance + Vec3.Up * set.Height;
                    s.SmoothPosition = first ? goal : Vec3.Lerp(s.SmoothPosition, goal, k);
                    position = AvoidWalls(s, pivot, s.SmoothPosition, followObj, dt, first);
                    var aim = Quat.LookRotation(aimAt - position);
                    s.SmoothAim = first ? aim : Quat.Slerp(s.SmoothAim, aim, k);
                    rotation = s.SmoothAim;
                    focus = aimAt;
                    break;
                }
                case ShotKind.Rail:
                {
                    var path = set.Path;
                    if (path.Count == 0) path = new List<Vec3> { own };
                    double goalAlong = hasFollow ? Nearest(path, followPos, out _) : s.RailAlong;
                    s.RailAlong = first ? goalAlong : s.RailAlong + (goalAlong - s.RailAlong) * k;
                    position = PointAt(path, s.RailAlong);
                    if (!TryLookPoint(set.LookAt, set.LookHeight, out focus)) focus = hasFollow ? focusGoal : position + ownRotation.Forward;
                    var aim = Quat.LookRotation(focus - position);
                    s.SmoothAim = first ? aim : Quat.Slerp(s.SmoothAim, aim, Smooth(set.AimDamping, dt));
                    rotation = s.SmoothAim;
                    break;
                }
                default: // Group
                {
                    var forward = ownRotation.Forward;
                    var sum = Vec3.Zero;
                    int n = 0;
                    var points = new List<Vec3>();
                    foreach (var t in set.Targets)
                        if (TryLookPoint(t, set.LookHeight, out var p)) points.Add(p);
                    if (hasFollow) points.Add(focusGoal);
                    foreach (var p in points) { sum += p; n++; }
                    var centre = n > 0 ? sum * (1.0 / n) : own + forward * set.Distance;
                    double radius = 0;
                    foreach (var p in points) radius = Math.Max(radius, Vec3.Distance(p, centre));
                    radius += set.Margin;
                    double half = s.Fov * Math.PI / 360;
                    double halfWide = Math.Atan(Math.Tan(half) * Math.Max(0.1, World.Aspect));
                    double distance = Math.Max(set.Distance, radius / Math.Sin(Math.Min(half, halfWide)));
                    s.SmoothFocus = first ? centre : Vec3.Lerp(s.SmoothFocus, centre, k);
                    var goal = s.SmoothFocus - forward * distance;
                    s.SmoothPosition = first ? goal : Vec3.Lerp(s.SmoothPosition, goal, k);
                    position = s.SmoothPosition;
                    focus = s.SmoothFocus;
                    rotation = Quat.LookRotation(focus - position);
                    break;
                }
            }

            if (set.Bounds is (Vec3 min, Vec3 max)) position = Vec3.Max(min, Vec3.Min(max, position));
            if (set.Dutch != 0) rotation *= Quat.Euler(0, 0, set.Dutch);
            s.Pose = new CameraPose(position, rotation, s.Fov);
            s.Focus = focus;
            s.Placed = true;
        }

        Vec3 AvoidWalls(ShotState s, Vec3 pivot, Vec3 goal, object? ignore, double dt, bool first)
        {
            var set = s.Settings;
            var offset = goal - pivot;
            double full = offset.Length;
            if (!set.AvoidWalls || full < 1e-6) return goal;
            double allowed = full;
            var hit = World.Cast(pivot, goal, set.WallRadius, ignore);
            if (hit.HasValue) allowed = Math.Max(0.3, Math.Min(full, hit.Value - 0.05));
            if (first || allowed < s.Wall) s.Wall = allowed;
            else s.Wall = Math.Min(allowed, s.Wall + full / Math.Max(0.01, set.WallRelease) * dt);
            return pivot + offset * (Math.Min(s.Wall, full) / full);
        }

        bool TryLookPoint(object? obj, double height, out Vec3 point)
        {
            if (obj != null && World.TryGetPose(obj, out var p, out _))
            {
                point = p + Vec3.Up * height;
                return true;
            }
            point = Vec3.Zero;
            return false;
        }

        /// <summary>The fraction of a step toward a goal in <paramref name="dt"/> seconds for a lag of <paramref name="seconds"/>.</summary>
        static double Smooth(double seconds, double dt) => seconds <= 0 ? 1 : 1 - Math.Exp(-dt / seconds);

        /// <summary>Meters along the path to the point nearest to <paramref name="p"/>.</summary>
        internal static double Nearest(List<Vec3> path, Vec3 p, out Vec3 point)
        {
            point = path[0];
            if (path.Count == 1) return 0;
            double best = double.MaxValue, bestAlong = 0, along = 0;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var a = path[i];
                var d = path[i + 1] - a;
                double length = d.Length;
                double t = length < 1e-9 ? 0 : Clamp(Vec3.Dot(p - a, d) / (length * length), 0, 1);
                var q = a + d * t;
                double dist = Vec3.Distance(q, p);
                if (dist < best)
                {
                    best = dist;
                    bestAlong = along + t * length;
                    point = q;
                }
                along += length;
            }
            return bestAlong;
        }

        internal static Vec3 PointAt(List<Vec3> path, double along)
        {
            if (path.Count == 1 || along <= 0) return path[0];
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var d = path[i + 1] - path[i];
                double length = d.Length;
                if (along <= length) return length < 1e-9 ? path[i] : path[i] + d * (along / length);
                along -= length;
            }
            return path[path.Count - 1];
        }

        static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

        // ---- Triggers

        object? OwnerOf(EventInstance ev)
        {
            if (!ownerOf.TryGetValue(ev, out var box))
            {
                box = new[] { host.ResolveObject(ev, RunArgs.Empty, null) };
                ownerOf.Add(ev, box);
            }
            return box[0];
        }

        void FireOwn(object shot, string trigger) =>
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), shot), _ => new RunArgs(null, null, null));

        void FireBrain(string trigger, object target, Dictionary<string, Value> args)
        {
            var brain = World.Brain;
            host.FireAll(trigger, (ev, node) => brain == null || Equals(OwnerOf(ev), brain), _ => new RunArgs(null, target, args));
        }
    }
}
