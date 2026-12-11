#nullable enable
using UnityEngine;

namespace Strand.Modules.Behavior
{
    /// <summary>
    /// Draws a patrol route in the Scene view: its children are the stops, in order. Any object with
    /// children works as a route for Patrol; this component only makes it visible.
    /// </summary>
    [AddComponentMenu("Strand/Route")]
    public sealed class StrandRoute : MonoBehaviour
    {
        [SerializeField, Tooltip("Draws the line from the last stop back to the first (as Patrol in a loop walks).")]
        bool loop = true;

        [SerializeField, Tooltip("Color of the route in the Scene view.")]
        Color color = new Color(0.18f, 0.83f, 0.75f);

        public bool Loop { get => loop; set => loop = value; }

        void OnDrawGizmos()
        {
            int n = transform.childCount;
            if (n == 0) return;
            Gizmos.color = color;
            for (int i = 0; i < n; i++)
            {
                var at = transform.GetChild(i).position;
                Gizmos.DrawWireSphere(at + Vector3.up * 0.1f, 0.25f);
                if (i + 1 < n) Gizmos.DrawLine(at + Vector3.up * 0.1f, transform.GetChild(i + 1).position + Vector3.up * 0.1f);
            }
            if (loop && n > 2) Gizmos.DrawLine(transform.GetChild(n - 1).position + Vector3.up * 0.1f, transform.GetChild(0).position + Vector3.up * 0.1f);
        }
    }
}
