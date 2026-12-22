#nullable enable
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// An object guards notice when it is tampered with (Tamper with evidence): a door left open, a missing
    /// painting, a knocked-out guard. Saved by a Save State on the same object.
    /// </summary>
    [AddComponentMenu("Strand/Evidence")]
    [DisallowMultipleComponent]
    public sealed class StrandEvidence : MonoBehaviour
    {
        [SerializeField, Tooltip("Starts tampered with: guards notice it as soon as they see it.")]
        bool tampered = false;

        /// <summary>Whether it is tampered with (while playing, the module's state).</summary>
        public bool Tampered
        {
            get
            {
                var host = StrandRunner.Host;
                return Application.isPlaying && host != null && PerceptionService.Of(host).TryGetEvidence(gameObject, out var e) ? e.Tampered : tampered;
            }
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            var service = PerceptionService.Of(StrandRunner.EnsureHost());
            bool known = service.TryGetEvidence(gameObject, out _);
            service.EvidenceOf(gameObject);
            if (!known && tampered) service.Tamper(gameObject);
        }
    }
}
