#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// Makes a GameObject a Strand character: the Character module moves it every frame with its Character
    /// Controller, from the player's input or from Instructions (Walk to, Jump, Dash…), and fires its
    /// jump, landing and footstep Triggers on its own Events.
    /// </summary>
    [AddComponentMenu("Strand/Character")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class StrandCharacter : MonoBehaviour
    {
        /// <summary>The characters that are enabled, in the order they were enabled.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandCharacter> active = new List<StrandCharacter>();

        public static IReadOnlyList<StrandCharacter> Active => active;

        [Tooltip("The player's input moves it. Turn off for characters that only Instructions move.")]
        [SerializeField] bool playerControlled = true;

        [Tooltip("Walk relative to the main camera (stick up walks away from the camera). Off: up is world forward (+Z).")]
        [SerializeField] bool cameraRelative = true;

        [Tooltip("Walk direction: keys, a stick or a Vector2 action. Separate alternatives with |.")]
        [SerializeField] string moveInput = "wasd|arrows|<Gamepad>/leftStick";

        [SerializeField] string jumpInput = "<Keyboard>/space|<Gamepad>/buttonSouth";

        [Tooltip("Held to run.")]
        [SerializeField] string runInput = "<Keyboard>/leftShift|<Gamepad>/leftStickPress";

        [Tooltip("Held to crouch.")]
        [SerializeField] string crouchInput = "<Keyboard>/c|<Keyboard>/leftCtrl|<Gamepad>/buttonEast";

        [SerializeField] CharacterSettings movement = new CharacterSettings();

        public bool PlayerControlled { get => playerControlled; set => playerControlled = value; }
        public bool CameraRelative { get => cameraRelative; set => cameraRelative = value; }
        public string MoveInput { get => moveInput; set => moveInput = value ?? ""; }
        public string JumpInput { get => jumpInput; set => jumpInput = value ?? ""; }
        public string RunInput { get => runInput; set => runInput = value ?? ""; }
        public string CrouchInput { get => crouchInput; set => crouchInput = value ?? ""; }

        /// <summary>How it moves. Instructions such as Set speeds change it while playing.</summary>
        public CharacterSettings Movement => movement;

        /// <summary>What it stands on, from the last move (for moving platforms).</summary>
        internal Transform? Ground { get; set; }

        /// <summary>Where the ground was after the last move.</summary>
        internal Vector3 GroundPosition { get; set; }

        internal Quaternion GroundRotation { get; set; } = Quaternion.identity;

        CharacterController? controller;

        public CharacterController Controller => controller != null ? controller : controller = GetComponent<CharacterController>();

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        void OnDisable()
        {
            active.Remove(this);
            Ground = null;
        }

        void Reset()
        {
            var c = GetComponent<CharacterController>();
            c.height = (float)movement.Height;
            c.radius = (float)movement.Radius;
            c.center = new Vector3(0, (float)movement.Height / 2f, 0);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Remember what it stands on, to ride it when it moves.
            if (hit.normal.y > 0.6f && hit.moveDirection.y < 0) Ground = hit.collider.transform;
        }
    }
}
