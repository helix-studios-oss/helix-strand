#nullable enable
using System;
using UnityEngine;
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace Strand.Modules.Input
{
    /// <summary>A kind of input device, for button prompts. A flag, so a prompt set can cover several.</summary>
    [Flags]
    public enum InputDeviceKind
    {
        [InspectorName("Keyboard & Mouse")] KeyboardMouse = 1,
        Xbox = 2,
        PlayStation = 4,
        [InspectorName("Switch (Pro Controller, Joy-Con)")] Switch = 8,
        [InspectorName("Other gamepad")] OtherGamepad = 16,
    }

    /// <summary>
    /// The device the player is using: the last one that pressed a button or moved a stick or the mouse. Button
    /// prompts follow it, so they show A on an Xbox pad, Cross on a PlayStation pad and Space on the keyboard.
    /// </summary>
    public static class InputDevices
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static InputDeviceKind current = InputDeviceKind.KeyboardMouse;

        /// <summary>The kind of device in use. Keyboard & Mouse until another device is used.</summary>
        public static InputDeviceKind Current => current;

        /// <summary>True while a gamepad of any kind is in use.</summary>
        public static bool IsGamepad => current != InputDeviceKind.KeyboardMouse;

        /// <summary>Fires when <see cref="Current"/> changes.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static event Action? Changed;

        /// <summary>Shows the prompts of a kind of device, such as a preview in a menu. Using another device switches back.</summary>
        public static void Use(InputDeviceKind kind)
        {
            if (kind == current) return;
            current = kind;
            Changed?.Invoke();
        }

#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static InputDevice? device;

        /// <summary>The device in use, or null before any is used.</summary>
        public static InputDevice? Device => device;

        /// <summary>The kind of a device, by the family its class belongs to, so every model counts (DualSense, DualShock 4…).</summary>
        public static InputDeviceKind KindOf(InputDevice d)
        {
            if (d is Keyboard || d is Pointer) return InputDeviceKind.KeyboardMouse;
            if (IsJoyCon(d)) return InputDeviceKind.Switch;
            // By class name: these classes only exist on some platforms, so they cannot be named in code.
            for (var type = d.GetType(); type != null && type != typeof(Gamepad); type = type.BaseType)
                switch (type.Name)
                {
                    case "DualShockGamepad": return InputDeviceKind.PlayStation;
                    case "XInputController": return InputDeviceKind.Xbox;
                    case "SwitchProController": case "NPad": return InputDeviceKind.Switch;
                }
            return InputDeviceKind.OtherGamepad;
        }

        // shortcut: on PC a Joy-Con is a plain HID joystick (its buttons need Steam Input or a driver to read as a gamepad); this only picks its pictures.
        static bool IsJoyCon(InputDevice d) => d.description.product?.IndexOf("Joy-Con", StringComparison.OrdinalIgnoreCase) >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            current = InputDeviceKind.KeyboardMouse;
            device = null;
            Changed = null;
            InputSystem.onEvent -= OnEvent;
            InputSystem.onEvent += OnEvent;
        }

        static void OnEvent(InputEventPtr e, InputDevice d)
        {
            if (d == device || !(d is Gamepad || d is Keyboard || d is Mouse || IsJoyCon(d))) return;
            // A real use, not noise: a button, a stick pushed past half way, or the mouse moving.
            if (e.GetFirstButtonPressOrNull(0.5f, buttonControlsOnly: false) == null) return;
            device = d;
            Use(KindOf(d));
        }
#endif
    }
}
