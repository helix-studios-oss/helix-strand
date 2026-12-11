#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace Strand.Modules.Input
{
    /// <summary>
    /// Reads input bindings written as text, so one field accepts any device. The same bindings work in
    /// Unity, so documents move between engines:
    /// <list type="bullet">
    /// <item><c>&lt;Keyboard&gt;/space</c>, <c>&lt;Mouse&gt;/leftButton</c>, <c>&lt;Gamepad&gt;/buttonSouth</c>: keys (by their physical place), mouse buttons and gamepad controls.</item>
    /// <item><c>action:jump</c>: an action of the Input Map (Project Settings). For directions, four actions: <c>action:left,right,down,up</c>.</item>
    /// <item><c>wasd</c>, <c>arrows</c>: keyboard directions, for the vector Signal.</item>
    /// <item>Several bindings separated by <c>|</c>: any of them (buttons) or their sum (directions).</item>
    /// </list>
    /// Directions are x right and y up, as in Unity; Move with input turns them into Godot's axes.
    /// </summary>
    public static class InputBinding
    {
        public const string ActionPrefix = "action:";
        const float Deadzone = 0.2f;

        /// <summary>
        /// Controls held down by code, such as <c>&lt;Keyboard&gt;/space</c>: tests, tutorials and replays
        /// add a binding to press it and remove it to release it.
        /// </summary>
        public static readonly HashSet<string> Simulated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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
            if (binding == "wasd" || binding == "arrows") return Vector(binding).LengthSquared() > 0.01f;
            if (Simulated.Count > 0 && Simulated.Contains(binding)) return true;
            if (binding.StartsWith(ActionPrefix, StringComparison.Ordinal))
            {
                string action = binding.Substring(ActionPrefix.Length);
                if (action.IndexOf(',') >= 0) return Vector(binding).LengthSquared() > 0.01f;
                return InputMap.HasAction(action) && Godot.Input.IsActionPressed(action);
            }
            int slash = binding.IndexOf('/');
            if (slash < 0) return false;
            string device = binding.Substring(0, slash), name = binding.Substring(slash + 1);
            switch (device)
            {
                case "<Keyboard>":
                    return TryKey(name, out var key) && Godot.Input.IsPhysicalKeyPressed(key);
                case "<Mouse>":
                    return name switch
                    {
                        "leftButton" => Godot.Input.IsMouseButtonPressed(MouseButton.Left),
                        "rightButton" => Godot.Input.IsMouseButtonPressed(MouseButton.Right),
                        "middleButton" => Godot.Input.IsMouseButtonPressed(MouseButton.Middle),
                        "forwardButton" => Godot.Input.IsMouseButtonPressed(MouseButton.Xbutton2),
                        "backButton" => Godot.Input.IsMouseButtonPressed(MouseButton.Xbutton1),
                        _ => false,
                    };
                case "<Gamepad>":
                    return GamepadHeld(name);
                default:
                    return false;
            }
        }

        /// <summary>A direction or stick as a vector, each axis from -1 to 1, x right and y up.</summary>
        public static Vector2 Vector(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return Vector2.Zero;
            if (binding.IndexOf('|') >= 0)
            {
                // Several bindings ("wasd|arrows|<Gamepad>/leftStick"): add them, at most length 1.
                var sum = Vector2.Zero;
                foreach (var part in binding.Split('|')) sum += Vector(part.Trim());
                return sum.LimitLength(1f);
            }
            if (binding == "wasd") return Keys("w", "s", "a", "d");
            if (binding == "arrows") return Keys("upArrow", "downArrow", "leftArrow", "rightArrow");
            if (binding.StartsWith(ActionPrefix, StringComparison.Ordinal))
            {
                var names = binding.Substring(ActionPrefix.Length).Split(',');
                if (names.Length == 4)
                {
                    float x = Strength(names[1]) - Strength(names[0]);
                    float y = Strength(names[3]) - Strength(names[2]);
                    return new Vector2(x, y).LimitLength(1f);
                }
                return new Vector2(Strength(names[0]), 0);
            }
            if (binding.StartsWith("<Gamepad>/", StringComparison.Ordinal))
            {
                string name = binding.Substring("<Gamepad>/".Length);
                switch (name)
                {
                    case "leftStick": return Stick(JoyAxis.LeftX, JoyAxis.LeftY);
                    case "rightStick": return Stick(JoyAxis.RightX, JoyAxis.RightY);
                    case "dpad":
                    {
                        float x = (GamepadHeld("dpad/right") ? 1 : 0) - (GamepadHeld("dpad/left") ? 1 : 0);
                        float y = (GamepadHeld("dpad/up") ? 1 : 0) - (GamepadHeld("dpad/down") ? 1 : 0);
                        return new Vector2(x, y).LimitLength(1f);
                    }
                    case "leftTrigger": return new Vector2(Axis(JoyAxis.TriggerLeft), 0);
                    case "rightTrigger": return new Vector2(Axis(JoyAxis.TriggerRight), 0);
                }
            }
            return new Vector2(IsHeld(binding) ? 1 : 0, 0);
        }

        /// <summary>The pointer (mouse or touch) position in the main viewport, in pixels from the top left.</summary>
        public static Vector2 PointerPosition() =>
            Godot.Engine.GetMainLoop() is SceneTree tree ? tree.Root.GetMousePosition() : Vector2.Zero;

        static float Strength(string action)
        {
            action = action.Trim();
            if (Simulated.Count > 0 && Simulated.Contains(ActionPrefix + action)) return 1f;
            return InputMap.HasAction(action) ? Godot.Input.GetActionStrength(action) : 0f;
        }

        static Vector2 Keys(string up, string down, string left, string right)
        {
            float x = (IsHeld("<Keyboard>/" + right) ? 1 : 0) - (IsHeld("<Keyboard>/" + left) ? 1 : 0);
            float y = (IsHeld("<Keyboard>/" + up) ? 1 : 0) - (IsHeld("<Keyboard>/" + down) ? 1 : 0);
            var v = new Vector2(x, y);
            return v.LengthSquared() > 1 ? v.Normalized() : v;
        }

        static Vector2 Stick(JoyAxis x, JoyAxis y)
        {
            // Godot's stick y points down; Strand directions point up.
            var v = new Vector2(Axis(x), -Axis(y));
            return v.Length() < Deadzone ? Vector2.Zero : v.LimitLength(1f);
        }

        static float Axis(JoyAxis axis)
        {
            float best = 0;
            foreach (int pad in Godot.Input.GetConnectedJoypads())
            {
                float v = Godot.Input.GetJoyAxis(pad, axis);
                if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
            }
            return best;
        }

        static bool GamepadHeld(string name)
        {
            switch (name)
            {
                case "leftTrigger": return Axis(JoyAxis.TriggerLeft) > 0.5f;
                case "rightTrigger": return Axis(JoyAxis.TriggerRight) > 0.5f;
                case "leftStick": return Stick(JoyAxis.LeftX, JoyAxis.LeftY) != Vector2.Zero;
                case "rightStick": return Stick(JoyAxis.RightX, JoyAxis.RightY) != Vector2.Zero;
            }
            JoyButton button = name switch
            {
                "buttonSouth" => JoyButton.A, "buttonEast" => JoyButton.B, "buttonWest" => JoyButton.X, "buttonNorth" => JoyButton.Y,
                "leftShoulder" => JoyButton.LeftShoulder, "rightShoulder" => JoyButton.RightShoulder,
                "leftStickPress" => JoyButton.LeftStick, "rightStickPress" => JoyButton.RightStick,
                "start" => JoyButton.Start, "select" => JoyButton.Back,
                "dpad/up" => JoyButton.DpadUp, "dpad/down" => JoyButton.DpadDown, "dpad/left" => JoyButton.DpadLeft, "dpad/right" => JoyButton.DpadRight,
                _ => JoyButton.Invalid,
            };
            if (button == JoyButton.Invalid) return false;
            foreach (int pad in Godot.Input.GetConnectedJoypads())
                if (Godot.Input.IsJoyButtonPressed(pad, button)) return true;
            return false;
        }

        /// <summary>The Godot key of a key name: "space", "a", "7", "f5", "leftShift", "upArrow"…</summary>
        public static bool TryKey(string name, out Key key)
        {
            key = name switch
            {
                "space" => Key.Space, "enter" => Key.Enter, "numpadEnter" => Key.KpEnter, "escape" => Key.Escape, "tab" => Key.Tab,
                "backspace" => Key.Backspace, "delete" => Key.Delete, "insert" => Key.Insert, "home" => Key.Home, "end" => Key.End,
                "pageUp" => Key.Pageup, "pageDown" => Key.Pagedown,
                "leftShift" or "rightShift" or "shift" => Key.Shift, "leftCtrl" or "rightCtrl" or "ctrl" => Key.Ctrl,
                "leftAlt" or "rightAlt" or "alt" => Key.Alt,
                "upArrow" => Key.Up, "downArrow" => Key.Down, "leftArrow" => Key.Left, "rightArrow" => Key.Right,
                "minus" => Key.Minus, "equals" => Key.Equal, "comma" => Key.Comma, "period" => Key.Period, "slash" => Key.Slash,
                "semicolon" => Key.Semicolon, "quote" => Key.Apostrophe, "backquote" => Key.Quoteleft,
                "leftBracket" => Key.Bracketleft, "rightBracket" => Key.Bracketright, "backslash" => Key.Backslash,
                _ => Key.None,
            };
            if (key != Key.None) return true;
            if (name.Length == 1 && name[0] >= 'a' && name[0] <= 'z') { key = Key.A + (name[0] - 'a'); return true; }
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9') { key = Key.Key0 + (name[0] - '0'); return true; }
            if (name.Length >= 2 && name[0] == 'f' && int.TryParse(name.Substring(1), out int f) && f >= 1 && f <= 12) { key = Key.F1 + (f - 1); return true; }
            return false;
        }

        /// <summary>Common bindings for editors, grouped as "Group/Label" → binding.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Suggestions()
        {
            foreach (var (label, path) in new[]
            {
                ("Space", "space"), ("Enter", "enter"), ("Escape", "escape"), ("Tab", "tab"), ("Left Shift", "leftShift"),
                ("Left Ctrl", "leftCtrl"), ("Up Arrow", "upArrow"), ("Down Arrow", "downArrow"), ("Left Arrow", "leftArrow"), ("Right Arrow", "rightArrow"),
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
                ("South (A / Cross)", "buttonSouth"), ("East (B / Circle)", "buttonEast"), ("West (X / Square)", "buttonWest"), ("North (Y / Triangle)", "buttonNorth"),
                ("Left Shoulder", "leftShoulder"), ("Right Shoulder", "rightShoulder"), ("Left Trigger", "leftTrigger"), ("Right Trigger", "rightTrigger"),
                ("Start", "start"), ("Select", "select"), ("Left Stick", "leftStick"), ("Right Stick", "rightStick"), ("D-Pad", "dpad"),
            })
                yield return new KeyValuePair<string, string>("Gamepad/" + label, "<Gamepad>/" + path);
            yield return new KeyValuePair<string, string>("Directions/WASD", "wasd");
            yield return new KeyValuePair<string, string>("Directions/Arrow keys", "arrows");
            foreach (var action in InputMap.GetActions())
            {
                string name = action.ToString();
                if (!name.StartsWith("ui_", StringComparison.Ordinal)) yield return new KeyValuePair<string, string>("Input Map/" + name, ActionPrefix + name);
            }
        }

        /// <summary>A readable name: "&lt;Keyboard&gt;/space" → "Space", "action:jump" → "jump (action)".</summary>
        public static string Describe(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return "(none)";
            if (binding == "wasd") return "WASD";
            if (binding == "arrows") return "Arrow keys";
            if (binding.StartsWith(ActionPrefix, StringComparison.Ordinal)) return binding.Substring(ActionPrefix.Length) + " (action)";
            foreach (var pair in Suggestions())
                if (pair.Value == binding)
                {
                    string label = pair.Key.Substring(pair.Key.LastIndexOf('/') + 1);
                    return pair.Key.StartsWith("Keyboard", StringComparison.Ordinal) ? label : pair.Key.Substring(0, pair.Key.IndexOf('/')) + " " + label;
                }
            return binding;
        }
    }
}
