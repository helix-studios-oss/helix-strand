#nullable enable
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// Colliders that let part of a sight line or a sound through instead of stopping it: glass (seen through,
    /// muffles sound), a hedge or a curtain (hides, lets sound through). Without one, a collider blocks sight
    /// and muffles sound like a wall.
    /// </summary>
    [AddComponentMenu("Strand/Obstruction")]
    [DisallowMultipleComponent]
    public sealed class StrandObstruction : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("How much of the view gets through: 1 clear glass, 0.3 a hedge, 0 a wall.")]
        float sight = 1f;

        [SerializeField, Range(0f, 1f), Tooltip("How much of a sound gets through: 1 a curtain, 0.35 a wall (the default for any collider).")]
        float sound = 0.6f;

        public float Sight { get => sight; set => sight = Mathf.Clamp01(value); }
        public float Sound { get => sound; set => sound = Mathf.Clamp01(value); }
    }
}
