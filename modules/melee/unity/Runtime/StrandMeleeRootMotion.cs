#nullable enable
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// Added to the Animator of a Strand Melee only while an attack with Root Motion plays, because Unity sends the
    /// motion callback there: the clip's motion moves the fighter.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class StrandMeleeRootMotion : MonoBehaviour
    {
        internal StrandMelee? Owner { get; set; }

        void OnAnimatorMove()
        {
            if (Owner != null && Owner.isActiveAndEnabled) Owner.ApplyRootMotion(GetComponent<Animator>());
        }
    }
}
