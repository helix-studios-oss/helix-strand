#nullable enable
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// One attack as an asset, to share between fighters and weapons: its timings, reach, damage, the button and the
    /// attack it follows (the combo tree), charge, cancel windows, lunge, hit pause, poise and guard damage, and the
    /// Animator state it plays. Add it to a Strand Melee's Skills or a weapon's Skills; what happens when it starts,
    /// hits and ends goes in Events (When it attacks, When its attack hits, When its attack ends, filtered by its name).
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Melee/Skill", fileName = "Melee Skill", order = 50)]
    [Icon("Packages/com.helixstudios.strand.melee/Editor/StrandIcons/sword.png")]
    public sealed class StrandMeleeSkill : ScriptableObject
    {
        [SerializeField] MeleeAttack attack = new MeleeAttack { Name = "" };

        /// <summary>The attack (its name empty: the asset's name).</summary>
        public MeleeAttack Attack => attack;

        /// <summary>A copy for the Melee module, named after the asset when its own name is empty.</summary>
        public MeleeAttack Build()
        {
            var a = attack.Clone();
            if (string.IsNullOrWhiteSpace(a.Name)) a.Name = name;
            return a;
        }
    }
}
