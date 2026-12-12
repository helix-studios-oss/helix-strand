#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// Lets a Strand Character ride Strand Mounts: it gets on from the nearest free side along the way its animation
    /// takes (measured into Rider Tracks), its feet go to the stirrups and its hands to the reins, the stick drives
    /// the mount (sprint gallops, jump jumps, crouch keeps it to a walk) and its animation copies the mount's, its
    /// bounce kept in step with the stride. The Player section's buttons get on and off and whistle for a mount.
    /// Set up in sections: Getting On &amp; Off, Player, Animation and Hands &amp; Feet.
    /// </summary>
    [AddComponentMenu("Strand/Rider")]
    [Icon("Packages/com.helixstudios.strand.mounts/Editor/StrandIcons/strand-rider.png")]
    [RequireComponent(typeof(StrandCharacter))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)]
    public sealed class StrandRider : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandRider> active = new List<StrandRider>();

        public static IReadOnlyList<StrandRider> Active => active;

        [SerializeField] RiderTracksSection tracks = new RiderTracksSection();
        [SerializeField] RiderPlayerSection player = new RiderPlayerSection();
        [SerializeField] RiderAnimationSection animations = new RiderAnimationSection();
        [SerializeField] RiderLimbsSection limbs = new RiderLimbsSection();

        public RiderTracksSection Tracks => tracks;
        public RiderPlayerSection Player => player;
        public RiderAnimationSection Animation => animations;
        public RiderLimbsSection Limbs => limbs;

        RiderSettings? settings;
        StrandCharacter? character;
        StrandRiderIK? ikRelay;
        StrandMount? mount;
        RidePhase phase;
        MountPose shown = (MountPose)(-1);
        float reach, reachTarget;
        bool mountHeld = true, whistleHeld = true;

        readonly int[] states = new int[8];
        int speedHash, turnHash, rateHash, jumpTimeHash, ridingHash;
        bool hasSpeed, hasTurn, hasRate, hasJumpTime, hasRiding;
        string hashedPrefix = "\0";
        Animator? hashedFor;

        public StrandCharacter Character => character != null ? character : character = GetComponent<StrandCharacter>();

        /// <summary>The mount it rides (getting on and off included), or null on foot.</summary>
        public StrandMount? Mount => mount;

        public RidePhase Phase => phase;

        /// <summary>The settings the Mounts module runs, from the Inspector (made again when it changes).</summary>
        public RiderSettings Settings => settings ??= BuildSettings();

        /// <summary>Where its hips are from its root while it sits.</summary>
        public Vector3 SeatedHips => tracks.tracks != null && tracks.tracks.HipsMeasured ? tracks.tracks.SeatedHips * tracks.trackScale : tracks.seatedHips;

        public RiderSettings BuildSettings()
        {
            var s = new RiderSettings { TrackScale = tracks.trackScale, Radius = tracks.radius, CallRange = player.callRange };
            if (tracks.tracks == null) return s;
            for (int i = 0; i < 3; i++)
            {
                s.SetTrack((MountSide)i, false, tracks.tracks.Track((MountSide)i, false));
                s.SetTrack((MountSide)i, true, tracks.tracks.Track((MountSide)i, true));
            }
            return s;
        }

        void OnValidate() => settings = null;

        public Animator? FindAnimator() => Character.Animation.FindAnimator(Character);

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable()
        {
            active.Remove(this);
            if (mount != null && StrandRunner.Host is Strand.Runtime.Host host) MountsService.Of(host).ThrowOff(gameObject);
        }

        // ---------------------------------------------------------------- input

        internal bool TryReadInput(out RiderButtons buttons)
        {
            buttons = default;
            if (!player.enabled || !isActiveAndEnabled || !Character.PlayerControlled) return false;
            bool mountPressed = Edge(player.mount, ref mountHeld);
            bool whistlePressed = Edge(player.whistle, ref whistleHeld);
            if (whistlePressed && mount == null && player.whistleSound != null)
                AudioSource.PlayClipAtPoint(player.whistleSound, transform.position + Vector3.up * 1.6f, 0.8f);
            buttons = new RiderButtons(mountPressed, whistlePressed);
            return mountPressed || whistlePressed;
        }

        static bool Edge(string binding, ref bool was)
        {
            bool now = !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);
            bool pressed = now && !was;
            was = now;
            return pressed;
        }

        // ---------------------------------------------------------------- the ride

        /// <summary>The ride went on to another phase: its body, its animation and its hands and feet follow.</summary>
        internal void ShowPhase(StrandMount on, RidePhase to, MountSide side)
        {
            phase = to;
            var a = FindAnimator();
            if (a != null) Hash(a);
            switch (to)
            {
                case RidePhase.Mounting:
                    mount = on;
                    on.Carry(transform);
                    Character.Driver.SetActive(Character, false);
                    shown = (MountPose)(-1);
                    reachTarget = 0f;
                    EnsureIK(a);
                    if (a != null)
                    {
                        if (hasRiding) a.SetBool(ridingHash, true);
                        Cross(a, animations.prefix + "Mount_" + side, animations.blend);
                    }
                    break;
                case RidePhase.Riding:
                    reachTarget = 1f;
                    on.OnSeated();
                    if (a != null) Cross(a, animations.prefix + MountPose.Move, 0.2f);
                    shown = MountPose.Move;
                    break;
                case RidePhase.Dismounting:
                    reachTarget = 0f;
                    if (a != null) Cross(a, animations.prefix + "Dismount_" + side, animations.blend);
                    break;
                default:
                    mount = null;
                    on.Carry(null);
                    reachTarget = 0f;
                    reach = 0f;
                    if (a != null && hasRiding) a.SetBool(ridingHash, false);
                    // Upright again, with its own body.
                    var forward = transform.forward;
                    forward.y = 0f;
                    var rotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
                    transform.rotation = rotation;
                    Character.Driver.SetActive(Character, true);
                    Character.Driver.Teleport(Character, transform.position, rotation);
                    break;
            }
        }

        static void Cross(Animator a, string state, float blend)
        {
            int hash = UnityEngine.Animator.StringToHash(state);
            if (a.HasState(0, hash)) a.CrossFadeInFixedTime(hash, blend, 0, 0f);
        }

        void Hash(Animator a)
        {
            if (hashedFor == a && hashedPrefix == animations.prefix) return;
            hashedFor = a;
            hashedPrefix = animations.prefix;
            for (int i = 0; i < states.Length; i++) states[i] = UnityEngine.Animator.StringToHash(animations.prefix + (MountPose)i);
            speedHash = Param(a, animations.prefix + "Speed", AnimatorControllerParameterType.Float, out hasSpeed);
            turnHash = Param(a, animations.prefix + "Turn", AnimatorControllerParameterType.Float, out hasTurn);
            rateHash = Param(a, animations.prefix + "Rate", AnimatorControllerParameterType.Float, out hasRate);
            jumpTimeHash = Param(a, animations.prefix + "JumpTime", AnimatorControllerParameterType.Float, out hasJumpTime);
            ridingHash = Param(a, animations.ridingBool, AnimatorControllerParameterType.Bool, out hasRiding);
        }

        static int Param(Animator a, string name, AnimatorControllerParameterType type, out bool has)
        {
            int hash = UnityEngine.Animator.StringToHash(name);
            has = false;
            foreach (var p in a.parameters)
                if (p.nameHash == hash && p.type == type) has = true;
            return hash;
        }

        // Its animation copies the mount's while it rides.
        void Update()
        {
            float limbSeconds = mount != null ? mount.Seat.limbSeconds : 0.3f;
            reach = Mathf.MoveTowards(reach, reachTarget, Time.deltaTime / Mathf.Max(0.05f, limbSeconds));
            if (mount == null || phase != RidePhase.Riding) return;
            var a = FindAnimator();
            var state = mount.State;
            if (a == null || state == null || a.runtimeAnimatorController == null) return;
            Hash(a);
            var model = state.Model;
            if (hasSpeed) a.SetFloat(speedHash, (float)model.Speed);
            if (hasTurn) a.SetFloat(turnHash, (float)model.Lean);
            if (hasJumpTime) a.SetFloat(jumpTimeHash, (float)state.Poses.JumpTime);

            // The rider has no shake of the head nor grazing of its own: it sits through them.
            var pose = state.Poses.Pose == MountPose.Shake || state.Poses.Pose == MountPose.Graze ? MountPose.Move : state.Poses.Pose;
            if (pose != shown)
            {
                shown = pose;
                int hash = states[(int)pose];
                if (!a.HasState(0, hash)) hash = states[(int)MountPose.Move];
                if (a.HasState(0, hash)) a.CrossFadeInFixedTime(hash, animations.blend, 0, 0f);
            }

            // Its bounce in step with the mount's stride.
            if (!hasRate) return;
            var info = a.GetCurrentAnimatorStateInfo(0);
            bool moving = info.shortNameHash == states[(int)MountPose.Move] && !a.IsInTransition(0);
            a.SetFloat(rateHash, moving ? (float)PhaseLock.Rate(mount.Cycle, Mathf.Repeat(info.normalizedTime, 1f), 1, animations.phaseGain, animations.phaseLimit) : 1f);
        }

        // ---------------------------------------------------------------- hands and feet

        void EnsureIK(Animator? a)
        {
            if (a == null || ikRelay != null) return;
            if (!a.TryGetComponent(out ikRelay)) ikRelay = a.gameObject.AddComponent<StrandRiderIK>();
            ikRelay!.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
            ikRelay.Owner = this;
        }

        /// <summary>Feet to the stirrups and hands to the reins, eased in once seated and out when getting off.</summary>
        internal void ApplyIK(Animator a)
        {
            if (mount == null || !a.isHuman || reach <= 0f) return;
            float w = Mathf.SmoothStep(0f, 1f, reach);
            var seat = mount.Seat;
            if (limbs.feet)
            {
                Goal(a, AvatarIKGoal.LeftFoot, seat.leftFoot, w * limbs.feetWeight, true);
                Goal(a, AvatarIKGoal.RightFoot, seat.rightFoot, w * limbs.feetWeight, true);
                Hint(a, AvatarIKHint.LeftKnee, seat.leftKnee, w * limbs.feetWeight);
                Hint(a, AvatarIKHint.RightKnee, seat.rightKnee, w * limbs.feetWeight);
            }
            if (limbs.hands)
            {
                Goal(a, AvatarIKGoal.LeftHand, seat.leftHand, w * limbs.handsWeight, false);
                Goal(a, AvatarIKGoal.RightHand, seat.rightHand, w * limbs.handsWeight, false);
            }
        }

        static void Goal(Animator a, AvatarIKGoal goal, Transform? target, float weight, bool rotate)
        {
            if (target == null) return;
            a.SetIKPositionWeight(goal, weight);
            a.SetIKPosition(goal, target.position);
            if (!rotate) return;
            a.SetIKRotationWeight(goal, weight);
            a.SetIKRotation(goal, target.rotation);
        }

        static void Hint(Animator a, AvatarIKHint hint, Transform? target, float weight)
        {
            if (target == null) return;
            a.SetIKHintPositionWeight(hint, weight);
            a.SetIKHintPosition(hint, target.position);
        }
    }
}
