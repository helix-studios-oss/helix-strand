#nullable enable
using System;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>Shared input helpers of the Player types.</summary>
    public static class CharacterPointer
    {
        /// <summary>Turns a stick into a world direction: relative to the main camera, or with up as world forward (+Z).</summary>
        public static Vector3 Direction(Vector2 stick, bool cameraRelative)
        {
            var cam = UnityEngine.Camera.main;
            if (!cameraRelative || cam == null) return new Vector3(stick.x, 0, stick.y);
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            return right * stick.x + forward * stick.y;
        }

        /// <summary>
        /// Where the pointer (mouse or touch) points on the ground, seen from the main camera. Colliders of the
        /// character itself are skipped; without a hit it uses the flat plane at the character's feet.
        /// </summary>
        public static bool OnGround(StrandCharacter character, LayerMask ground, out Vector3 point)
        {
            point = default;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(InputBinding.PointerPosition());
            var hits = Physics.RaycastAll(ray, 500f, ground, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.transform.IsChildOf(character.transform) || hit.distance >= best) continue;
                best = hit.distance;
                point = hit.point;
            }
            if (best < float.MaxValue) return true;
            var plane = new Plane(Vector3.up, character.transform.position);
            if (!plane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }
    }

    [Serializable]
    [StrandType("Directional", Icon = "gamepad-2", Order = 0,
        Description = "Walks where the keys or the stick point, relative to the camera. Buttons jump, run and crouch.")]
    public sealed class PlayerDirectional : CharacterPlayer
    {
        [Tooltip("Where to walk: keys, a stick or a Vector2 action. Separate alternatives with |.")]
        [StrandInput(direction: true)] public string move = "wasd|arrows|<Gamepad>/leftStick";

        [Tooltip("Up on the stick walks away from the main camera. Off: up is world forward (+Z).")]
        public bool cameraRelative = true;

        [StrandInput] public string jump = "<Keyboard>/space|<Gamepad>/buttonSouth";

        [Tooltip("Held to run.")]
        [StrandInput] public string run = "<Keyboard>/leftShift|<Gamepad>/leftStickPress";

        [Tooltip("Held to crouch.")]
        [StrandInput] public string crouch = "<Keyboard>/c|<Keyboard>/leftCtrl|<Gamepad>/buttonEast";

        public override CharacterInput Read(StrandCharacter character)
        {
            var stick = Vector2.ClampMagnitude(InputBinding.Vector(move), 1f);
            return new CharacterInput(StrandCharacter.P(CharacterPointer.Direction(stick, cameraRelative)),
                InputBinding.IsHeld(jump), InputBinding.IsHeld(run), InputBinding.IsHeld(crouch));
        }
    }

    [Serializable]
    [StrandType("Tank", Icon = "arrow-up-down", Order = 1,
        Description = "Up and down walk forward and back; left and right turn the character (classic survival horror). Goes with the Tank rotation.")]
    public sealed class PlayerTank : CharacterPlayer
    {
        [Tooltip("Up/down walk, left/right turn.")]
        [StrandInput(direction: true)] public string move = "wasd|arrows|<Gamepad>/leftStick";

        [StrandInput] public string jump = "<Keyboard>/space|<Gamepad>/buttonSouth";

        [StrandInput] public string run = "<Keyboard>/leftShift|<Gamepad>/leftStickPress";

        [StrandInput] public string crouch = "<Keyboard>/c|<Gamepad>/buttonEast";

        [Tooltip("Walking back is this much slower.")]
        [Range(0.1f, 1f)] public float backSpeed = 0.6f;

        float turn;

        public override float Turn => turn;

        public override CharacterInput Read(StrandCharacter character)
        {
            var stick = Vector2.ClampMagnitude(InputBinding.Vector(move), 1f);
            turn = stick.x;
            float forward = stick.y < 0 ? stick.y * backSpeed : stick.y;
            return new CharacterInput(StrandCharacter.P(character.transform.forward * forward),
                InputBinding.IsHeld(jump), forward > 0 && InputBinding.IsHeld(run), InputBinding.IsHeld(crouch));
        }
    }

    [Serializable]
    [StrandType("Point & Click", Icon = "mouse-pointer-click", Order = 2,
        Description = "Walks to where the player clicks on the ground (around obstacles with the NavMesh Agent driver). Moving with the keys cancels it.")]
    public sealed class PlayerPointClick : CharacterPlayer
    {
        [Tooltip("The button that picks where to go.")]
        [StrandInput] public string click = "<Mouse>/leftButton";

        [Tooltip("What counts as ground.")]
        public LayerMask ground = ~0;

        [Tooltip("Arrives this close, in meters.")]
        [Min(0.05f)] public float stopDistance = 0.2f;

        [Tooltip("Run there instead of walking.")]
        public bool run = false;

        [Tooltip("Keys or a stick that walk directly and cancel the destination. Empty: none.")]
        [StrandInput(direction: true)] public string move = "";

        [StrandInput] public string jump = "";

        bool held;
        bool going;
        Vector3 destination;

        /// <summary>Where it walks to, while it has somewhere to go.</summary>
        public Vector3? Destination => going ? destination : (Vector3?)null;

        public void Stop() => going = false;

        public override CharacterInput Read(StrandCharacter character)
        {
            bool down = InputBinding.IsHeld(click);
            if (down && !held && CharacterPointer.OnGround(character, ground, out var point))
            {
                destination = point;
                going = true;
            }
            held = down;

            bool jumping = InputBinding.IsHeld(jump);
            var stick = Vector2.ClampMagnitude(InputBinding.Vector(move), 1f);
            if (stick.sqrMagnitude > 0.01f)
            {
                going = false;
                return new CharacterInput(StrandCharacter.P(CharacterPointer.Direction(stick, true)), jumping, false, false);
            }
            if (!going) return new CharacterInput(default, jumping, false, false);

            var position = character.transform.position;
            var flat = destination - position;
            flat.y = 0;
            float left = flat.magnitude;
            if (left <= stopDistance)
            {
                going = false;
                return new CharacterInput(default, jumping, false, false);
            }
            var next = character.Driver.NextWaypoint(character, position, destination) - position;
            next.y = 0;
            if (next.sqrMagnitude < 1e-6f) next = flat;
            float scale = Mathf.Clamp((left - stopDistance) / 1f, 0.3f, 1f);
            return new CharacterInput(StrandCharacter.P(next.normalized * scale), jumping, run, false);
        }
    }

    [Serializable]
    [StrandType("Follow Pointer", Icon = "mouse-pointer-2", Order = 3,
        Description = "While the button is held, walks toward where the pointer is on the ground, and runs when it is far.")]
    public sealed class PlayerFollowPointer : CharacterPlayer
    {
        [Tooltip("Held to walk toward the pointer. Empty: always.")]
        [StrandInput] public string hold = "<Mouse>/leftButton";

        [Tooltip("What counts as ground.")]
        public LayerMask ground = ~0;

        [Tooltip("Closer than this, it stands still.")]
        [Min(0f)] public float deadZone = 0.5f;

        [Tooltip("Farther than this, it runs. 0: never.")]
        [Min(0f)] public float runDistance = 5f;

        [StrandInput] public string jump = "<Keyboard>/space";

        public override CharacterInput Read(StrandCharacter character)
        {
            bool jumping = InputBinding.IsHeld(jump);
            if ((!string.IsNullOrEmpty(hold) && !InputBinding.IsHeld(hold)) || !CharacterPointer.OnGround(character, ground, out var point))
                return new CharacterInput(default, jumping, false, false);
            var to = point - character.transform.position;
            to.y = 0;
            if (to.magnitude <= deadZone) return new CharacterInput(default, jumping, false, false);
            return new CharacterInput(StrandCharacter.P(to.normalized), jumping, runDistance > 0 && to.magnitude > runDistance, false);
        }
    }
}
