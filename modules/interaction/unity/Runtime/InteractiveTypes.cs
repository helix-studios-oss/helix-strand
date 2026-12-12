#nullable enable
using System;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Interaction
{
    /// <summary>
    /// What a Strand Interactive is: a button, a switch, something to pick up… Pick it in the Inspector; add your
    /// own by deriving from it and marking it [Serializable] and [StrandType].
    /// </summary>
    [Serializable]
    public abstract class InteractiveType
    {
        public abstract InteractionKind Kind { get; }

        /// <summary>The way the user faces, from the object's blue axis (most point it out toward the user).</summary>
        public virtual Vector3 UserFacing(Transform t) => -t.forward;

        /// <summary>Where the hands go (or the seat, or the cover spot) when no hand targets are set.</summary>
        public virtual Vector3 Point(Transform t) => t.position;

        /// <summary>Fills in what the type adds.</summary>
        public virtual void Fill(Interactive item) { }
    }

    [Serializable]
    [StrandType("Use", Icon = "hand", Order = 0, Description = "Reach it and use it: a lock, a terminal, a lid. When used fires on its own Events.")]
    public sealed class InteractiveUse : InteractiveType
    {
        public override InteractionKind Kind => InteractionKind.Use;
    }

    [Serializable]
    [StrandType("Button", Icon = "circle-dot", Order = 1, Description = "A quick press with the nearer hand. The blue axis points out of the wall, toward who presses it.")]
    public sealed class InteractiveButton : InteractiveType
    {
        public override InteractionKind Kind => InteractionKind.Button;
    }

    [Serializable]
    [StrandType("Switch", Icon = "toggle-right", Order = 2, Description = "A lever or switch: each use flips it on or off. A handle turns between two angles to show it.")]
    public sealed class InteractiveSwitch : InteractiveType
    {
        [Tooltip("It starts on.")]
        public bool on = false;

        [Tooltip("A part that turns to show the state (the lever's arm). Empty: nothing moves.")]
        public Transform? handle;

        [Tooltip("The handle's local rotation when off and when on (degrees).")]
        public Vector3 offAngles = new Vector3(-35f, 0f, 0f);
        public Vector3 onAngles = new Vector3(35f, 0f, 0f);

        [Tooltip("Seconds the handle takes to move.")]
        [Min(0f)] public float turnTime = 0.3f;

        public override InteractionKind Kind => InteractionKind.Switch;
    }

    [Serializable]
    [StrandType("Wheel", Icon = "rotate-ccw", Order = 3, Description = "A wheel or valve: both hands stay on it while it turns. A part spins while it is used.")]
    public sealed class InteractiveWheel : InteractiveType
    {
        [Tooltip("The part that spins (the wheel). Empty: nothing moves.")]
        public Transform? wheel;

        [Tooltip("Degrees per second it spins while held, about its own blue axis.")]
        public float speed = 180f;

        public override InteractionKind Kind => InteractionKind.Wheel;
    }

    [Serializable]
    [StrandType("Pick Up", Icon = "hand-grab", Order = 4, Description = "Picked up with one hand and carried in it; the interact button puts it down in front.")]
    public sealed class InteractivePick : InteractiveType
    {
        [Tooltip("Where it sits in the hand: offset and rotation from the hand bone.")]
        public Vector3 gripOffset = new Vector3(0f, 0.05f, 0.05f);
        public Vector3 gripRotation = Vector3.zero;

        public override InteractionKind Kind => InteractionKind.Pick;
        public override Vector3 UserFacing(Transform t) => Vector3.zero;
    }

    [Serializable]
    [StrandType("Carry", Icon = "package", Order = 5, Description = "Lifted with both hands and carried in front of the chest; the interact button puts it down. Set hand targets on its sides.")]
    public sealed class InteractiveCarry : InteractiveType
    {
        [Tooltip("Where it is held, from the character's feet: x right, y up, z forwards (meters).")]
        public Vector3 holdAt = new Vector3(0f, 1.05f, 0.45f);

        public override InteractionKind Kind => InteractionKind.Carry;
        public override Vector3 UserFacing(Transform t) => Vector3.zero;
    }

    [Serializable]
    [StrandType("Push", Icon = "move", Order = 6, Description = "Pushed and pulled along its blue axis (pointing out of the side the character pushes from). Jump or the interact button lets go.")]
    public sealed class InteractivePush : InteractiveType
    {
        [Tooltip("Meters per second while pushing or pulling.")]
        [Min(0.1f)] public float speed = 1.2f;

        [Tooltip("Meters from its origin to the face the character pushes (along the blue axis).")]
        [Min(0f)] public float face = 0.5f;

        [Tooltip("Meters above its origin where the hands go.")]
        public float handHeight = 0.8f;

        public override InteractionKind Kind => InteractionKind.Push;
        public override Vector3 Point(Transform t) => t.position + t.forward * face + Vector3.up * handHeight;
        public override void Fill(Interactive item) => item.PushSpeed = speed;
    }

    [Serializable]
    [StrandType("Seat", Icon = "armchair", Order = 7, Description = "Sat on until jump or the interact button stands the character up. The blue axis is the way the sitter faces.")]
    public sealed class InteractiveSeat : InteractiveType
    {
        [Tooltip("The Animator bool set while sitting. Empty: none.")]
        public string sitParameter = "Sit";

        public override InteractionKind Kind => InteractionKind.Seat;
        public override Vector3 UserFacing(Transform t) => t.forward;
    }

    [Serializable]
    [StrandType("Cover", Icon = "brick-wall", Order = 8, Description = "Taken cover behind: the character stays there, hidden, until it pulls back, jumps or presses the interact button. The blue axis points out of the wall toward where the character hides.")]
    public sealed class InteractiveCover : InteractiveType
    {
        [Tooltip("Low cover: the character crouches behind it.")]
        public bool crouch = true;

        [Tooltip("Meters from the wall where the character stands.")]
        [Min(0f)] public float standOff = 0.45f;

        public override InteractionKind Kind => InteractionKind.Cover;
        public override Vector3 Point(Transform t) => t.position + t.forward * standOff;
        public override void Fill(Interactive item) => item.Crouch = crouch;
    }
}
