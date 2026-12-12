#nullable enable
using System;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>One weapon of a Strand Melee: its combo and timings, and the model that moves between the hand and its holster.</summary>
    [Serializable]
    public sealed class StrandMeleeWeapon
    {
        [Tooltip("Its name, for Draw weapon, Switch weapon and the Triggers' weapon filter.")]
        public string name = "Sword";

        [Tooltip("Its combo. Empty: the Attacks section.")]
        public List<MeleeAttack> attacks = new List<MeleeAttack>();

        [Tooltip("Seconds taking it out takes.")]
        [Min(0f)] public float drawSeconds = 0.26f;

        [Tooltip("Seconds putting it away takes.")]
        [Min(0f)] public float sheatheSeconds = 0.55f;

        [Tooltip("How far into taking it out (0 to 1) it moves from the holster to the hand. 0: at once.")]
        [Range(0f, 1f)] public float grabAt = 0f;

        [Tooltip("How far into putting it away (0 to 1) it leaves the hand for the holster.")]
        [Range(0f, 1f)] public float releaseAt = 0.55f;

        [Tooltip("The weapon's model (its pivot is the grip). Empty: nothing moves (an unarmed style).")]
        public Transform? model;

        [Tooltip("Where it hangs while put away (a child of the spine or the hips). Empty: the model hides while away.")]
        public Transform? holster;

        [Tooltip("The hand that holds it (on a humanoid).")]
        public HumanBodyBones hand = HumanBodyBones.RightHand;

        [Tooltip("Where it sits in the hand instead of the hand bone. Empty: the hand bone, with the grip offset below.")]
        public Transform? handSocket;

        [Tooltip("The grip's position and rotation in the hand bone.")]
        public Vector3 gripPosition = Vector3.zero;
        public Vector3 gripRotation = Vector3.zero;

        /// <summary>Its numbers, for the Melee module.</summary>
        public MeleeWeapon Build()
        {
            var w = new MeleeWeapon
            {
                Name = name,
                DrawSeconds = drawSeconds,
                SheatheSeconds = sheatheSeconds,
                GrabAt = grabAt,
                ReleaseAt = releaseAt,
            };
            foreach (var a in attacks) if (a != null) w.Attacks.Add(a.Clone());
            return w;
        }
    }

    /// <summary>The weapons a fighter draws, puts away and switches between.</summary>
    [Serializable]
    [StrandSection(Icon = "sword", Title = "Weapons")]
    public sealed class MeleeWeapons
    {
        [Tooltip("Weapons it can draw and switch between. Empty: the Attacks section is always in hand (fists, a fixed sword).")]
        public List<StrandMeleeWeapon> weapons = new List<StrandMeleeWeapon>();

        [Tooltip("Starts with its first weapon in hand. Off: put away.")]
        public bool startDrawn = false;

        [Tooltip("Attacking or blocking with the weapon put away takes it out first.")]
        public bool autoDraw = true;

        [Tooltip("Seconds without attacking or blocking before the weapon goes back by itself. 0: never.")]
        [Min(0f)] public float sheatheAfter = 1.8f;

        [Tooltip("The same while another fighter is near. 0: never while one is.")]
        [Min(0f)] public float sheatheAfterInCombat = 6f;

        [Tooltip("Meters within which another fighter counts as near.")]
        [Min(0f)] public float threatRadius = 8f;

        [Tooltip("The hand reaches for the holster while drawing and putting away (hand IK), for models without draw animations. Needs IK Pass on the Animator layer.")]
        public bool handIK = true;

        [Range(0f, 1f)] public float ikWeight = 1f;
    }

    /// <summary>The Animator states and parameters a fighter plays; missing ones are skipped.</summary>
    [Serializable]
    [StrandSection(Icon = "clapperboard", Title = "Animation")]
    public sealed class MeleeAnimation
    {
        public bool enabled = true;

        [Tooltip("The Animator. Empty: the first one on this object or its children.")]
        public Animator? animator;

        [Tooltip("Each attack plays the Animator state named like it, after this prefix (\"Slash\", \"Sword Slash\"). Fit the state's speed to the attack's wind-up, active and recovery.")]
        public string attackPrefix = "";

        [Tooltip("A counter plays this state when the Animator has it; otherwise the attack's own.")]
        public string counterState = "Counter";

        [Tooltip("A Bool parameter set while the guard is up.")]
        public string blockingBool = "Blocking";

        [Tooltip("State played when the fighter is staggered (hit, parried).")]
        public string hitState = "Hit React";

        [Tooltip("State played when the fighter parries a hit (the guard catches it in its window).")]
        public string parryState = "Parry";

        [Tooltip("State played when the raised guard stops a hit. Empty or missing: the guard just stays up.")]
        public string blockHitState = "Block Hit";

        [Tooltip("States played while drawing and putting the weapon away; when the Animator has them the hand IK stays off.")]
        public string drawState = "Draw";
        public string sheatheState = "Sheathe";

        [Tooltip("State the attack layer goes back to when an attack ends (an empty state of an override layer). Missing: the attack's own exit.")]
        public string endState = "Empty";

        [Tooltip("Seconds each cross-fade takes.")]
        [Min(0f)] public float fade = 0.1f;
    }
}
