#nullable enable
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// Added while playing to the Animator of a Strand Melee with weapons, because Unity sends the IK callback there:
    /// the hand reaches for the holster while drawing and putting the weapon away.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class StrandMeleeIK : MonoBehaviour
    {
        internal StrandMelee? Owner { get; set; }

        void OnAnimatorIK(int layerIndex)
        {
            if (Owner != null && Owner.isActiveAndEnabled) Owner.ApplyIK(GetComponent<Animator>());
        }
    }
}
