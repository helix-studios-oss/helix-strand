#nullable enable
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// An edge to hang from. The object's position is the middle of the edge, its red (right) axis runs
    /// along it and its blue (forward) axis points out, over the drop. Characters that fall past it grab it,
    /// shimmy sideways, climb up with up or jump, and drop with down or crouch.
    /// </summary>
    [AddComponentMenu("Strand/Ledge")]
    [DisallowMultipleComponent]
    public sealed class StrandLedge : StrandTraversable
    {
        [Tooltip("How long the edge is, in meters.")]
        [SerializeField, Min(0.2f)] float length = 4f;

        [Tooltip("Shimmy speed, in meters per second.")]
        [SerializeField, Min(0.1f)] float speed = 1.5f;

        public float Length { get => length; set => length = Mathf.Max(0.2f, value); }
        public float Speed { get => speed; set => speed = Mathf.Max(0.1f, value); }

        public override Traversable Describe()
        {
            var t = transform;
            var half = t.right * (length / 2f);
            return new Traversable(gameObject, TraversalKind.Hang, P(t.position - half), P(t.position + half), P(t.forward))
            {
                Speed = speed, AutoGrab = AutoGrab,
            };
        }

        void OnDrawGizmos()
        {
            var t = transform;
            Gizmos.color = new Color(0.98f, 0.75f, 0.14f);
            var half = t.right * (length / 2f);
            Gizmos.DrawLine(t.position - half, t.position + half);
            Gizmos.DrawLine(t.position, t.position + t.forward * 0.4f);
        }
    }
}
