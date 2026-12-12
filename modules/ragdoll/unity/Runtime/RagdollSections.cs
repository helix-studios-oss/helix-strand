#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Ragdoll
{
    /// <summary>The bodies: built at start on the humanoid, or the ones already under the model.</summary>
    [Serializable]
    [StrandSection(Icon = "bone", Title = "Body")]
    public sealed class RagdollBodySection
    {
        public enum Source { BuildAtStart, UseExisting }

        [Tooltip("Build at Start: eleven bodies with capsules and joints on the humanoid's hips, chest, head, arms and legs. Use Existing: the Rigidbodies already on its bones (the Strand Character's Build Ragdoll button).")]
        public Source source = Source.BuildAtStart;

        [Tooltip("The humanoid. Empty: the Strand Character's Animator.")]
        public Animator? animator;

        [Tooltip("Mass of the whole body, kg (Build at Start).")]
        [Min(1f)] public float mass = 78f;

        [Tooltip("Ground the fallen body lies on, to stand the character on when it gets up.")]
        public LayerMask ground = 1;

        [Tooltip("While limp, the character (and the camera that follows it) moves with the body. Needs the Animator on a child of the character.")]
        public bool followBody = true;
    }

    /// <summary>How hard a hit must be to swing a limb or knock the body down.</summary>
    [Serializable]
    [StrandSection(Icon = "zap", Title = "Reactions")]
    public sealed class RagdollReactions
    {
        [Tooltip("A hit at least this strong (impulse, kg·m/s) knocks the whole body down.")]
        [Min(0f)] public float fullImpulse = 260f;

        [Tooltip("A hit at least this strong swings the limb nearest to it.")]
        [Min(0f)] public float partialImpulse = 40f;

        [Tooltip("Seconds a limb swings before the animation takes it back.")]
        [Min(0.05f)] public float swingSeconds = 0.55f;

        [Tooltip("Seconds of the blend that gives a swinging limb back to the animation.")]
        [Min(0.01f)] public float swingBlend = 0.3f;

        [Tooltip("A landing at least this fast (m/s) knocks the character down. 0: landings never do.")]
        [Min(0f)] public float landingSpeed = 0f;
    }

    /// <summary>When the fallen body counts as still and may get up.</summary>
    [Serializable]
    [StrandSection(Icon = "hourglass", Title = "On The Ground")]
    public sealed class RagdollGround
    {
        [Tooltip("The body gets up by itself once still. Off: only the Get up Instruction does it.")]
        public bool autoGetUp = true;

        [Tooltip("Below this speed (m/s) the body counts as still.")]
        [Min(0f)] public float settleSpeed = 0.35f;

        [Tooltip("Seconds it must stay still before it gets up.")]
        [Min(0f)] public float settleSeconds = 0.9f;

        [Tooltip("A fall lasts at least this long.")]
        [Min(0f)] public float minSeconds = 1.2f;

        [Tooltip("After this long it gets up even if it still slides.")]
        [Min(0f)] public float maxSeconds = 5f;
    }

    /// <summary>The get-up: the Animator states it plays and how long it holds the character.</summary>
    [Serializable]
    [StrandSection(Icon = "arrow-up", Title = "Get Up")]
    public sealed class RagdollGetUp
    {
        [Tooltip("Animator state played when it gets up from its back. Missing states are skipped.")]
        public string fromBack = "Get Up Back";

        [Tooltip("Animator state played when it gets up from its belly.")]
        public string fromBelly = "Get Up Belly";

        [Tooltip("Seconds of the blend from the pose the body was left in into the animation.")]
        [Min(0.05f)] public float blend = 0.6f;

        [Tooltip("Seconds the character is held still while it gets up (the length of the get-up animation).")]
        [Min(0f)] public float holdSeconds = 1.6f;
    }
}
