#nullable enable
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// Put it on the Camera. It shows the Strand Shot Cameras: the main shot first, then the shots Events change
    /// to. It blends between them, avoids walls, shakes and kicks. Its own Events hear When the camera changes
    /// shot and When the camera finishes blending.
    /// </summary>
    [AddComponentMenu("Strand/Main Camera")]
    [Icon("Packages/com.helixstudios.strand.camera/Editor/StrandIcons/strand-camera.png")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.Camera))]
    [DefaultExecutionOrder(10000)]
    public sealed class StrandMainCamera : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static StrandMainCamera? current;

        /// <summary>The enabled main camera (the last one enabled).</summary>
        public static StrandMainCamera? Current => current;

        [System.Serializable]
        public sealed class BlendOverride
        {
            [Tooltip("From this shot. Empty: any shot.")]
            public StrandShotCamera? from;

            [Tooltip("To this shot. Empty: any shot.")]
            public StrandShotCamera? to;

            public StrandShotCamera.Curve curve = StrandShotCamera.Curve.EaseInOut;

            [Min(0f)] public float duration = 0.6f;
        }

        [Tooltip("How the camera blends to another shot when neither the Event nor the shot says.")]
        [SerializeField] StrandShotCamera.Curve defaultCurve = StrandShotCamera.Curve.EaseInOut;
        [SerializeField, Min(0f)] float defaultDuration = 0.6f;

        [Tooltip("Blends for a change from one shot to another. The first match wins.")]
        [SerializeField] List<BlendOverride> overrides = new List<BlendOverride>();

        [Tooltip("What shots avoid (move in front of).")]
        [SerializeField] LayerMask wallLayers = ~0;

        [Tooltip("Hide renderers between the camera and what it looks at (they still cast shadows).")]
        [SerializeField] bool hideObstacles = false;

        [SerializeField] LayerMask obstacleLayers = ~0;

        [Tooltip("Seed of the shake noise: the same seed shakes the same way.")]
        [SerializeField] int seed = 1;

        [Tooltip("While playing, hide the cursor and keep it inside the game, so the mouse turns the camera without a button (shots with Mouse: Always). The release key frees it; a click in the game takes it back.")]
        [SerializeField] bool lockCursor = false;

        [Tooltip("The key that frees the cursor.")]
        [SerializeField, StrandInput] string releaseKey = "<Keyboard>/escape";

        [Tooltip("The button that takes the cursor back after it was freed.")]
        [SerializeField, StrandInput] string lockButton = "<Mouse>/leftButton";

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

        /// <summary>Hide the cursor and keep it in the game while playing (see the Cursor section).</summary>
        public bool LockCursor
        {
            get => lockCursor;
            set
            {
                lockCursor = value;
                wantLocked = value;
            }
        }

        /// <summary>
        /// The cursor is the player's again (freed with the release key): shots that turn with the mouse always wait
        /// until a click takes it back.
        /// </summary>
        public static bool CursorFreed => current != null && current.lockCursor && !current.cursorLocked;

        /// <summary>
        /// Another module needs the cursor on screen for now (the Shooter module's guns that aim at it, in a top-down or a side
        /// view): while on, Lock Cursor waits. Set every frame by who needs it.
        /// </summary>
        public static bool CursorNeeded { get => cursorNeeded; set => cursorNeeded = value; }
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static bool cursorNeeded;

        bool wantLocked = true, cursorLocked, releaseWasHeld, lockWasHeld;

        void OnEnable()
        {
            current = this;
            // The Camera module runs on Strand's Host: start it even in a scene without any Strand Event.
            if (Application.isPlaying) Strand.Unity.StrandRunner.EnsureHost();
        }

        void OnDisable()
        {
            if (current == this) current = null;
            ShowAll();
            if (cursorLocked) SetCursor(false);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            bool release = !string.IsNullOrEmpty(releaseKey) && InputBinding.IsHeld(releaseKey);
            bool click = !string.IsNullOrEmpty(lockButton) && InputBinding.IsHeld(lockButton);
            if (lockCursor)
            {
                if (release && !releaseWasHeld) wantLocked = false;
                else if (click && !lockWasHeld && !wantLocked) wantLocked = true;
            }
            releaseWasHeld = release;
            lockWasHeld = click;
            bool on = lockCursor && wantLocked && !cursorNeeded && Application.isFocused;
            if (on != cursorLocked || (on && Cursor.lockState != CursorLockMode.Locked)) SetCursor(on);
        }

        void SetCursor(bool locked)
        {
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>Gives the Inspector settings to the Camera module (once, when it first sees this camera).</summary>
        internal void Configure(CameraService service)
        {
            service.DefaultBlend = new Blend(defaultDuration, (BlendCurve)(int)defaultCurve);
            service.Seed = seed;
            service.BlendOverrides.Clear();
            foreach (var o in overrides)
                service.BlendOverrides.Add((o.from != null ? o.from.gameObject : null, o.to != null ? o.to.gameObject : null,
                    new Blend(o.duration, (BlendCurve)(int)o.curve)));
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
                hidden.Remove(r!);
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
