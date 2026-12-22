#nullable enable
using System.Collections.Generic;
using UnityEngine;
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Strand.Modules.Input
{
    /// <summary>
    /// Reads input bindings written as text, so one field accepts any device:
    /// <list type="bullet">
    /// <item><c>&lt;Keyboard&gt;/space</c>, <c>&lt;Mouse&gt;/leftButton</c>, <c>&lt;Gamepad&gt;/buttonSouth</c>: Input System control paths.</item>
    /// <item><c>action:Player/Jump</c>: an action of the project-wide Input Actions (Input System 1.8 or newer).</item>
    /// <item><c>wasd</c>, <c>arrows</c>: keyboard directions, for the vector Signal.</item>
    /// <item>Several bindings separated by <c>|</c>: any of them (buttons) or their sum (directions).</item>
    /// </list>
    /// Without the Input System package, keyboard, mouse and gamepad buttons use the legacy Input Manager.
    /// </summary>
    public static class InputBinding
    {
        public const string ActionPrefix = "action:";

        /// <summary>
        /// Controls held down by code, such as <c>&lt;Keyboard&gt;/space</c>: Play Mode tests, tutorials and
        /// replays add a path to press it and remove it to release it. Cleared when Play mode starts.
        /// </summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly HashSet<string> Simulated = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Directions pushed by code, by control path, such as <c>&lt;Gamepad&gt;/leftStick</c>: a Touch Stick sets
        /// one while it is dragged, and every binding with that path reads it. Cleared when Play mode starts.
        /// </summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly Dictionary<string, Vector2> Virtual = new Dictionary<string, Vector2>(System.StringComparer.OrdinalIgnoreCase);

        /// <summary>True while the binding is held down.</summary>
        public static bool IsHeld(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return false;
            if (binding.IndexOf('|') >= 0)
            {
                foreach (var part in binding.Split('|'))
                    if (IsHeld(part.Trim())) return true;
                return false;
            }
            if (binding == "wasd" || binding == "arrows") return Vector(binding).sqrMagnitude > 0.01f;
            if (Simulated.Count > 0 && Simulated.Contains(binding)) return true;
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            if (binding.StartsWith(ActionPrefix))
            {
#if STRAND_INPUT_ACTIONS
                var action = FindAction(binding);
                return action != null && action.IsPressed();
#else
                return false;
#endif
            }
            // Every device that has it: "<Gamepad>/buttonSouth" works on any of the connected gamepads.
            foreach (var control in Find(binding))
                if (control.IsPressed()) return true;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return LegacyHeld(binding);
#else
            return false;
#endif
        }

        /// <summary>A direction or stick as a vector, each axis from -1 to 1.</summary>
        public static Vector2 Vector(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return Vector2.zero;
            if (binding.IndexOf('|') >= 0)
            {
                // Several bindings ("wasd|arrows|<Gamepad>/leftStick"): add them, at most length 1.
                var sum = Vector2.zero;
                foreach (var part in binding.Split('|')) sum += Vector(part.Trim());
                return Vector2.ClampMagnitude(sum, 1f);
            }
            if (Virtual.Count > 0 && Virtual.TryGetValue(binding, out var pushed) && pushed.sqrMagnitude > 0f) return pushed;
            if (binding == "wasd") return Keys("w", "s", "a", "d");
            if (binding == "arrows") return Keys("upArrow", "downArrow", "leftArrow", "rightArrow");
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
#if STRAND_INPUT_ACTIONS
            if (binding.StartsWith(ActionPrefix))
            {
                var action = FindAction(binding);
                if (action == null) return Vector2.zero;
                return action.expectedControlType == "Vector2" || action.expectedControlType == "Stick" || action.expectedControlType == "Dpad"
                    ? action.ReadValue<Vector2>() : new Vector2(action.ReadValue<float>(), 0);
            }
#endif
            // The device pushed the most, so a resting second gamepad doesn't cancel the one in use.
            var best = Vector2.zero;
            foreach (var control in Find(binding))
            {
                var value = control is InputControl<Vector2> v2 ? v2.ReadValue()
                    : control is InputControl<float> f ? new Vector2(f.ReadValue(), 0) : Vector2.zero;
                if (value.sqrMagnitude > best.sqrMagnitude) best = value;
            }
            return best;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (binding.Contains("leftStick")) return new Vector2(UnityEngine.Input.GetAxis("Horizontal"), UnityEngine.Input.GetAxis("Vertical"));
            return new Vector2(LegacyHeld(binding) ? 1 : 0, 0);
#else
            return Vector2.zero;
#endif
        }

        /// <summary>The pointer (mouse or touch) position in screen pixels.</summary>
        public static Vector2 PointerPosition()
        {
#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var pointer = Pointer.current;
            return pointer != null ? pointer.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.mousePosition;
#else
            return Vector2.zero;
#endif
        }

        static Vector2 Keys(string up, string down, string left, string right)
        {
            float x = (IsHeld("<Keyboard>/" + right) ? 1 : 0) - (IsHeld("<Keyboard>/" + left) ? 1 : 0);
            float y = (IsHeld("<Keyboard>/" + up) ? 1 : 0) - (IsHeld("<Keyboard>/" + down) ? 1 : 0);
            var v = new Vector2(x, y);
            return v.sqrMagnitude > 1 ? v.normalized : v;
        }

#if STRAND_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, InputControl[]> Controls = new Dictionary<string, InputControl[]>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static int devices = -1;

        static InputControl[] Find(string path)
        {
            // A device added or removed changes what a path finds.
            if (devices != InputSystem.devices.Count)
            {
                Controls.Clear();
                devices = InputSystem.devices.Count;
            }
            if (Controls.TryGetValue(path, out var found) && System.Array.TrueForAll(found, c => c.device.added)) return found;
            try
            {
                using var list = InputSystem.FindControls(path);
                found = list.ToArray();
            }
            catch (System.Exception) { found = System.Array.Empty<InputControl>(); } // malformed path
            Controls[path] = found;
            return found;
        }

#if STRAND_INPUT_ACTIONS
        static InputAction? FindAction(string binding)
        {
            var actions = InputSystem.actions;
            return actions != null ? actions.FindAction(binding.Substring(ActionPrefix.Length)) : null;
        }
#endif
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        static bool LegacyHeld(string binding)
        {
            int slash = binding.IndexOf('/');
            if (slash < 0) return false;
            string device = binding.Substring(0, slash), name = binding.Substring(slash + 1);
            switch (device)
            {
                case "<Mouse>":
                    return name switch
                    {
                        "leftButton" => UnityEngine.Input.GetMouseButton(0),
                        "rightButton" => UnityEngine.Input.GetMouseButton(1),
                        "middleButton" => UnityEngine.Input.GetMouseButton(2),
                        _ => false,
                    };
                case "<Gamepad>":
                    int button = name switch
                    {
                        "buttonSouth" => 0, "buttonEast" => 1, "buttonWest" => 2, "buttonNorth" => 3,
                        "leftShoulder" => 4, "rightShoulder" => 5, "select" => 6, "start" => 7, _ => -1,
                    };
                    return button >= 0 && UnityEngine.Input.GetKey("joystick button " + button);
                case "<Keyboard>":
                    return LegacyKey(name, out var code) && UnityEngine.Input.GetKey(code);
                default:
                    return false;
            }
        }

        static bool LegacyKey(string name, out KeyCode code)
        {
            code = name switch
            {
                "space" => KeyCode.Space, "enter" => KeyCode.Return, "escape" => KeyCode.Escape, "tab" => KeyCode.Tab,
                "backspace" => KeyCode.Backspace, "leftShift" => KeyCode.LeftShift, "rightShift" => KeyCode.RightShift,
                "leftCtrl" => KeyCode.LeftControl, "rightCtrl" => KeyCode.RightControl, "leftAlt" => KeyCode.LeftAlt, "capsLock" => KeyCode.CapsLock,
                "upArrow" => KeyCode.UpArrow, "downArrow" => KeyCode.DownArrow, "leftArrow" => KeyCode.LeftArrow, "rightArrow" => KeyCode.RightArrow,
                _ => KeyCode.None,
            };
            if (code != KeyCode.None) return true;
            if (name.Length == 1 && name[0] >= 'a' && name[0] <= 'z') return System.Enum.TryParse(name.ToUpperInvariant(), out code);
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9') return System.Enum.TryParse("Alpha" + name, out code);
            if (name.Length >= 2 && name[0] == 'f' && int.TryParse(name.Substring(1), out int f) && f >= 1 && f <= 15) return System.Enum.TryParse("F" + f, out code);
            return false;
        }
#endif

        /// <summary>Common bindings for editors, grouped as "Group/Label" → binding.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Suggestions()
        {
            foreach (var (label, path) in new[]
            {
                ("Space", "space"), ("Enter", "enter"), ("Escape", "escape"), ("Tab", "tab"), ("Left Shift", "leftShift"),
                ("Left Ctrl", "leftCtrl"), ("Left Alt", "leftAlt"), ("Caps Lock", "capsLock"),
                ("Up Arrow", "upArrow"), ("Down Arrow", "downArrow"), ("Left Arrow", "leftArrow"), ("Right Arrow", "rightArrow"),
            })
                yield return new KeyValuePair<string, string>("Keyboard/" + label, "<Keyboard>/" + path);
            for (char c = 'a'; c <= 'z'; c++) yield return new KeyValuePair<string, string>("Keyboard/Letters/" + char.ToUpperInvariant(c), "<Keyboard>/" + c);
            for (char c = '0'; c <= '9'; c++) yield return new KeyValuePair<string, string>("Keyboard/Digits/" + c, "<Keyboard>/" + c);
            for (int f = 1; f <= 12; f++) yield return new KeyValuePair<string, string>("Keyboard/Function keys/F" + f, "<Keyboard>/f" + f);
            yield return new KeyValuePair<string, string>("Mouse/Left Button", "<Mouse>/leftButton");
            yield return new KeyValuePair<string, string>("Mouse/Right Button", "<Mouse>/rightButton");
            yield return new KeyValuePair<string, string>("Mouse/Middle Button", "<Mouse>/middleButton");
            foreach (var (label, path) in new[]
            {
                // By position: South is A on Xbox, Cross on PlayStation and B on Switch. No "/" in a label: it is a menu path.
                ("South (A, Cross)", "buttonSouth"), ("East (B, Circle)", "buttonEast"), ("West (X, Square)", "buttonWest"), ("North (Y, Triangle)", "buttonNorth"),
                ("Left Shoulder (LB, L1)", "leftShoulder"), ("Right Shoulder (RB, R1)", "rightShoulder"), ("Left Trigger (LT, L2)", "leftTrigger"), ("Right Trigger (RT, R2)", "rightTrigger"),
                ("Left Stick Press (L3)", "leftStickPress"), ("Right Stick Press (R3)", "rightStickPress"),
                ("Start (Menu, Options, +)", "start"), ("Select (View, Create, -)", "select"), ("Left Stick", "leftStick"), ("Right Stick", "rightStick"),
                ("D-Pad", "dpad"), ("D-Pad Up", "dpad/up"), ("D-Pad Down", "dpad/down"), ("D-Pad Left", "dpad/left"), ("D-Pad Right", "dpad/right"),
            })
                yield return new KeyValuePair<string, string>("Gamepad/" + label, "<Gamepad>/" + path);
            yield return new KeyValuePair<string, string>("Directions/WASD", "wasd");
            yield return new KeyValuePair<string, string>("Directions/Arrow keys", "arrows");
        }

        /// <summary>A readable name: "&lt;Keyboard&gt;/space" → "Space", "action:Player/Jump" → "Jump (Player)".</summary>
        public static string Describe(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return "(none)";
            if (binding == "wasd") return "WASD";
            if (binding == "arrows") return "Arrow keys";
            if (binding.StartsWith(ActionPrefix))
            {
                string rest = binding.Substring(ActionPrefix.Length);
                int slash = rest.IndexOf('/');
                return slash < 0 ? rest : rest.Substring(slash + 1) + " (" + rest.Substring(0, slash) + ")";
            }
            foreach (var pair in Suggestions())
                if (pair.Value == binding)
                {
                    string label = pair.Key.Substring(pair.Key.LastIndexOf('/') + 1);
                    return pair.Key.StartsWith("Keyboard") ? label : pair.Key.Substring(0, pair.Key.IndexOf('/')) + " " + label;
                }
            return binding;
        }
    }
}
