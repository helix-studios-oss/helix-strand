#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Input;
using UnityEngine;
using Strand.Unity;

namespace Strand.Modules.Camera
{
    // The parts shot types are made of. Each one is a section of the Shot Camera's Inspector and writes its
    // values into the ShotSettings the Camera module runs. "full" is false when the camera only refreshes the
    // values that read variables (every frame).

    static class Write
    {
        public static void Number(StrandNumber n, ref double field, GameObject self, bool full)
        {
            if (full || n.IsBound) field = n.Get(self);
        }

        /// <summary>Sets a target when describing; later, only fills a Player target that was not found yet (the player spawned late).</summary>
        public static void Target(StrandTarget t, ref object? field, GameObject self, bool full)
        {
            if (full) field = t.Resolve(self);
            else if (t.Kind == StrandTarget.Mode.Player && (field == null || (field is UnityEngine.Object o && o == null))) field = t.Resolve(self);
        }

        public static void Path(List<Transform> points, Transform owner, List<Vec3> path)
        {
            path.Clear();
            foreach (var p in Points(points, owner)) path.Add(UnityCameraWorld.P(p.position));
        }

        /// <summary>The points of a path: the list, or the owner's children in order.</summary>
        public static IEnumerable<Transform> Points(List<Transform> points, Transform owner)
        {
            if (points.Count > 0)
            {
                foreach (var p in points) if (p != null) yield return p;
                yield break;
            }
            foreach (Transform child in owner) yield return child;
        }
    }

    /// <summary>How the player turns a shot: the mouse (always, or while a button is held) and a stick.</summary>
    [Serializable]
    [StrandSection(Icon = "mouse")]
    public sealed class PlayerLook
    {
        public enum MouseMode { Off, WhileHeld, Always }

        [Tooltip("The player turns the camera.")]
        public bool enabled = true;

        [Tooltip("Off, while a button is held, or always (turn on Lock Cursor on the Main Camera for this).")]
        public MouseMode mouse = MouseMode.WhileHeld;

        [Tooltip("The button to hold for mouse look.")]
        [StrandInput] public string mouseButton = "<Mouse>/rightButton";

        [Tooltip("Degrees per pixel the mouse moves.")]
        [Min(0f)] public float mouseSpeed = 0.15f;

        [Tooltip("A stick or a Vector2 action. Empty: none.")]
        [StrandInput(direction: true)] public string stick = "<Gamepad>/rightStick";

        [Tooltip("Degrees per second at full stick.")]
        [Min(0f)] public float stickSpeed = 180f;

        public bool invertY = false;

        [Tooltip("Multiplies left-right turning. Bind it to a variable for an options menu.")]
        public StrandNumber sensitivityX = new StrandNumber(1);

        [Tooltip("Multiplies up-down turning.")]
        public StrandNumber sensitivityY = new StrandNumber(1);

        [Tooltip("Keep the turn within Max Yaw degrees of the start angle.")]
        public bool limitYaw = false;

        [Range(0f, 180f)] public float maxYaw = 45f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            if (full)
            {
                s.UseInput = enabled;
                s.MaxYaw = limitYaw ? maxYaw : (double?)null;
            }
            Write.Number(sensitivityX, ref s.SensitivityX, self, full);
            Write.Number(sensitivityY, ref s.SensitivityY, self, full);
        }

