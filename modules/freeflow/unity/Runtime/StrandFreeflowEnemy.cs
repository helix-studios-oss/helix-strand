#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// An enemy of a freeflow fight: it circles the fighter, runs in to attack when the Director gives it its turn
    /// (with a warning over its head while the attack can be countered), staggers, gets stunned, dazed and knocked
    /// down, and gets up again until its health runs out. Set up in sections: Health &amp; Damage, Movement, Attacks,
    /// Daze, Animation and Warning. Give it a Character Controller to walk with collision; with a Strand Stats, its
    /// health attribute takes the damage.
    /// </summary>
    [AddComponentMenu("Strand/Freeflow Enemy")]
    [Icon("Packages/com.helixstudios.strand.freeflow/Editor/StrandIcons/strand-freeflow-enemy.png")]
    [DisallowMultipleComponent]
    public sealed class StrandFreeflowEnemy : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandFreeflowEnemy> active = new List<StrandFreeflowEnemy>();

        public static IReadOnlyList<StrandFreeflowEnemy> Active => active;

        [SerializeField] FreeflowEnemyHealth health = new FreeflowEnemyHealth();
        [SerializeField] FreeflowEnemyMovement movement = new FreeflowEnemyMovement();
        [SerializeField] FreeflowEnemyAttacks attacks = new FreeflowEnemyAttacks();
        [SerializeField] FreeflowEnemyDaze daze = new FreeflowEnemyDaze();
        [SerializeField] FreeflowEnemyAnimation animations = new FreeflowEnemyAnimation();
        [SerializeField] FreeflowEnemyWarning warning = new FreeflowEnemyWarning();

        public FreeflowEnemyHealth Health => health;
        public FreeflowEnemyMovement Movement => movement;
        public FreeflowEnemyAttacks Attacks => attacks;
        public FreeflowEnemyDaze Daze => daze;
        public FreeflowEnemyAnimation Animation => animations;
        public FreeflowEnemyWarning Warning => warning;

        readonly FreeflowAnimator animator = new FreeflowAnimator();
        Animator? cachedAnimator;
        CharacterController? controller;
        float fallSpeed;
        int moveXHash, moveYHash;
        bool hasMoveX, hasMoveY, checkedParameters;
        GameObject? marker;
        Renderer? markerRenderer;
        MaterialPropertyBlock? block;
        bool telegraph;
        float baseSpeed = 1f;
        bool slowed;

        /// <summary>The module's view of this enemy (phase, daze, attack), or null before it joins a fight.</summary>
        public FreeflowEnemy? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null ? FreeflowService.Of(host).Enemy(gameObject) : null;
            }
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable()
        {
            active.Remove(this);
            ShowTelegraph(false, false);
        }

        void OnDestroy()
        {
            if (marker != null) Destroy(marker);
        }

        public Animator? FindAnimator()
        {
            if (animations.animator != null) return animations.animator;
            if (cachedAnimator == null) cachedAnimator = GetComponentInChildren<Animator>();
            return cachedAnimator;
        }

        /// <summary>The settings the Freeflow module runs, from the Inspector.</summary>
        public FreeflowEnemySettings BuildSettings()
        {
            var s = new FreeflowEnemySettings
            {
                Health = health.health,
                Damage = health.damage,
                Kind = health.kind,
                WalkSpeed = movement.walkSpeed,
                RunSpeed = movement.runSpeed,
                RingMin = movement.ringMin,
                RingMax = Mathf.Max(movement.ringMin, movement.ringMax),
                AttackReach = movement.attackReach,
                ApproachTimeout = movement.approachTimeout,
                HoldWhileCountered = movement.holdWhileCountered,
                TurnSpeed = movement.turnSpeed,
                Attacks = StrandFreeflowMove.Build(attacks.attacks),
                StunSeconds = attacks.stunSeconds,
                DownSeconds = attacks.downSeconds,
                GetUpSeconds = attacks.getUpSeconds,
                DazeThreshold = daze.threshold,
                DazeResistance = daze.resistance,
                DazeDecayDelay = daze.decayDelay,
                DazeDecayRate = daze.decayRate,
                DazeSeconds = daze.dazeSeconds,
                RepeatFactor = daze.repeatFactor,
                RecoverySeconds = daze.recoverySeconds,
                RecoveryGain = daze.recoveryGain,
                LightStagger = daze.lightStagger,
                HeavyStagger = daze.heavyStagger,
                Locomotion = animations.locomotion,
                HitForward = animations.hitForward,
                HitLeft = animations.hitLeft,
                HitRight = animations.hitRight,
                HeadHit = animations.headHit,
                StunBegin = animations.stunBegin,
                StunLoop = animations.stunLoop,
                StunEnd = animations.stunEnd,
                KnockDownBegin = animations.knockDown,
                KnockDownLoop = animations.lying,
                KnockDownEnd = animations.getUp,
                DeathForward = animations.deathForward,
                DeathBack = animations.deathBack,
                FlyBack = animations.flyBack,
            };
            if (s.Attacks.Count == 0) s.Attacks.Add(new FreeflowMove("Punch", 0, 0.45, 0.9, 0.9));
            return s;
        }

        /// <summary>Where the body is on the ground: its hips (a stagger can carry them away from the root), at the feet's height.</summary>
        internal Vector3 Body()
        {
            var a = FindAnimator();
            var hips = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) return transform.position;
            var p = hips.position;
            p.y = transform.position.y;
            return p;
        }

        internal void Walk(Vector3 delta, float dt)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            if (controller != null && controller.enabled)
            {
                fallSpeed = controller.isGrounded ? -1f : fallSpeed + movement.gravity * dt;
                controller.Move(delta + Vector3.up * fallSpeed * dt);
                return;
            }
            transform.position += delta;
        }

        internal void Place(Vector3 position)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            bool on = controller != null && controller.enabled;
            if (on) controller!.enabled = false;
            transform.position = position;
            if (on) controller!.enabled = true;
        }

        internal void Play(string state, float from, float speed, float fade) =>
            animator.Play(FindAnimator(), state, from, speed, fade, animations.speedParameter, "");

        internal void ShowMove(float x, float y, float dt)
        {
            var a = FindAnimator();
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return;
            if (!checkedParameters)
            {
                checkedParameters = true;
                hasMoveX = FreeflowAnimator.HasFloat(a, animations.moveX);
                hasMoveY = FreeflowAnimator.HasFloat(a, animations.moveY);
                moveXHash = Animator.StringToHash(animations.moveX);
                moveYHash = Animator.StringToHash(animations.moveY);
            }
            if (hasMoveX) a.SetFloat(moveXHash, x, 0.12f, dt);
            if (hasMoveY) a.SetFloat(moveYHash, y, 0.12f, dt);
        }

        internal void ShowTimeScale(float scale)
        {
            var a = FindAnimator();
            if (a == null) return;
            bool slow = scale < 0.999f;
            if (slow && !slowed) baseSpeed = a.speed;
            slowed = slow;
            a.speed = slow ? baseSpeed * Mathf.Max(0f, scale) : baseSpeed;
        }

        internal void ShowTelegraph(bool on, bool counterable)
        {
            telegraph = on;
            if (warning.indicator != null)
            {
                warning.indicator.SetActive(on);
                return;
            }
            if (!warning.simpleMarker || !Application.isPlaying) return;
            if (on && marker == null) MakeMarker();
            if (marker == null) return;
            marker.SetActive(on);
            if (!on || markerRenderer == null) return;
            block ??= new MaterialPropertyBlock();
            var color = counterable ? warning.counterable : warning.tooFar;
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            markerRenderer.SetPropertyBlock(block);
        }

        void MakeMarker()
        {
            marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Freeflow Warning";
            marker.hideFlags = HideFlags.DontSave;
            var col = marker.GetComponent<Collider>();
            if (col != null) Destroy(col);
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = Vector3.up * warning.height;
            marker.transform.localScale = Vector3.one * 0.22f;
            markerRenderer = marker.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            if (markerRenderer != null && shader != null)
            {
                markerRenderer.sharedMaterial = new Material(shader) { name = "Freeflow Warning", hideFlags = HideFlags.DontSave };
                markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void LateUpdate()
        {
            // The marker bobs a little so it reads as a warning.
            if (telegraph && marker != null && marker.activeSelf)
                marker.transform.localPosition = Vector3.up * (warning.height + Mathf.Sin(Time.time * 14f) * 0.04f);
        }
    }
}
