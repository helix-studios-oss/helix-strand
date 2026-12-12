#nullable disable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Interaction
{
    /// <summary>
    /// Inverse kinematics applied after the animation (and after anything else that bends the bones in LateUpdate):
    /// two-bone solves for the arms and legs towards goals, the hips moved towards a body goal, the chest and head turned
    /// to look, and small per-bone offsets (a flinch). Works whatever drives the pose (an Animator Controller, motion
    /// matching, a playable graph), on any humanoid rig.
    /// <para>
    /// Hand and foot poses use one convention for every rig: the goal's forward is where the fingers (toes) point and
    /// its up is the back of the hand (top of the foot). The rig's own bone axes are measured once at start.
    /// </para>
    /// <para>
    /// With the Animator on the physics step, frames without a step keep last frame's bones (already bent): the pose
    /// of the last fresh frame is put back first, so the IK never adds up.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class StrandLimbIK : MonoBehaviour
    {
        private struct Chain
        {
            public Transform Upper;
            public Transform Lower;
            public Transform End;
            public Quaternion Frame; // the end bone's pose convention, in its own local space
            public bool Valid;
        }

        private struct Goal
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float PositionWeight;
            public float RotationWeight;
            public Vector3 Hint;
            public bool HasHint;
        }

        [SerializeField] private Animator _animator;
        [Tooltip("The character's root, for the rig's forward and up (empty = the animator's parent).")]
        [SerializeField] private Transform _root;
        [Header("Look")]
        [SerializeField, Range(0f, 1f)] private float _spineShare = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _headShare = 0.75f;
        [SerializeField, Range(0f, 120f)] private float _maxLookAngle = 75f;
        [Header("Lean")]
        [Tooltip("The torso leans towards what a hand cannot reach with the arm alone, up to this angle (0 = never).")]
        [SerializeField, Range(0f, 70f)] private float _maxLean = 42f;
        [Tooltip("Share of the arm's length used before the torso starts to lean (a fully stretched arm looks stiff).")]
        [SerializeField, Range(0.5f, 1f)] private float _armComfort = 0.94f;

        private readonly Chain[] _chains = new Chain[Effectors.Count];
        private readonly Goal[] _goals = new Goal[Effectors.Count];
        private readonly Vector3[] _animatedPosition = new Vector3[Effectors.Count];
        private readonly Quaternion[] _animatedRotation = new Quaternion[Effectors.Count];
        private readonly List<Transform> _bones = new List<Transform>();
        private readonly List<Quaternion> _cache = new List<Quaternion>();
        private readonly List<KeyValuePair<Transform, Quaternion>> _offsets = new List<KeyValuePair<Transform, Quaternion>>();
        private Transform _hips;
        private Vector3 _hipsLocal;
        private Transform _spine;
        private Transform _leanBone;
        private Transform _head;
        private readonly float[] _error = new float[Effectors.Count];
        private readonly Vector3[] _solvedPosition = new Vector3[Effectors.Count];
        private readonly Quaternion[] _solvedRotation = new Quaternion[Effectors.Count];
        private bool _hasSolved;
        private Vector3 _headForward; // the head's facing, in its local space
        private Vector3 _spineForward;
        private Vector3 _lookPoint;
        private float _lookWeight;
        private bool _stepped;
        private bool _hasCache;
        private int _capturedFrame = -1;

        public Animator Animator => _animator;
        public bool Ready { get; private set; }

        /// <summary>No IK at all (a ragdoll has the bones).</summary>
        public bool Paused { get; set; }

        public Transform Root => _root != null ? _root : transform.parent != null ? transform.parent : transform;
        public Transform Hips => _hips;
        public Transform Head => _head;

        public Transform Bone(Effector effector) => _chains[(int)effector].End;

        /// <summary>The limb's pose convention in its end bone's own space (bone rotation * this = forward along the fingers, up out of the back of the hand).</summary>
        public Quaternion Frame(Effector effector) => _chains[(int)effector].Frame;

        /// <summary>The upper bone of a limb (shoulder side of the arm, hip side of the leg).</summary>
        public Transform UpperBone(Effector effector) => _chains[(int)effector].Upper;

        /// <summary>Length of a limb from its upper joint to its end (shoulder to wrist, hip to ankle); 0 for the body.</summary>
        public float LimbLength(Effector effector)
        {
            Chain chain = _chains[(int)effector];
            if (!chain.Valid || chain.Upper == null || chain.Lower == null) return 0f;
            return Vector3.Distance(chain.Upper.position, chain.Lower.position) + Vector3.Distance(chain.Lower.position, chain.End.position);
        }

        /// <summary>How far the torso's lean can carry a shoulder (metres), for planning a reach.</summary>
        public float LeanReach
        {
            get
            {
                Transform shoulder = _chains[(int)Effector.RightHand].Upper;
                if (_leanBone == null || shoulder == null || _maxLean <= 0f) return 0f;
                return 2f * Vector3.Distance(_leanBone.position, shoulder.position) * Mathf.Sin(_maxLean * 0.5f * Mathf.Deg2Rad);
            }
        }

        /// <summary>
        /// How far the limb's end was from its goal after the last solve (metres); 0 when it had no full goal. A way to
        /// check that hands really get to what they reach for.
        /// </summary>
        public float LastError(Effector effector) => _error[(int)effector];

        /// <summary>
        /// Where the limb's end bone really was once the last frame's IK was done. During a frame's scripts the bones
        /// hold the animated pose (the IK comes last): what a hand holds is where this says, not where the bone is now.
        /// </summary>
        public bool TryGetSolved(Effector effector, out Vector3 position, out Quaternion rotation)
        {
            position = _solvedPosition[(int)effector];
            rotation = _solvedRotation[(int)effector];
            return _hasSolved && _chains[(int)effector].Valid;
        }

        public void SetGoal(Effector effector, Vector3 position, Quaternion rotation, float positionWeight, float rotationWeight)
        {
            ref Goal goal = ref _goals[(int)effector];
            goal.Position = position;
            goal.Rotation = rotation;
            goal.PositionWeight = Mathf.Clamp01(positionWeight);
            goal.RotationWeight = Mathf.Clamp01(rotationWeight);
            goal.HasHint = false;
        }

        /// <summary>Where the elbow or knee points this frame (after <see cref="SetGoal"/>).</summary>
        public void SetHint(Effector effector, Vector3 hint)
        {
            _goals[(int)effector].Hint = hint;
            _goals[(int)effector].HasHint = true;
        }

        public void SetLook(Vector3 point, float weight)
        {
            _lookPoint = point;
            _lookWeight = Mathf.Clamp01(weight);
        }

        /// <summary>Turns a bone this frame by a world rotation (applied before the limbs are solved).</summary>
        public void AddOffset(Transform bone, Quaternion worldRotation)
        {
            if (bone != null) _offsets.Add(new KeyValuePair<Transform, Quaternion>(bone, worldRotation));
        }

        /// <summary>The limb's place in the animated pose this frame (before any IK).</summary>
        public Vector3 AnimatedPosition(Effector effector)
        {
            Capture();
            return _animatedPosition[(int)effector];
        }

        /// <summary>The limb's pose in the animated pose this frame, in the goal convention.</summary>
        public Quaternion AnimatedRotation(Effector effector)
        {
            Capture();
            return _animatedRotation[(int)effector];
        }

        /// <summary>
        /// Makes the bones hold this frame's animated pose (putting back the last fresh one on frames the Animator did
        /// not run) and records the limbs' animated places. Runs once a frame; anyone may call it first.
        /// </summary>
        public void Capture()
        {
            if (_capturedFrame == Time.frameCount || !Ready || Paused) return;
            _capturedFrame = Time.frameCount;

            #if UNITY_2023_1_OR_NEWER
            bool fixedStep = _animator != null && _animator.updateMode == AnimatorUpdateMode.Fixed;
#else
            bool fixedStep = _animator != null && _animator.updateMode == AnimatorUpdateMode.AnimatePhysics;
#endif
            bool fresh = !fixedStep || _stepped || !_hasCache;
            _stepped = false;
            if (fresh)
            {
                for (int i = 0; i < _bones.Count; i++) _cache[i] = _bones[i] != null ? _bones[i].localRotation : Quaternion.identity;
                if (_hips != null) _hipsLocal = _hips.localPosition;
                _hasCache = true;
            }
            else
            {
                for (int i = 0; i < _bones.Count; i++)
                    if (_bones[i] != null)
                        _bones[i].localRotation = _cache[i];
                if (_hips != null) _hips.localPosition = _hipsLocal;
            }

            for (int e = 0; e < Effectors.Count; e++)
            {
                Chain chain = _chains[e];
                if (!chain.Valid) continue;
                _animatedPosition[e] = chain.End.position;
                _animatedRotation[e] = chain.End.rotation * chain.Frame;
            }
        }

        private void Awake()
        {
            if (_animator == null) _animator = GetComponent<Animator>();
            Calibrate();
        }

        /// <summary>Measures the rig (call again after changing the avatar).</summary>
        public void Calibrate()
        {
            Ready = false;
            _bones.Clear();
            _cache.Clear();
            _hasCache = false;
            if (_animator == null || !_animator.isHuman) return;

            Transform root = Root;
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _spine = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (_spine == null) _spine = _animator.GetBoneTransform(HumanBodyBones.Chest);
            if (_spine == null) _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _leanBone = _animator.GetBoneTransform(HumanBodyBones.Spine);
            if (_leanBone == null) _leanBone = _spine;
            if (_head != null) _headForward = Quaternion.Inverse(_head.rotation) * root.forward;
            if (_spine != null) _spineForward = Quaternion.Inverse(_spine.rotation) * root.forward;

            _chains[(int)Effector.LeftHand] = Arm(true, root);
            _chains[(int)Effector.RightHand] = Arm(false, root);
            _chains[(int)Effector.LeftFoot] = Leg(true, root);
            _chains[(int)Effector.RightFoot] = Leg(false, root);
            _chains[(int)Effector.Body] = new Chain
            {
                End = _hips,
                Frame = _hips != null ? Quaternion.Inverse(_hips.rotation) * Quaternion.LookRotation(root.forward, root.up) : Quaternion.identity,
                Valid = _hips != null,
            };

            // Every human bone is cached: a frame the Animator skipped gets the whole last pose back.
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform bone = _animator.GetBoneTransform((HumanBodyBones)i);
                if (bone == null) continue;
                _bones.Add(bone);
                _cache.Add(bone.localRotation);
            }

            Ready = _hips != null;
        }

        private Chain Arm(bool left, Transform root)
        {
            Transform upper = _animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = _animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var chain = new Chain { Upper = upper, Lower = lower, End = hand, Valid = upper != null && lower != null && hand != null };
            if (!chain.Valid) return chain;

            Transform middle = _animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform index = _animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Transform little = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (little == null) little = _animator.GetBoneTransform(left ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal);

            Vector3 fingers = middle != null ? middle.position - hand.position : hand.position - lower.position;
            Vector3 side = index != null && little != null ? index.position - little.position : root.forward;
            if (fingers.sqrMagnitude < 1e-8f) fingers = left ? -root.right : root.right;
            fingers.Normalize();
            Vector3 back = Vector3.Cross(fingers, side.normalized) * (left ? 1f : -1f);
            if (back.sqrMagnitude < 1e-6f) back = root.up;
            chain.Frame = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(fingers, back.normalized);
            return chain;
        }

        private Chain Leg(bool left, Transform root)
        {
            Transform upper = _animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform lower = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = _animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            var chain = new Chain { Upper = upper, Lower = lower, End = foot, Valid = upper != null && lower != null && foot != null };
            if (!chain.Valid) return chain;

            Transform toes = _animator.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            Vector3 forward = toes != null ? Vector3.ProjectOnPlane(toes.position - foot.position, root.up) : root.forward;
            if (forward.sqrMagnitude < 1e-6f) forward = root.forward;
            chain.Frame = Quaternion.Inverse(foot.rotation) * Quaternion.LookRotation(forward.normalized, root.up);
            return chain;
        }

        private void FixedUpdate()
        {
            _stepped = true;
        }

        private void LateUpdate()
        {
            if (!Ready) return;
            if (Paused)
            {
                Clear();
                _hasSolved = false;
                _capturedFrame = -1;
                _hasCache = false; // the bones are someone else's now: nothing old is put back afterwards
                return;
            }

            Capture();

            // Flinches first (they are part of the pose the limbs then correct).
            for (int i = 0; i < _offsets.Count; i++) _offsets[i].Key.rotation = _offsets[i].Value * _offsets[i].Key.rotation;

            Goal body = _goals[(int)Effector.Body];
            if (body.PositionWeight > 0f && _hips != null)
                _hips.position = Vector3.Lerp(_hips.position, body.Position, body.PositionWeight);
            if (body.RotationWeight > 0f && _hips != null)
            {
                Quaternion want = body.Rotation * Quaternion.Inverse(_chains[(int)Effector.Body].Frame);
                _hips.rotation = Quaternion.Slerp(_hips.rotation, want, body.RotationWeight);
            }

            Lean();
            Look();

            for (int e = 1; e < Effectors.Count; e++) SolveLimb((Effector)e);
            for (int e = 1; e < Effectors.Count; e++)
            {
                if (!_chains[e].Valid) continue;
                _solvedPosition[e] = _chains[e].End.position;
                _solvedRotation[e] = _chains[e].End.rotation;
            }

            _hasSolved = true;
            Clear();
        }

        private void Clear()
        {
            for (int i = 0; i < _goals.Length; i++)
            {
                _goals[i].PositionWeight = 0f;
                _goals[i].RotationWeight = 0f;
                _goals[i].HasHint = false;
            }

            _offsets.Clear();
            _lookWeight = 0f;
        }

        // What an arm cannot reach, the torso gives: it leans (from the lowest spine bone) so the shoulders get closer.
        private void Lean()
        {
            if (_leanBone == null || _maxLean <= 0f) return;
            Vector3 shift = Vector3.zero;
            Vector3 shoulders = Vector3.zero;
            int reaching = 0, arms = 0;
            for (int e = (int)Effector.LeftHand; e <= (int)Effector.RightHand; e++)
            {
                Chain chain = _chains[e];
                if (!chain.Valid) continue;
                shoulders += chain.Upper.position;
                arms++;
                Goal goal = _goals[e];
                if (goal.PositionWeight <= 0f) continue;
                Vector3 to = goal.Position - chain.Upper.position;
                float distance = to.magnitude;
                float arm = (Vector3.Distance(chain.Upper.position, chain.Lower.position) + Vector3.Distance(chain.Lower.position, chain.End.position)) * _armComfort;
                if (distance <= arm || distance < 1e-4f) continue;
                shift += to / distance * ((distance - arm) * goal.PositionWeight);
                reaching++;
            }

            if (reaching == 0 || arms == 0) return;
            shift /= reaching;
            Vector3 pivot = _leanBone.position;
            Vector3 from = shoulders / arms - pivot;
            if (from.sqrMagnitude < 1e-6f) return;
            Quaternion.FromToRotation(from, from + shift).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            angle = Mathf.Clamp(angle, -_maxLean, _maxLean);
            if (Mathf.Abs(angle) < 0.01f || axis.sqrMagnitude < 1e-6f) return;
            _leanBone.rotation = Quaternion.AngleAxis(angle, axis) * _leanBone.rotation;
        }

        private void Look()
        {
            if (_lookWeight <= 0f) return;
            if (_spine != null) Turn(_spine, _spineForward, _lookWeight * _spineShare);
            if (_head != null) Turn(_head, _headForward, _lookWeight * _headShare);
        }

        private void Turn(Transform bone, Vector3 localForward, float weight)
        {
            Vector3 facing = bone.rotation * localForward;
            Vector3 to = _lookPoint - bone.position;
            if (to.sqrMagnitude < 1e-4f || facing.sqrMagnitude < 1e-6f) return;
            Quaternion delta = Quaternion.FromToRotation(facing, to);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            angle = Mathf.Clamp(angle, -_maxLookAngle, _maxLookAngle) * weight;
            if (Mathf.Abs(angle) < 0.01f || axis.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }

        private void SolveLimb(Effector effector)
        {
            Goal goal = _goals[(int)effector];
            Chain chain = _chains[(int)effector];
            _error[(int)effector] = 0f;
            if (!chain.Valid || (goal.PositionWeight <= 0f && goal.RotationWeight <= 0f)) return;

            if (goal.PositionWeight > 0f)
            {
                Vector3 hint = goal.HasHint ? goal.Hint : DefaultHint(chain, Effectors.IsFoot(effector));
                SolveTwoBone(chain.Upper, chain.Lower, chain.End, goal.Position, hint, goal.PositionWeight);
                if (goal.PositionWeight >= 0.999f) _error[(int)effector] = Vector3.Distance(chain.End.position, goal.Position);
            }

            if (goal.RotationWeight > 0f)
            {
                Quaternion want = goal.Rotation * Quaternion.Inverse(chain.Frame);
                chain.End.rotation = Quaternion.Slerp(chain.End.rotation, want, goal.RotationWeight);
            }
        }

        // Keeps the bend of the animated pose (the elbow out and back, the knee forward).
        private Vector3 DefaultHint(Chain chain, bool leg)
        {
            Vector3 a = chain.Upper.position, b = chain.Lower.position, c = chain.End.position;
            Vector3 bend = b - (a + c) * 0.5f;
            if (bend.sqrMagnitude < 1e-5f)
            {
                Transform root = Root;
                bend = leg ? root.forward : -root.forward - root.up * 0.5f;
            }

            return b + bend.normalized * 0.5f;
        }

        /// <summary>Bends a three-bone limb so its end reaches <paramref name="target"/> (weighted), the middle joint towards <paramref name="hint"/>.</summary>
        public static void SolveTwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 hint, float weight)
        {
            if (weight <= 0f) return;
            Vector3 a = upper.position, b = lower.position, c = end.position;
            target = Vector3.Lerp(c, target, weight);
            float la = Vector3.Distance(a, b), lb = Vector3.Distance(b, c);
            if (la < 1e-4f || lb < 1e-4f) return;

            Vector3 at = target - a;
            float d = at.magnitude;
            if (d < 1e-4f) return;
            Vector3 dir = at / d;
            d = Mathf.Clamp(d, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);

            Vector3 toHint = hint - a;
            Vector3 bend = toHint - dir * Vector3.Dot(toHint, dir);
            if (bend.sqrMagnitude < 1e-6f)
            {
                Vector3 toB = b - a;
                bend = toB - dir * Vector3.Dot(toB, dir);
                if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.up);
            }

            bend.Normalize();
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 wantB = a + dir * (cosA * la) + bend * (sinA * la);

            upper.rotation = Quaternion.FromToRotation(b - a, wantB - a) * upper.rotation;
            Vector3 nowB = lower.position, nowC = end.position;
            lower.rotation = Quaternion.FromToRotation(nowC - nowB, a + dir * d - nowB) * lower.rotation;
        }
    }
}
