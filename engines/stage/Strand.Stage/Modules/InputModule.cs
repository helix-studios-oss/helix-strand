using System;
using System.Collections.Generic;
using Vec2 = System.Numerics.Vector2;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Stage.Modules
{
    /// <summary>
    /// The <c>input</c> module for Stage: one binding field for keyboard, mouse and gamepad. Same node
    /// ids, parameters and binding texts as in Unity and Godot.
    /// </summary>
    public sealed class InputModule : IStageModule
    {
        public const string OnPress = "input.button.on-press@1";
        public const string OnRelease = "input.button.on-release@1";
        public const string MoveWithInput = "input.move.with-input@1";

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Trigger(OnPress, "On press", Binding("<Keyboard>/space"))
                .WithDescription("Fires when a key or button goes down.")
                .WithIcon("arrow-down-to-line").WithSummary("On press {binding}"));
            catalog.Add(NodeDescriptor.Trigger(OnRelease, "On release", Binding("<Keyboard>/space"))
                .WithDescription("Fires when a key or button goes up.")
                .WithIcon("arrow-up-from-line").WithSummary("On release {binding}"));
            catalog.Add(NodeDescriptor.ForCondition("input.button.is-held@1", "Is held",
                    c => InputBinding.Of(c).IsHeld(c.Text("binding")), Binding("<Keyboard>/space"))
                .WithDescription("True while a key or button is held down.")
                .WithIcon("keyboard").WithSummary("{binding} is held"));
            catalog.Add(NodeDescriptor.ForSignal("input.axis.vector@1", "Direction", ParamType.Vector2, c =>
                {
                    var v = InputBinding.Of(c).Vector(c.Text("binding"));
                    return Value.FromVector(v.X, v.Y);
                }, Binding("wasd"))
                .WithDescription("A direction from WASD, arrow keys or a stick, each axis from -1 to 1 (x right, y up).")
                .WithIcon("gamepad-2").WithSummary("Direction from {binding}"));
            catalog.Add(NodeDescriptor.Instruction(MoveWithInput, "Move with input", () => new MoveWithInputInstruction(),
                    Object("target"),
                    Binding("wasd|arrows|<Gamepad>/leftStick"),
                    Number("speed", 6).WithDescription("Pixels per second at full tilt."),
                    Enum("plane", "xy", "xy", "xz")
                        .WithOptionLabel("xy", "XY (2D, top-down shooters)").WithOptionLabel("xz", "XZ (3D ground)")
                        .WithDescription("Stage scenes are flat, so both move right and up on screen."),
                    Bool("onScreen").WithLabel("Stay on screen").WithDescription("Keep the object inside the scene's view."),
                    Number("margin", 0.5).WithDescription("Distance from the screen edges, in pixels, when Stay on screen is on."))
                .WithDescription("Moves an object with a direction input every frame, until the run ends: the player's ship, a top-down character, a cursor. Solid objects stop at other solid objects.")
                .WithIcon("gamepad-2").WithSummary("Move {target} with {binding} at {speed}[ on {plane}][, stay on screen: {onScreen}]"));
            catalog.Add(NodeDescriptor.ForSignal("input.pointer.position@1", "Pointer position", ParamType.Vector2, c =>
                {
                    var p = StageWorld.Of(c).Input.Pointer;
                    return Value.FromVector(p.X, p.Y);
                })
                .WithDescription("The mouse or touch position in the scene, in pixels from the top left.")
                .WithIcon("mouse-pointer-click").WithSummary("Pointer position"));
        }

        public void SetUp(StageWorld world)
        {
            var binding = world.Host.Service(_ => new InputBinding(world));
            var triggers = new InputTriggers(world, binding);
            world.Host.Ticked += _ => triggers.Step();
        }

        static ParamDescriptor Binding(string defaultValue) => String("binding", defaultValue).WithHint("input")
            .WithDescription("A key or button: <Keyboard>/space, <Mouse>/leftButton or <Gamepad>/buttonSouth.");
    }

    /// <summary>
    /// Reads input bindings written as text, as in Unity and Godot: <c>&lt;Keyboard&gt;/space</c>,
    /// <c>&lt;Mouse&gt;/leftButton</c>, <c>&lt;Gamepad&gt;/buttonSouth</c>, <c>wasd</c>, <c>arrows</c>,
    /// <c>&lt;Gamepad&gt;/leftStick</c>, and several separated by <c>|</c>. <c>action:</c> bindings only
    /// count when simulated (Stage has no input map). Directions are x right and y up.
    /// </summary>
    public sealed class InputBinding
    {
        public const string ActionPrefix = "action:";
        const float Deadzone = 0.2f;
        readonly StageWorld world;

        internal InputBinding(StageWorld world) { this.world = world; }

        public static InputBinding Of(NodeContext ctx) => ctx.Event.Host.Service(_ => new InputBinding(StageWorld.Of(ctx)));

        IStageInput Device => world.Input;

        public bool IsHeld(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return false;
            if (binding.IndexOf('|') >= 0)
            {
                foreach (var part in binding.Split('|'))
                    if (IsHeld(part.Trim())) return true;
                return false;
            }
            if (binding == "wasd" || binding == "arrows") return Vector(binding).LengthSquared() > 0.01f;
            if (world.Simulated.Count > 0 && world.Simulated.Contains(binding)) return true;
            if (binding.StartsWith(ActionPrefix, StringComparison.Ordinal))
            {
                string action = binding.Substring(ActionPrefix.Length);
                return action.IndexOf(',') >= 0 && Vector(binding).LengthSquared() > 0.01f;
            }
            int slash = binding.IndexOf('/');
            if (slash < 0) return false;
            string device = binding.Substring(0, slash), name = binding.Substring(slash + 1);
            switch (device)
            {
                case "<Keyboard>": return Device.IsKeyDown(name);
                case "<Mouse>": return Device.IsMouseDown(name);
                case "<Gamepad>": return GamepadHeld(name);
                default: return false;
            }
        }

        /// <summary>A direction or stick as a vector, each axis from -1 to 1, x right and y up.</summary>
        public Vec2 Vector(string binding)
        {
            if (string.IsNullOrEmpty(binding)) return Vec2.Zero;
            if (binding.IndexOf('|') >= 0)
            {
                var sum = Vec2.Zero;
                foreach (var part in binding.Split('|')) sum += Vector(part.Trim());
                return Limit(sum);
            }
            if (binding == "wasd") return Keys("w", "s", "a", "d");
            if (binding == "arrows") return Keys("upArrow", "downArrow", "leftArrow", "rightArrow");
            if (binding.StartsWith(ActionPrefix, StringComparison.Ordinal))
            {
                var names = binding.Substring(ActionPrefix.Length).Split(',');
                float S(string n) => world.Simulated.Contains(ActionPrefix + n.Trim()) ? 1f : 0f;
                if (names.Length == 4) return Limit(new Vec2(S(names[1]) - S(names[0]), S(names[3]) - S(names[2])));
                return new Vec2(S(names[0]), 0);
            }
            if (binding.StartsWith("<Gamepad>/", StringComparison.Ordinal))
            {
                switch (binding.Substring("<Gamepad>/".Length))
                {
                    case "leftStick": return Stick("leftX", "leftY");
                    case "rightStick": return Stick("rightX", "rightY");
                    case "dpad":
                        return Limit(new Vec2((GamepadHeld("dpad/right") ? 1 : 0) - (GamepadHeld("dpad/left") ? 1 : 0),
                            (GamepadHeld("dpad/up") ? 1 : 0) - (GamepadHeld("dpad/down") ? 1 : 0)));
                    case "leftTrigger": return new Vec2(Device.GamepadAxis("leftTrigger"), 0);
                    case "rightTrigger": return new Vec2(Device.GamepadAxis("rightTrigger"), 0);
                }
            }
            return new Vec2(IsHeld(binding) ? 1 : 0, 0);
        }

        Vec2 Keys(string up, string down, string left, string right)
        {
            float x = (IsHeld("<Keyboard>/" + right) ? 1 : 0) - (IsHeld("<Keyboard>/" + left) ? 1 : 0);
            float y = (IsHeld("<Keyboard>/" + up) ? 1 : 0) - (IsHeld("<Keyboard>/" + down) ? 1 : 0);
            var v = new Vec2(x, y);
            return v.LengthSquared() > 1 ? Vec2.Normalize(v) : v;
        }

        Vec2 Stick(string x, string y)
        {
            var v = new Vec2(Device.GamepadAxis(x), Device.GamepadAxis(y));
            return v.Length() < Deadzone ? Vec2.Zero : Limit(v);
        }

        bool GamepadHeld(string name)
        {
            switch (name)
            {
                case "leftTrigger": return Device.GamepadAxis("leftTrigger") > 0.5f;
                case "rightTrigger": return Device.GamepadAxis("rightTrigger") > 0.5f;
                case "leftStick": return Stick("leftX", "leftY") != Vec2.Zero;
                case "rightStick": return Stick("rightX", "rightY") != Vec2.Zero;
                default: return Device.IsGamepadDown(name);
            }
        }

        internal static Vec2 Limit(Vec2 v) => v.LengthSquared() > 1 ? Vec2.Normalize(v) : v;
    }

    sealed class MoveWithInputInstruction : Instruction
    {
        StageObject? obj;
        double last;

        protected override Step Enter(InstructionContext ctx)
        {
            obj = StageWorld.Of(ctx).Object(ctx, "target");
            last = ctx.Now("game");
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (obj == null || obj.IsDestroyed) return Step.Next;
            double now = ctx.Now("game");
            float dt = (float)(now - last);
            last = now;
            var d = InputBinding.Limit(InputBinding.Of(ctx).Vector(ctx.Text("binding"))) * (float)ctx.Number("speed") * dt;
            // Screen y points down, so "up" subtracts.
            var world = obj.World;
            world.Move(obj, new Vec2(d.X, -d.Y));
            if (ctx.Bool("onScreen") && world.Scene != null)
            {
                float margin = (float)ctx.Number("margin");
                var half = obj.WorldSize / 2;
                var size = world.Scene.Size;
                var p = obj.WorldPosition;
                obj.WorldPosition = new Vec2(
                    Clamp(p.X, half.X + margin, size.X - half.X - margin),
                    Clamp(p.Y, half.Y + margin, size.Y - half.Y - margin));
            }
            return Step.Running;
        }

        static float Clamp(float v, float min, float max) => max < min ? (min + max) / 2 : Math.Max(min, Math.Min(max, v));
    }

    /// <summary>Fires press and release Triggers by sampling their bindings once per frame.</summary>
    sealed class InputTriggers
    {
        readonly Dictionary<string, bool> held = new Dictionary<string, bool>();
        readonly HashSet<string> pressed = new HashSet<string>();
        readonly HashSet<string> released = new HashSet<string>();
        readonly StageWorld world;
        readonly InputBinding binding;

        public InputTriggers(StageWorld world, InputBinding binding)
        {
            this.world = world;
            this.binding = binding;
        }

        static string BindingOf(CompiledNode trigger) =>
            trigger.TryGetLiteral("binding", out var b) && b.Kind == ValueKind.Text ? b.AsText : "";

        public void Step()
        {
            var bindings = new HashSet<string>();
            foreach (var ev in world.Host.Events)
            {
                if (!ev.IsEnabled) continue;
                foreach (var t in ev.Compiled.Triggers)
                    if (t.Enabled && (t.Descriptor.Id == InputModule.OnPress || t.Descriptor.Id == InputModule.OnRelease))
                        bindings.Add(BindingOf(t));
            }
            pressed.Clear();
            released.Clear();
            foreach (var b in bindings)
            {
                bool now = binding.IsHeld(b);
                bool before = held.TryGetValue(b, out var h) && h;
                held[b] = now;
                if (now && !before) pressed.Add(b);
                if (!now && before) released.Add(b);
            }
            if (pressed.Count > 0) world.Host.FireAll(InputModule.OnPress, (_, t) => pressed.Contains(BindingOf(t)), _ => RunArgs.Empty);
            if (released.Count > 0) world.Host.FireAll(InputModule.OnRelease, (_, t) => released.Contains(BindingOf(t)), _ => RunArgs.Empty);
        }
    }
}
