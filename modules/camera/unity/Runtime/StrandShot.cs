#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// A camera shot: where the camera goes and what it looks at while this shot is shown. The Strand Camera
    /// Brain shows the live shot with the highest priority. Put it on an empty GameObject (Fixed, Track and
    /// Group shots use its position and forward).
    /// </summary>
    [AddComponentMenu("Strand/Camera Shot")]
    [DisallowMultipleComponent]
    public sealed class StrandShot : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandShot> active = new List<StrandShot>();

        /// <summary>The shots that are enabled, in the order they were enabled.</summary>
        public static IReadOnlyList<StrandShot> Active => active;

        public enum Kind { Fixed, Follow, Orbit, FirstPerson, LockOn, Track, Rail, Group }

        public enum Curve { Cut, Linear, EaseInOut, EaseIn, EaseOut }

        [Tooltip("How this shot places the camera.")]
        [SerializeField] Kind kind = Kind.Orbit;

        [Tooltip("Among live shots the highest priority is shown; equal priorities: the one made live last.")]
        [SerializeField] int priority = 10;

        [Tooltip("Live from the start, without an Event.")]
        [SerializeField] bool startLive = false;

        [Tooltip("What it follows. Empty: the GameObject tagged Player.")]
        [SerializeField] Transform? follow = null;

        [Tooltip("What it aims at (Fixed, Track, Rail) or keeps in view (Lock-on: the enemy).")]
        [SerializeField] Transform? lookAt = null;

        [Tooltip("Group: the objects to frame, with Follow.")]
        [SerializeField] List<Transform> targets = new List<Transform>();

        [Tooltip("Rail: the points of the path. Empty: this object's children, in order.")]
        [SerializeField] List<Transform> path = new List<Transform>();

        [SerializeField, Range(1f, 179f)] float fieldOfView = 60f;

        [Tooltip("Roll, degrees (a tilted Dutch angle).")]
        [SerializeField, Range(-45f, 45f)] float dutch = 0f;

        [Tooltip("Follow, Orbit, Lock-on: meters from the look point. Group: the closest it gets.")]
        [SerializeField, Min(0f)] float distance = 6f;

        [Tooltip("Follow and Lock-on: meters above the look point.")]
        [SerializeField] float height = 1.5f;

        [Tooltip("Meters to the right of the target (negative: left). 0.5 to 1 makes an over-the-shoulder camera.")]
        [SerializeField] float side = 0f;

        [Tooltip("The look point is this high above the target's position.")]
        [SerializeField] float lookHeight = 1.4f;

        [Tooltip("First person: the eyes are this high above Follow's position.")]
        [SerializeField] float eyeHeight = 1.6f;

        [Tooltip("Seconds to catch up with a moving target. 0 follows at once.")]
        [SerializeField, Min(0f)] float damping = 0.1f;

        [Tooltip("Track and Rail: seconds to turn toward the target. 0 turns at once.")]
        [SerializeField, Min(0f)] float aimDamping = 0.15f;

        [Tooltip("Orbit and First person: start angle around the target; 0 looks along world +Z.")]
        [SerializeField] float yaw = 0f;

        [Tooltip("Orbit and First person: start angle below the horizon (negative looks up).")]
        [SerializeField, Range(-89f, 89f)] float pitch = 15f;

        [SerializeField, Range(-89f, 89f)] float minPitch = -40f;
        [SerializeField, Range(-89f, 89f)] float maxPitch = 75f;

        [Tooltip("Orbit and First person: the player turns it with the brain's look input.")]
        [SerializeField] bool useLookInput = true;

        [Tooltip("Multiplies the look input.")]
        [SerializeField, Min(0f)] float lookSpeed = 1f;

        [Tooltip("Group: meters of room around the targets.")]
        [SerializeField, Min(0f)] float margin = 1f;

        [Tooltip("Follow, Orbit, Lock-on: move in front of solid things between the target and the camera.")]
        [SerializeField] bool avoidWalls = true;

        [SerializeField, Min(0.01f)] float wallRadius = 0.2f;

        [Tooltip("Seconds to ease back out after a wall stops blocking.")]
        [SerializeField, Min(0f)] float wallRelease = 0.3f;

        [Tooltip("Keep the camera inside a box.")]
        [SerializeField] bool useBounds = false;

        [Tooltip("The box, in world space.")]
        [SerializeField] Bounds bounds = new Bounds(Vector3.zero, new Vector3(20, 10, 20));

        [Tooltip("Use its own blend when the camera changes to it (unless the Event gives one).")]
        [SerializeField] bool ownBlend = false;

        [SerializeField] Curve blendCurve = Curve.EaseInOut;

        [SerializeField, Min(0f)] float blendDuration = 0.6f;

        public Kind ShotKind { get => kind; set => kind = value; }
        public int Priority { get => priority; set => priority = value; }
        public bool StartLive { get => startLive; set => startLive = value; }
        public Transform? Follow { get => follow; set => follow = value; }
        public Transform? LookAt { get => lookAt; set => lookAt = value; }
        public List<Transform> Targets => targets;
        public List<Transform> Path => path;
        public float FieldOfView { get => fieldOfView; set => fieldOfView = value; }
        public float Dutch { get => dutch; set => dutch = value; }
        public float EyeHeight { get => eyeHeight; set => eyeHeight = value; }
        public float Margin { get => margin; set => margin = value; }
        public bool AvoidWalls { get => avoidWalls; set => avoidWalls = value; }
        public float Distance { get => distance; set => distance = value; }
        public float Height { get => height; set => height = value; }
        public float Side { get => side; set => side = value; }
        public float LookHeight { get => lookHeight; set => lookHeight = value; }
        public float Damping { get => damping; set => damping = value; }
        public float Yaw { get => yaw; set => yaw = value; }
        public float Pitch { get => pitch; set => pitch = value; }
        public bool UseBounds { get => useBounds; set => useBounds = value; }
        public Bounds Box { get => bounds; set => bounds = value; }

        public void SetBlend(Curve curve, float duration)
        {
            ownBlend = true;
            blendCurve = curve;
            blendDuration = duration;
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        void OnDisable() => active.Remove(this);

        static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);

        static bool NeedsFollow(Kind k) => k != Kind.Fixed && k != Kind.Group;

        /// <summary>The settings the Camera module starts this shot from.</summary>
        public ShotSettings Describe()
        {
            var s = new ShotSettings
            {
                Kind = (ShotKind)(int)kind,
                Priority = priority,
                StartLive = startLive,
                Fov = fieldOfView,
                Dutch = dutch,
                Distance = distance,
                Height = height,
                Side = side,
                LookHeight = lookHeight,
                EyeHeight = eyeHeight,
                Damping = damping,
                AimDamping = aimDamping,
                Yaw = yaw,
                Pitch = pitch,
                MinPitch = Mathf.Min(minPitch, maxPitch),
                MaxPitch = Mathf.Max(minPitch, maxPitch),
                UseInput = useLookInput,
                LookSpeed = lookSpeed,
                Margin = margin,
                AvoidWalls = avoidWalls,
                WallRadius = wallRadius,
                WallRelease = wallRelease,
            };
            Transform? f = follow;
            if (f == null && NeedsFollow(kind))
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null) f = player.transform;
            }
            if (f != null) s.Follow = f.gameObject;
            if (lookAt != null) s.LookAt = lookAt.gameObject;
            foreach (var t in targets) if (t != null) s.Targets.Add(t.gameObject);
            foreach (var p in PathPoints()) s.Path.Add(P(p.position));
            if (useBounds) s.Bounds = (P(bounds.min), P(bounds.max));
            if (ownBlend) s.BlendIn = new Blend(blendDuration, (BlendCurve)(int)blendCurve);
            return s;
        }

        /// <summary>The rail's points: the Path list, or the children in order.</summary>
        public IEnumerable<Transform> PathPoints()
        {
            if (path.Count > 0)
            {
                foreach (var p in path) if (p != null) yield return p;
                yield break;
            }
            foreach (Transform child in transform) yield return child;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.506f, 0.549f, 0.973f);
            if (kind == Kind.Fixed || kind == Kind.Track || kind == Kind.Group)
            {
                var m = Gizmos.matrix;
                Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
                Gizmos.DrawFrustum(Vector3.zero, fieldOfView, 4f, 0.2f, 16f / 9f);
                Gizmos.matrix = m;
            }
            if (kind == Kind.Rail)
            {
                Vector3? last = null;
                foreach (var p in PathPoints())
                {
                    if (last is Vector3 l) Gizmos.DrawLine(l, p.position);
                    Gizmos.DrawWireSphere(p.position, 0.15f);
                    last = p.position;
                }
            }
            if (useBounds) Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
