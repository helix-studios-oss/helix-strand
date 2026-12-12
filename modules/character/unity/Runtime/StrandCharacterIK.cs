#nullable enable
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// Added while playing to the Animator of a Strand Character, because Unity sends the IK callback there:
    /// it applies the character's Look At and Feet On Ground.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class StrandCharacterIK : MonoBehaviour
    {
        internal StrandCharacter? Owner { get; set; }

        void OnAnimatorIK(int layerIndex)
        {
            if (Owner != null && Owner.isActiveAndEnabled) Owner.ApplyIK(GetComponent<Animator>());
        }
    }
}
