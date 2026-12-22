#nullable enable
#if STRAND_UGUI
using UnityEngine;
using UnityEngine.EventSystems;

namespace Strand.Modules.Input
{
    /// <summary>
    /// An on-screen button for touch screens. Put it on a UI Image. While a finger holds it, every binding that
    /// uses its control path (the gamepad's south button by default) is held, so When pressed and Is held
    /// Triggers and Conditions work with it as with a gamepad.
    /// </summary>
    [AddComponentMenu("Strand/Touch Button")]
    public sealed class StrandTouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("The control path it presses, as bindings write it.")]
        [SerializeField] string binding = "<Gamepad>/buttonSouth";
        [Tooltip("Hide it on computers and consoles; it shows on phones and tablets.")]
        [SerializeField] bool onlyOnTouchDevices;

        bool held;

        public bool IsHeld => held;

        void Awake()
        {
            if (onlyOnTouchDevices && !Application.isMobilePlatform) gameObject.SetActive(false);
        }

        void OnDisable() => Release();

        public void OnPointerDown(PointerEventData e)
        {
            held = true;
            InputBinding.Simulated.Add(binding);
        }

        public void OnPointerUp(PointerEventData e) => Release();

        void Release()
        {
            if (!held) return;
            held = false;
            InputBinding.Simulated.Remove(binding);
        }
    }
}
#endif
