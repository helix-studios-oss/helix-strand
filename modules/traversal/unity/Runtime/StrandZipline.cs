#nullable enable
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// A line to slide along, from this object's position to the End object. Characters that jump into it
    /// grab it and ride it to the end; jump lets go with a hop, crouch drops.
    /// </summary>
    [AddComponentMenu("Strand/Zip Line")]
    [DisallowMultipleComponent]
    public sealed class StrandZipline : StrandTraversable
    {
        [Tooltip("Where the line ends.")]
        [SerializeField] Transform? end = null;

        [Tooltip("Meters per second.")]
        [SerializeField, Min(0.5f)] float speed = 10f;

        public Transform? End { get => end; set => end = value; }
        public float Speed { get => speed; set => speed = Mathf.Max(0.5f, value); }

        public override Traversable Describe()
        {
            var a = transform.position;
            var b = end != null ? end.position : a + transform.forward * 10f;
            return new Traversable(gameObject, TraversalKind.Zipline, P(a), P(b), P(b - a)) { Speed = speed, AutoGrab = AutoGrab };
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.98f, 0.75f, 0.14f);
            var a = transform.position;
            Gizmos.DrawLine(a, end != null ? end.position : a + transform.forward * 10f);
        }
    }
}
