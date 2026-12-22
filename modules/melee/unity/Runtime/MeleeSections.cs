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

        [Tooltip("Skill assets (Create > Strand > Melee > Skill) added to its combo after the attacks above.")]
        public List<StrandMeleeSkill> skills = new List<StrandMeleeSkill>();

        [Tooltip("The blade, in the model's space, from its base to its tip, for attacks that hit with the blade (Sweep). Both zero: the model's longest side.")]
        public Vector3 bladeBase = Vector3.zero;
        public Vector3 bladeTip = Vector3.zero;

        [Tooltip("How thick the blade is for Sweep attacks, in meters (a radius around its line).")]
        [Min(0.01f)] public float bladeRadius = 0.08f;

        [Tooltip("A trail behind the blade's tip while it strikes.")]
        public bool trail = false;
        public Color trailColor = new Color(1f, 1f, 1f, 0.55f);
        [Min(0.01f)] public float trailSeconds = 0.12f;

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
            foreach (var s in skills) if (s != null) w.Attacks.Add(s.Build());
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

    /// <summary>Sounds and effects of a fighter's attacks: swing, hit, blocked and parried.</summary>
    [Serializable]
    [StrandSection(Icon = "volume-2", Title = "Feedback")]
    public sealed class MeleeFeedback
    {
        [Tooltip("Played when a strike begins (hit or miss).")]
        public AudioClip? swing;

        [Tooltip("Played where its attack hits for damage.")]
        public AudioClip? hit;

        [Tooltip("Played when its guard stops an attack.")]
        public AudioClip? blocked;

        [Tooltip("Played where it parries an attack.")]
        public AudioClip? parried;

        [Range(0f, 1f)] public float volume = 0.8f;

        [Tooltip("Spawned where its attack hits for damage, turned along the blow.")]
        public GameObject? hitEffect;

        [Tooltip("Spawned where its guard stops an attack.")]
        public GameObject? blockedEffect;

        [Tooltip("Spawned where it parries an attack.")]
        public GameObject? parriedEffect;

        [Tooltip("Seconds the effects live.")]
        [Min(0.1f)] public float effectSeconds = 2f;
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

        [Tooltip("State played when the fighter is staggered (hit, parried) and none of the ones below fits.")]
        public string hitState = "Hit React";

        [Tooltip("States played when a hit staggers it, by the side it came from; a heavy hit (Heavy Force) plays Hit Heavy. Missing ones: Hit State.")]
        public string hitFront = "Hit Front";
        public string hitBack = "Hit Back";
        public string hitLeft = "Hit Left";
        public string hitRight = "Hit Right";
        public string hitHeavy = "Hit Heavy";

        [Tooltip("State played when its guard breaks.")]
        public string guardBreakState = "Guard Break";

        [Tooltip("State played while it charges an attack: the attack's own state + \" Charge\" when the Animator has it, else this one.")]
        public string chargeState = "Charge";

        [Tooltip("States played by an execution or a grab: Execute by the one doing it, Executed by its target (when the target has an Animator).")]
        public string executeState = "Execute";
        public string executedState = "Executed";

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