        public Vector2 Read()
        {
            if (!enabled) return Vector2.zero;
            var look = Vector2.zero;
            if (!string.IsNullOrEmpty(stick)) look += InputBinding.Vector(stick) * (stickSpeed * Time.unscaledDeltaTime);
            // Always: not while the Main Camera has freed a locked cursor (the player is clicking around).
            if ((mouse == MouseMode.Always && !StrandMainCamera.CursorFreed) || (mouse == MouseMode.WhileHeld && InputBinding.IsHeld(mouseButton)))
                look += InputBinding.Vector("<Mouse>/delta") * mouseSpeed;
            if (invertY) look.y = -look.y;
            return look;
        }
    }

    /// <summary>Third person and Lock-on: how close the camera can get, and the scroll wheel.</summary>
    [Serializable]
    [StrandSection(Icon = "zoom-in")]
    public sealed class ZoomSystem
    {
        [Tooltip("The closest the zoom gets, meters. The farthest is the shot's Distance.")]
        [Min(0f)] public float minDistance = 1.5f;

        [Tooltip("Where it starts: 0 at Min Distance, 1 at Distance.")]
        [Range(0f, 1f)] public float startLevel = 1f;

        [Tooltip("Seconds the zoom takes to catch up.")]
        [Min(0f)] public float smoothTime = 0.12f;

        [Tooltip("The mouse scroll wheel zooms.")]
        public bool scrollWheel = true;

        [Tooltip("Zoom level per scroll notch.")]
        [Min(0f)] public float sensitivity = 0.1f;

        public void WriteTo(ShotSettings s, bool full)
        {
            if (!full) return;
            s.MinDistance = minDistance;
            s.ZoomLevel = startLevel;
            s.ZoomSmooth = smoothTime;
            s.UseZoomInput = scrollWheel;
            s.ZoomSensitivity = sensitivity;
        }

        /// <summary>Scroll notches this frame (positive: in).</summary>
        public float Read()
        {
            if (!scrollWheel) return 0f;
            float y = InputBinding.Vector("<Mouse>/scroll").y;
            return Mathf.Abs(y) >= 20f ? y / 120f : y; // some platforms report 120 per notch
        }
    }

    /// <summary>
    /// Third and first person: while the player holds the aim button the view comes in over the shoulder and narrows,
    /// and turns slower. Use the same button as the gun's Aim Input.
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "crosshair")]
    public sealed class AimSystem
    {
        public bool enabled = false;

        [Tooltip("Held to aim.")]
        [StrandInput] public string input = "<Mouse>/rightButton|<Gamepad>/leftTrigger";

        [Tooltip("Third person: meters from the pivot while aiming.")]
        [Min(0f)] public float distance = 1.6f;

        [Tooltip("Third person: meters to the side while aiming, on the shoulder the shot is on.")]
        [Min(0f)] public float side = 0.6f;

        [Tooltip("Field of view while aiming, degrees.")]
        [Range(1f, 179f)] public float fieldOfView = 40f;

        [Tooltip("Look speed while aiming (1: the same as without).")]
        [Range(0.05f, 1f)] public float lookSpeed = 0.6f;

        [Tooltip("Seconds it takes to come in and to go back.")]
        [Min(0f)] public float smoothTime = 0.1f;

        public void WriteTo(ShotSettings s, bool thirdPerson, bool full)
        {
            if (!full) return;
            s.AimFov = enabled ? fieldOfView : (double?)null;
            s.AimDistance = enabled && thirdPerson ? distance : (double?)null;
            s.AimSide = enabled && thirdPerson ? side : (double?)null;
            s.AimSensitivity = enabled ? lookSpeed : 1;
            s.AimSmooth = smoothTime;
        }

        // Until when a shot holds third person shots in their aim (see Hold).
        static float heldUntil = -1f;

        /// <summary>
        /// Third person shots aim for at least <paramref name="seconds"/>, as if the button were held: firing from the
        /// hip brings the view in too (the Shooter module calls it with each player shot).
        /// </summary>
        public static void Hold(float seconds) => heldUntil = Mathf.Max(heldUntil, Time.time + seconds);

        /// <summary>True while the aim button is held (and the section is on); with <paramref name="held"/>, also for a while after <see cref="Hold"/>.</summary>
        public bool Read(bool held = false) => enabled && (InputBinding.IsHeld(input) || (held && Time.time < heldUntil));
    }

    /// <summary>Turns the camera back by itself after the player stops turning it.</summary>
    [Serializable]
    [StrandSection(Icon = "rotate-ccw")]
    public sealed class AlignSystem
    {
        [Tooltip("Turn back behind the target (Anchor: back to its facing) after a while without look input.")]
        public bool enabled = false;

        [Tooltip("Seconds without look input before it turns back.")]
        [Min(0f)] public float delay = 2f;

        [Tooltip("Seconds it takes to turn back.")]
        [Min(0f)] public float smoothTime = 0.6f;

        public void WriteTo(ShotSettings s, bool full)
        {
            if (!full) return;
            s.AutoAlign = enabled;
            s.AlignDelay = delay;
            s.AlignSmooth = smoothTime;
        }
    }

    /// <summary>Third person: orbits around the target at a distance.</summary>
    [Serializable]
    [StrandSection(Icon = "orbit")]
    public sealed class OrbitSystem
    {
        [Tooltip("What it orbits around.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Player);

        [Tooltip("Meters from the pivot (the farthest the zoom goes).")]
        public StrandNumber distance = new StrandNumber(5f);

        [Tooltip("Meters to the right of the target (negative: left). 0.5 to 1 makes an over-the-shoulder camera.")]
        public StrandNumber side = new StrandNumber(0f);

        [Tooltip("The pivot is this high above the target's position.")]
        public float pivotHeight = 1.4f;

        [Tooltip("Seconds to catch up with a moving target. 0 follows at once.")]
        [Min(0f)] public float damping = 0.1f;

        [Tooltip("Start angle; 0 looks along world +Z.")]
        public float yaw = 0f;

        [Tooltip("Start angle below the horizon (negative looks up).")]
        [Range(-89f, 89f)] public float pitch = 15f;

        [Range(-89f, 89f)] public float minPitch = -40f;
        [Range(-89f, 89f)] public float maxPitch = 75f;

        [Tooltip("When the camera changes to this shot, start facing where the camera faces.")]
        public bool matchView = true;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Target(target, ref s.Follow, self, full);
            Write.Number(distance, ref s.Distance, self, full);
            Write.Number(side, ref s.Side, self, full);
            if (!full) return;
            s.LookHeight = pivotHeight;
            s.Damping = damping;
            s.Yaw = yaw;
            s.Pitch = pitch;
            s.MinPitch = Mathf.Min(minPitch, maxPitch);
            s.MaxPitch = Mathf.Max(minPitch, maxPitch);
            s.MatchView = matchView;
        }
    }

    /// <summary>
    /// Third person: shapes the orbit with three rings around the target instead of a sphere. Looking up and down
    /// slides the camera on a curve through them (Min Pitch on the bottom ring, Max Pitch on the top one). Select
    /// the shot to drag the rings in the Scene view.
    /// </summary>
    [Serializable]
    [StrandSection(Title = "Orbit Rings", Icon = "target")]
    public sealed class OrbitRingsSystem
    {
        [Serializable]
        public struct Ring
        {
            [Tooltip("Meters above the target's position.")]
            public float height;

            [Tooltip("Meters away from the target.")]
            [Min(0f)] public float radius;

            public Ring(float height, float radius) { this.height = height; this.radius = radius; }

            internal OrbitRing Core => new OrbitRing(height, radius);
        }

        public bool enabled = false;
        public Ring top = new Ring(4.5f, 2.5f);
        public Ring middle = new Ring(2f, 5f);
        public Ring bottom = new Ring(0.3f, 3f);

        // Every frame, not only when described: dragging the rings in Play mode reshapes the orbit live.
        public void WriteTo(ShotSettings s) => s.Rings = enabled ? new OrbitRings(top.Core, middle.Core, bottom.Core) : (OrbitRings?)null;
    }

    /// <summary>First person: at the target's eyes.</summary>
    [Serializable]
    [StrandSection(Icon = "eye")]
    public sealed class FirstPersonSystem
    {
        [Tooltip("Whose eyes.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Player);

        [Tooltip("Meters above the target's position.")]
        public StrandNumber eyeHeight = new StrandNumber(1.6f);

        [Tooltip("Start angle; 0 looks along world +Z.")]
        public float yaw = 0f;

        [Range(-89f, 89f)] public float pitch = 0f;
        [Range(-89f, 89f)] public float minPitch = -80f;
        [Range(-89f, 89f)] public float maxPitch = 80f;

        [Tooltip("When the camera changes to this shot, start facing where the camera faces.")]
        public bool matchView = true;

        [Tooltip("Shrink the head of the target's humanoid away while this shot is shown, so the camera never sees its inside.")]
        public bool hideHead = false;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Target(target, ref s.Follow, self, full);
            Write.Number(eyeHeight, ref s.EyeHeight, self, full);
            if (!full) return;
            s.Yaw = yaw;
            s.Pitch = pitch;
            s.MinPitch = Mathf.Min(minPitch, maxPitch);
            s.MaxPitch = Mathf.Max(minPitch, maxPitch);
            s.MatchView = matchView;
        }
    }

    /// <summary>First person: the head bobs while walking.</summary>
    [Serializable]
    [StrandSection(Icon = "activity")]
    public sealed class HeadBobSystem
    {
        public bool enabled = true;

        [Tooltip("Meters up and down at a run.")]
        public StrandNumber amount = new StrandNumber(0.04f);

        [Tooltip("Steps per meter walked.")]
        [Min(0f)] public float frequency = 0.9f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            if (!enabled)
            {
                if (full) s.BobAmount = 0;
                return;
            }
            Write.Number(amount, ref s.BobAmount, self, full);
            if (full) s.BobFrequency = frequency;
        }
    }

    /// <summary>First person: the head leans into a strafe.</summary>
    [Serializable]
    [StrandSection(Icon = "person-standing")]
    public sealed class HeadLeanSystem
    {
        public bool enabled = false;

        [Tooltip("Degrees at full strafe.")]
        [Range(0f, 15f)] public float angle = 3f;

        public void WriteTo(ShotSettings s, bool full)
        {
            if (full) s.LeanAngle = enabled ? angle : 0;
        }
    }

    /// <summary>A slow handheld drift.</summary>
    [Serializable]
    [StrandSection(Icon = "waves")]
    public sealed class NoiseSystem
    {
        public bool enabled = false;

        [Tooltip("Degrees it drifts at most.")]
        public StrandNumber angle = new StrandNumber(0.6f);

        [Tooltip("How fast it drifts, per second.")]
        [Min(0f)] public float frequency = 0.4f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            if (!enabled)
            {
                if (full) s.NoiseAngle = 0;
                return;
            }
            Write.Number(angle, ref s.NoiseAngle, self, full);
            if (full) s.NoiseFrequency = frequency;
        }
    }

    /// <summary>Follow: behind and above the target, turning with it.</summary>
    [Serializable]
    [StrandSection(Icon = "footprints")]
    public sealed class FollowSystem
    {
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Player);

        [Tooltip("Meters behind the target.")]
        public StrandNumber distance = new StrandNumber(6f);

        [Tooltip("Meters above the look point.")]
        public StrandNumber height = new StrandNumber(1.5f);

        [Tooltip("Meters to the right (negative: left).")]
        public float side = 0f;

        [Tooltip("The look point is this high above the target's position.")]
        public float lookHeight = 1.4f;

        [Tooltip("Seconds to catch up. 0 follows at once.")]
        [Min(0f)] public float damping = 0.15f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Target(target, ref s.Follow, self, full);
            Write.Number(distance, ref s.Distance, self, full);
            Write.Number(height, ref s.Height, self, full);
            if (!full) return;
            s.Side = side;
            s.LookHeight = lookHeight;
            s.Damping = damping;
        }
    }

    /// <summary>What a shot turns to look at.</summary>
    [Serializable]
    [StrandSection(Icon = "crosshair")]
    public sealed class LookAtSystem
    {
        [Tooltip("What it turns to. None: Fixed and Anchor look along their forward, Track at what it follows, Animation along the path.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.None);

        [Tooltip("Looks this high above the target's position.")]
        public float height = 1.4f;

        [Tooltip("Seconds to turn toward it. 0 turns at once.")]
        [Min(0f)] public float damping = 0.15f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Target(target, ref s.LookAt, self, full);
            if (!full) return;
            s.LookHeight = height;
            s.AimDamping = damping;
        }
    }

    /// <summary>Lock on: behind the player, keeping an enemy in view.</summary>
    [Serializable]
    [StrandSection(Icon = "target")]
    public sealed class LockOnSystem
    {
        [Tooltip("Who it stays behind.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Player);

        [Tooltip("What it keeps in view. Events usually set it with Set what the shot looks at.")]
        public StrandTarget enemy = new StrandTarget(StrandTarget.Mode.None);

        [Tooltip("Meters behind the player (the farthest the zoom goes).")]
        public StrandNumber distance = new StrandNumber(4.5f);

        [Tooltip("Meters above the player's look point.")]
        public float height = 1.2f;

        [Tooltip("Meters to the right (negative: left).")]
        public float side = 0.6f;

        public float lookHeight = 1.4f;

        [Min(0f)] public float damping = 0.1f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Target(target, ref s.Follow, self, full);
            Write.Number(distance, ref s.Distance, self, full);
            if (!full) return;
            s.LookAt = enemy.Resolve(self);
            s.Height = height;
            s.Side = side;
            s.LookHeight = lookHeight;
            s.Damping = damping;
        }
    }

    /// <summary>Follow track: slides along a path to the point nearest to the target.</summary>
    [Serializable]
    [StrandSection(Icon = "route")]
    public sealed class TrackSystem
    {
        [Tooltip("What it stays near.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Player);

        [Tooltip("The points of the track. Empty: this object's children, in order.")]
        public List<Transform> path = new List<Transform>();

        [Tooltip("Seconds to catch up along the track.")]
        [Min(0f)] public float damping = 0.2f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Target(target, ref s.Follow, self, full);
            if (!full) return;
            Write.Path(path, self.transform, s.Path);
            s.Damping = damping;
        }
    }

    /// <summary>Group: frames every target, looking along this object's forward.</summary>
    [Serializable]
    [StrandSection(Icon = "users")]
    public sealed class GroupSystem
    {
        [Tooltip("The objects to frame.")]
        public List<Transform> targets = new List<Transform>();

        [Tooltip("Frame the player too.")]
        public bool includePlayer = true;

        [Tooltip("Meters of room around the targets.")]
        public StrandNumber margin = new StrandNumber(1f);

        [Tooltip("The closest it gets, meters.")]
        [Min(0f)] public float minDistance = 4f;

        [Tooltip("Frames points this high above each target.")]
        public float lookHeight = 1f;

        [Min(0f)] public float damping = 0.2f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Number(margin, ref s.Margin, self, full);
            if (includePlayer)
            {
                if (full) s.Follow = StrandPlayer.Find();
                else if (s.Follow == null || (s.Follow is UnityEngine.Object o && o == null)) s.Follow = StrandPlayer.Find();
            }
            if (!full) return;
            s.Targets.Clear();
            foreach (var t in targets) if (t != null) s.Targets.Add(t.gameObject);
            s.Distance = minDistance;
            s.LookHeight = lookHeight;
            s.Damping = damping;
        }
    }

    /// <summary>Anchor: stays at a point (this object, or an offset from a target) and lets the player peek.</summary>
    [Serializable]
    [StrandSection(Icon = "anchor")]
    public sealed class AnchorSystem
    {
        [Tooltip("Where it is anchored. Self: this object (and its facing). Player or Object: an offset from it that turns with it.")]
        public StrandTarget anchor = new StrandTarget(StrandTarget.Mode.Self);

        [Tooltip("From the anchor target, in its space: right, up, forward (negative: behind).")]
        public Vector3 offset = new Vector3(0.5f, 1.6f, -1f);

        [Tooltip("Seconds to catch up with a moving anchor.")]
        [Min(0f)] public float damping = 0.05f;

        [Tooltip("Peek: how far down and up the player can look, degrees.")]
        [Range(-89f, 89f)] public float minPitch = -25f;
        [Range(-89f, 89f)] public float maxPitch = 25f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            if (!full) return;
            var a = anchor.Kind == StrandTarget.Mode.Self ? null : anchor.Resolve(self);
            s.Follow = a;
            s.Side = offset.x;
            s.Height = offset.y;
            s.Distance = -offset.z;
            s.Damping = damping;
            s.Yaw = 0;
            s.Pitch = 0;
            s.MinPitch = Mathf.Min(minPitch, maxPitch);
            s.MaxPitch = Mathf.Max(minPitch, maxPitch);
        }
    }

    /// <summary>Animation: moves along a path over a duration, like a dolly in a cutscene.</summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard")]
    public sealed class AnimationSystem
    {
        [Tooltip("The points of the path. Empty: this object's children, in order.")]
        public List<Transform> path = new List<Transform>();

        [Tooltip("Seconds to travel the path.")]
        public StrandNumber duration = new StrandNumber(4f);

        public StrandShotCamera.Curve easing = StrandShotCamera.Curve.EaseInOut;

        [Tooltip("Start over at the end. Without it, the shot's Events hear When this animation ends.")]
        public bool loop = false;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            Write.Number(duration, ref s.Duration, self, full);
            if (!full) return;
            Write.Path(path, self.transform, s.Path);
            s.PathCurve = easing == StrandShotCamera.Curve.Cut ? BlendCurve.Linear : (BlendCurve)(int)easing;
            s.Loop = loop;
        }
    }
}
