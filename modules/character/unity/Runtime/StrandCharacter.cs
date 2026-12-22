#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;
using UnityEngine.Serialization;

namespace Strand.Modules.Character
{
    /// <summary>
    /// Makes a GameObject a Strand character, set up in the Inspector from slots: Player (how the player's
    /// input moves it), Motion (speeds, jumps, gravity), Driver (what moves and collides), Rotation (where
    /// it faces) and Animation (how it drives its model), plus IK (Look At, Feet, Lean), Footsteps and Ragdoll. The Character
    /// module moves it every frame and fires its jump, landing and footstep Triggers on its own Events.
    /// </summary>
    [AddComponentMenu("Strand/Character")]
    [Icon("Packages/com.helixstudios.strand.character/Editor/StrandIcons/strand-character.png")]
    [DisallowMultipleComponent]
    public sealed class StrandCharacter : MonoBehaviour
    {
        /// <summary>The characters that are enabled, in the order they were enabled.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandCharacter> active = new List<StrandCharacter>();

        public static IReadOnlyList<StrandCharacter> Active => active;

        [Tooltip("The player controls it with the Player slot. Off: only Instructions move it.")]
        [FormerlySerializedAs("playerControlled")]
        [SerializeField] bool isPlayer = true;

        [SerializeReference] CharacterPlayer? player = new PlayerDirectional();
        [SerializeReference] CharacterMotion? motion = new MotionController();
        [SerializeReference] CharacterDriver? driver = new DriverCharacterController();
        [SerializeReference] CharacterRotation? rotation = new RotationMovement();
        [SerializeReference] CharacterAnimation? animationType = new AnimationAnimator();

        [SerializeField] CharacterLookAt lookAt = new CharacterLookAt();
        [SerializeField] CharacterAim aim = new CharacterAim();
        [SerializeField] CharacterFeetIK feetIK = new CharacterFeetIK();
        [SerializeField] CharacterLean lean = new CharacterLean();
        [SerializeField] CharacterFootsteps footsteps = new CharacterFootsteps();
        [SerializeField] CharacterRagdoll ragdoll = new CharacterRagdoll();
        [SerializeField] CharacterActions actions = new CharacterActions();

        CharacterSettings? settings;
        StrandCharacterIK? ikRelay;

        /// <summary>
        /// The player controls it. While playing this is the module's state (Set player control changes it);
        /// setting it changes both.
        /// </summary>
        public bool PlayerControlled
        {
            get => State?.Player ?? isPlayer;
            set
            {
                isPlayer = value;
                if (State is CharacterState s) s.Player = value;
            }
        }

        public CharacterPlayer Player { get => player ??= new PlayerDirectional(); set => player = value; }
        public CharacterMotion Motion { get => motion ??= new MotionController(); set { motion = value; settings = null; } }
        public CharacterDriver Driver { get => driver ??= new DriverCharacterController(); set => driver = value; }
        public CharacterRotation Rotation { get => rotation ??= new RotationMovement(); set => rotation = value; }
        public CharacterAnimation Animation { get => animationType ??= new AnimationNone(); set => animationType = value; }

        public CharacterLookAt LookAt => lookAt;
        public CharacterAim Aim => aim;
        public CharacterFeetIK FeetIK => feetIK;
        public CharacterLean Lean => lean;
        public CharacterFootsteps Footsteps => footsteps;
        public CharacterRagdoll Ragdoll => ragdoll;
        public CharacterActions Actions => actions;

        /// <summary>The module's settings, built from the Motion slot. Instructions such as Set speeds change them while playing.</summary>
        public CharacterSettings Movement => settings ??= BuildSettings();

        CharacterSettings BuildSettings()
        {
            var built = Motion.Build(gameObject);
            actions.Build(built, this);
            return built;
        }

        /// <summary>Rebuilds the actions after editing the Action Sets while playing.</summary>
        public void RefreshActions()
        {
            var s = State?.Settings ?? settings;
            if (s != null) actions.Build(s, this);
        }

        /// <summary>Makes the slot a new <typeparamref name="T"/> and returns it to fill in (Editor scripts, demos).</summary>
        public T Use<T>() where T : class, new()
        {
            var made = new T();
            switch (made)
            {
                case CharacterPlayer p: player = p; break;
                case CharacterMotion m: Motion = m; break;
                case CharacterDriver d: driver = d; break;
                case CharacterRotation r: rotation = r; break;
                case CharacterAnimation a: animationType = a; break;
                default: throw new System.ArgumentException(typeof(T).Name + " is not a character slot type");
            }
            return made;
        }

