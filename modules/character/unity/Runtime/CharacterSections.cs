#nullable enable
using System;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>Turns a humanoid's head (and a little of its body) toward a target. Needs IK Pass on the Animator layer.</summary>
    [Serializable]
    [StrandSection(Icon = "scan-eye", Title = "IK: Look At")]
    public sealed class CharacterLookAt
    {
        public enum LookMode { Target, CameraDirection }

        public bool enabled = false;

        [Tooltip("Look at a target, or where the main camera looks.")]
        public LookMode mode = LookMode.Target;

        [Tooltip("What to look at (Target mode).")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Object);

        [Tooltip("Only look at targets in front, within this many degrees of where it faces.")]
        [Range(0f, 180f)] public float maxAngle = 100f;

        [Range(0f, 1f)] public float weight = 1f;
        [Range(0f, 1f)] public float body = 0.2f;
        [Range(0f, 1f)] public float head = 0.8f;

        [Tooltip("How fast it starts and stops looking (per second).")]
        [Min(0.1f)] public float speed = 4f;

        float blend;

        internal void Apply(StrandCharacter character, Animator animator, float dt)
        {
            Vector3 point = default;
            var looking = UnityCharacterWorld.GameObjectOf(character.State?.LookTarget);
            bool want = (enabled || looking != null) && character.State?.Ragdoll != true && Point(character, looking, out point);
            if (want)
            {
                var to = point - StrandCharacter.HeadOf(character.gameObject);
                to.y = 0;
                // Right over or inside the head the direction swings with every breath: fade out instead of shaking.
                near = Mathf.Clamp01((to.magnitude - 0.2f) / 0.4f);
                // A little slack once looking, so a target on the edge doesn't flicker in and out.
                want = near > 0f && Vector3.Angle(character.transform.forward, to) <= maxAngle + (blend > 0f ? 10f : 0f);
            }
            blend = Mathf.MoveTowards(blend, want ? 1f : 0f, speed * dt);
            if (blend <= 0f) return;
            if (want) last = point;
            animator.SetLookAtWeight(weight * blend * near, body, head, 1f, 0.5f);
            animator.SetLookAtPosition(last);
        }

        Vector3 last;
        float near = 1f;

        bool Point(StrandCharacter character, GameObject? looking, out Vector3 point)
        {
            point = default;
            // The Look at Instruction wins over the setting.
            if (looking != null && looking != character.gameObject)
            {
                point = StrandCharacter.HeadOf(looking);
                return true;
            }
            if (mode == LookMode.CameraDirection)
            {
                var cam = UnityEngine.Camera.main;
                if (cam == null) return false;
                point = cam.transform.position + cam.transform.forward * 20f;
                return true;
            }
            var go = target.Resolve(character.gameObject);
            if (go == null || go == character.gameObject) return false;
            point = StrandCharacter.HeadOf(go);
            return true;
        }
    }

    /// <summary>Puts a humanoid's feet on the ground under them (stairs, slopes) and lowers the hips to match.</summary>
    [Serializable]
    [StrandSection(Icon = "footprints", Title = "IK: Feet On Ground")]
    public sealed class CharacterFeetIK
    {
        public bool enabled = false;

        [Tooltip("What counts as ground.")]
        public LayerMask ground = ~0;

        [Tooltip("Height of the ankle above the sole, in meters.")]
        [Min(0f)] public float footOffset = 0.08f;

        [Tooltip("How far down a foot reaches for the ground, in meters.")]
        [Min(0f)] public float reach = 0.45f;

        [Tooltip("How fast the hips follow, per second.")]
        [Min(0.1f)] public float hipsSpeed = 8f;

        float hips;

        internal void Apply(StrandCharacter character, Animator animator, float dt)
        {
            var state = character.State;
            bool on = enabled && animator.isHuman && state != null && state.Grounded && !state.Ragdoll && state.Controller == null;
            float lowest = 0f;
            if (on)
            {
                Foot(character, animator, AvatarIKGoal.LeftFoot, ref lowest);
                Foot(character, animator, AvatarIKGoal.RightFoot, ref lowest);
            }
            hips = Mathf.MoveTowards(hips, on ? lowest : 0f, hipsSpeed * dt);
            if (Mathf.Abs(hips) > 1e-4f) animator.bodyPosition += Vector3.up * hips;
        }

        void Foot(StrandCharacter character, Animator animator, AvatarIKGoal goal, ref float lowest)
        {
            var foot = animator.GetIKPosition(goal);
            float feet = character.transform.position.y;
            var from = new Vector3(foot.x, feet + reach, foot.z);
            if (!Ground.Below(character.transform, from, reach * 2f, ground, out var hit))
            {
                animator.SetIKPositionWeight(goal, 0f);
                animator.SetIKRotationWeight(goal, 0f);
                return;
            }
            float delta = hit.point.y - feet;
            lowest = Mathf.Min(lowest, delta);
            animator.SetIKPositionWeight(goal, 1f);
            animator.SetIKRotationWeight(goal, 1f);
            animator.SetIKPosition(goal, new Vector3(foot.x, Mathf.Max(foot.y + delta, hit.point.y + footOffset), foot.z));
            animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hit.normal) * animator.GetIKRotation(goal));
        }
    }

    /// <summary>
    /// Leans a humanoid's back with its momentum: forward while it speeds up, back while it slows down, and
    /// toward the side it is drifting in a turn. Bends bones after the Animator, so it needs no IK Pass.
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "wind", Title = "IK: Lean")]
    public sealed class CharacterLean
    {
        [Serializable]
        public sealed class Bend
        {
            [Tooltip("The bone to bend.")]
            public HumanBodyBones bone = HumanBodyBones.Spine;

            [Tooltip("Degrees forward at full speeding up.")]
            public float speedingUp = 5f;

            [Tooltip("Degrees forward at full slowing down (negative leans back).")]
            public float slowingDown = -10f;

            [Tooltip("Degrees toward the side it drifts, at full sideways speed.")]
            public float sideways = 5f;

            public Bend() { }

            public Bend(HumanBodyBones bone, float speedingUp, float slowingDown, float sideways)
            {
                this.bone = bone;
                this.speedingUp = speedingUp;
                this.slowingDown = slowingDown;
                this.sideways = sideways;
            }
        }

        public bool enabled = false;

        [Tooltip("The bones that bend, from the hips up. Each adds to the ones below it.")]
        public List<Bend> bones = new List<Bend>
        {
            new Bend(HumanBodyBones.Spine, 5f, -10f, 5f),
            new Bend(HumanBodyBones.Chest, 5f, 5f, 10f),
            new Bend(HumanBodyBones.UpperChest, 10f, -5f, 5f),
        };

        [Tooltip("Seconds the lean takes to settle (leaning into a start takes half).")]
        [Min(0.01f)] public float smoothing = 0.25f;

        float forward, forwardSpeed, side, sideSpeed, lastLocalZ;
        bool started;

        internal void Apply(StrandCharacter character, float dt)
        {
            var state = character.State;
            var animator = character.Animation.FindAnimator(character);
            if (!enabled || state == null || animator == null || !animator.isHuman || dt <= 0f) return;

            // How hard it speeds up or slows down, and how fast it drifts sideways, against its top speed.
            float top = Mathf.Max(0.01f, (float)Math.Max(state.Settings.WalkSpeed, state.Settings.RunSpeed));
            var v = StrandCharacter.V(state.Velocity);
            var local = character.transform.InverseTransformDirection(new Vector3(v.x, 0f, v.z));
            float accel = started ? (local.z - lastLocalZ) / dt : 0f;
            lastLocalZ = local.z;
            started = true;
            bool on = !state.Ragdoll && state.Controller == null && !state.Prone; // bending a body lying face down drives it into the floor
            float wantForward = on ? Mathf.Clamp(accel / top, -1f, 1f) : 0f;
            float wantSide = on ? Mathf.Clamp(local.x / top, -1f, 1f) : 0f;
            float time = smoothing * (wantForward >= forward ? 0.5f : 1f);
            forward = Mathf.SmoothDamp(forward, wantForward, ref forwardSpeed, time, Mathf.Infinity, dt);
            side = Mathf.SmoothDamp(side, wantSide, ref sideSpeed, smoothing, Mathf.Infinity, dt);
            if (Mathf.Abs(forward) < 1e-4f && Mathf.Abs(side) < 1e-4f) return;

            var right = character.transform.right;
            var ahead = character.transform.forward;
            foreach (var b in bones)
            {
                var t = animator.GetBoneTransform(b.bone);
                if (t == null) continue;
                float pitch = forward >= 0f ? b.speedingUp * forward : b.slowingDown * -forward;
                float roll = b.sideways * side;
                t.rotation = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(-roll, ahead) * t.rotation;
            }
        }
    }

    /// <summary>Sounds at every footstep, picked by what it stands on.</summary>
    [Serializable]
    [StrandSection(Icon = "audio-lines", Title = "Footsteps")]
    public sealed class CharacterFootsteps
    {
        [Serializable]
        public sealed class Surface
        {
            [Tooltip("Ground objects with this tag use these sounds.")]
            public string tag = "Untagged";
            public AudioClip[] clips = new AudioClip[0];
        }

        public bool enabled = true;

        [Tooltip("Played when no surface matches. Steps happen every Step Length meters (Motion > Body).")]
        public AudioClip[] clips = new AudioClip[0];

        [Tooltip("Played while running. Empty: the clips above.")]
        public AudioClip[] runClips = new AudioClip[0];

        [Tooltip("Played while crouched or crawling. Empty: the clips above.")]
        public AudioClip[] crouchClips = new AudioClip[0];

        [Tooltip("Sounds for tagged ground (wood, metal, grass…).")]
        public List<Surface> surfaces = new List<Surface>();

        [Range(0f, 1f)] public float volume = 0.5f;

        [Tooltip("Each step picks a pitch between these, so steps do not sound the same.")]
        public Vector2 pitch = new Vector2(0.9f, 1.1f);

        [Tooltip("Running steps are louder by this much.")]
        [Range(1f, 2f)] public float runBoost = 1.3f;

        [Tooltip("How much of it is 3D: 1 is heard from where the character is (louder nearby, to its side of the view), 0 the same everywhere.")]
        [Range(0f, 1f)] public float spatialBlend = 1f;

        [Tooltip("Meters from the listener (the camera), for 3D steps: at full volume within the first, fading evenly to silence at the second.")]
        public Vector2 range = new Vector2(5f, 30f);

        AudioSource? source;
        int lastClip = -1;

        internal void Play(StrandCharacter character, CharacterState state, CharacterEvent e)
        {
            if (!enabled || e.Kind != CharacterEventKind.Step) return;
            var list = ClipsFor(character, state);
            if (list == null || list.Length == 0) return;
            int i = UnityEngine.Random.Range(0, list.Length);
            if (list.Length > 1 && i == lastClip) i = (i + 1) % list.Length;
            lastClip = i;
            var clip = list[i];
            if (clip == null) return;
            if (source == null)
            {
                var holder = new GameObject("Footsteps") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
                holder.transform.SetParent(character.transform, false);
                source = holder.AddComponent<AudioSource>();
                source.playOnAwake = false;
            }
            source.spatialBlend = spatialBlend;
            // Even falloff: Unity's default one never reaches silence, and is already faint at a third person camera's distance.
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Min(range.x, range.y);
            source.maxDistance = Mathf.Max(range.x, range.y);
            source.dopplerLevel = 0f;
            source.pitch = UnityEngine.Random.Range(Mathf.Min(pitch.x, pitch.y), Mathf.Max(pitch.x, pitch.y));
            source.PlayOneShot(clip, volume * (state.Sprinting ? runBoost : 1f));
        }

        AudioClip[]? ClipsFor(StrandCharacter character, CharacterState state)
        {
            if (surfaces.Count > 0 && Ground.Below(character.transform, character.transform.position + Vector3.up * 0.3f, 1f, ~0, out var hit))
                foreach (var s in surfaces)
                    if (s.clips.Length > 0 && hit.collider.CompareTag(s.tag)) return s.clips;
            if ((state.Crouching || state.Prone) && crouchClips.Length > 0) return crouchClips;
            if (state.Sprinting && runClips.Length > 0) return runClips;
            return clips;
        }

        internal void Release()
        {
            if (source != null) UnityEngine.Object.Destroy(source.gameObject);
            source = null;
        }
    }

    /// <summary>
    /// The ragdoll: rigidbodies and colliders on the model's bones that take over when Start ragdoll runs.
    /// Build one with the button below (humanoid models) or Unity's Ragdoll Wizard.
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "bone", Title = "Ragdoll")]
    public sealed class CharacterRagdoll
    {
        public bool enabled = true;

        [Tooltip("Keep the speed it had when it goes limp.")]
        public bool keepVelocity = true;

        [Tooltip("What it stands up on when it recovers.")]
        public LayerMask ground = ~0;

        readonly List<Rigidbody> parts = new List<Rigidbody>();
        readonly List<Collider> colliders = new List<Collider>();
        readonly Dictionary<Rigidbody, RigidbodyInterpolation> smoothing = new Dictionary<Rigidbody, RigidbodyInterpolation>();
        bool found;

        /// <summary>The ragdoll's bodies (every Rigidbody below the character, not on it).</summary>
        public IReadOnlyList<Rigidbody> Parts => parts;

        internal void Prepare(StrandCharacter character)
        {
            parts.Clear();
            colliders.Clear();
            foreach (var rb in character.GetComponentsInChildren<Rigidbody>(true))
                if (rb.gameObject != character.gameObject)
                {
                    parts.Add(rb);
                    smoothing.TryAdd(rb, rb.interpolation);
                }
            foreach (var col in character.GetComponentsInChildren<Collider>(true))
                if (col.gameObject != character.gameObject && col.attachedRigidbody != null && parts.Contains(col.attachedRigidbody)) colliders.Add(col);
            found = true;
            // The bones follow the animation until the ragdoll starts; the body's own collider ignores them.
            var own = character.GetComponents<Collider>();
            foreach (var rb in parts) Loosen(rb, false);
            foreach (var col in colliders)
                foreach (var o in own)
                    if (o != null) Physics.IgnoreCollision(o, col, true);
        }

        /// <summary>To physics, or back to the animation: an animated bone that is also smoothed between physics steps reads, until the next animation, far from where it is seen.</summary>
        void Loosen(Rigidbody rb, bool on)
        {
            rb.interpolation = on && smoothing.TryGetValue(rb, out var own) ? own : RigidbodyInterpolation.None;
            rb.isKinematic = !on;
        }

        public bool Has(StrandCharacter character)
        {
            if (Custom(character) is IStrandRagdollBody body) return body.HasBody;
            if (!found) Prepare(character);
            return enabled && parts.Count > 0;
        }

        internal bool Set(StrandCharacter character, bool on, Vector3 velocity)
        {
            if (Custom(character) is IStrandRagdollBody body) return body.HasBody && body.SetLimp(on, velocity);
            if (!Has(character)) return false;
            var animator = character.Animation.FindAnimator(character);
            if (on)
            {
                character.Driver.SetActive(character, false);
                if (animator != null) animator.enabled = false;
                foreach (var rb in parts)
                {
                    Loosen(rb, true);
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = keepVelocity ? velocity : Vector3.zero;
#else
                    rb.velocity = keepVelocity ? velocity : Vector3.zero;
#endif
                }
                return true;
            }

            // Stand up where the body lies, facing the way the hips point.
            var hips = Hips(character, animator);
            var at = hips != null ? hips.position : character.transform.position;
            if (Ground.Below(character.transform, at + Vector3.up * 0.5f, 5f, ground, out var hit))
                at = hit.point;
            var facing = hips != null ? Vector3.ProjectOnPlane(hips.forward, Vector3.up) : character.transform.forward;
            if (facing.sqrMagnitude < 1e-4f) facing = character.transform.forward;
            foreach (var rb in parts) Loosen(rb, false);
            character.Driver.SetActive(character, true);
            character.Driver.Teleport(character, at, Quaternion.LookRotation(facing.normalized, Vector3.up));
            if (animator != null) animator.enabled = true;
            return true;
        }

        /// <summary>Another component that runs the ragdoll instead of this section (the Ragdoll module's Strand Ragdoll).</summary>
        static IStrandRagdollBody? Custom(StrandCharacter character) =>
            character.TryGetComponent<IStrandRagdollBody>(out var body) && body is Behaviour b && b.isActiveAndEnabled ? body : null;

        Transform? Hips(StrandCharacter character, Animator? animator)
        {
            if (animator != null && animator.isHuman)
            {
                var bone = animator.GetBoneTransform(HumanBodyBones.Hips);
                if (bone != null) return bone;
            }
            return parts.Count > 0 ? parts[0].transform : null;
        }
    }

    /// <summary>
    /// A component next to a Strand Character that runs its ragdoll in place of the Ragdoll section (the Ragdoll
    /// module's Strand Ragdoll): Start ragdoll and Recover from ragdoll go to it.
    /// </summary>
    public interface IStrandRagdollBody
    {
        /// <summary>It has bodies to go limp with.</summary>
        bool HasBody { get; }

        /// <summary>Goes limp, keeping <paramref name="velocity"/>, or stands up where the body lies.</summary>
        bool SetLimp(bool on, Vector3 velocity);
    }

    /// <summary>The ground under a point, looking past the character's own colliders (its ragdoll's limbs).</summary>
    static class Ground
    {
        static readonly RaycastHit[] hits = new RaycastHit[16];

        public static bool Below(Transform self, Vector3 from, float distance, int mask, out RaycastHit hit)
        {
            hit = default;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, distance, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (hits[i].distance < best && !hits[i].transform.IsChildOf(self)) { best = hits[i].distance; hit = hits[i]; }
            return best < float.MaxValue;
        }
    }
}
