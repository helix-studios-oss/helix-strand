#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    [Serializable]
    [StrandType("Where It Moves", Icon = "move", Order = 0,
        Description = "Turns to face where it walks, and keeps facing that way when it stops.")]
    public sealed class RotationMovement : CharacterRotation
    {
        public override Vector3? Facing(StrandCharacter character, CharacterState state, Vector3 moving) =>
            moving.sqrMagnitude > 1e-6f ? moving : (Vector3?)null;
    }

    [Serializable]
    [StrandType("Where The Camera Looks", Icon = "video", Order = 1,
        Description = "Faces where the main camera looks and strafes sideways (shooters, aiming).")]
    public sealed class RotationCamera : CharacterRotation
    {
        [Tooltip("Only turn while it moves; standing still it keeps its facing.")]
        public bool onlyWhileMoving = false;

        public override Vector3? Facing(StrandCharacter character, CharacterState state, Vector3 moving)
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null || (onlyWhileMoving && moving.sqrMagnitude < 1e-6f)) return null;
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            return forward.sqrMagnitude > 1e-6f ? forward : (Vector3?)null;
        }
    }

    [Serializable]
    [StrandType("Toward A Target", Icon = "crosshair", Order = 2,
        Description = "Keeps facing a target and strafes around it (lock-on). Without a target it faces where it moves.")]
    public sealed class RotationTarget : CharacterRotation
    {
        [Tooltip("What to face. Empty: the character's own target, the one Events and the Melee module's lock-on set.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Object);

        public override Vector3? Facing(StrandCharacter character, CharacterState state, Vector3 moving)
        {
            var go = target.IsNone ? state.Target as GameObject : target.Resolve(character.gameObject);
            if (go == null || go == character.gameObject) return moving.sqrMagnitude > 1e-6f ? moving : (Vector3?)null;
            var to = go.transform.position - character.transform.position;
            to.y = 0;
            return to.sqrMagnitude > 1e-4f ? to : (Vector3?)null;
        }
    }

    [Serializable]
    [StrandType("Toward The Pointer", Icon = "mouse-pointer-2", Order = 3,
        Description = "Faces where the mouse points on the ground (twin-stick and top-down games).")]
    public sealed class RotationPointer : CharacterRotation
    {
        [Tooltip("What counts as ground.")]
        public LayerMask ground = ~0;

        public override Vector3? Facing(StrandCharacter character, CharacterState state, Vector3 moving)
        {
            if (!CharacterPointer.OnGround(character, ground, out var point)) return null;
            var to = point - character.transform.position;
            to.y = 0;
            return to.sqrMagnitude > 0.01f ? to : (Vector3?)null;
        }
    }

    [Serializable]
    [StrandType("Tank", Icon = "rotate-cw", Order = 4,
        Description = "Turns with the player's left and right input. Goes with the Tank player; with others it does not turn.")]
    public sealed class RotationTank : CharacterRotation
    {
        [Tooltip("Degrees per second at full input.")]
        [Min(0f)] public float turnSpeed = 150f;

        public override Vector3? Facing(StrandCharacter character, CharacterState state, Vector3 moving)
        {
            float turn = state.Player ? character.Player.Turn : 0f;
            if (Mathf.Abs(turn) < 0.01f) return null;
            return Quaternion.Euler(0, turn * turnSpeed * Time.deltaTime, 0) * character.transform.forward;
        }
    }
}
