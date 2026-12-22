#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// A camera shot, set up in the Inspector: pick its type (Third Person, First Person, Follow Target, Fixed
    /// Position, Lock On, Follow Track, Group, Anchor Peek, Animation) and fill in its sections. The Strand Main
    /// Camera shows the main shot first; Events change to other shots (Change shot) and go back (Revert to
    /// previous shot). Its own Events hear When this shot is shown and When this shot stops being shown.
    /// </summary>
    [AddComponentMenu("Strand/Shot Camera")]
    [Icon("Packages/com.helixstudios.strand.camera/Editor/StrandIcons/strand-shot-camera.png")]
    [DisallowMultipleComponent]
    public sealed class StrandShotCamera : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandShotCamera> active = new List<StrandShotCamera>();

        /// <summary>The shots that are enabled, in the order they were enabled.</summary>
        public static IReadOnlyList<StrandShotCamera> Active => active;

        public enum Curve { Cut, Linear, EaseInOut, EaseIn, EaseOut }

        [Tooltip("The camera shows this shot when the scene starts. Without one, the first shot is the main one.")]
        [SerializeField] bool isMain = false;

        [SerializeReference] ShotType? type = new ShotTypeThirdPerson();

        [Tooltip("Vertical field of view, degrees.")]
        [SerializeField] StrandNumber fieldOfView = new StrandNumber(60f);

        [Tooltip("Roll, degrees (a tilted Dutch angle).")]
        [SerializeField, Range(-45f, 45f)] float dutch = 0f;

        [Tooltip("Use its own blend when the camera changes to it (unless the Event gives one).")]
        [SerializeField] bool ownBlend = false;

        [SerializeField] Curve blendCurve = Curve.EaseInOut;

        [SerializeField, Min(0f)] float blendDuration = 0.6f;

        [Tooltip("Move in front of solid things between the target and the camera.")]
        [SerializeField] bool avoidWalls = true;

        [Tooltip("Radius of the camera when it avoids walls.")]
        [SerializeField, Min(0.01f)] float wallRadius = 0.2f;

        [Tooltip("Seconds to ease back out after a wall stops blocking.")]
        [SerializeField, Min(0f)] float wallRelease = 0.3f;

        [Tooltip("Keep the camera inside a box.")]
        [SerializeField] bool useBounds = false;

        [Tooltip("The box, in world space.")]
        [SerializeField] Bounds bounds = new Bounds(Vector3.zero, new Vector3(20, 10, 20));

        public bool IsMain { get => isMain; set => isMain = value; }

        /// <summary>The shot type. Set it to change how the shot places the camera (before the camera first sees it).</summary>
        public ShotType Type
        {
            get => type ??= new ShotTypeThirdPerson();
            set => type = value;
        }

        /// <summary>Makes the shot a new <typeparamref name="T"/> and returns it to fill in.</summary>
        public T Use<T>() where T : ShotType, new()
        {
            var t = new T();
            type = t;
            return t;
        }

        public StrandNumber FieldOfView => fieldOfView;
        public float Dutch { get => dutch; set => dutch = value; }
        public bool AvoidWalls { get => avoidWalls; set => avoidWalls = value; }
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

        void OnDisable()
        {
            active.Remove(this);
            ShowHead();
        }

        Transform? hiddenHead;
        Vector3 headScale;

        /// <summary>First person with Hide Head: the target's head shrinks away while this shot is shown (not while blending to it).</summary>
        void LateUpdate()
        {
            if (!(type is ShotTypeFirstPerson fp) || !fp.firstPerson.hideHead)
            {
                ShowHead();
                return;
            }
            var host = StrandRunner.Host;
            var service = host != null ? CameraService.Of(host) : null;
            bool shown = service != null && service.Current?.Object is GameObject go && go == gameObject && !service.IsBlending;
            var target = shown ? fp.firstPerson.target.Resolve(gameObject) : null;
            var animator = target != null ? target.GetComponentInParent<Animator>() ?? target.GetComponentInChildren<Animator>() : null;
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != hiddenHead) ShowHead();
            if (head == null || head == hiddenHead) return;
            hiddenHead = head;
            headScale = head.localScale;
            head.localScale = headScale * 0.001f;
        }

        void ShowHead()
        {
            if (hiddenHead != null) hiddenHead.localScale = headScale;
            hiddenHead = null;
        }

        static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);

        /// <summary>The settings the Camera module starts this shot from.</summary>
        public ShotSettings Describe()
        {
            var t = Type;
            var s = new ShotSettings
            {
                Kind = t.Kind,
                IsMain = isMain,
                Fov = fieldOfView.Get(gameObject),
                Dutch = dutch,
                AvoidWalls = avoidWalls && t.AvoidsWalls,
                WallRadius = wallRadius,
                WallRelease = wallRelease,
            };
            t.WriteTo(s, gameObject, true);
            if (useBounds) s.Bounds = (P(bounds.min), P(bounds.max));
            if (ownBlend) s.BlendIn = new Blend(blendDuration, (BlendCurve)(int)blendCurve);
            return s;
        }

        /// <summary>Every frame while shown: reads again the values bound to variables (and a player that spawned late).</summary>
        public void Sync(ShotSettings s)
        {
            if (fieldOfView.IsBound) s.Fov = fieldOfView.Get(gameObject);
            Type.WriteTo(s, gameObject, false);
        }

        public LookInput ReadLook() => Type.ReadLook();

        void OnDrawGizmosSelected()
        {
            var t = Type;
            Gizmos.color = new Color(0.506f, 0.549f, 0.973f);
            if (t.StandsAtObject)
            {
                var m = Gizmos.matrix;
                Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
                Gizmos.DrawFrustum(Vector3.zero, fieldOfView.Constant, 4f, 0.2f, 16f / 9f);
                Gizmos.matrix = m;
            }
            Vector3? last = null;
            foreach (var p in t.PathPoints(transform))
            {
                if (p == null) continue;
                if (last is Vector3 l) Gizmos.DrawLine(l, p.position);
                Gizmos.DrawWireSphere(p.position, 0.15f);
                last = p.position;
            }
            if (useBounds) Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
