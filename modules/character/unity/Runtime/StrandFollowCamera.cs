#nullable enable
using Strand.Modules.Input;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// A third-person camera: follows a target from behind and above, orbits with the mouse (right button
    /// held) or the right stick, and moves in when a wall is between it and the target. Put it on the camera.
    /// </summary>
    [AddComponentMenu("Strand/Follow Camera")]
    [DisallowMultipleComponent]
    public sealed class StrandFollowCamera : MonoBehaviour
    {
        [Tooltip("What to follow. Empty: the first Strand Character the player controls.")]
        [SerializeField] Transform? target = null;

        [Tooltip("Height of the point it looks at, above the target's position.")]
        [SerializeField] float lookHeight = 1.4f;

        [SerializeField, Min(0.5f)] float distance = 7f;

        [Tooltip("Degrees above the horizon.")]
        [SerializeField, Range(-10f, 85f)] float pitch = 22f;

        [Tooltip("Degrees around the target; 0 looks along world +Z.")]
        [SerializeField] float yaw = 0f;

        [Tooltip("Orbit input: a stick or a Vector2 action. Empty to keep the angle fixed.")]
        [SerializeField] string orbitInput = "<Gamepad>/rightStick";

        [Tooltip("Mouse orbit: drag while this button is held. Empty to turn mouse orbit off.")]
        [SerializeField] string mouseOrbitButton = "<Mouse>/rightButton";

        [Tooltip("Degrees per second at full stick; the mouse uses a tenth of it per pixel.")]
        [SerializeField] float orbitSpeed = 180f;

        [Tooltip("Seconds to catch up with the target. 0 follows at once.")]
        [SerializeField, Min(0f)] float smoothing = 0.08f;

        [Tooltip("Move closer when something solid is between the camera and the target.")]
        [SerializeField] bool avoidWalls = true;

        Vector3 focus;
        Vector3 velocity;
        bool placed;
        readonly RaycastHit[] hits = new RaycastHit[8];

        public Transform? Target { get => target; set { target = value; placed = false; } }
        public float Distance { get => distance; set => distance = Mathf.Max(0.5f, value); }
        public float Pitch { get => pitch; set => pitch = Mathf.Clamp(value, -10f, 85f); }
        public float Yaw { get => yaw; set => yaw = value; }

        void LateUpdate()
        {
            if (target == null)
            {
                foreach (var c in StrandCharacter.Active)
                    if (c != null && c.PlayerControlled) { target = c.transform; break; }
                if (target == null) return;
            }

            var orbit = string.IsNullOrEmpty(orbitInput) ? Vector2.zero : InputBinding.Vector(orbitInput) * (orbitSpeed * Time.unscaledDeltaTime);
            if (!string.IsNullOrEmpty(mouseOrbitButton) && InputBinding.IsHeld(mouseOrbitButton))
                orbit += InputBinding.Vector("<Mouse>/delta") * (orbitSpeed * 0.01f);
            yaw += orbit.x;
            pitch = Mathf.Clamp(pitch - orbit.y, -10f, 85f);

            var goal = target.position + Vector3.up * lookHeight;
            if (!placed || smoothing <= 0f)
            {
                focus = goal;
                velocity = Vector3.zero;
                placed = true;
            }
            else focus = Vector3.SmoothDamp(focus, goal, ref velocity, smoothing, Mathf.Infinity, Time.unscaledDeltaTime);

            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var back = rotation * Vector3.back;
            float d = distance;
            if (avoidWalls)
            {
                // Objects on the Ignore Raycast layer (a prop you drag, a pickup) don't push the camera in.
                int n = Physics.SphereCastNonAlloc(focus, 0.25f, back, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var hit = hits[i];
                    if (hit.collider == null || hit.transform.IsChildOf(target) || hit.distance <= 0f) continue;
                    d = Mathf.Min(d, Mathf.Max(0.5f, hit.distance - 0.1f));
                }
            }
            transform.SetPositionAndRotation(focus + back * d, rotation);
        }
    }
}
