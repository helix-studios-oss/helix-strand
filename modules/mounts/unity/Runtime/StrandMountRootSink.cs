#nullable enable
using UnityEngine;

namespace Strand.Modules.Mounts
{
    /// <summary>Added while playing to a mount's Animator: the root motion of its clips is dropped (the mount's body moves itself).</summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class StrandMountRootSink : MonoBehaviour
    {
        void OnAnimatorMove() { }
    }
}
