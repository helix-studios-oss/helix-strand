#nullable disable
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>
    /// One overlay: a way of carrying the upper body laid over whatever the legs are doing, as in ALS (a rifle held, a
    /// box carried, an injured arm). It can take its pose from a clip, region by region with the weights below, from hand
    /// targets solved with IK, or from both (the clip first). It may bring something to hold, and a second pose for when
    /// the character aims.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Locomotion Overlay", fileName = "Overlay")]
    [Icon("Packages/com.helixstudios.strand.locomotion/Editor/StrandIcons/strand-overlay.png")]
    public sealed class StrandOverlay : ScriptableObject
    {
        [SerializeField] private string _displayName = "";
        [Tooltip("Shown in the menu after the name.")]
        [SerializeField] private string _note = "";

        [Header("Pose from a clip")]
        [Tooltip("A clip to take the pose from (a humanoid one). Empty: only the hands below.")]
        [SerializeField] private AnimationClip _clip;
        [Tooltip("The clip plays (looping); off, only its first frame is used.")]
        [SerializeField] private bool _animated = true;
        [Tooltip("Arms keep the clip's direction whatever the spine does (as ALS lays a weapon pose). Off: they follow the spine.")]
        [SerializeField] private bool _armsInMeshSpace = true;
        [Tooltip("How much of the clip each part of the body takes: standing still, moving and crouched.")]
        [SerializeField] private OverlayWeights _weights = OverlayWeights.Same(RegionWeights.UpperBody());

        [Header("Pose by IK")]
        [SerializeField] private OverlayPose _pose = new OverlayPose();
        [Tooltip("A second pose for when the character aims (a rifle raised to the eye).")]
        [SerializeField] private bool _hasAimed;
        [SerializeField] private OverlayPose _aimed = new OverlayPose();
        [Tooltip("How much of the hand targets is taken standing still, moving and crouched.")]
        [SerializeField, Range(0f, 1f)] private float _handsIdle = 1f;
        [SerializeField, Range(0f, 1f)] private float _handsMoving = 1f;
        [SerializeField, Range(0f, 1f)] private float _handsCrouching = 1f;

        [Header("What it carries")]
        [SerializeField] private GameObject _prop;
        [SerializeField] private OverlayCarry _carry = OverlayCarry.RightHand;
        [SerializeField, Min(0.01f)] private float _propScale = 1f;

        [Header("Rules")]
        [Tooltip("With this overlay the character does not sprint (both hands full, hurt).")]
        [SerializeField] private bool _noSprint;
        [Tooltip("With this overlay the character walks.")]
        [SerializeField] private bool _walkOnly;

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public string Note => _note;
        public AnimationClip Clip => _clip;
        public bool Animated => _animated;
        public bool ArmsInMeshSpace => _armsInMeshSpace;
        public OverlayWeights Weights => _weights;
        public OverlayPose Pose => _pose;
        public bool HasAimed => _hasAimed;
        public OverlayPose Aimed => _aimed;
        public GameObject Prop => _prop;
        public OverlayCarry Carry => _carry;
        public float PropScale => _propScale;
        public bool NoSprint => _noSprint;
        public bool WalkOnly => _walkOnly;

        /// <summary>It changes something of the body or brings something to carry (the empty one, "no overlay", does not).</summary>
        public bool HasPose => _clip != null || _prop != null || _pose.RightHand.Use || _pose.LeftHand.Use ||
                               _pose.SpineLean != Vector3.zero || _pose.HeadLean != Vector3.zero;

        /// <summary>How much of the hand targets to take, by how much the character moves and crouches (0 to 1 each).</summary>
        public float HandsAmount(float moving, float crouching) => Mathf.Lerp(Mathf.Lerp(_handsIdle, _handsMoving, moving), _handsCrouching, crouching);
    
        /// <summary>What the Locomotion rules need of it.</summary>
        public OverlaySpec Spec() => new OverlaySpec { Name = DisplayName, NoSprint = _noSprint, WalkOnly = _walkOnly, Weights = _weights };
    }
}
