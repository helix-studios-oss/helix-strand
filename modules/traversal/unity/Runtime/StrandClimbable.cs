#nullable enable
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// A ladder or a climbing wall. The object's position is the bottom of the climbing face, its up axis
    /// is the way up and its blue (forward) axis points out of the wall, toward the climber. Characters
    /// that walk into it climb it, and climb out on top onto what it leans on.
    /// </summary>
    [AddComponentMenu("Strand/Climbable")]
    [DisallowMultipleComponent]
    public sealed class StrandClimbable : StrandTraversable
    {
        [Tooltip("How high it goes, in meters.")]
        [SerializeField, Min(0.5f)] float height = 4f;

        [Tooltip("How wide the climbing face is. 0 is a ladder (straight up and down).")]
        [SerializeField, Min(0f)] float width = 0f;

        [Tooltip("Meters per second.")]
        [SerializeField, Min(0.1f)] float speed = 2f;

        public float Height { get => height; set => height = Mathf.Max(0.5f, value); }
        public float Width { get => width; set => width = Mathf.Max(0f, value); }
        public float Speed { get => speed; set => speed = Mathf.Max(0.1f, value); }

        public override Traversable Describe()
        {
            var t = transform;
            return new Traversable(gameObject, TraversalKind.Climb, P(t.position), P(t.position + t.up * height), P(t.forward))
            {
                Width = width, Speed = speed, AutoGrab = AutoGrab,
            };
        }

        void OnDrawGizmos()
        {
            var t = transform;
            Gizmos.color = new Color(0.98f, 0.75f, 0.14f);
            var right = t.right * (width / 2f);
            var top = t.position + t.up * height;
            Gizmos.DrawLine(t.position - right, top - right);
            Gizmos.DrawLine(t.position + right, top + right);
            Gizmos.DrawLine(top - right, top + right);
            Gizmos.DrawLine(t.position + t.up * (height / 2f), t.position + t.up * (height / 2f) + t.forward * 0.6f);
        }
    }
}
