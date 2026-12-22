#nullable enable
using System;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Interaction
{
    /// <summary>Who can use it and from where: the word shown, the range and the angle, where the user stands.</summary>
    [Serializable]
    [StrandSection(Icon = "hand", Title = "Use")]
    public sealed class InteractiveUsage
    {
        [Tooltip("The word shown to the player (When focused gives it). Empty: the type's own (Press, Pull, Pick up…).")]
        public string verb = "";

        [Tooltip("Characters can use it now. Set interactive enabled changes it while playing.")]
        public bool interactable = true;

        [Tooltip("Meters from the character's feet within which it can focus it.")]
        [Min(0.1f)] public float range = 1.6f;

        [Tooltip("Degrees in front of the character within which it can focus it.")]
        [Range(10f, 360f)] public float angle = 140f;

        [Tooltip("Meters in front of it where the character stands to use it: it walks there and turns first. Negative: the type's own (0.6 m; 0.45 m for pushing; 0 for seats and cover).")]
        public float approach = -1f;

        [Tooltip("The hand that reaches. Default: the type's own (the nearer hand; both for carrying, pushing and wheels). None: no hand reaches (talking to someone).")]
        public HandChoice hand = HandChoice.Default;

        [Tooltip("The Animator state (or trigger) the character plays while it reaches. Empty: none (the hand reaches with IK).")]
        public string animation = "";

        public enum HandChoice { Default, Nearer, Left, Right, Both, None }
    }

    /// <summary>Seconds the hand takes to reach it, stays on it and comes back. Off: the type's own.</summary>
    [Serializable]
    [StrandSection(Icon = "timer", Title = "Timing")]
    public sealed class InteractiveTiming
    {
        public bool enabled = false;

        [Min(0.01f)] public float reach = 0.5f;
        [Min(0f)] public float hold = 0.3f;
        [Min(0.01f)] public float back = 0.45f;
    }

    /// <summary>Where the hands go on it. Empty: its middle (one hand) or its sides (two hands).</summary>
    [Serializable]
    [StrandSection(Icon = "hand-grab", Title = "Hand Targets")]
    public sealed class InteractiveHands
    {
        [Tooltip("Where the left hand goes: its blue axis is where the fingers point, its green axis the back of the hand.")]
        public Transform? left;

        [Tooltip("Where the right hand goes.")]
        public Transform? right;

        [Tooltip("Without targets, two hands go this many meters to each side of its middle.")]
        [Min(0f)] public float spread = 0.25f;
    }

    /// <summary>The button that uses what the character has in focus (and lets go, and puts down).</summary>
    [Serializable]
    [StrandSection(Icon = "keyboard", Title = "Input")]
    public sealed class InteractorInput
    {
        [Tooltip("Pressed while the player controls the character: uses what it has in focus, lets go of what it holds, puts down what it carries.")]
        [StrandInput] public string interact = "<Keyboard>/e|<Gamepad>/buttonWest";
    }

    /// <summary>The hands reach with IK (a humanoid), and what is carried sits in the hands.</summary>
    [Serializable]
    [StrandSection(Icon = "hand", Title = "Hands")]
    public sealed class InteractorHands
    {
        public bool enabled = true;

        [Tooltip("The humanoid to pose. Empty: the Strand Character's Animator.")]
        public Animator? animator;

        [Tooltip("How much the hand also turns to the target's rotation (when it has one).")]
        [Range(0f, 1f)] public float rotation = 0.8f;

        [Tooltip("Where the elbows point, from the character: x out to the side, y up, z forwards (meters).")]
        public Vector3 elbowHint = new Vector3(0.6f, -0.3f, -0.4f);
    }

    /// <summary>Shows the focus in the Scene view and, while playing, writes the verb on screen (for testing).</summary>
    [Serializable]
    [StrandSection(Icon = "scan", Title = "Focus")]
    public sealed class InteractorFocus
    {
        [Tooltip("Writes the focused verb near the bottom of the screen while playing (a quick prompt for prototypes; use When focused for your own UI).")]
        public bool showPrompt = true;

        [Tooltip("The key named in the prompt.")]
        public string promptKey = "E";
    }
}
