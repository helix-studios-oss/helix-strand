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
            SyncedFov = settings.Fov;
            ZoomNow = settings.ZoomLevel;
        }

        public object Object { get; }
        public ShotSettings Settings { get; }

        /// <summary>Third person, First person, Anchor: the angles the player turned it to (Anchor: the peek).</summary>
        public double Yaw { get; internal set; }
        public double Pitch { get; internal set; }

        /// <summary>The field of view now (Zoom changes it over time).</summary>
        public double Fov { get; internal set; }

        /// <summary>Third person and Lock-on: the zoom level now, 0 (closest) to 1 (farthest); it eases to <see cref="ShotSettings.ZoomLevel"/>.</summary>
        public double ZoomNow { get; internal set; }

        /// <summary>How far into aiming it is: 0 not aiming, 1 aiming (it eases in between).</summary>
        public double AimNow { get; internal set; }

        /// <summary>Where this shot puts the camera, from the last tick it was current.</summary>
        public CameraPose Pose { get; internal set; }

        /// <summary>The point it looks at.</summary>
        public Vec3 Focus { get; internal set; }

        /// <summary>Animation: seconds since it started moving along its path.</summary>
        public double AnimationTime { get; internal set; }

        /// <summary>Animation: true once it reached the end of its path (never when it loops).</summary>
        public bool AnimationDone { get; internal set; }

        internal bool Placed;
        internal Vec3 SmoothFocus;
        internal Vec3 SmoothPosition;
        internal Quat SmoothAim = Quat.Identity;
        internal double Wall = 1;
        internal double TrackAlong;
        internal double Idle;
        internal Vec3 LastFollow;
        internal double BobPhase, BobWeight, Lean, NoiseTime;

        internal double SyncedFov;
        internal double ZoomFrom, ZoomTo, ZoomStart, ZoomDuration;
        internal BlendCurve ZoomCurve;
        internal int ZoomToken;
        internal bool Zooming;
    }

    /// <summary>
    /// The camera of one Host: it keeps the shots, shows one at a time (the main shot first, then the one an
    /// Instruction changes to), remembers the shots it showed so it can go back, blends between them, adds
    /// shake and kick, and gives the pose to the engine every tick (after the on-tick Triggers). Get it with
    /// <see cref="Of"/>. Spec: modules/camera/spec/camera-v0.md.
    /// </summary>
    public sealed class CameraService
    {
        /// <summary>The most shots <see cref="History"/> remembers.</summary>
        public const int HistoryLimit = 32;

        readonly Host host;
        readonly Dictionary<object, ShotState> shots = new Dictionary<object, ShotState>();
        readonly List<ShotState> order = new List<ShotState>();
        readonly List<ShotState> history = new List<ShotState>();
        readonly Dictionary<EventInstance, object?[]> ownerOf = new Dictionary<EventInstance, object?[]>();
        readonly List<object> seen = new List<object>();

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

        /// <summary>The shot the camera shows (or blends to), or null before the first tick or when there are no shots.</summary>
        public ShotState? Current { get; private set; }

        /// <summary>The shots shown before the current one, the last one first. <see cref="Revert"/> goes back to them.</summary>
        public IReadOnlyList<ShotState> History => history;

        public bool IsBlending => blending;

        /// <summary>The pose of the shots and blends, before shake and kick.</summary>
        public CameraPose Pose { get; private set; }

        /// <summary>The pose given to the engine: <see cref="Pose"/> with shake and kick.</summary>
        public CameraPose Final { get; private set; }

        /// <summary>True once the camera has shown a shot.</summary>
        public bool HasPose { get; private set; }

        public double Trauma { get; private set; }

        public IReadOnlyList<ShotState> Shots => order;

        /// <summary>Raised when the camera changes to another shot: the old one (or null) and the new one.</summary>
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
            return state;
        }

        public bool TryGetShot(object obj, out ShotState state) => shots.TryGetValue(obj, out state!);

        /// <summary>The shot the camera starts with: the first one marked main, else the first one.</summary>
        public ShotState? Main
        {
            get
            {
                foreach (var s in order)
                    if (s.Settings.IsMain) return s;
                return order.Count > 0 ? order[0] : null;
            }
        }

        /// <summary>
        /// Shows a shot: the camera blends to it and remembers the shot it leaves, for <see cref="Revert"/>.
        /// <paramref name="blend"/>: how to change to it (null: the usual). Nothing happens when it is already shown.
        /// </summary>
        public void Change(object obj, Blend? blend = null)
        {
            var s = Shot(obj);
            Start();
            if (s == Current) return;
            if (Current != null)
            {
                history.Insert(0, Current);
                if (history.Count > HistoryLimit) history.RemoveAt(history.Count - 1);
            }
            Show(s, blend);
        }

        /// <summary>Goes back to the shot shown before the current one. False when there is none.</summary>
        public bool Revert(Blend? blend = null)
        {
            while (history.Count > 0)
            {
                var s = history[0];
                history.RemoveAt(0);
                if (s == Current || !shots.ContainsKey(s.Object)) continue;
                Show(s, blend);
                return true;
            }
            return false;
        }

        /// <summary>Forgets the shots shown before; <see cref="Revert"/> then has nowhere to go.</summary>
        public void ClearHistory() => history.Clear();

        /// <summary>Takes a shot out of the history, so <see cref="Revert"/> skips it (a camera zone the player left).</summary>
        public void Forget(object obj) => history.RemoveAll(s => Equals(s.Object, obj));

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

        /// <summary>Third person and Lock-on: moves the camera in (0, at its closest distance) or out (1, at its distance). It eases there.</summary>
        public void SetZoomLevel(object obj, double level, bool relative)
        {
            var s = Shot(obj);
            s.Settings.ZoomLevel = Clamp(relative ? s.Settings.ZoomLevel + level : level, 0, 1);
        }

        /// <summary>Turns a Third person, First person or Anchor shot to an angle (or by one, when <paramref name="relative"/>).</summary>
        public void Orbit(object obj, double yaw, double pitch, bool relative)
        {
            var s = Shot(obj);
            s.Yaw = ClampYaw(s.Settings, relative ? s.Yaw + yaw : s.Settings.MaxYaw != null ? NearYaw(s.Settings, yaw) : yaw);
            s.Pitch = Clamp(relative ? s.Pitch + pitch : pitch, s.Settings.MinPitch, s.Settings.MaxPitch);
            s.Idle = 0;
        }

        /// <summary>Puts the shot's Side on the other shoulder.</summary>
        public void SwitchShoulder(object obj) => Shot(obj).Settings.Side *= -1;

        // ---- shake and kick

        double amplitude = 0.3, angle = 3, frequency = 15, decay = 1, noiseTime;
        double kickPitch, kickYaw, kickFov, kickRecover = 0.25;
        (double Side, double Roll) leanNow, leanFrom, leanGoal;
        double leanTime, leanLength;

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

        /// <summary>
        /// A lean of the view on top of the shot: meters to its right (negative: left) and degrees it rolls (a character
        /// leaning out round cover). It stays until set back to zero; a module sets it as its lean eases.
        /// </summary>
        public (double Side, double Roll) Lean { get; set; }

        /// <summary>
        /// Leans the view (the Lean camera node): eases to <paramref name="side"/> meters right and <paramref name="roll"/>
        /// degrees in <paramref name="seconds"/>, on top of <see cref="Lean"/>, which modules drive every frame.
        /// </summary>
        public void LeanTo(double side, double roll, double seconds)
        {
            leanFrom = leanNow;
            leanGoal = (side, roll);
            leanTime = 0;
            leanLength = Math.Max(0, seconds);
            if (leanLength == 0) leanNow = leanGoal;
        }

        /// <summary>Where the Lean camera node has the view now.</summary>
        public (double Side, double Roll) NodeLean => leanNow;

        /// <summary>A recoil: turns the camera up (and sideways) and widens it, then eases back in <paramref name="recover"/> seconds.</summary>
        public void Kick(double pitch, double yaw, double fov, double recover)
        {
            kickPitch += pitch;
            kickYaw += yaw;
            kickFov += fov;
            kickRecover = Math.Max(0.02, recover);
        }

        // ---- showing and blending

        bool blending;
        CameraPose blendFrom;
        double blendStart;
        Blend blend;

        /// <summary>Registers the world's shots and, when nothing is shown yet, shows the main shot.</summary>
        void Start()
        {
            Refresh();
            if (Current == null && Main is ShotState main) Show(main, null);
        }

        void Refresh()
        {
            seen.Clear();
            foreach (var obj in World.Shots) seen.Add(obj);
            foreach (var obj in seen) Shot(obj);
            ShotState? lost = null;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var s = order[i];
                if (World.IsPresent(s.Object)) continue;
                order.RemoveAt(i);
                shots.Remove(s.Object);
                history.Remove(s);
                if (Current == s) lost = s;
            }
            if (lost == null) return;
            // The shown shot is gone: go back to the one before, else to the main shot.
            Current = null;
            if (!Revert() && Main is ShotState main) Show(main, null, lost);
        }

        void Show(ShotState next, Blend? given, ShotState? gone = null)
        {
            var previous = Current ?? gone;
            if (Current != null)
            {
                Current.Placed = false;
                FireOwn(Current.Object, CameraIds.OnDeactivate);
            }
            Current = next;
            var b = given ?? Override(previous?.Object, next.Object) ?? next.Settings.BlendIn ?? DefaultBlend;
            if (HasPose && !b.IsCut)
            {
                blendFrom = Pose;
                blendStart = host.Time;
                blend = b;
                blending = true;
            }
            else blending = false;
            next.Placed = false;
            next.Idle = 0;
            if (next.Settings.Kind == ShotKind.Animation)
            {
                next.AnimationTime = 0;
                next.AnimationDone = false;
            }
            if (HasPose && next.Settings.MatchView && (next.Settings.Kind == ShotKind.ThirdPerson || next.Settings.Kind == ShotKind.FirstPerson))
            {
                var r = Pose.Rotation;
                next.Yaw = ClampYaw(next.Settings, NearYaw(next.Settings, r.Yaw));
                next.Pitch = Clamp(r.Pitch, next.Settings.MinPitch, next.Settings.MaxPitch);
            }
            ShotChanged?.Invoke(previous, next);
            FireOwn(next.Object, CameraIds.OnActivate);
            FireBrain(CameraIds.OnShotChange, next.Object, new Dictionary<string, Value>
            {
                ["from"] = Value.FromText(previous != null ? host.NameOf(previous.Object) : ""),
                ["to"] = Value.FromText(host.NameOf(next.Object)),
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
            lastDt = dt;
            Start();
            foreach (var s in order) UpdateZoom(s);
            var current = Current;
            if (current == null) return;

            World.Sync(current.Object, current.Settings);
            if (current.Settings.Fov != current.SyncedFov)
            {
                // The engine bound the field of view to a variable that changed.
                current.SyncedFov = current.Settings.Fov;
                if (!current.Zooming) current.Fov = current.Settings.Fov;
            }
            Place(current, dt, World.ReadLook(current.Object));
            if (current != Current) return; // an Event it fired changed the shot; the next tick places the new one

            var pose = current.Pose;
            if (blending)
            {
                double t = blend.Duration <= 0 ? 1 : (host.Time - blendStart) / blend.Duration;
                if (t >= 1)
                {
                    blending = false;
                    FireBrain(CameraIds.OnBlendEnd, current.Object, new Dictionary<string, Value>
                    {
                        ["shot"] = Value.FromText(host.NameOf(current.Object)),
                    });
                }
                else pose = CameraPose.Lerp(blendFrom, pose, Blend.Ease(blend.Curve, t));
            }
            Pose = pose;
            HasPose = true;
            Final = Effects(pose, dt);
            World.Apply(Final, current.Focus);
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
                position += (rotation.Right * Noise(noiseTime, 0) + rotation.Up * Noise(noiseTime, 1)) * (amplitude * k);
                rotation *= Quat.Euler(Noise(noiseTime, 2) * angle * k, Noise(noiseTime, 3) * angle * k, Noise(noiseTime, 4) * angle * k);
                Trauma = Math.Max(0, Trauma - decay * dt);
            }
            if (leanTime < leanLength)
            {
                leanTime += dt;
                double t = Math.Min(1, leanTime / leanLength);
                t = t * t * (3 - 2 * t);
                leanNow = (leanFrom.Side + (leanGoal.Side - leanFrom.Side) * t, leanFrom.Roll + (leanGoal.Roll - leanFrom.Roll) * t);
            }
            double leanSide = Lean.Side + leanNow.Side, leanRoll = Lean.Roll + leanNow.Roll;
            if (leanSide != 0 || leanRoll != 0)
            {
                position += rotation.Right * leanSide;
                rotation *= Quat.Euler(0, 0, leanRoll);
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
        double Noise(double t, int channel)
        {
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
            var velocity = first || dt <= 0 ? Vec3.Zero : (followPos - s.LastFollow) * (1 / dt);
            s.LastFollow = followPos;

            bool turns = set.Kind == ShotKind.ThirdPerson || set.Kind == ShotKind.FirstPerson || set.Kind == ShotKind.Anchor;
            bool aims = (set.Kind == ShotKind.ThirdPerson || set.Kind == ShotKind.FirstPerson) && look.Aim;
            s.AimNow = first ? (aims ? 1 : 0) : s.AimNow + ((aims ? 1 : 0) - s.AimNow) * Smooth(set.AimSmooth, dt);
            if (s.AimNow < 1e-3) s.AimNow = 0;
            bool turned = false;
            if (turns && set.UseInput && (look.X != 0 || look.Y != 0))
            {
                double slow = 1 + (set.AimSensitivity - 1) * s.AimNow;
                s.Yaw = ClampYaw(set, s.Yaw + look.X * set.SensitivityX * slow);
                s.Pitch = Clamp(s.Pitch - look.Y * set.SensitivityY * slow, set.MinPitch, set.MaxPitch);
                turned = true;
            }
            if (set.UseZoomInput && look.Zoom != 0 && (set.Kind == ShotKind.ThirdPerson || set.Kind == ShotKind.LockOn))
                set.ZoomLevel = Clamp(set.ZoomLevel - look.Zoom * set.ZoomSensitivity, 0, 1);
            s.ZoomNow = first ? set.ZoomLevel : s.ZoomNow + (set.ZoomLevel - s.ZoomNow) * Smooth(set.ZoomSmooth, dt);
            double distance = set.MinDistance + (Math.Max(set.MinDistance, set.Distance) - set.MinDistance) * s.ZoomNow;
            if (set.AimDistance is double aimDistance) distance += (aimDistance - distance) * s.AimNow;

            s.Idle = turned ? 0 : s.Idle + dt;
            if (turns && set.AutoAlign && s.Idle >= set.AlignDelay && !first)
            {
                double homeYaw = set.Kind == ShotKind.Anchor ? set.Yaw : followRot.Yaw;
                double homePitch = set.Pitch;
                double a = Smooth(set.AlignSmooth, dt);
                s.Yaw = ClampYaw(set, s.Yaw + DeltaAngle(s.Yaw, homeYaw) * a);
                s.Pitch += (homePitch - s.Pitch) * a;
            }

            Vec3 position, focus;
            Quat rotation;
            switch (set.Kind)
            {
                case ShotKind.Fixed:
                {
                    position = own;
                    if (TryLookPoint(set.LookAt, set.LookHeight, out focus))
                    {
                        var aim = Quat.LookRotation(focus - position);
                        s.SmoothAim = first ? aim : Quat.Slerp(s.SmoothAim, aim, Smooth(set.AimDamping, dt));
                        rotation = s.SmoothAim;
                    }
                    else
                    {
                        rotation = ownRotation;
                        focus = position + rotation.Forward * set.Distance;
                    }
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
                case ShotKind.ThirdPerson:
                {
                    s.SmoothFocus = first ? focusGoal : Vec3.Lerp(s.SmoothFocus, focusGoal, k);
                    rotation = Quat.Euler(s.Pitch, s.Yaw, 0);
                    double side = set.Side;
                    // Aiming stays on the shoulder the shot is on (Switch shoulder flips Side).
                    if (set.AimSide is double aimSide) side += (Math.Abs(aimSide) * (set.Side < 0 ? -1 : 1) - side) * s.AimNow;
                    var pivot = s.SmoothFocus + rotation.Right * side;
                    focus = pivot;
                    var goal = pivot - rotation.Forward * distance;
                    if (set.Rings is OrbitRings rings)
                    {
                        var ring = rings.At(OrbitRings.T(s.Pitch, set.MinPitch, set.MaxPitch));
                        var flat = Quat.Euler(0, s.Yaw, 0);
                        var onRing = pivot + Vec3.Up * (ring.Height - set.LookHeight) - flat.Forward * ring.Radius;
                        goal = pivot + (onRing - pivot) * (distance / Math.Max(1e-6, Math.Max(set.MinDistance, set.Distance)));
                        if ((pivot - goal).Length > 1e-6) rotation = Quat.LookRotation(pivot - goal);
                    }
                    position = AvoidWalls(s, pivot, goal, followObj, dt, first);
                    break;
                }
                case ShotKind.FirstPerson:
                {
                    position = followPos + Vec3.Up * set.EyeHeight;
                    var view = Quat.Euler(0, s.Yaw, 0);
                    var flat = velocity.Flat;
                    double speed = flat.Length;
                    if (set.BobAmount > 0)
                    {
                        s.BobWeight += (Math.Min(1, speed / 5) - s.BobWeight) * Smooth(0.1, dt);
                        s.BobPhase += speed * dt * set.BobFrequency * Math.PI;
                        position += Vec3.Up * (Math.Sin(2 * s.BobPhase) * set.BobAmount * s.BobWeight)
                                    + view.Right * (Math.Sin(s.BobPhase) * set.BobAmount * 0.5 * s.BobWeight);
                    }
                    double roll = 0;
                    if (set.LeanAngle != 0)
                    {
                        double side = Clamp(Vec3.Dot(flat, view.Right) / 5, -1, 1);
                        s.Lean += (-side * set.LeanAngle - s.Lean) * Smooth(0.15, dt);
                        roll = s.Lean;
                    }
                    rotation = Quat.Euler(s.Pitch, s.Yaw, roll);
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
                    var goal = pivot + away * distance + Vec3.Up * set.Height;
                    s.SmoothPosition = first ? goal : Vec3.Lerp(s.SmoothPosition, goal, k);
                    position = AvoidWalls(s, pivot, s.SmoothPosition, followObj, dt, first);
                    var aim = Quat.LookRotation(aimAt - position);
                    s.SmoothAim = first ? aim : Quat.Slerp(s.SmoothAim, aim, k);
                    rotation = s.SmoothAim;
                    focus = aimAt;
                    break;
                }
                case ShotKind.Track:
                {
                    var path = set.Path;
                    if (path.Count == 0) path = new List<Vec3> { own };
                    double goalAlong = hasFollow ? Nearest(path, followPos, out _) : s.TrackAlong;
                    s.TrackAlong = first ? goalAlong : s.TrackAlong + (goalAlong - s.TrackAlong) * k;
                    position = PointAt(path, s.TrackAlong);
                    if (!TryLookPoint(set.LookAt, set.LookHeight, out focus)) focus = hasFollow ? focusGoal : position + ownRotation.Forward;
                    rotation = Aim(s, position, focus, first, dt);
                    break;
                }
                case ShotKind.Anchor:
                {
                    Quat baseRotation;
                    if (hasFollow)
                    {
                        var turn = Quat.Euler(0, followRot.Yaw, 0);
                        var goal = followPos + turn.Right * set.Side + Vec3.Up * set.Height - turn.Forward * set.Distance;
                        s.SmoothPosition = first ? goal : Vec3.Lerp(s.SmoothPosition, goal, k);
                        position = s.SmoothPosition;
                        baseRotation = turn;
                    }
                    else
                    {
                        position = own;
                        baseRotation = ownRotation;
                    }
                    if (TryLookPoint(set.LookAt, set.LookHeight, out var at)) baseRotation = Quat.LookRotation(at - position);
                    rotation = baseRotation * Quat.Euler(s.Pitch, s.Yaw, 0);
                    focus = position + rotation.Forward * 10;
                    break;
                }
                case ShotKind.Animation:
                {
                    var path = set.Path;
                    if (path.Count == 0) path = new List<Vec3> { own };
                    double length = Length(path);
                    s.AnimationTime += dt;
                    double t = set.Duration <= 0 ? 1 : s.AnimationTime / set.Duration;
                    if (set.Loop && t >= 1) t -= Math.Floor(t);
                    t = Math.Min(1, t);
                    double eased = Blend.Ease(set.PathCurve == BlendCurve.Cut ? BlendCurve.Linear : set.PathCurve, t);
                    position = PointAt(path, eased * length);
                    if (!TryLookPoint(set.LookAt, set.LookHeight, out focus))
                    {
                        var ahead = PointAt(path, Math.Min(length, eased * length + 0.5));
                        var behind = PointAt(path, Math.Max(0, eased * length - 0.5));
                        var along = ahead - behind;
                        focus = along.Length > 1e-6 ? position + along.Normalized * 10 : position + ownRotation.Forward * 10;
                    }
                    rotation = Aim(s, position, focus, first, dt);
                    if (t >= 1 && !set.Loop && !s.AnimationDone)
                    {
                        s.AnimationDone = true;
                        Finish(s, position, rotation, focus);
                        FireOwn(s.Object, CameraIds.OnAnimationEnd);
                        return;
                    }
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
                    double far = Math.Max(set.Distance, radius / Math.Sin(Math.Min(half, halfWide)));
                    s.SmoothFocus = first ? centre : Vec3.Lerp(s.SmoothFocus, centre, k);
                    var goal = s.SmoothFocus - forward * far;
                    s.SmoothPosition = first ? goal : Vec3.Lerp(s.SmoothPosition, goal, k);
                    position = s.SmoothPosition;
                    focus = s.SmoothFocus;
                    rotation = Quat.LookRotation(focus - position);
                    break;
                }
            }
            Finish(s, position, rotation, focus);
        }

        void Finish(ShotState s, Vec3 position, Quat rotation, Vec3 focus)
        {
            var set = s.Settings;
            if (set.Bounds is (Vec3 min, Vec3 max)) position = Vec3.Max(min, Vec3.Min(max, position));
            if (set.NoiseAngle > 0)
            {
                s.NoiseTime += Math.Max(0.01, set.NoiseFrequency) * lastDt;
                rotation *= Quat.Euler(Noise(s.NoiseTime, 10) * set.NoiseAngle, Noise(s.NoiseTime, 11) * set.NoiseAngle, 0);
            }
            if (set.Dutch != 0) rotation *= Quat.Euler(0, 0, set.Dutch);
            double fov = s.Fov;
            if (set.AimFov is double aimFov) fov += (aimFov - fov) * s.AimNow;
            s.Pose = new CameraPose(position, rotation, fov);
            s.Focus = focus;
            s.Placed = true;
        }

        double lastDt;

        Quat Aim(ShotState s, Vec3 position, Vec3 focus, bool first, double dt)
        {
            var aim = Quat.LookRotation(focus - position);
            s.SmoothAim = first ? aim : Quat.Slerp(s.SmoothAim, aim, Smooth(s.Settings.AimDamping, dt));
            return s.SmoothAim;
        }

        Vec3 AvoidWalls(ShotState s, Vec3 pivot, Vec3 goal, object? ignore, double dt, bool first)
        {
            var set = s.Settings;
            var offset = goal - pivot;
            double full = offset.Length;
            if (!set.AvoidWalls || full < 1e-6) return goal;
            double allowed = 1; // the part of the way the camera may go, so zooming does not look like a wall
            var hit = World.Cast(pivot, goal, set.WallRadius, ignore);
            if (hit.HasValue) allowed = Math.Max(0.3, Math.Min(full, hit.Value - 0.05)) / full;
            if (first || allowed < s.Wall) s.Wall = allowed;
            else s.Wall = Math.Min(allowed, s.Wall + dt / Math.Max(0.01, set.WallRelease));
            return pivot + offset * Math.Min(s.Wall, 1);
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

        /// <summary>Keeps a yaw within <see cref="ShotSettings.MaxYaw"/> of the start yaw (when set).</summary>
        static double ClampYaw(ShotSettings set, double yaw) =>
            set.MaxYaw is double max ? set.Yaw + Clamp(yaw - set.Yaw, -Math.Abs(max), Math.Abs(max)) : yaw;

        /// <summary>The same direction as <paramref name="yaw"/>, as near to the start yaw as it gets.</summary>
        static double NearYaw(ShotSettings set, double yaw) => set.Yaw + DeltaAngle(set.Yaw, yaw);

        /// <summary>The shortest turn from <paramref name="from"/> to <paramref name="to"/>, in degrees (-180..180).</summary>
        static double DeltaAngle(double from, double to)
        {
            double d = (to - from) % 360;
            if (d > 180) d -= 360;
            if (d < -180) d += 360;
            return d;
        }

        /// <summary>The fraction of a step toward a goal in <paramref name="dt"/> seconds for a lag of <paramref name="seconds"/>.</summary>
        static double Smooth(double seconds, double dt) => seconds <= 0 ? 1 : 1 - Math.Exp(-dt / seconds);

        static double Length(List<Vec3> path)
        {
            double length = 0;
            for (int i = 0; i + 1 < path.Count; i++) length += Vec3.Distance(path[i], path[i + 1]);
            return length;
        }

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
