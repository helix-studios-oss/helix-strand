#nullable enable
using System.Collections;
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Ragdoll
{
    /// <summary>
    /// The ragdoll of a Strand Character with a humanoid model: eleven bodies built at start (or the ones already on
    /// its bones). A medium hit swings one limb while the rest stays animated; a strong hit, a fall or a death drops
    /// the whole body, which keeps the speed it had, and the character follows it. Getting up stands the character
    /// where the body lies, plays the get-up from its back or its belly and blends from the fallen pose into it.
    /// When each thing happens is decided by the Ragdoll module (Ragdoll hit, Fall limp, Get up, Go limp).
    /// </summary>
    [AddComponentMenu("Strand/Ragdoll")]
    [Icon("Packages/com.helixstudios.strand.ragdoll/Editor/StrandIcons/strand-ragdoll.png")]
    [RequireComponent(typeof(StrandCharacter))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-60)]
    public sealed class StrandRagdoll : MonoBehaviour, IStrandRagdollBody
    {
        [SerializeField] RagdollBodySection body = new RagdollBodySection();
        [SerializeField] RagdollReactions reactions = new RagdollReactions();
        [SerializeField] RagdollGround ground = new RagdollGround();
        [SerializeField] RagdollGetUp getUp = new RagdollGetUp();

        public RagdollBodySection Body => body;
        public RagdollReactions Reactions => reactions;
        public RagdollGround Ground => ground;
        public RagdollGetUp GetUp => getUp;

        static readonly HumanBodyBones[] Parts =
        {
            HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };

        static readonly int[] Parent = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };

        static readonly HumanBodyBones[] Child =
        {
            HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.LastBone,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };

        static readonly float[] Radius = { 0.13f, 0.15f, 0.11f, 0.055f, 0.045f, 0.055f, 0.045f, 0.08f, 0.06f, 0.08f, 0.06f };
        static readonly float[] Mass = { 15f, 22f, 5f, 2.5f, 2f, 2.5f, 2f, 9f, 5f, 9f, 5f };

        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<HumanBodyBones> bodyBone = new List<HumanBodyBones>();
        readonly Dictionary<HumanBodyBones, int> bodyOf = new Dictionary<HumanBodyBones, int>();
        readonly List<Transform> skeleton = new List<Transform>();
        readonly List<Vector3> restPos = new List<Vector3>();
        readonly List<Quaternion> restRot = new List<Quaternion>();
        readonly List<bool> mapped = new List<bool>();
        readonly List<Transform> human = new List<Transform>();
        readonly List<Quaternion> snapRot = new List<Quaternion>();
        readonly List<int> simulated = new List<int>();
        readonly List<int> limbBlend = new List<int>();
        readonly Dictionary<int, Quaternion> snapLocal = new Dictionary<int, Quaternion>();

        StrandCharacter? character;
        Animator? animator;
        Transform? hips;
        Transform? model;
        Vector3 modelPos;
        Quaternion modelRot;
        Vector3 chestFront = Vector3.forward;
        Vector3 snapHips;
        Vector3[] trackPos = new Vector3[0];
        Vector3[] trackVel = new Vector3[0];
        Vector3[] savedPos = new Vector3[0];
        Quaternion[] savedRot = new Quaternion[0];
        bool capture, limp, detached;
        float blend = -1f, limbTime = -1f;

        public StrandCharacter Character => character != null ? character : character = GetComponent<StrandCharacter>();

        /// <summary>The settings the module uses, from the Inspector.</summary>
        public RagdollSettings Settings => new RagdollSettings
        {
            FullImpulse = reactions.fullImpulse,
            PartialImpulse = reactions.partialImpulse,
            PartialSeconds = reactions.swingSeconds,
            PartialRecoverSeconds = reactions.swingBlend,
            LandingSpeed = reactions.landingSpeed,
            AutoGetUp = ground.autoGetUp,
            SettleSpeed = ground.settleSpeed,
            SettleSeconds = ground.settleSeconds,
            MinFallSeconds = ground.minSeconds,
            MaxFallSeconds = ground.maxSeconds,
            RecoverSeconds = getUp.blend,
            GetUpSeconds = getUp.holdSeconds,
        };

        /// <summary>The module's view of this ragdoll (mode, get-up), or null before Strand starts.</summary>
        public RagdollBody? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null ? RagdollService.Of(host).Get(gameObject) : null;
            }
        }

        public RagdollMode Mode => State?.Mode ?? RagdollMode.Off;
        public int BodyCount => bodies.Count;
        public bool HasBody => isActiveAndEnabled && bodies.Count > 0;
        /// <summary>The body lies (or lay) face up.</summary>
        public bool FaceUp { get; private set; } = true;
        public Vector3 CenterOfMass { get; private set; }
        public Vector3 CenterVelocity { get; private set; }

        public Animator? FindAnimator()
        {
            if (body.animator != null) return body.animator;
            var a = Character.Animation.FindAnimator(Character);
            return a != null ? a : GetComponentInChildren<Animator>();
        }

        void Awake()
        {
            animator = FindAnimator();
            Build();
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnEnable() => StartCoroutine(AfterPhysics());

        // ---- building

        void Build()
        {
            if (animator == null || !animator.isHuman) return;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;
            model = animator.transform != transform ? animator.transform : null;
            if (model != null)
            {
                modelPos = model.localPosition;
                modelRot = model.localRotation;
            }

            foreach (var t in hips.GetComponentsInChildren<Transform>(true))
            {
                skeleton.Add(t);
                restPos.Add(t.localPosition);
                restRot.Add(t.localRotation);
            }
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
            {
                var t = animator.GetBoneTransform(b);
                if (t != null && !human.Contains(t)) human.Add(t);
            }
            foreach (var t in skeleton) mapped.Add(human.Contains(t));
            for (int i = 0; i < human.Count; i++) snapRot.Add(Quaternion.identity);

            var chest = Bone(HumanBodyBones.Chest);
            if (chest != null) chestFront = Quaternion.Inverse(chest.rotation) * (model != null ? model.forward : transform.forward);

            var own = GetComponents<Collider>();
            bool build = body.source == RagdollBodySection.Source.BuildAtStart;
            for (int i = 0; i < Parts.Length; i++)
            {
                var t = Bone(Parts[i]);
                if (t == null || bodyOf.ContainsKey(Parts[i])) continue;
                var rb = t.GetComponent<Rigidbody>();
                // A ragdoll the prefab already has may hold the chest by the spine (Build Ragdoll does): left out, it would hang the whole body.
                if (rb == null && Parts[i] == HumanBodyBones.Chest && Bone(HumanBodyBones.Spine) is { } spine && spine != null) rb = spine.GetComponent<Rigidbody>();
                if (rb == null)
                {
                    if (!build) continue;
                    rb = MakeBody(t, i);
                }
                var col = rb.GetComponent<Collider>();
                if (col == null) continue;
                bodies.Add(rb);
                Loosen(bodies.Count - 1, false);
                rb.detectCollisions = false;
                col.enabled = false;
                foreach (var mine in own)
                    if (mine != null) Physics.IgnoreCollision(col, mine, true);
                bodyOf[Parts[i]] = bodies.Count - 1;
                colliders.Add(col);
                bodyBone.Add(Parts[i]);
            }
            if (build)
                for (int i = 0; i < Parts.Length; i++)
                {
                    if (Parent[i] < 0 || !bodyOf.TryGetValue(Parts[i], out int b) || !bodyOf.TryGetValue(Parts[Parent[i]], out int p)) continue;
                    if (bodies[b].GetComponent<Joint>() != null) continue;
                    var joint = bodies[b].gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody = bodies[p];
                    joint.enableProjection = true;
                    joint.enablePreprocessing = false;
                    var part = Parts[i];
                    bool hinge = part == HumanBodyBones.LeftLowerArm || part == HumanBodyBones.RightLowerArm || part == HumanBodyBones.LeftLowerLeg || part == HumanBodyBones.RightLowerLeg;
                    float swing = hinge ? 55f : part == HumanBodyBones.Head ? 35f : part == HumanBodyBones.Chest ? 25f : 60f;
                    joint.swing1Limit = new SoftJointLimit { limit = swing };
                    joint.swing2Limit = new SoftJointLimit { limit = hinge ? 12f : swing };
                    joint.lowTwistLimit = new SoftJointLimit { limit = hinge ? -10f : -30f };
                    joint.highTwistLimit = new SoftJointLimit { limit = hinge ? 10f : 30f };
                }

            int n = bodies.Count;
            trackPos = new Vector3[n];
            trackVel = new Vector3[n];
            savedPos = new Vector3[n];
            savedRot = new Quaternion[n];
            for (int i = 0; i < n; i++) trackPos[i] = bodies[i].transform.position;
        }

        Rigidbody MakeBody(Transform t, int i)
        {
            var rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = Mass[i] * body.mass / 78f;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.08f;
            rb.angularDamping = 0.6f;
#else
            rb.drag = 0.08f;
            rb.angularDrag = 0.6f;
#endif
            rb.maxDepenetrationVelocity = 3f;
            rb.solverIterations = 14;
            float scale = Mathf.Max(1e-4f, t.lossyScale.x);
            var end = Child[i] != HumanBodyBones.LastBone ? Bone(Child[i]) : null;
            if (Parts[i] == HumanBodyBones.Chest && end == null) end = Bone(HumanBodyBones.Head);
            if (end != null)
            {
                var local = t.InverseTransformPoint(end.position);
                int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y)
                    ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2)
                    : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                var capsule = t.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = axis;
                capsule.center = local * 0.5f;
                capsule.radius = Radius[i] / scale;
                capsule.height = local.magnitude + capsule.radius * 1.2f;
            }
            else
            {
                var sphere = t.gameObject.AddComponent<SphereCollider>();
                var neck = Bone(HumanBodyBones.Neck);
                var up = neck != null ? (t.position - neck.position).normalized : Vector3.up;
                sphere.center = t.InverseTransformPoint(t.position + up * 0.09f);
                sphere.radius = Radius[i] / scale;
            }
            return rb;
        }

        /// <summary>To physics, or back to the animation: an animated bone that is also smoothed between physics steps reads, until the next animation, far from where it is seen.</summary>
        void Loosen(int i, bool on)
        {
            bodies[i].interpolation = on ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            bodies[i].isKinematic = !on;
        }

        Transform? Bone(HumanBodyBones bone)
        {
            if (animator == null) return null;
            var t = animator.GetBoneTransform(bone);
            if (t == null && bone == HumanBodyBones.Chest) t = animator.GetBoneTransform(HumanBodyBones.Spine);
            return t;
        }

        // ---- what the module asks (through UnityRagdollWorld and the Strand Character)

        bool IStrandRagdollBody.SetLimp(bool on, Vector3 velocity)
        {
            if (bodies.Count == 0) return false;
            if (on) GoLimp(velocity);
            else StandUp();
            return true;
        }

        void GoLimp(Vector3 velocity)
        {
            EndPartial(false);
            limp = true;
            blend = -1f;
            var c = Character;
            c.Driver.SetActive(c, false);
            if (animator != null) animator.enabled = false;
            if (model != null && body.followBody)
            {
                model.SetParent(null, true);
                detached = true;
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                var rb = bodies[i];
                colliders[i].enabled = true;
                rb.detectCollisions = true;
                Loosen(i, true);
                // Each piece starts with the speed it had in the animation: the body keeps its momentum.
                var v = Vector3.ClampMagnitude(trackVel[i], 12f) * 0.6f + velocity * 0.4f;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = v;
#else
                rb.velocity = v;
#endif
                rb.angularVelocity = Vector3.zero;
            }
        }

        void StandUp()
        {
            if (!limp) return;
            limp = false;
            var c = Character;
            FaceUp = IsFaceUp();
            var at = hips != null ? hips.position : transform.position;
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 3f, body.ground, QueryTriggerInteraction.Ignore)) at = hit.point;
            else at.y = transform.position.y;
            var head = Bone(HumanBodyBones.Head);
            var spine = head != null && hips != null ? head.position - hips.position : Vector3.zero;
            spine.y = 0f;
            // Face up, the get-up from the back ends looking away from the head; face down, towards it.
            var forward = spine.sqrMagnitude > 0.01f ? (FaceUp ? -spine : spine) : transform.forward;

            for (int i = 0; i < human.Count; i++) snapRot[i] = human[i].rotation;
            snapHips = hips != null ? hips.position : at;
            for (int i = 0; i < bodies.Count; i++)
            {
                Loosen(i, false);
                bodies[i].detectCollisions = false;
                colliders[i].enabled = false;
            }
            RestoreSkeleton(false);
            if (detached && model != null)
            {
                model.SetParent(transform, false);
                model.localPosition = modelPos;
                model.localRotation = modelRot;
                detached = false;
            }
            c.Driver.SetActive(c, true);
            c.Driver.Teleport(c, at, Quaternion.LookRotation(forward.normalized, Vector3.up));
            if (animator != null)
            {
                animator.enabled = true;
                string state = FaceUp ? getUp.fromBack : getUp.fromBelly;
                if (!Play(state)) Play(FaceUp ? getUp.fromBelly : getUp.fromBack);
            }
            blend = 0f;
        }

        bool Play(string state)
        {
            if (animator == null || string.IsNullOrEmpty(state)) return false;
            int hash = Animator.StringToHash(state);
            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                if (!animator.HasState(layer, hash)) continue;
                animator.Play(hash, layer, 0f);
                return true;
            }
            return false;
        }

        internal bool IsFaceUp()
        {
            var chest = Bone(HumanBodyBones.Chest);
            return chest == null || (chest.rotation * chestFront).y > 0f;
        }

        internal float BodySpeed()
        {
            if (bodies.Count == 0 || bodies[0].isKinematic) return 0f;
#if UNITY_6000_0_OR_NEWER
            return bodies[0].linearVelocity.magnitude;
#else
            return bodies[0].velocity.magnitude;
#endif
        }

        internal void Push(Vector3 impulse, Vector3 point)
        {
            if (bodies.Count == 0) return;
            var rb = bodies[Nearest(point)];
            if (!rb.isKinematic) rb.AddForceAtPosition(impulse, point, ForceMode.Impulse);
            else
                foreach (int b in simulated) bodies[b].AddForce(impulse / Mathf.Max(1, simulated.Count), ForceMode.Impulse);
        }

        /// <summary>Pushes every body away from a point (an explosion). The body must be limp already (Fall limp).</summary>
        public void Explode(Vector3 center, float impulse, float radius)
        {
            float total = 0f;
            foreach (var rb in bodies) total += rb.mass;
            foreach (var rb in bodies)
                if (!rb.isKinematic) rb.AddExplosionForce(impulse * rb.mass / Mathf.Max(1f, total), center, radius, 0.35f, ForceMode.Impulse);
        }

        internal void Swing(RagdollChain? chain, Vector3 point, Vector3 impulse)
        {
            if (bodies.Count == 0 || limp) return;
            StartChain(chain is RagdollChain c ? BonesOf(c) : Nearest(point, impulse), impulse);
        }

        internal void EndSwing() => EndPartial(true);

        HumanBodyBones[] Nearest(Vector3 point, Vector3 impulse)
        {
            var near = bodyBone[Nearest(point)];
            bool leftSide = Vector3.Dot(point - transform.position, transform.right) < 0f;
            if (near == HumanBodyBones.RightUpperArm || near == HumanBodyBones.RightLowerArm) return BonesOf(RagdollChain.RightArm);
            if (near == HumanBodyBones.LeftUpperArm || near == HumanBodyBones.LeftLowerArm) return BonesOf(RagdollChain.LeftArm);
            if (near == HumanBodyBones.Head || near == HumanBodyBones.Chest) return BonesOf(RagdollChain.UpperBody);
            return BonesOf(leftSide ? RagdollChain.LeftArm : RagdollChain.RightArm);
        }

        static HumanBodyBones[] BonesOf(RagdollChain chain) => chain switch
        {
            RagdollChain.LeftArm => new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm },
            RagdollChain.RightArm => new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm },
            RagdollChain.BothArms => new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm },
            _ => new[] { HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm },
        };

        // These bones go to physics, hanging from the animated rest of the body.
        void StartChain(HumanBodyBones[] chain, Vector3 impulse)
        {
            EndPartial(false);
            limbTime = -1f;
            foreach (var bone in chain)
            {
                if (!bodyOf.TryGetValue(bone, out int b)) continue;
                var rb = bodies[b];
                // The swinging part does not collide: it only swings from its joints.
                colliders[b].enabled = false;
                rb.detectCollisions = false;
                Loosen(b, true);
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = trackVel[b];
#else
                rb.velocity = trackVel[b];
#endif
                rb.angularVelocity = Vector3.zero;
                savedPos[b] = rb.transform.position;
                savedRot[b] = rb.transform.rotation;
                simulated.Add(b);
            }
            foreach (int b in simulated) bodies[b].AddForce(impulse / Mathf.Max(1, simulated.Count), ForceMode.Impulse);
        }

        void EndPartial(bool smooth)
        {
            if (simulated.Count == 0) return;
            limbBlend.Clear();
            snapLocal.Clear();
            if (smooth)
                foreach (int b in simulated)
                {
                    limbBlend.Add(b);
                    snapLocal[b] = bodies[b].transform.localRotation;
                }
            limbTime = smooth ? 0f : -1f;
            foreach (int b in simulated) Loosen(b, false);
            simulated.Clear();
        }

        // The animation rewrites the swinging bones every frame: before each physics step they go back to where physics left them.
        void FixedUpdate()
        {
            if (simulated.Count == 0) return;
            foreach (int b in simulated) bodies[b].transform.SetPositionAndRotation(savedPos[b], savedRot[b]);
            capture = true;
        }

        IEnumerator AfterPhysics()
        {
            var wait = new WaitForFixedUpdate();
            while (true)
            {
                yield return wait;
                if (simulated.Count == 0 || !capture) continue;
                foreach (int b in simulated)
                {
                    savedPos[b] = bodies[b].position;
                    savedRot[b] = bodies[b].rotation;
                }
                capture = false;
            }
        }

        // ---- every frame, after the animation

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (bodies.Count == 0 || dt <= 0f) return;

            if (!limp)
            {
                // Speed of each piece while the animation moves it, to hand it to the body when it falls.
                for (int i = 0; i < bodies.Count; i++)
                {
                    if (simulated.Contains(i)) continue;
                    var p = bodies[i].transform.position;
                    trackVel[i] = Vector3.Lerp(trackVel[i], (p - trackPos[i]) / dt, 0.5f);
                    trackPos[i] = p;
                }
            }

            // Only the rotation of a swinging bone: it does not come off the skeleton.
            foreach (int b in simulated) bodies[b].transform.rotation = savedRot[b];

            if (limbTime >= 0f)
            {
                limbTime += dt;
                float w = Weight(limbTime, reactions.swingBlend);
                foreach (int b in limbBlend)
                    if (snapLocal.TryGetValue(b, out var r)) bodies[b].transform.localRotation = Quaternion.Slerp(bodies[b].transform.localRotation, r, w);
                if (w <= 0f) limbTime = -1f;
            }

            if (blend >= 0f && hips != null)
            {
                blend += dt;
                float w = Weight(blend, getUp.blend);
                hips.position = Vector3.Lerp(hips.position, snapHips, w);
                for (int i = 0; i < human.Count; i++) human[i].rotation = Quaternion.Slerp(human[i].rotation, snapRot[i], w);
                if (w <= 0f) blend = -1f;
            }

            var com = Vector3.zero;
            var velocity = Vector3.zero;
            float mass = 0f;
            for (int i = 0; i < bodies.Count; i++)
            {
                var rb = bodies[i];
                com += rb.worldCenterOfMass * rb.mass;
#if UNITY_6000_0_OR_NEWER
                var v = rb.isKinematic ? trackVel[i] : rb.linearVelocity;
#else
                var v = rb.isKinematic ? trackVel[i] : rb.velocity;
#endif
                velocity += v * rb.mass;
                mass += rb.mass;
            }
            if (mass <= 0f) return;
            CenterOfMass = com / mass;
            CenterVelocity = velocity / mass;

            // The character (and the camera following it) stays with the fallen body.
            if (limp && detached)
            {
                var at = new Vector3(CenterOfMass.x, transform.position.y, CenterOfMass.z);
                if (Physics.Raycast(CenterOfMass + Vector3.up * 0.3f, Vector3.down, out var hit, 3f, body.ground, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
                transform.position = at;
            }
        }

        static float Weight(float time, float length)
        {
            float t = length > 0f ? Mathf.Clamp01(time / length) : 1f;
            return 1f - t * t * (3f - 2f * t);
        }

        void RestoreSkeleton(bool rotations)
        {
            // Physics moved the bones in the world: each goes back to its place under its parent; bones the animation
            // does not drive also get back their rest rotation.
            for (int i = 0; i < skeleton.Count; i++)
            {
                var bone = skeleton[i];
                if (bone == null || bone == hips) continue;
                bone.localPosition = restPos[i];
                if (rotations || !mapped[i]) bone.localRotation = restRot[i];
            }
        }

        /// <summary>Back to the animation at once (a respawn); the module's Reset does this through the Character.</summary>
        public void ResetPose()
        {
            if (bodies.Count == 0) return;
            if (limp) StandUp();
            EndPartial(false);
            blend = -1f;
            limbTime = -1f;
            RestoreSkeleton(true);
        }

        int Nearest(Vector3 point)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < bodies.Count; i++)
            {
                float d = (bodies[i].worldCenterOfMass - point).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }
            return best;
        }

        void OnDestroy()
        {
            // A model let go of the character while limp would stay behind in the scene.
            if (detached && model != null) Destroy(model.gameObject);
        }
    }
}
