#nullable enable
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// Keyboard access that works with the Input System package and with the legacy Input Manager.
    /// Key names are the values of the <c>key</c> parameter of the input nodes.
    /// </summary>
    public static class StrandInput
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string[] KeyNames =
        {
            "space", "enter", "escape", "tab", "backspace", "left-shift", "left-ctrl",
            "up", "down", "left", "right",
            "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m",
            "n", "o", "p", "q", "r", "s", "t", "u", "v", "w", "x", "y", "z",
            "0", "1", "2", "3", "4", "5", "6", "7", "8", "9",
        };

        public static bool WasPressedThisFrame(string key)
        {
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            return keyboard != null && TryKey(key, out var k) && keyboard[k].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return TryKeyCode(key, out var code) && Input.GetKeyDown(code);
#else
            return false;
#endif
        }

        public static bool IsHeld(string key)
        {
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            return keyboard != null && TryKey(key, out var k) && keyboard[k].isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return TryKeyCode(key, out var code) && Input.GetKey(code);
#else
            return false;
#endif
        }

#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        static bool TryKey(string name, out UnityEngine.InputSystem.Key key)
        {
            key = UnityEngine.InputSystem.Key.None;
            switch (name)
            {
                case "space": key = UnityEngine.InputSystem.Key.Space; return true;
                case "enter": key = UnityEngine.InputSystem.Key.Enter; return true;
                case "escape": key = UnityEngine.InputSystem.Key.Escape; return true;
                case "tab": key = UnityEngine.InputSystem.Key.Tab; return true;
                case "backspace": key = UnityEngine.InputSystem.Key.Backspace; return true;
                case "left-shift": key = UnityEngine.InputSystem.Key.LeftShift; return true;
                case "left-ctrl": key = UnityEngine.InputSystem.Key.LeftCtrl; return true;
                case "up": key = UnityEngine.InputSystem.Key.UpArrow; return true;
                case "down": key = UnityEngine.InputSystem.Key.DownArrow; return true;
                case "left": key = UnityEngine.InputSystem.Key.LeftArrow; return true;
                case "right": key = UnityEngine.InputSystem.Key.RightArrow; return true;
            }
            if (name.Length == 1 && name[0] >= 'a' && name[0] <= 'z')
                return System.Enum.TryParse(name.ToUpperInvariant(), out key);
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9')
                return System.Enum.TryParse("Digit" + name, out key);
            return false;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        static bool TryKeyCode(string name, out KeyCode code)
        {
            code = KeyCode.None;
            switch (name)
            {
                case "space": code = KeyCode.Space; return true;
                case "enter": code = KeyCode.Return; return true;
                case "escape": code = KeyCode.Escape; return true;
                case "tab": code = KeyCode.Tab; return true;
                case "backspace": code = KeyCode.Backspace; return true;
                case "left-shift": code = KeyCode.LeftShift; return true;
                case "left-ctrl": code = KeyCode.LeftControl; return true;
                case "up": code = KeyCode.UpArrow; return true;
                case "down": code = KeyCode.DownArrow; return true;
                case "left": code = KeyCode.LeftArrow; return true;
                case "right": code = KeyCode.RightArrow; return true;
            }
            if (name.Length == 1 && name[0] >= 'a' && name[0] <= 'z')
                return System.Enum.TryParse(name.ToUpperInvariant(), out code);
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9')
                return System.Enum.TryParse("Alpha" + name, out code);
            return false;
        }
#endif
    }
}
