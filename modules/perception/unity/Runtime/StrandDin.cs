#nullable enable
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>A loud place (machines, a waterfall, a party): noises are heard less far inside its radius.</summary>
    [AddComponentMenu("Strand/Din")]
    [DisallowMultipleComponent]
    public sealed class StrandDin : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Meters around the object.")]
        float radius = 6f;

        [SerializeField, Range(0f, 1f), Tooltip("0 silent, 0.5 noises carry half as far, 1 nothing is heard. It fades out toward the edge.")]
        float din = 0.6f;

        public float Radius { get => radius; set => radius = Mathf.Max(0f, value); }
        public float Din { get => din; set => din = Mathf.Clamp01(value); }

        /// <summary>The din at a point: full inside 70% of the radius, fading to 0 at the edge.</summary>
        public float At(Vector3 point)
        {
            if (!isActiveAndEnabled || radius <= 0f) return 0f;
            float d = Vector3.Distance(transform.position, point) / radius;
            return d >= 1f ? 0f : din * Mathf.Clamp01((1f - d) / 0.3f);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.6f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
