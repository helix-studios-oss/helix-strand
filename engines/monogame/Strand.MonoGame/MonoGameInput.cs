using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Strand.Stage;
using Num = System.Numerics;

namespace Strand.MonoGame
{
    /// <summary>
    /// The keyboard, mouse and first gamepad, read once per frame with <see cref="Update"/>. Key names
    /// are those of bindings (<c>space</c>, <c>a</c>, <c>f5</c>, <c>leftShift</c>, <c>upArrow</c>…).
    /// </summary>
    public sealed class MonoGameInput : IStageInput
    {
        KeyboardState keyboard;
        MouseState mouse;
        GamePadState pad;

        /// <summary>Keys pressed by code (replays, tests, the player's <c>--press</c>), by binding key name.</summary>
        public HashSet<string> HeldByCode { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public Num.Vector2 Pointer { get; set; }

        /// <summary>Reads the devices. <paramref name="toScene"/> turns window pixels into scene pixels.</summary>
        public void Update(Func<Point, Num.Vector2> toScene, bool focused = true)
        {
            keyboard = focused ? Keyboard.GetState() : default;
            mouse = focused ? Mouse.GetState() : default;
            pad = GamePad.GetState(PlayerIndex.One);
            Pointer = toScene(mouse.Position);
        }

        public bool IsKeyDown(string key)
        {
            if (HeldByCode.Contains(key)) return true;
            switch (key)
            {
                case "shift": return keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
                case "ctrl": return keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl);
                case "alt": return keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt);
            }
            return TryKey(key, out var k) && keyboard.IsKeyDown(k);
        }

        public bool IsMouseDown(string button) => HeldByCode.Contains("mouse:" + button) || button switch
        {
            "leftButton" => mouse.LeftButton == ButtonState.Pressed,
            "rightButton" => mouse.RightButton == ButtonState.Pressed,
            "middleButton" => mouse.MiddleButton == ButtonState.Pressed,
            "forwardButton" => mouse.XButton2 == ButtonState.Pressed,
            "backButton" => mouse.XButton1 == ButtonState.Pressed,
            _ => false,
        };

        public bool IsGamepadDown(string control)
        {
            if (!pad.IsConnected) return false;
            Buttons? button = control switch
            {
                "buttonSouth" => Buttons.A, "buttonEast" => Buttons.B, "buttonWest" => Buttons.X, "buttonNorth" => Buttons.Y,
                "leftShoulder" => Buttons.LeftShoulder, "rightShoulder" => Buttons.RightShoulder,
                "leftStickPress" => Buttons.LeftStick, "rightStickPress" => Buttons.RightStick,
                "start" => Buttons.Start, "select" => Buttons.Back,
                "dpad/up" => Buttons.DPadUp, "dpad/down" => Buttons.DPadDown, "dpad/left" => Buttons.DPadLeft, "dpad/right" => Buttons.DPadRight,
                _ => null,
            };
            return button is Buttons b && pad.IsButtonDown(b);
        }

        public float GamepadAxis(string axis)
        {
            if (!pad.IsConnected) return 0;
            // MonoGame sticks point up for positive y, like Strand directions.
            return axis switch
            {
                "leftX" => pad.ThumbSticks.Left.X,
                "leftY" => pad.ThumbSticks.Left.Y,
                "rightX" => pad.ThumbSticks.Right.X,
                "rightY" => pad.ThumbSticks.Right.Y,
                "leftTrigger" => pad.Triggers.Left,
                "rightTrigger" => pad.Triggers.Right,
                _ => 0,
            };
        }

        /// <summary>The MonoGame key of a binding key name.</summary>
        public static bool TryKey(string name, out Keys key)
        {
            key = name switch
            {
                "space" => Keys.Space, "enter" => Keys.Enter, "numpadEnter" => Keys.Enter, "escape" => Keys.Escape, "tab" => Keys.Tab,
                "backspace" => Keys.Back, "delete" => Keys.Delete, "insert" => Keys.Insert, "home" => Keys.Home, "end" => Keys.End,
                "pageUp" => Keys.PageUp, "pageDown" => Keys.PageDown,
                "leftShift" => Keys.LeftShift, "rightShift" => Keys.RightShift, "leftCtrl" => Keys.LeftControl, "rightCtrl" => Keys.RightControl,
                "leftAlt" => Keys.LeftAlt, "rightAlt" => Keys.RightAlt,
                "upArrow" => Keys.Up, "downArrow" => Keys.Down, "leftArrow" => Keys.Left, "rightArrow" => Keys.Right,
                "minus" => Keys.OemMinus, "equals" => Keys.OemPlus, "comma" => Keys.OemComma, "period" => Keys.OemPeriod, "slash" => Keys.OemQuestion,
                "semicolon" => Keys.OemSemicolon, "quote" => Keys.OemQuotes, "backquote" => Keys.OemTilde,
                "leftBracket" => Keys.OemOpenBrackets, "rightBracket" => Keys.OemCloseBrackets, "backslash" => Keys.OemPipe,
                _ => Keys.None,
            };
            if (key != Keys.None) return true;
            if (name.Length == 1 && name[0] >= 'a' && name[0] <= 'z') { key = Keys.A + (name[0] - 'a'); return true; }
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9') { key = Keys.D0 + (name[0] - '0'); return true; }
            if (name.Length >= 2 && name[0] == 'f' && int.TryParse(name.Substring(1), out int f) && f >= 1 && f <= 12) { key = Keys.F1 + (f - 1); return true; }
            return false;
        }
    }
}
