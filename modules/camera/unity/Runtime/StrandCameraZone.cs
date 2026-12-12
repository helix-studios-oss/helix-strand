#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// A trigger volume that changes to a shot while the player is inside and goes back to the previous shot
    /// when they leave, with no Events. Needs a Collider marked Is Trigger (and a Rigidbody on the player or on
    /// the zone).
    /// </summary>
    [AddComponentMenu("Strand/Camera Zone")]
    [Icon("Packages/com.helixstudios.strand.camera/Editor/StrandIcons/strand-camera-zone.png")]
    [DisallowMultipleComponent]
    public sealed class StrandCameraZone : MonoBehaviour
    {
        [Tooltip("The shot to show inside.")]
        [SerializeField] StrandShotCamera? shot = null;

        [Tooltip("Only objects with this tag switch the shot.")]
        [SerializeField] string playerTag = "Player";

        [Tooltip("How to change to the shot and back. Usual: the shot's own blend or the Main Camera's default.")]
        [SerializeField] bool ownBlend = false;

        [SerializeField] StrandShotCamera.Curve curve = StrandShotCamera.Curve.EaseInOut;

        [SerializeField, Min(0f)] float duration = 0.8f;

        readonly HashSet<Collider> inside = new HashSet<Collider>();
        readonly List<Collider> gone = new List<Collider>();
        Collider? volume;

        public StrandShotCamera? Shot { get => shot; set => shot = value; }

        Blend? Blend => ownBlend ? new Blend(duration, (BlendCurve)(int)curve) : (Blend?)null;

        void OnTriggerEnter(Collider other)
        {
            if (shot == null || !Matches(other) || !inside.Add(other)) return;
            if (inside.Count == 1 && StrandRunner.Host is Strand.Runtime.Host host) CameraService.Of(host).Change(shot.gameObject, Blend);
        }

        void OnTriggerExit(Collider other)
        {
            if (inside.Remove(other) && inside.Count == 0) Release();
        }

        /// <summary>
        /// Unity sends no exit when a collider inside is turned off, destroyed or teleported away (a
        /// CharacterController moved with the controller off), so the zone checks its visitors itself.
        /// </summary>
        void FixedUpdate()
        {
            if (inside.Count == 0) return;
            if (volume == null) volume = GetComponent<Collider>();
            gone.Clear();
            foreach (var c in inside)
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy || (volume != null && !volume.bounds.Intersects(c.bounds)))
                    gone.Add(c!);
            if (gone.Count == 0) return;
            foreach (var c in gone) inside.Remove(c);
            if (inside.Count == 0) Release();
        }

        void OnDisable()
        {
            if (inside.Count > 0) Release();
            inside.Clear();
        }

        /// <summary>Goes back to the shot before when the zone's shot is shown; otherwise just takes it out of the history.</summary>
        void Release()
        {
            if (shot == null || !(StrandRunner.Host is Strand.Runtime.Host host)) return;
            var service = CameraService.Of(host);
            if (!service.TryGetShot(shot.gameObject, out var state)) return;
            if (service.Current == state) service.Revert(Blend);
            service.Forget(shot.gameObject);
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
