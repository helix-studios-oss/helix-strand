#nullable enable
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// How a target (the player) is perceived: how visible it is, how loud its steps are and whether it leaves a
    /// scent trail. Without one a target is seen normally, its steps are heard when it has a Strand Character and
    /// it leaves no scent.
    /// </summary>
    [AddComponentMenu("Strand/Stealth")]
    [DisallowMultipleComponent]
    public sealed class StrandStealth : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Multiplies how easy it is to see: 0.5 for a dark suit, 0 invisible. Crouching, standing still and camouflage lower it further.")]
        float visibility = 1f;

        [SerializeField, Min(0f), Tooltip("Multiplies how far its footsteps are heard (a Strand Character's walk 4 m, run 8 m, sprint 12 m, crouch 1.5 m). 0 is silent.")]
        float loudness = 1f;

        [Header("Scent")]
        [SerializeField, Tooltip("Leaves a trail guards with smell can follow.")]
        bool scent = false;

        [SerializeField, Min(0.05f), Tooltip("Seconds between two points of the trail.")]
        float scentEvery = 0.5f;

        [SerializeField, Min(0f), Tooltip("Seconds a point of the trail lasts before it fades away.")]
        float scentLasts = 20f;

        public float Visibility { get => visibility; set => visibility = Mathf.Max(0f, value); }
        public float Loudness { get => loudness; set => loudness = Mathf.Max(0f, value); }
        public bool Scent { get => scent; set => scent = value; }
        public float ScentEvery { get => scentEvery; set => scentEvery = Mathf.Max(0.05f, value); }
        public float ScentLasts { get => scentLasts; set => scentLasts = Mathf.Max(0f, value); }
    }
}
