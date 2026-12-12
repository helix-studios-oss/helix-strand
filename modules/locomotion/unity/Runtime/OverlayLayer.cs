#nullable disable
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>
    /// Lays the shown overlay over a humanoid that the Animator already animated, the way ALS layers a pose over
    /// the locomotion: after the Animator has written the frame, each part of the body takes its share of the
    /// overlay's clip, the hands go to their targets by IK and the carried object is put in place. It changes
    /// nothing of the Animator. Strand Locomotion drives it every LateUpdate from the module's overlay blend.
    /// </summary>
    internal sealed class OverlayLayer
    {
        private static readonly HumanBodyBones[] SpineBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
        private static readonly HumanBodyBones[] HeadBones = { HumanBodyBones.Neck, HumanBodyBones.Head };
        private static readonly HumanBodyBones[] LegBones =
        {
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
        };

        private readonly Transform _owner;
        private OverlayRig _rig;
        private GameObject _prop;
        private StrandOverlay _propOf;
        private float _aim;

        public OverlayLayer(Transform owner, Animator animator)
        {
            _owner = owner;
            _rig = OverlayRig.Build(animator);
        }

        public bool Ready => _rig != null;
        public float AimAmount => _aim;
        /// <summary>How far up the character aims, in degrees (down is negative). The aimed pose follows it.</summary>
        public float AimPitch { get; set; }

        public void Hide()
        {
            if (_prop != null) _prop.SetActive(false);
        }

        public void Dispose()
        {
            if (_prop != null) Object.Destroy(_prop);
            _prop = null;
            if (_rig != null) _rig.Dispose();
            _rig = null;
        }

        /// <summary>Lays <paramref name="overlay"/> (the shown one) with the blend's amounts. Call in LateUpdate.</summary>
        public void Apply(StrandOverlay overlay, OverlayBlend blend, bool aiming, float aimBlend, float dt)
        {
            if (_rig == null) return;
            if (blend.Swapped || overlay != _propOf) Swap(overlay);
            _aim = Mathf.MoveTowards(_aim, aiming && overlay != null && overlay.HasAimed ? 1f : 0f, dt / Mathf.Max(0.01f, aimBlend));

            float amount = (float)blend.Amount;
            if (overlay == null || amount <= 0f)
            {
                if (_prop != null && _prop.activeSelf) _prop.SetActive(false);
                return;
            }

            float eased = blend.Eased;
            if (_rig.HasClip)
            {
                _rig.Advance(dt, overlay.Animated);
                ApplyClip(overlay, blend.Weights(overlay.Weights));
            }

            OverlayPose relaxed = overlay.Pose, aimed = overlay.HasAimed ? overlay.Aimed : overlay.Pose;
            if (_aim > 0f)
            {
                // Aiming, the chest follows the eye half way up and down and the head looks along the aim.
                float follow = _aim * eased;
                Lean(SpineBones, new Vector3(-ClampedPitch * 0.5f, 0f, 0f), follow);
                Transform head = _rig.Bone(HumanBodyBones.Head);
                if (head != null) head.rotation = Quaternion.Slerp(head.rotation, AimRotation() * _rig.Rest[(int)HumanBodyBones.Head], follow);
            }

            Lean(SpineBones, Vector3.Lerp(relaxed.SpineLean, aimed.SpineLean, _aim), eased);
            Lean(HeadBones, Vector3.Lerp(relaxed.HeadLean, aimed.HeadLean, _aim), eased);

            float hands = eased * overlay.HandsAmount((float)blend.MovingAmount, (float)blend.CrouchingAmount);
            bool body = overlay.Carry == OverlayCarry.Body;
            bool carriedRight = overlay.Carry != OverlayCarry.LeftHand;
            if (body) PlaceOnBody(overlay, relaxed, aimed);
            SolveHand(relaxed, aimed, carriedRight, hands);
            if (!body) PlaceInHand(overlay, relaxed, aimed, carriedRight);
            SolveHand(relaxed, aimed, !carriedRight, hands);

            if (_prop != null)
            {
                float shown = Mathf.Clamp01(eased * 2.5f);
                if (_prop.activeSelf != shown > 0.01f) _prop.SetActive(shown > 0.01f);
                _prop.transform.localScale = Vector3.one * (overlay.PropScale * shown);
            }
        }

        private void Swap(StrandOverlay overlay)
        {
            _propOf = overlay;
            if (_prop != null) Object.Destroy(_prop);
            _prop = null;
            _aim = 0f;
            _rig.SetClip(overlay != null ? overlay.Clip : null);
            if (overlay == null || overlay.Prop == null) return;
            _prop = Object.Instantiate(overlay.Prop);
            _prop.name = overlay.Prop.name + " (overlay)";
            // It is carried, not bumped into: nothing of it takes part in the physics.
            foreach (Collider collider in _prop.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Rigidbody body in _prop.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            _prop.transform.SetParent(_owner, true);
            _prop.SetActive(false);
        }

        // ── The clip, region by region ───────────────────────────────────────────────────────────────────────────

        private void ApplyClip(StrandOverlay overlay, in RegionWeights weights)
        {
            if (weights.IsZero) return;
            // Parents first: each bone is blended against where its parent has already been left.
            if (weights.Pelvis > 0f) BlendInMesh(HumanBodyBones.Hips, weights.Pelvis);
            for (int i = 0; i < SpineBones.Length; i++) Blend(SpineBones[i], weights.Spine);
            for (int i = 0; i < HeadBones.Length; i++) Blend(HeadBones[i], weights.Head);
            Arm(true, weights.ArmLeft, weights.HandLeft, overlay.ArmsInMeshSpace);
            Arm(false, weights.ArmRight, weights.HandRight, overlay.ArmsInMeshSpace);
            for (int i = 0; i < LegBones.Length; i++) Blend(LegBones[i], weights.Legs);
        }

        private void Arm(bool left, float arm, float hand, bool meshSpace)
        {
            HumanBodyBones shoulder = left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder;
            if (meshSpace && _rig.Bone(shoulder) != null) BlendInMesh(shoulder, arm);
            else Blend(shoulder, arm);
            HumanBodyBones upper = left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
            if (meshSpace && _rig.Bone(shoulder) == null) BlendInMesh(upper, arm);
            else Blend(upper, arm);
            Blend(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, arm);
            Blend(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, hand);
            int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            for (int i = 0; i < 15; i++) Blend((HumanBodyBones)(first + i), hand);
        }

        private void Blend(HumanBodyBones bone, float weight)
        {
            Transform live = _rig.Bones[(int)bone], ghost = _rig.Ghost[(int)bone];
            if (weight <= 0f || live == null || ghost == null) return;
            live.localRotation = Quaternion.Slerp(live.localRotation, ghost.localRotation, weight);
        }

        // In the character's frame: the bone points where the clip has it whatever its parents do.
        private void BlendInMesh(HumanBodyBones bone, float weight)
        {
            Transform live = _rig.Bones[(int)bone], ghost = _rig.Ghost[(int)bone];
            if (weight <= 0f || live == null || ghost == null) return;
            Quaternion target = _rig.Root.rotation * (Quaternion.Inverse(_rig.GhostRoot.rotation) * ghost.rotation);
            live.rotation = Quaternion.Slerp(live.rotation, target, weight);
        }

        private void Lean(HumanBodyBones[] bones, Vector3 degrees, float weight)
        {
            if (weight <= 0f || degrees.sqrMagnitude < 1e-6f) return;
            int count = 0;
            for (int i = 0; i < bones.Length; i++)
                if (_rig.Bone(bones[i]) != null) count++;
            if (count == 0) return;
            Quaternion facing = _rig.Root.rotation;
            Quaternion step = facing * Quaternion.Euler(degrees * (weight / count)) * Quaternion.Inverse(facing);
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = _rig.Bone(bones[i]);
                if (bone != null) bone.rotation = step * bone.rotation;
            }
        }

        // ── Frames ───────────────────────────────────────────────────────────────────────────────────────────────

        private float ClampedPitch => Mathf.Clamp(AimPitch, -70f, 70f);

        // Where the character aims: the way it faces, tilted up or down by the eye.
        private Quaternion AimRotation()
        {
            Quaternion facing = _rig.Root.rotation;
            return Quaternion.AngleAxis(-ClampedPitch, facing * Vector3.right) * facing;
        }

        // A bone's turn away from its T pose: it takes the character's directions (right, up, forwards) to where that
        // part of the body has them now.
        private Quaternion Turn(HumanBodyBones bone)
        {
            Transform t = _rig.Bone(bone);
            return t != null ? t.rotation * Quaternion.Inverse(_rig.Rest[(int)bone]) : _rig.Root.rotation;
        }

        private HumanBodyBones ChestBone()
        {
            if (_rig.Bone(HumanBodyBones.UpperChest) != null) return HumanBodyBones.UpperChest;
            return _rig.Bone(HumanBodyBones.Chest) != null ? HumanBodyBones.Chest : HumanBodyBones.Spine;
        }

        private bool Frame(OverlayAnchor anchor, bool right, bool aimed, out Vector3 origin, out Quaternion frame, out float size)
        {
            size = _rig.Size;
            Transform leftArm = _rig.Bone(HumanBodyBones.LeftUpperArm), rightArm = _rig.Bone(HumanBodyBones.RightUpperArm);
            Vector3 chest = leftArm != null && rightArm != null ? (leftArm.position + rightArm.position) * 0.5f : _rig.Root.position + _rig.Root.up * (1.4f * size);
            switch (anchor)
            {
                case OverlayAnchor.Prop:
                    if (_prop == null) goto default;
                    origin = _prop.transform.position;
                    frame = _prop.transform.rotation;
                    size = _propOf != null ? _propOf.PropScale : 1f;
                    return true;
                case OverlayAnchor.Head:
                {
                    Transform head = _rig.Bone(HumanBodyBones.Head);
                    origin = head != null ? head.position : chest;
                    frame = Turn(HumanBodyBones.Head);
                    break;
                }
                case OverlayAnchor.Hips:
                {
                    Transform hips = _rig.Bone(HumanBodyBones.Hips);
                    origin = hips != null ? hips.position : chest;
                    frame = Turn(HumanBodyBones.Hips);
                    break;
                }
                case OverlayAnchor.Shoulder:
                {
                    Transform arm = right ? rightArm : leftArm;
                    origin = arm != null ? arm.position : chest;
                    frame = Turn(ChestBone());
                    break;
                }
                default:
                    origin = chest;
                    frame = Turn(ChestBone());
                    break;
            }

            // An aimed pose points where the character aims, whatever the animation does with the chest and the head.
            if (aimed) frame = AimRotation();
            return true;
        }

        // ── What it carries ──────────────────────────────────────────────────────────────────────────────────────

        private void PlaceOnBody(StrandOverlay overlay, OverlayPose relaxed, OverlayPose aimed)
        {
            if (_prop == null) return;
            OnBody(relaxed, false, out Vector3 position, out Quaternion rotation);
            if (_aim > 0f)
            {
                OnBody(aimed, true, out Vector3 aimPosition, out Quaternion aimRotation);
                position = Vector3.Lerp(position, aimPosition, _aim);
                rotation = Quaternion.Slerp(rotation, aimRotation, _aim);
            }

            _prop.transform.SetPositionAndRotation(position, rotation);
        }

        private void OnBody(OverlayPose pose, bool aimed, out Vector3 position, out Quaternion rotation)
        {
            OverlayAnchor anchor = pose.PropAnchor == OverlayAnchor.Prop ? OverlayAnchor.Chest : pose.PropAnchor;
            Frame(anchor, true, aimed, out Vector3 origin, out Quaternion frame, out float size);
            position = origin + frame * (pose.PropPosition * size);
            rotation = frame * Quaternion.Euler(pose.PropRotation);
        }

        private void PlaceInHand(StrandOverlay overlay, OverlayPose relaxed, OverlayPose aimed, bool right)
        {
            if (_prop == null) return;
            HumanBodyBones bone = right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
            Transform hand = _rig.Bone(bone);
            if (hand == null) return;
            // The hand's own frame: x along the fingers, y out of its back.
            Quaternion grip = Turn(bone) * (right ? Quaternion.identity : Quaternion.AngleAxis(180f, Vector3.up));
            Vector3 offset = Vector3.Lerp(relaxed.PropPosition, aimed.PropPosition, _aim);
            Quaternion turn = Quaternion.Slerp(Quaternion.Euler(relaxed.PropRotation), Quaternion.Euler(aimed.PropRotation), _aim);
            _prop.transform.SetPositionAndRotation(hand.position + grip * (offset * _rig.Size), grip * turn);
        }

        // ── Hands ────────────────────────────────────────────────────────────────────────────────────────────────

        private struct HandGoal
        {
            public Vector3 Position, Pole;
            public Quaternion Rotation;
            public float Curl, Weight;
        }

        private bool Goal(OverlayHand hand, bool right, bool aimed, out HandGoal goal)
        {
            goal = default;
            if (hand == null || !hand.Use) return false;
            Frame(hand.Anchor, right, aimed, out Vector3 origin, out Quaternion frame, out float size);
            Vector3 fingers = hand.Fingers.sqrMagnitude > 1e-6f ? frame * hand.Fingers.normalized : frame * Vector3.forward;
            Vector3 palm = hand.Palm.sqrMagnitude > 1e-6f ? frame * hand.Palm.normalized : frame * Vector3.down;
            if (Mathf.Abs(Vector3.Dot(fingers, palm)) > 0.99f) palm = Vector3.Cross(fingers, frame * Vector3.right);
            // The turn that takes the hand's T-pose directions (fingers out to its side, palm down) to the wanted ones.
            Quaternion turn = Quaternion.LookRotation(fingers, -palm) * Quaternion.Inverse(Quaternion.LookRotation(right ? Vector3.right : Vector3.left, Vector3.up));
            goal.Position = origin + frame * (hand.Position * size);
            goal.Rotation = turn * _rig.Rest[(int)(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand)];
            goal.Pole = _rig.Root.rotation * hand.Elbow;
            goal.Curl = hand.Curl;
            goal.Weight = 1f;
            return true;
        }

        private void SolveHand(OverlayPose relaxed, OverlayPose aimed, bool right, float weight)
        {
            if (weight <= 0f) return;
            bool hasRelaxed = Goal(right ? relaxed.RightHand : relaxed.LeftHand, right, false, out HandGoal goal);
            if (_aim > 0f)
            {
                bool hasAimed = Goal(right ? aimed.RightHand : aimed.LeftHand, right, true, out HandGoal aimGoal);
                if (hasRelaxed && hasAimed)
                {
                    goal.Position = Vector3.Lerp(goal.Position, aimGoal.Position, _aim);
                    goal.Rotation = Quaternion.Slerp(goal.Rotation, aimGoal.Rotation, _aim);
                    goal.Pole = Vector3.Slerp(goal.Pole, aimGoal.Pole, _aim);
                    goal.Curl = Mathf.Lerp(goal.Curl, aimGoal.Curl, _aim);
                }
                else if (hasAimed)
                {
                    goal = aimGoal;
                    goal.Weight = _aim;
                }
                else if (hasRelaxed)
                {
                    goal.Weight = 1f - _aim;
                }

                hasRelaxed |= hasAimed;
            }

            if (!hasRelaxed) return;
            weight *= goal.Weight;
            if (weight <= 0f) return;

            Transform upper = _rig.Bone(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform lower = _rig.Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform hand = _rig.Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (upper == null || lower == null || hand == null) return;
            OverlayIk.Reach(upper, lower, hand, goal.Position, goal.Pole, goal.Rotation, weight);
            Curl(right, goal.Curl * weight);
        }

        // Fingers close about the line across the palm, each joint a little more.
        private void Curl(bool right, float degrees)
        {
            if (Mathf.Abs(degrees) < 0.01f) return;
            HumanBodyBones handBone = right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
            Quaternion turn = Turn(handBone);
            Vector3 side = right ? Vector3.right : Vector3.left;
            Vector3 fingersAxis = turn * Vector3.Cross(side, Vector3.down);
            Vector3 thumbAxis = turn * Vector3.Cross((side + Vector3.forward).normalized, Vector3.down);
            int first = (int)(right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal);
            for (int finger = 0; finger < 5; finger++)
            {
                Vector3 axis = finger == 0 ? thumbAxis : fingersAxis;
                float angle = finger == 0 ? degrees * 0.4f : degrees;
                for (int joint = 0; joint < 3; joint++)
                {
                    Transform bone = _rig.Bones[first + finger * 3 + joint];
                    if (bone != null) bone.rotation = Quaternion.AngleAxis(angle * (joint == 2 ? 0.7f : 1f), axis) * bone.rotation;
                }
            }
        }
    }
}

