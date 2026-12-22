#nullable enable
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// Says what this object (and its children) is made of: bullets landing on it show and sound as its Surface Type
    /// does, and When a shot hits gets its name as "surface".
    /// </summary>
    [AddComponentMenu("Strand/Surface")]
    [DisallowMultipleComponent]
    public sealed class StrandSurface : MonoBehaviour
    {
        [Tooltip("What it is made of (a Strand Surface Type asset).")]
        [SerializeField] StrandSurfaceType? type = null;

        public StrandSurfaceType? Type { get => type; set => type = value; }
    }
}
