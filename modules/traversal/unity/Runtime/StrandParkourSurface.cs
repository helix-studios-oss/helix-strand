#nullable enable
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// A level designer's hint on an obstacle for Strand Parkour: vault it, long-vault it, slide under it, only climb
    /// it, or no parkour at all. Without it the obstacle's shape decides. Put it on the collider or a parent.
    /// </summary>
    [AddComponentMenu("Strand/Parkour Surface")]
    [DisallowMultipleComponent]
    public sealed class StrandParkourSurface : MonoBehaviour
    {
        [Tooltip("Auto: its shape decides.")]
        [SerializeField] SurfaceHint hint = SurfaceHint.Auto;

        public SurfaceHint Hint { get => hint; set => hint = value; }

        public static SurfaceHint HintOf(Collider? collider)
        {
            if (collider == null) return SurfaceHint.Auto;
            var s = collider.GetComponentInParent<StrandParkourSurface>();
            return s != null && s.isActiveAndEnabled ? s.hint : SurfaceHint.Auto;
        }
    }
}
