#nullable disable
using System;
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>What a target is measured from. Each is a frame that faces the way the character does when it stands straight.</summary>
    public enum OverlayAnchor
    {
        /// <summary>The middle of the line between the shoulders, turning with the chest.</summary>
        Chest = 0,
        Head = 1,
        Hips = 2,
        /// <summary>The shoulder of the same side, turning with the chest.</summary>
        Shoulder = 3,
        /// <summary>What is carried: the hand goes to a point of it. In its own axes and its own size.</summary>
        Prop = 4,
    }

    /// <summary>Who carries the object of an overlay.</summary>
    public enum OverlayCarry
    {
        RightHand = 0,
        LeftHand = 1,
        /// <summary>It is held against the body (in front of the chest, on a shoulder, before the eyes) and the hands go to it.</summary>
        Body = 2,
    }

    /// <summary>Where one hand goes, solved with IK: no clip needed.</summary>
    [Serializable]
    public sealed class OverlayHand
    {
        public bool Use;
        public OverlayAnchor Anchor = OverlayAnchor.Chest;
        [Tooltip("Where the wrist goes, from the anchor: x to the character's right, y up, z forwards. Metres for a character 1.8 m tall; " +
                 "from a prop, in the prop's own axes.")]
        public Vector3 Position;
        [Tooltip("Which way the fingers point and which way the palm faces, in the anchor's frame.")]
        public Vector3 Fingers = Vector3.forward;
        public Vector3 Palm = Vector3.down;
        [Tooltip("Which way the elbow points, in the character's frame.")]
        public Vector3 Elbow = new Vector3(0f, -1f, -0.3f);
        [Tooltip("Degrees the fingers close, added to what the animation does.")]
        [Range(-30f, 90f)] public float Curl = 40f;
    }

    /// <summary>One way of holding an overlay: the hands, the object and how the body leans.</summary>
    [Serializable]
    public sealed class OverlayPose
    {
        public OverlayHand RightHand = new OverlayHand();
        public OverlayHand LeftHand = new OverlayHand();

        [Header("What it carries")]
        [Tooltip("Carried on the body: what its place is measured from.")]
        public OverlayAnchor PropAnchor = OverlayAnchor.Chest;
        [Tooltip("Carried in a hand, in the hand's frame: x along the fingers, y out of the back of the hand, z towards the thumb " +
                 "(right hand; away from it in the left). Carried on the body, in the anchor's frame.")]
        public Vector3 PropPosition;
        public Vector3 PropRotation;

        [Header("Body")]
        [Tooltip("Degrees the spine leans, spread over its bones: x forwards, y turning to its right, z to its left side.")]
        public Vector3 SpineLean;
        public Vector3 HeadLean;
    }
}
