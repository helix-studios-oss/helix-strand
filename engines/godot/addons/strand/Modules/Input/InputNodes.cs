#nullable enable
using System.Collections.Generic;
using Godot;
using Strand.Catalog;
using Strand.GodotEngine;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Input
{
    /// <summary>
    /// The <c>input</c> module for Godot: one binding field for keyboard, mouse, gamepad or Input Map
    /// actions. Same node ids and parameters as in Unity.
    /// </summary>
    public sealed class InputModule : IStrandNodeProvider, IStrandHostSetup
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
                    c => InputBinding.IsHeld(c.Text("binding")), Binding("<Keyboard>/space"))
                .WithDescription("True while a key or button is held down.")
                .WithIcon("keyboard").WithSummary("{binding} is held"));
            catalog.Add(NodeDescriptor.ForSignal("input.axis.vector@1", "Direction", ParamType.Vector2, c =>
                {
                    var v = InputBinding.Vector(c.Text("binding"));
                    return Value.FromVector(v.X, v.Y);
                }, Binding("wasd"))
                .WithDescription("A direction from WASD, arrow keys, a stick or four Input Map actions, each axis from -1 to 1 (x right, y up).")
                .WithIcon("gamepad-2").WithSummary("Direction from {binding}"));
            catalog.Add(NodeDescriptor.Instruction(MoveWithInput, "Move with input", () => new MoveWithInputInstruction(),
                    Object("target"),
                    Binding("wasd|arrows|<Gamepad>/leftStick"),
                    Number("speed", 6).WithDescription("Units per second at full tilt (pixels per second in 2D)."),
                    Enum("plane", "xy", "xy", "xz")
                        .WithOptionLabel("xy", "XY (2D, top-down shooters)").WithOptionLabel("xz", "XZ (3D ground)")
                        .WithDescription("XY moves right and up, for 2D games. XZ moves right and forward, for 3D games on the ground."),
                    Bool("onScreen").WithLabel("Stay on screen").WithDescription("Keep the node inside the camera's view."),
                    Number("margin", 0.5).WithDescription("Distance from the screen edges, in units (pixels in 2D), when Stay on screen is on."))
                .WithDescription("Moves a node with a direction input every frame, until the run ends: the player's ship, a top-down character, a cursor. A CharacterBody2D or CharacterBody3D stops at walls.")
                .WithIcon("gamepad-2").WithSummary("Move {target} with {binding} at {speed}[ on {plane}][, stay on screen: {onScreen}]"));
            catalog.Add(NodeDescriptor.ForSignal("input.pointer.position@1", "Pointer position", ParamType.Vector2, _ =>
                {
                    var p = InputBinding.PointerPosition();
                    return Value.FromVector(p.X, p.Y);
                })
                .WithDescription("The mouse or touch position in the window, in pixels from the top left.")
                .WithIcon("mouse-pointer-click").WithSummary("Pointer position"));
        }

        public void SetUp(Host host) => InputTriggers.Reset();

        static ParamDescriptor Binding(string defaultValue) => String("binding", defaultValue).WithHint("input")
            .WithDescription("A key, button or action: <Keyboard>/space, <Mouse>/leftButton, <Gamepad>/buttonSouth or action:jump.");
    }

    sealed class MoveWithInputInstruction : Instruction
    {
        Node? node;
        double last;

        protected override Step Enter(InstructionContext ctx)
        {
            node = Targets.Node(ctx, "target");
            if (!(node is Node3D) && !(node is Node2D) && !(node is Control))
                throw new StrandException(ErrorCodes.InvalidValue, $"Move with input: {node.Name} is not a 2D, 3D or UI node");
            last = ctx.Now("game");
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (!GodotObject.IsInstanceValid(node)) return Step.Next; // freed meanwhile
            double now = ctx.Now("game");
            float dt = (float)(now - last);
            last = now;
            var d = InputBinding.Vector(ctx.Text("binding")).LimitLength(1f) * (float)ctx.Number("speed") * dt;
            bool xz = ctx.Enum("plane") == "xz";
            bool onScreen = ctx.Bool("onScreen");
            float margin = (float)ctx.Number("margin");
            switch (node)
            {
                case Node3D n3:
                {
                    // Forward is -Z in Godot, so "up" on the stick moves away from the camera.
                    var move = xz ? new Godot.Vector3(d.X, 0, -d.Y) : new Godot.Vector3(d.X, d.Y, 0);
                    var p = n3.GlobalPosition + move;
                    if (onScreen) p = KeepOnScreen(n3, p, xz, margin);
                    if (n3 is CharacterBody3D body) body.MoveAndCollide(p - n3.GlobalPosition);
                    else n3.GlobalPosition = p;
                    break;
                }
                case Node2D n2:
                {
                    // 2D y points down in Godot, so "up" subtracts.
                    var p = n2.GlobalPosition + new Godot.Vector2(d.X, -d.Y);
                    if (onScreen) p = KeepOnScreen(n2, p, margin);
                    if (n2 is CharacterBody2D body) body.MoveAndCollide(p - n2.GlobalPosition);
                    else n2.GlobalPosition = p;
                    break;
                }
                case Control ui:
                    ui.Position += new Godot.Vector2(d.X, -d.Y);
                    break;
            }
            return Step.Running;
        }

        static Godot.Vector2 KeepOnScreen(Node2D node, Godot.Vector2 p, float margin)
        {
            var rect = node.GetViewportRect();
            var toWorld = node.GetCanvasTransform().AffineInverse();
            Godot.Vector2 a = toWorld * rect.Position, b = toWorld * rect.End;
            return new Godot.Vector2(
                Mathf.Clamp(p.X, Mathf.Min(a.X, b.X) + margin, Mathf.Max(a.X, b.X) - margin),
                Mathf.Clamp(p.Y, Mathf.Min(a.Y, b.Y) + margin, Mathf.Max(a.Y, b.Y) - margin));
        }

        static Godot.Vector3 KeepOnScreen(Node3D node, Godot.Vector3 p, bool xz, float margin)
        {
            var camera = node.GetViewport()?.GetCamera3D();
            if (camera == null) return p;
            float depth = -(camera.GlobalTransform.AffineInverse() * p).Z;
            if (depth <= 0.01f) return p;
            var size = node.GetViewport().GetVisibleRect().Size;
            Godot.Vector3 a = camera.ProjectPosition(Godot.Vector2.Zero, depth), b = camera.ProjectPosition(size, depth);
            p.X = Mathf.Clamp(p.X, Mathf.Min(a.X, b.X) + margin, Mathf.Max(a.X, b.X) - margin);
            if (xz) p.Z = Mathf.Clamp(p.Z, Mathf.Min(a.Z, b.Z) + margin, Mathf.Max(a.Z, b.Z) - margin);
            else p.Y = Mathf.Clamp(p.Y, Mathf.Min(a.Y, b.Y) + margin, Mathf.Max(a.Y, b.Y) - margin);
            return p;
        }
    }

    /// <summary>Fires press and release Triggers by sampling their bindings once per frame.</summary>
    static class InputTriggers
    {
        static readonly Dictionary<string, bool> Held = new Dictionary<string, bool>();
        static readonly HashSet<string> Pressed = new HashSet<string>();
        static readonly HashSet<string> Released = new HashSet<string>();
        static readonly List<string> Bindings = new List<string>();

        internal static void Reset()
        {
            Held.Clear();
            StrandRunner.Ticked += Step;
        }

        static string BindingOf(StrandRunner.TriggerSlot slot) =>
            slot.Node.TryGetLiteral("binding", out var b) && b.Kind == ValueKind.Text ? b.AsText : "";

        static void Step()
        {
            var presses = StrandRunner.TriggersOfType(InputModule.OnPress);
            var releases = StrandRunner.TriggersOfType(InputModule.OnRelease);
            if (presses.Count == 0 && releases.Count == 0) return;
            Bindings.Clear();
            foreach (var slot in presses) Bindings.Add(BindingOf(slot));
            foreach (var slot in releases) Bindings.Add(BindingOf(slot));
            Pressed.Clear();
            Released.Clear();
            foreach (var binding in Bindings)
            {
                if (Pressed.Contains(binding) || Released.Contains(binding)) continue;
                bool now = InputBinding.IsHeld(binding);
                bool before = Held.TryGetValue(binding, out var b) && b;
                Held[binding] = now;
                if (now && !before) Pressed.Add(binding);
                if (!now && before) Released.Add(binding);
            }
            if (Pressed.Count > 0) StrandRunner.FireAll(InputModule.OnPress, slot => Pressed.Contains(BindingOf(slot)), _ => RunArgs.Empty);
            if (Released.Count > 0) StrandRunner.FireAll(InputModule.OnRelease, slot => Released.Contains(BindingOf(slot)), _ => RunArgs.Empty);
        }
    }
}
