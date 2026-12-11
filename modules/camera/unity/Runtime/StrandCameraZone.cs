#nullable enable
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// A trigger volume that shows a shot while the player is inside and releases it when they leave, with
    /// no Events. Needs a Collider marked Is Trigger (and a Rigidbody on the player or on the zone).
    /// </summary>
    [AddComponentMenu("Strand/Camera Zone")]
    [DisallowMultipleComponent]
    public sealed class StrandCameraZone : MonoBehaviour
    {
        [Tooltip("The shot to show inside.")]
        [SerializeField] StrandShot? shot = null;

        [Tooltip("Only objects with this tag switch the shot.")]
        [SerializeField] string playerTag = "Player";

        [Tooltip("How to change to the shot and back. Usual: the shot's own blend or the brain's default.")]
        [SerializeField] bool ownBlend = false;

        [SerializeField] StrandShot.Curve curve = StrandShot.Curve.EaseInOut;

        [SerializeField, Min(0f)] float duration = 0.8f;

        int inside;

        public StrandShot? Shot { get => shot; set => shot = value; }

        Blend? Blend => ownBlend ? new Blend(duration, (BlendCurve)(int)curve) : (Blend?)null;

        void OnTriggerEnter(Collider other)
        {
            if (shot == null || !Matches(other)) return;
            if (inside++ == 0 && StrandRunner.Host is Strand.Runtime.Host host) CameraService.Of(host).Activate(shot.gameObject, Blend);
        }

        void OnTriggerExit(Collider other)
        {
            if (shot == null || !Matches(other) || inside == 0) return;
            if (--inside == 0) Release();
        }

        void OnDisable()
        {
            if (inside > 0) Release();
            inside = 0;
        }

        void Release()
        {
            if (shot != null && StrandRunner.Host is Strand.Runtime.Host host && CameraService.Of(host).TryGetShot(shot.gameObject, out _))
                CameraService.Of(host).Release(shot.gameObject, Blend);
        }

        bool Matches(Collider other) => string.IsNullOrEmpty(playerTag) || other.CompareTag(playerTag) ||
                                        (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(playerTag));

        void OnDrawGizmos()
        {
            if (!TryGetComponent<BoxCollider>(out var box)) return;
            Gizmos.color = new Color(0.506f, 0.549f, 0.973f, 0.15f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
