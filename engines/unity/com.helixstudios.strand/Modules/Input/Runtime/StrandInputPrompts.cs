#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Strand.Modules.Input
{
    /// <summary>
    /// The button pictures of one kind of device: a list of bindings (<c>&lt;Gamepad&gt;/buttonSouth</c>,
    /// <c>&lt;Keyboard&gt;/space</c>) and their sprites. Strand finds every set in a Resources folder; it ships Keyboard &amp;
    /// Mouse, Xbox, PlayStation and Switch sets (Kenney's Input Prompts, CC0). Make your own with
    /// Create > Strand > Input Prompts and a higher priority to replace them.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Input Prompts", fileName = "Input Prompts")]
    public sealed class StrandInputPrompts : ScriptableObject
    {
        [Serializable]
        public sealed class Prompt
        {
            [Tooltip("A key or button: <Gamepad>/buttonSouth, <Keyboard>/space, <Mouse>/leftButton. Gamepad buttons are named by position, so <Gamepad>/buttonSouth is A on Xbox, Cross on PlayStation and B on Switch.")]
            [StrandInput] public string control = "";
            public Sprite? sprite;
        }

        [Tooltip("The devices that show these pictures.")]
        public InputDeviceKind devices = InputDeviceKind.KeyboardMouse;

        [Tooltip("When two sets have a picture for the same button, the higher priority wins. The sets that ship with Strand are 0.")]
        public int priority;

        public List<Prompt> prompts = new List<Prompt>();

        /// <summary>The sprite of a key or button, or null.</summary>
        public Sprite? Find(string control)
        {
            foreach (var p in prompts)
                if (p.sprite != null && string.Equals(p.control, control, StringComparison.OrdinalIgnoreCase)) return p.sprite;
            return null;
        }
    }

    /// <summary>
    /// What to show for a binding on the device in use: <c>&lt;Keyboard&gt;/c|&lt;Gamepad&gt;/buttonEast</c> is the C key on
    /// the keyboard and B, Circle or A on a gamepad. Pictures come from the <see cref="StrandInputPrompts"/> sets, names
    /// from the device itself.
    /// </summary>
    public static class InputPrompts
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static StrandInputPrompts[]? sets;

        /// <summary>Every prompt set in a Resources folder, highest priority first.</summary>
        public static IReadOnlyList<StrandInputPrompts> Sets
        {
            get
            {
                if (sets == null || Array.Exists(sets, s => s == null))
                {
                    sets = Resources.LoadAll<StrandInputPrompts>("");
                    Array.Sort(sets, (a, b) => b.priority.CompareTo(a.priority));
                }
                return sets;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init() => sets = null;

        /// <summary>
        /// The part of a binding that a kind of device uses: the first keyboard or mouse part for Keyboard &amp; Mouse,
        /// the first gamepad part for a gamepad. A binding without such a part gives its first part.
        /// Actions (<c>action:Player/Jump</c>) give the matching binding of the action.
        /// </summary>
        public static string Part(string binding, InputDeviceKind kind)
        {
            if (string.IsNullOrEmpty(binding)) return "";
            string first = "";
            bool keyboard = kind == InputDeviceKind.KeyboardMouse;
            foreach (var raw in binding.Split('|'))
            {
                foreach (var part in Expand(raw.Trim()))
                {
                    if (first.Length == 0) first = part;
                    if (IsKeyboardOrMouse(part) == keyboard) return part;
                }
            }
            return first;
        }

        /// <summary>The picture of a binding on a kind of device, or null when no set has one.</summary>
        public static Sprite? Sprite(string binding, InputDeviceKind kind)
        {
            string part = Part(binding, kind);
            if (part.Length == 0) return null;
            // A binding without a part for this device shows its first part: a mouse button on a gamepad, say.
            if (IsKeyboardOrMouse(part)) kind = InputDeviceKind.KeyboardMouse;
            else if (kind == InputDeviceKind.KeyboardMouse) kind = InputDeviceKind.OtherGamepad;
            string gamepad = AsGamepad(part);
            foreach (var set in Sets)
            {
                if ((set.devices & kind) == 0) continue;
                var sprite = set.Find(part) ?? (gamepad != part ? set.Find(gamepad) : null);
                if (sprite != null) return sprite;
            }
            return null;
        }

        /// <summary>The name of a binding on the device in use: "A", "Cross", "Left Shift", "WASD".</summary>
        public static string Label(string binding, InputDeviceKind kind)
        {
            string part = Part(binding, kind);
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            InputDevice? on = part.StartsWith("<Keyboard>") ? Keyboard.current
                : part.StartsWith("<Mouse>") || part.StartsWith("<Pointer>") ? (InputDevice?)Mouse.current
                : InputDevices.Device is Gamepad pad && InputDevices.KindOf(pad) == kind ? pad
                : null;
            if (on != null && part.StartsWith("<"))
            {
                var control = InputControlPath.TryFindControl(on, part);
                if (control != null) return !string.IsNullOrEmpty(control.shortDisplayName) ? control.shortDisplayName : control.displayName;
            }
#endif
            return InputBinding.Describe(part);
        }

        static bool IsKeyboardOrMouse(string part) =>
            part == "wasd" || part == "arrows" || part.StartsWith("<Keyboard>") || part.StartsWith("<Mouse>") || part.StartsWith("<Pointer>");

        // "<DualShockGamepad>/buttonSouth" → "<Gamepad>/buttonSouth", so the sets only list the common names.
        static string AsGamepad(string part)
        {
            if (!part.StartsWith("<") || IsKeyboardOrMouse(part)) return part;
            int close = part.IndexOf('>');
            return close < 0 ? part : "<Gamepad>" + part.Substring(close + 1);
        }

        static IEnumerable<string> Expand(string part)
        {
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM && STRAND_INPUT_ACTIONS
            if (part.StartsWith(InputBinding.ActionPrefix))
            {
                var actions = InputSystem.actions;
                var action = actions != null ? actions.FindAction(part.Substring(InputBinding.ActionPrefix.Length)) : null;
                if (action != null)
                {
                    foreach (var b in action.bindings)
                        if (!b.isComposite && !b.isPartOfComposite && !string.IsNullOrEmpty(b.effectivePath)) yield return b.effectivePath;
                    yield break;
                }
            }
#endif
            yield return part;
        }
    }
}