        /// <summary>The module's state of this character while playing.</summary>
        public CharacterState? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null && CharacterService.Of(host).TryGetCharacter(gameObject, out var s) ? s : null;
            }
        }

        public static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);
        public static Vector3 V(Vec3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        /// <summary>Where to look at an object: a character's head, the middle of a collider or renderer, or its position.</summary>
        public static Vector3 HeadOf(GameObject go)
        {
            if (go.TryGetComponent<StrandCharacter>(out var c))
            {
                var a = c.Animation.FindAnimator(c);
                var head = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Head) : null;
                return head != null ? head.position : go.transform.position + Vector3.up * (float)(c.Movement.Height * 0.9);
            }
            if (go.TryGetComponent<Collider>(out var col)) return col.bounds.center;
            if (go.TryGetComponent<Renderer>(out var r)) return r.bounds.center;
            return go.transform.position;
        }

        void Awake()
        {
            Driver.Setup(this, Movement);
            ragdoll.Prepare(this);
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            // The Character module runs on Strand's Host: start it even in a scene without any Strand Event.
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable()
        {
            active.Remove(this);
        }

        void OnDestroy()
        {
            footsteps.Release();
            if (ikRelay != null) Destroy(ikRelay);
        }

        void Reset()
        {
            Driver.Setup(this, Movement);
        }

        void OnControllerColliderHit(ControllerColliderHit hit) => Driver.OnControllerHit(this, hit);

        void Update()
        {
            aim.Update(this, Time.deltaTime);
            var host = StrandRunner.Host;
            if (host == null) return;
            var state = State;
            // A gun out (aiming, firing, reloading or just held) isn't idle: a stretch would drop it.
            if (state != null) state.HandsFull = aim.Current != null;
            if (!PlayerControlled || state == null || state.Controller != null) return;
            actions.ReadPresses(this, CharacterService.Of(host));
        }

        void LateUpdate()
        {
            var state = State;
            if (state == null) return;
            Animation.Animate(this, state, Time.deltaTime);
            SlowAnimator(state);
            lean.Apply(this, Time.deltaTime);
            if (lookAt.enabled || feetIK.enabled || aim.enabled || state.LookTarget != null)
            {
                var animator = Animation.FindAnimator(this);
                if (animator != null && ikRelay == null)
                {
                    if (!animator.TryGetComponent(out ikRelay)) ikRelay = animator.gameObject.AddComponent<StrandCharacterIK>();
                    ikRelay!.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
                    ikRelay.Owner = this;
                }
            }
            // After the Animator's pose and the lean: the Animation hold of IK: Aim.
            aim.Hold(this, Time.deltaTime);
        }

        float animatorSpeed = 1f;
        bool slowed;

        /// <summary>A character whose time is slowed (a perfect dodge against it) slows its Animator with it.</summary>
        void SlowAnimator(CharacterState state)
        {
            float scale = Mathf.Max(0f, (float)state.TimeScale);
            bool slow = !Mathf.Approximately(scale, 1f);
            if (!slow && !slowed) return;
            var animator = Animation.FindAnimator(this);
            if (animator == null) return;
            if (slow && !slowed) animatorSpeed = animator.speed;
            slowed = slow;
            animator.speed = slow ? animatorSpeed * scale : animatorSpeed;
        }

        internal void ApplyIK(Animator animator)
        {
            float dt = Time.deltaTime;
            lookAt.Apply(this, animator, dt);
            // After Look At: while it aims, the aim turns the head.
            aim.Apply(this, animator, dt);
            feetIK.Apply(this, animator, dt);
        }

        internal void OnCharacterEvent(CharacterState state, CharacterEvent e)
        {
            Animation.OnEvent(this, state, e);
            footsteps.Play(this, state, e);
        }

        internal bool SetRagdoll(bool on, Vector3 velocity) => ragdoll.Set(this, on, velocity);

        void OnDrawGizmosSelected()
        {
            if (Player is PlayerPointClick click && click.Destination is Vector3 to)
            {
                Gizmos.color = new Color(0.65f, 0.55f, 0.98f);
                Gizmos.DrawWireSphere(to, 0.25f);
                Gizmos.DrawLine(transform.position, to);
            }
        }
    }
}
