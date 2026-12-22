#nullable enable
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Input
{
    /// <summary>
    /// A button prompt on the UI: shows the picture of a binding for the device in use, and swaps it when the player
    /// changes from the keyboard to a gamepad. A binding without a picture (WASD) shows its name in the label.
    /// </summary>
    [AddComponentMenu("Strand/Input Prompt")]
    public sealed class StrandInputPrompt : MonoBehaviour
    {
        [Tooltip("The key, button or action to show. Give the keyboard and the gamepad bindings separated by |: it shows the one of the device in use.")]
        [StrandInput] public string binding = "<Keyboard>/space|<Gamepad>/buttonSouth";

#if STRAND_UGUI
        [Tooltip("Shows the button's picture. Hidden when there is none.")]
        public Image? image;

        [Tooltip("Shows the button's name when there is no picture, or always when there is no Image. Optional.")]
        public Text? label;

        void Reset()
        {
            image = GetComponent<Image>();
            label = GetComponentInChildren<Text>();
        }
#endif

        void OnEnable()
        {
            InputDevices.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => InputDevices.Changed -= Refresh;

        /// <summary>Shows the binding again, after changing it from a script.</summary>
        public void Refresh()
        {
#if STRAND_UGUI
            var kind = InputDevices.Current;
            var sprite = image != null ? InputPrompts.Sprite(binding, kind) : null;
            if (image != null)
            {
                image.sprite = sprite;
                image.preserveAspect = true;
                image.enabled = sprite != null;
            }
            if (label != null)
            {
                label.enabled = sprite == null;
                label.text = sprite == null ? InputPrompts.Label(binding, kind) : "";
            }
#endif
        }
    }
}
