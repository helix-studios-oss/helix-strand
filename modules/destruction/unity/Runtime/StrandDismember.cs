#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("HelixStudios.Strand.Destruction.Melee")]

namespace Strand.Modules.Destruction
{
    /// <summary>
    /// Lets a humanoid character lose limbs: its head, arms, forearms, legs and shins. Hits from Strand Guns and Strand
    /// Melee (or the Sever a limb Instruction) wound the limb they land on until it comes off; the model is cut along
    /// its own skin weights, the limb flies away as a piece with physics, and the cut is capped and bleeds. Losing a lethal
    /// limb empties the character's Strand Stats health. Mend limbs puts them all back. Works on any humanoid model
    /// (modular ones too: every skinned mesh is cut), without Read/Write.
    /// </summary>
    [AddComponentMenu("Strand/Dismember")]
    [Icon("Packages/com.helixstudios.strand.destruction/Editor/StrandIcons/strand-dismember.png")]
    [DisallowMultipleComponent]
    public sealed class StrandDismember : MonoBehaviour
    {
        [SerializeField] DismemberLimbs limbs = new DismemberLimbs();
        [SerializeField] DismemberHits hits = new DismemberHits();
        [SerializeField] DismemberPieces pieces = new DismemberPieces();
        [SerializeField] DismemberGore gore = new DismemberGore();

        LimbCutter? cutter;
        bool tried;

        public DismemberLimbs Limbs => limbs;
        public DismemberHits Hits => hits;
        public DismemberPieces Pieces => pieces;
        public DismemberGore Gore => gore;

        /// <summary>The humanoid: the Limbs section's, else the Animator below this object.</summary>
        public Animator? FindAnimator() => limbs.animator != null ? limbs.animator : GetComponentInChildren<Animator>();

        /// <summary>The limbs it has lost (while playing).</summary>
        public Destruction.Limbs Severed => cutter?.Severed ?? Destruction.Limbs.None;

        internal DismemberRules Rules() => new DismemberRules
        {
            Allowed = limbs.severable,
            Lethal = limbs.lethal,
            When = hits.when,
            LimbHealth = hits.limbHealth,
            Chance = hits.chance,
        };

        /// <summary>The cutter, made the first time it is needed (null: not a humanoid).</summary>
        internal LimbCutter? Cutter
        {
            get
            {
                if (cutter == null && !tried)
                {
                    tried = true;
                    cutter = LimbCutter.For(this);
                }
                return cutter;
            }
        }

        // After the Animator: cut limbs stay folded.
        void LateUpdate() => cutter?.Hold();
    }

    /// <summary>Which limbs can come off, and which kill.</summary>
    [Serializable]
    [StrandSection(Icon = "bone", Title = "Limbs")]
    public sealed class DismemberLimbs
    {
        [Tooltip("The limbs hits can cut off. An arm takes its forearm along, a leg its shin.")]
        public Limbs severable = Destruction.Limbs.All;

        [Tooltip("Losing one of these kills it: its Strand Stats health drops to 0 (so its death Events run).")]
        public Limbs lethal = Destruction.Limbs.Head | Destruction.Limbs.LeftLeg | Destruction.Limbs.LeftShin | Destruction.Limbs.RightLeg | Destruction.Limbs.RightShin;

        [Tooltip("The humanoid model. Empty: the Animator below this object.")]
        public Animator? animator;
    }

    /// <summary>When hits cut.</summary>
    [Serializable]
    [StrandSection(Icon = "zap", Title = "Hits")]
    public sealed class DismemberHits
    {
        [Tooltip("Wounds: the damage each limb takes adds up, and at Limb Health it comes off. Killing Blow: only the hit that kills it (or any hit on the dead body) cuts the limb it lands on. Never: only the Sever a limb Instruction.")]
        public SeverWhen when = SeverWhen.Wounds;

        [Tooltip("Damage a limb takes before it comes off (Wounds).")]
        [Min(0f)] public float limbHealth = 40f;

        [Tooltip("The chance (0 to 1) that a hit that could cut does.")]
        [Range(0f, 1f)] public float chance = 1f;
    }

    /// <summary>The limbs that come off.</summary>
    [Serializable]
    [StrandSection(Icon = "boxes", Title = "Pieces")]
    public sealed class DismemberPieces
    {
        [Tooltip("Seconds a limb stays on the ground before it shrinks away. 0: it stays.")]
        [Min(0f)] public float lifetime = 15f;

        [Tooltip("Mass of the whole body, kg. Each limb weighs its share (a head about 7%).")]
        [Min(1f)] public float bodyMass = 75f;

        [Tooltip("How hard hits throw the limbs they cut off (times the hit's force).")]
        [Min(0f)] public float push = 1f;

        [Tooltip("Random spin of a limb that flies off, degrees per second.")]
        [Min(0f)] public float spin = 300f;
    }

    /// <summary>How a cut looks.</summary>
    [Serializable]
    [StrandSection(Icon = "heart-pulse", Title = "Gore")]
    public sealed class DismemberGore
    {
        [Tooltip("Colour of the blood and the cut. Oil black or spark yellow for robots.")]
        public Color blood = new Color(0.5f, 0.02f, 0.03f);

        [Tooltip("Drops of blood that spray from a cut. 0: none.")]
        [Min(0)] public int drops = 45;

        [Tooltip("Seconds the stump keeps dripping.")]
        [Min(0f)] public float bleedSeconds = 2f;

        [Tooltip("The material that closes the cut on the body and on the limb. Empty: a plain one of the blood's colour.")]
        public Material? cap;

        [Tooltip("Spawned at a cut, along the limb (your own blood or sparks). Empty: only the drops above.")]
        public GameObject? effect;
    }
}
