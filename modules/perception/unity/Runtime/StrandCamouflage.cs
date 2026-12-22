#nullable enable
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// A hiding place (tall grass, a bush, a dark alcove): targets inside its colliders are harder to see. Its
    /// colliders are usually triggers, so they do not block walking.
    /// </summary>
    [AddComponentMenu("Strand/Camouflage")]
    [DisallowMultipleComponent]
    public sealed class StrandCamouflage : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("Multiplies how visible a target inside is: 0.3 is a good bush, 0 hides it completely.")]
        float visibility = 0.3f;

        [SerializeField, Tooltip("Only while crouching (with a Strand Character), like tall grass.")]
        bool crouchedOnly = false;

        Collider[] colliders = System.Array.Empty<Collider>();

        public float Visibility { get => visibility; set => visibility = Mathf.Clamp01(value); }
        public bool CrouchedOnly { get => crouchedOnly; set => crouchedOnly = value; }

        void OnEnable() => colliders = GetComponentsInChildren<Collider>();

        /// <summary>True when a point is inside one of its colliders.</summary>
        public bool Contains(Vector3 point)
        {
            foreach (var c in colliders)
            {
                if (c == null || !c.enabled) continue;
                if (!c.bounds.Contains(point)) continue;
                if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider m && m.convex))
                {
                    if ((c.ClosestPoint(point) - point).sqrMagnitude < 0.0001f) return true;
                }
                else return true;
            }
            return false;
        }
    }
}
