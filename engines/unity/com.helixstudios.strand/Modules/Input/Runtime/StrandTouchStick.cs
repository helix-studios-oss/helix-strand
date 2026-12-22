#nullable enable
#if STRAND_UGUI
using UnityEngine;
using UnityEngine.EventSystems;

namespace Strand.Modules.Input
{
    /// <summary>
    /// An on-screen stick for touch screens. Put it on a UI Image (the base) with a child Image (the knob).
    /// While it is dragged, every binding that uses its control path (the left stick by default) reads it,
    /// so the same Events work with a gamepad, a keyboard and a touch screen.
    /// </summary>
    [AddComponentMenu("Strand/Touch Stick")]
    [RequireComponent(typeof(RectTransform))]
    public sealed class StrandTouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Tooltip("The control path it pushes, as bindings write it.")]
        [SerializeField] string binding = "<Gamepad>/leftStick";
        [Tooltip("The knob that follows the finger (a child Image).")]
        [SerializeField] RectTransform? knob;
        [Tooltip("How far the knob moves from the center, in UI pixels; there the stick is pushed all the way.")]
        [SerializeField, Min(1)] float radius = 80;
        [Tooltip("Pushes under this share of the way count as nothing.")]
        [SerializeField, Range(0, 0.5f)] float deadZone = 0.1f;
        [Tooltip("Hide it on computers and consoles; it shows on phones and tablets.")]
        [SerializeField] bool onlyOnTouchDevices;

        RectTransform? rect;

        /// <summary>The direction it pushes now, each axis from -1 to 1.</summary>
        public Vector2 Value { get; private set; }

        void Awake()
        {
            rect = (RectTransform)transform;
            if (onlyOnTouchDevices && !Application.isMobilePlatform) gameObject.SetActive(false);
        }

        void OnDisable() => Release();

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            if (rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var local)) return;
            local -= rect.rect.center;
            var offset = Vector2.ClampMagnitude(local, radius);
            if (knob != null) knob.anchoredPosition = offset;
            var v = offset / radius;
            Value = v.magnitude < deadZone ? Vector2.zero : v;
            InputBinding.Virtual[binding] = Value;
        }

        public void OnPointerUp(PointerEventData e) => Release();

        void Release()
        {
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            InputBinding.Virtual.Remove(binding);
        }
    }
}
#endif
