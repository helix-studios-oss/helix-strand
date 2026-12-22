#nullable enable
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// Changes how much a light counts for the Perception module. Every enabled Light lights targets up already
    /// (through its range, cone and walls); add this to make one count more or less, or not at all.
    /// </summary>
    [AddComponentMenu("Strand/Luminance")]
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class StrandLuminance : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Multiplies the light it gives to targets: 0 does not count (a decorative light), 2 counts double.")]
        float weight = 1f;

        public float Weight { get => weight; set => weight = Mathf.Max(0f, value); }
    }
}
