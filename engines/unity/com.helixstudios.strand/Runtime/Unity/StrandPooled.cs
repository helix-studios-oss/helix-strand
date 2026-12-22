#nullable enable
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>Added by <see cref="StrandPool"/> to the copies it makes: Destroy gives them back instead.</summary>
    [AddComponentMenu("")]
    public sealed class StrandPooled : MonoBehaviour
    {
        public GameObject? prefab;
    }
}
