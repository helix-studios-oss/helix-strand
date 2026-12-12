#nullable enable
using System.Collections.Generic;
using Strand.Modules.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// Put it on the Camera. It shows the live Strand Shot with the highest priority, blends between shots,
    /// shakes and kicks, and reads the player's look input for Orbit and First person shots. Its own Events
    /// hear When the camera changes shot and When the camera finishes blending.
    /// </summary>
    [AddComponentMenu("Strand/Camera Brain")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.Camera))]
    [DefaultExecutionOrder(10000)]
    public sealed class StrandCameraBrain : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static StrandCameraBrain? current;

        /// <summary>The enabled brain (the last one enabled).</summary>
        public static StrandCameraBrain? Current => current;

        [System.Serializable]
        public sealed class BlendOverride
        {
            [Tooltip("From this shot. Empty: any shot.")]
            public StrandShot? from;

            [Tooltip("To this shot. Empty: any shot.")]
            public StrandShot? to;

            public StrandShot.Curve curve = StrandShot.Curve.EaseInOut;

            [Min(0f)] public float duration = 0.6f;
        }

        [Header("Blends")]
        [SerializeField] StrandShot.Curve defaultCurve = StrandShot.Curve.EaseInOut;
        [SerializeField, Min(0f)] float defaultDuration = 0.6f;

        [Tooltip("Blends for a change from one shot to another. The first match wins.")]
        [SerializeField] List<BlendOverride> overrides = new List<BlendOverride>();

        [Header("Look input (Orbit and First person shots)")]
        [Tooltip("A stick or a Vector2 action. Empty: no stick.")]
        [SerializeField] string lookStick = "<Gamepad>/rightStick";

        [Tooltip("Degrees per second at full stick.")]
        [SerializeField] float stickSpeed = 180f;

        [Tooltip("Mouse look: held button. Empty: the mouse always turns the camera (lock the cursor).")]
        [SerializeField] string mouseButton = "<Mouse>/rightButton";

        [Tooltip("Turn off mouse look.")]
        [SerializeField] bool mouseLook = true;

        [Tooltip("Degrees per pixel of mouse movement.")]
        [SerializeField] float mouseSpeed = 0.15f;

        [SerializeField] bool invertY = false;

        [Header("Walls")]
        [Tooltip("What shots avoid (move in front of).")]
        [SerializeField] LayerMask wallLayers = ~0;

        [Tooltip("Hide renderers between the camera and what it looks at (they still cast shadows).")]
        [SerializeField] bool hideObstacles = false;

        [SerializeField] LayerMask obstacleLayers = ~0;

        [Header("Shake")]
        [Tooltip("Seed of the shake noise: the same seed shakes the same way.")]
        [SerializeField] int seed = 1;

        UnityEngine.Camera? cam;
        bool hasPose;
        Vector3 position, focus;
        Quaternion rotation = Quaternion.identity;
        float fov = 60f;
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Dictionary<Renderer, ShadowCastingMode> hidden = new Dictionary<Renderer, ShadowCastingMode>();
        readonly HashSet<Renderer> stillHidden = new HashSet<Renderer>();
        readonly List<Renderer> restore = new List<Renderer>();
        readonly List<Transform> subjects = new List<Transform>();

        public LayerMask WallLayers => wallLayers;

        public UnityEngine.Camera Camera => cam != null ? cam : cam = GetComponent<UnityEngine.Camera>();

        public double Aspect => Camera.aspect > 0 ? Camera.aspect : 16.0 / 9.0;

        public bool HideObstacles { get => hideObstacles; set => hideObstacles = value; }

        void OnEnable() => current = this;

        void OnDisable()
        {
            if (current == this) current = null;
            ShowAll();
        }

        /// <summary>Gives the brain's Inspector settings to the Camera module (once, when it first sees this brain).</summary>
        internal void Configure(CameraService service)
        {
            service.DefaultBlend = new Blend(defaultDuration, (BlendCurve)(int)defaultCurve);
            service.Seed = seed;
            service.BlendOverrides.Clear();
            foreach (var o in overrides)
                service.BlendOverrides.Add((o.from != null ? o.from.gameObject : null, o.to != null ? o.to.gameObject : null,
                    new Blend(o.duration, (BlendCurve)(int)o.curve)));
        }

        internal LookInput ReadLook()
        {
            var look = Vector2.zero;
            if (!string.IsNullOrEmpty(lookStick)) look += InputBinding.Vector(lookStick) * (stickSpeed * Time.unscaledDeltaTime);
            if (mouseLook && (string.IsNullOrEmpty(mouseButton) || InputBinding.IsHeld(mouseButton)))
                look += InputBinding.Vector("<Mouse>/delta") * mouseSpeed;
            return new LookInput(look.x, invertY ? -look.y : look.y);
        }

        internal void SetPose(Vector3 position, Quaternion rotation, float fov, Vector3 focus)
        {
            this.position = position;
            this.rotation = rotation;
            this.fov = fov;
            this.focus = focus;
            hasPose = true;
        }

        void LateUpdate()
        {
            if (!hasPose) return;
            transform.SetPositionAndRotation(position, rotation);
            Camera.fieldOfView = fov;
            if (hideObstacles) Hide();
            else if (hidden.Count > 0) ShowAll();
        }

        void Hide()
        {
            stillHidden.Clear();
            var d = focus - position;
            float length = d.magnitude - 0.5f;
            if (length > 0.05f)
            {
                FindSubjects();
                int n = Physics.SphereCastNonAlloc(position, 0.2f, d.normalized, hits, length, obstacleLayers.value, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = hits[i].collider;
                    if (c == null || IsSubject(c.transform)) continue;
                    foreach (var r in c.GetComponentsInChildren<Renderer>())
                    {
                        stillHidden.Add(r);
                        if (hidden.ContainsKey(r)) continue;
                        hidden.Add(r, r.shadowCastingMode);
                        r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                }
            }
            restore.Clear();
            foreach (var r in hidden.Keys) if (!stillHidden.Contains(r)) restore.Add(r);
            foreach (var r in restore)
            {
                if (r != null) r.shadowCastingMode = hidden[r];
                hidden.Remove(r);
            }
        }

        /// <summary>What the current shot frames (Follow, Look at, group Targets): never hidden.</summary>
        void FindSubjects()
        {
            subjects.Clear();
            var host = Strand.Unity.StrandRunner.Host;
            var shot = host != null ? CameraService.Of(host).Current : null;
            if (shot == null) return;
            Add(shot.Settings.Follow);
            Add(shot.Settings.LookAt);
            foreach (var t in shot.Settings.Targets) Add(t);

            void Add(object? o)
            {
                if (o is GameObject go && go != null) subjects.Add(go.transform);
                else if (o is Component c && c != null) subjects.Add(c.transform);
            }
        }

        bool IsSubject(Transform t)
        {
            foreach (var s in subjects)
                if (s != null && (t.IsChildOf(s) || s.IsChildOf(t))) return true;
            return false;
        }

        void ShowAll()
        {
            foreach (var pair in hidden)
                if (pair.Key != null) pair.Key.shadowCastingMode = pair.Value;
            hidden.Clear();
        }
    }
}
