#nullable enable
using UnityEngine;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// Added while playing to a Strand Rider's Animator, because Unity sends the IK callback there: the feet go to
    /// the stirrups and the hands to the reins while it rides.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class StrandRiderIK : MonoBehaviour
    {
        internal StrandRider? Owner { get; set; }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex == 0 && Owner != null && Owner.isActiveAndEnabled) Owner.ApplyIK(GetComponent<Animator>());
        }
    }
}
