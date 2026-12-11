#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.GodotEngine
{
    /// <summary>
    /// The <c>godot</c> catalog: Triggers, Instructions, Conditions and Signals that use Godot. Object
    /// parameters left empty mean the Event's node (the StrandEvent's parent).
    /// </summary>
    public static class GodotNodes
    {
        public const string OnEnter = "godot.physics.on-enter@1";
        public const string OnExit = "godot.physics.on-exit@1";
        public const string OnCollision = "godot.physics.on-collision@1";
        public const string OnPressed = "godot.ui.on-pressed@1";
        public const string OnSignal = "godot.node.on-signal@1";

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Triggers
            catalog.Add(NodeDescriptor.Trigger(OnEnter, "On enter", Group())
                .WithDescription("Fires when a body or area enters this Area2D or Area3D. Leave the group empty to accept any node. The other node becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnExit, "On exit", Group())
                .WithDescription("Fires when a body or area leaves this Area2D or Area3D. The other node becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnCollision, "On collision", Group())
                .WithDescription("Fires when this RigidBody2D or RigidBody3D touches another body (contact monitoring is turned on for you). The other body becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnPressed, "On pressed")
                .WithDescription("Fires when this Button (or any BaseButton) is pressed."));
            catalog.Add(NodeDescriptor.Trigger(OnSignal, "On signal", String("signal", "timeout").WithHint("signal")
                    .WithDescription("A signal of this node, such as timeout (Timer), animation_finished or a signal of its script."))
                .WithDescription("Fires when this node emits a signal. Its arguments become the params arg1, arg2… and the first node among them becomes the run's Target."));

            // Instructions
            catalog.Add(NodeDescriptor.Instruction("godot.node.set-active@1", "Set active", () => SetActive.Shared, Object("target"), Bool("active"))
                .WithDescription("Shows or hides a node and turns its processing on or off, so it stops moving, colliding and running Events while it is off."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.set-visible@1", "Set visible", () => SetVisible.Shared, Object("target"), Bool("visible"))
                .WithDescription("Shows or hides a node (2D, 3D or UI) and its children. It keeps working while hidden."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.free@1", "Free", () => FreeNode.Shared, Object("target"), Number("delay", 0))
                .WithDescription("Removes a node and its children from the game (queue_free), after an optional delay in seconds."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.spawn@1", "Spawn", () => Spawn.Shared,
                    Asset("scene").WithHint("scene"), Object("at"), Vector3("offset"))
                .WithDescription("Adds a copy of a scene (a PackedScene, such as res://bullet.tscn) to the current scene, at an object's position and rotation plus an offset."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.set-color@1", "Set color", () => SetColor.Shared, Object("target"), Color("color", "#FFFFFF"))
                .WithDescription("Changes the color of a node: the modulate of 2D nodes, UI and sprites, the albedo of 3D meshes (each gets its own material) or the color of a light."));
            catalog.Add(NodeDescriptor.Instruction("godot.ui.show-message@1", "Show message", () => ShowMessage.Shared,
                    Any("text", Json.JsonValue.FromString("")), Number("seconds", 3))
                .WithDescription("Shows a message at the bottom of the screen."));
            catalog.Add(NodeDescriptor.Instruction("godot.ui.set-text@1", "Set text", () => SetText.Shared, Object("target"), Any("text", Json.JsonValue.FromString("")))
                .WithDescription("Changes the text of a Label, Label3D, RichTextLabel, Button or LineEdit. Use it for scores, timers and labels."));
            catalog.Add(NodeDescriptor.Instruction("godot.event.send-command@1", "Send command", () => SendCommand.Shared,
                    Object("target"), String("command", null).WithHint("command-name"),
                    Bool("children").WithDescription("Also send it to the Events of the target's descendants, for example to every answer button of a panel."))
                .WithDescription("Runs the On command Triggers with this name on every Strand Event of the target. This Event's node becomes their Target."));
            catalog.Add(NodeDescriptor.Instruction("godot.scene.change@1", "Change scene", () => ChangeScene.Shared, String("scene", null).WithHint("scene-path"))
                .WithDescription("Switches to another scene file, such as res://levels/level_2.tscn."));
            catalog.Add(NodeDescriptor.Instruction("godot.scene.reload@1", "Reload scene", () => ReloadScene.Shared)
                .WithDescription("Loads the current scene again, for a Play again button. Global variables keep their values: reset them in an On start Event."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.keep-moving@1", "Keep moving", () => new KeepMoving(),
                    Object("target"), Vector3("velocity", 0, 1, 0), Enum("space", "world", "world", "self"))
                .WithDescription("Moves a node every frame at a velocity in units (pixels in 2D) per second, until the run ends. Bullets, falling enemies, conveyor belts. The velocity is read every frame, so it can come from a Signal."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.set-property@1", "Set property", () => SetProperty.Shared,
                    Object("target"), String("property", "").WithHint("property")
                        .WithDescription("A property of the node, such as modulate, text or position:x."),
                    Any("value", Json.JsonValue.Null))
                .WithDescription("Sets any property of a node, the way the Inspector does. Numbers, text, booleans, vectors and colors (\"#FF8800\") are converted to the property's type."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.call@1", "Call method", () => CallMethod.Shared,
                    Object("target"), String("method", "").WithHint("method"), ParamDescriptor.Values("args"))
                .WithDescription("Calls a method of a node (GDScript or C#) with arguments, to reach game code from an Event."));
            catalog.Add(NodeDescriptor.Instruction("godot.node.emit-signal@1", "Emit signal", () => EmitSignal.Shared,
                    Object("target"), String("signal", "").WithHint("signal"), ParamDescriptor.Values("args"))
                .WithDescription("Emits a signal of a node with arguments, so scripts connected to it react."));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition("godot.node.is-active@1", "Is active",
                    c => Activity.IsActive(Targets.Node(c, "target")), Object("target"))
                .WithDescription("True when the node is in the scene, visible and processing."));
            catalog.Add(NodeDescriptor.ForCondition("godot.node.in-group@1", "In group",
                    c => Targets.Node(c, "target").IsInGroup(c.Text("group")), Object("target"), String("group", "player").WithHint("group"))
                .WithDescription("True when the node is in a group (Node > Groups), such as player or enemies."));
            catalog.Add(NodeDescriptor.ForCondition("godot.random.chance@1", "Chance",
                    c => GD.Randf() * 100.0 < c.Number("percent"), Number("percent", 50))
                .WithDescription("True this percent of the times it is checked: drops, critical hits, random events."));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal("godot.node.position@1", "Position", ParamType.Vector3, c =>
                {
                    var node = Targets.Node(c, "target");
                    switch (node)
                    {
                        case Node3D n3: { var p = n3.GlobalPosition; return Value.FromVector(p.X, p.Y, p.Z); }
                        case Node2D n2: { var p = n2.GlobalPosition; return Value.FromVector(p.X, p.Y, 0); }
                        case Control ui: { var p = ui.GlobalPosition; return Value.FromVector(p.X, p.Y, 0); }
                        default: throw new StrandException(ErrorCodes.InvalidValue, $"Position: {node.Name} is not a 2D, 3D or UI node");
                    }
                }, Object("target"))
                .WithDescription("The global position of a node. 2D and UI nodes give (x, y, 0)."));
            catalog.Add(NodeDescriptor.ForSignal("godot.node.name@1", "Name", ParamType.String,
                c => Value.FromText(Targets.Node(c, "target").Name), Object("target")));
            catalog.Add(NodeDescriptor.ForSignal("godot.node.property@1", "Property", ParamType.Any,
                    c => StrandVariants.ToValue(Properties.Get(c, Targets.Node(c, "target"), c.Text("property"))),
                    Object("target"), String("property", "").WithHint("property"))
                .WithDescription("Reads any property of a node, such as visible, text or position:y. Colors come as \"#RRGGBB\" text and nodes as object references."));
            catalog.Add(NodeDescriptor.ForSignal("godot.random.number@1", "Random number", ParamType.Number, c =>
                {
                    double min = c.Number("min"), max = c.Number("max");
                    if (max < min) (min, max) = (max, min);
                    if (c.Bool("whole")) return Value.FromNumber(GD.RandRange((int)Math.Ceiling(min), (int)Math.Floor(max)));
                    return Value.FromNumber(min + (max - min) * GD.Randf());
                }, Number("min", 0), Number("max", 1), Bool("whole").WithDescription("Only whole numbers, both ends included (1 to 6 rolls a die)."))
                .WithDescription("A new random number each time it is read."));
            catalog.Add(NodeDescriptor.ForSignal("godot.math.vector@1", "Vector", ParamType.Vector3,
                    c => Value.FromVector(c.Number("x"), c.Number("y"), c.Number("z")), Number("x"), Number("y"), Number("z"))
                .WithDescription("Builds a position or direction from three numbers, so each one can come from a Signal (a random x, a variable…)."));
            Present(catalog);
            return catalog;
        }

        static ParamDescriptor Group() => String("group").WithHint("group")
            .WithDescription("Only nodes in this group (Node > Groups). Empty accepts any node.");

        static void Present(NodeCatalog catalog)
        {
            void P(string id, string icon, string summary)
            {
                if (catalog.TryGet(id, out var d)) d.WithIcon(icon).WithSummary(summary);
            }
            P(OnEnter, "log-in", "On enter[ from group {group}]");
            P(OnExit, "log-out", "On exit[ from group {group}]");
            P(OnCollision, "boxes", "On collision[ with group {group}]");
            P(OnPressed, "mouse-pointer-click", "On pressed");
            P(OnSignal, "radio", "On signal {signal}");
            P("godot.node.set-active@1", "power", "Set {target} active: {active}");
            P("godot.node.set-visible@1", "eye", "Set {target} visible: {visible}");
            P("godot.node.free@1", "trash-2", "Free {target}[ after {delay} s]");
            P("godot.node.spawn@1", "copy-plus", "Spawn {scene} at {at}[ + {offset}]");
            P("godot.node.set-color@1", "palette", "Set color of {target} to {color}");
            P("godot.ui.show-message@1", "message-square", "Show message {text}[ for {seconds} s]");
            P("godot.ui.set-text@1", "text-cursor-input", "Set text of {target} to {text}");
            P("godot.event.send-command@1", "send", "Send {command} to {target}[ and children: {children}]");
            P("godot.scene.change@1", "clapperboard", "Change scene to {scene}");
            P("godot.scene.reload@1", "refresh-cw", "Reload this scene");
            P("godot.node.keep-moving@1", "move-right", "Keep moving {target} at {velocity} per second[ ({space} space)]");
            P("godot.node.set-property@1", "sliders-horizontal", "Set {property} of {target} to {value}");
            P("godot.node.call@1", "square-function", "Call {method} on {target}[ with {args}]");
            P("godot.node.emit-signal@1", "radio-tower", "Emit {signal} from {target}[ with {args}]");
            P("godot.node.is-active@1", "eye", "{target} is active");
            P("godot.node.in-group@1", "tag", "{target} is in group {group}");
            P("godot.random.chance@1", "dices", "{percent}% chance");
            P("godot.node.position@1", "map-pin", "Position of {target}");
            P("godot.node.name@1", "type", "Name of {target}");
            P("godot.node.property@1", "file-search", "{property} of {target}");
            P("godot.random.number@1", "dices", "Random {min} to {max}[ whole: {whole}]");
            P("godot.math.vector@1", "move-3d", "({x}, {y}, {z})");
        }

        internal static Vector3 V3(IReadOnlyList<double> v) => new Vector3((float)v[0], (float)v[1], v.Count > 2 ? (float)v[2] : 0f);

        sealed class SetActive : Instruction
        {
            public static readonly SetActive Shared = new SetActive();

            protected override Step Enter(InstructionContext ctx)
            {
                Activity.SetActive(Targets.Node(ctx, "target"), ctx.Bool("active"));
                return Step.Next;
            }
        }

        sealed class SetVisible : Instruction
        {
            public static readonly SetVisible Shared = new SetVisible();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                if (!Activity.SetVisible(node, ctx.Bool("visible")))
                    throw new StrandException(ErrorCodes.InvalidValue, $"Set visible: {node.Name} is not a 2D, 3D or UI node");
                return Step.Next;
            }
        }

        sealed class FreeNode : Instruction
        {
            public static readonly FreeNode Shared = new FreeNode();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                double delay = ctx.Number("delay");
                if (delay <= 0 || !node.IsInsideTree()) node.QueueFree();
                else node.GetTree().CreateTimer(delay, processAlways: false).Timeout += () =>
                {
                    if (GodotObject.IsInstanceValid(node)) node.QueueFree();
                };
                return Step.Next;
            }
        }

        sealed class Spawn : Instruction
        {
            public static readonly Spawn Shared = new Spawn();

            protected override Step Enter(InstructionContext ctx)
            {
                var scene = Targets.Asset<PackedScene>(ctx, "scene")
                    ?? throw new StrandException(ErrorCodes.InvalidValue, "Spawn: choose a scene");
                var at = Targets.Node(ctx, "at");
                var offset = V3(ctx.Vector("offset"));
                var copy = scene.Instantiate();
                var tree = at.GetTree();
                var parent = tree.CurrentScene ?? tree.Root;
                // Place it before it enters the tree, so its own Events start where it appears.
                if (copy is Node3D c3)
                {
                    var t = at is Node3D a3 ? a3.GlobalTransform : Transform3D.Identity;
                    t.Origin += offset;
                    c3.Transform = parent is Node3D p3 ? p3.GlobalTransform.AffineInverse() * t : t;
                }
                else if (copy is Node2D c2)
                {
                    var t = at is Node2D a2 ? a2.GlobalTransform : at is Control ui ? new Transform2D(0, ui.GlobalPosition) : Transform2D.Identity;
                    t.Origin += new Vector2(offset.X, offset.Y);
                    c2.Transform = parent is Node2D p2 ? p2.GlobalTransform.AffineInverse() * t : t;
                }
                parent.AddChild(copy);
                return Step.Next;
            }
        }

        sealed class SetColor : Instruction
        {
            public static readonly SetColor Shared = new SetColor();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                if (!Tint.TryGet(node, out _, out _, out var set))
                    throw new StrandException(ErrorCodes.InvalidValue, $"Set color: {node.Name} has no color (a 2D, UI, sprite, mesh or light node)");
                set(StrandVariants.ToColor(ctx.Color("color")));
                return Step.Next;
            }
        }

        sealed class ShowMessage : Instruction
        {
            public static readonly ShowMessage Shared = new ShowMessage();

            protected override Step Enter(InstructionContext ctx)
            {
                StrandRunner.ShowMessage(ctx.Any("text").ToText(), ctx.Number("seconds"));
                return Step.Next;
            }
        }

        sealed class SetText : Instruction
        {
            public static readonly SetText Shared = new SetText();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                if (node.Get(PropertyName.Text).VariantType != Variant.Type.String)
                    throw new StrandException(ErrorCodes.InvalidValue, $"Set text: {node.Name} has no text (Label, Label3D, RichTextLabel, Button or LineEdit)");
                node.Set(PropertyName.Text, ctx.Any("text").ToText());
                return Step.Next;
            }
        }

        static class PropertyName
        {
            public static readonly StringName Text = "text";
        }

        sealed class SendCommand : Instruction
        {
            public static readonly SendCommand Shared = new SendCommand();

            protected override Step Enter(InstructionContext ctx)
            {
                var target = Targets.Node(ctx, "target");
                string command = ctx.Text("command");
                var sender = (ctx.Event.Owner as StrandEvent)?.Subject;
                var events = new List<StrandEvent>();
                Collect(target, ctx.Bool("children"), events);
                foreach (var ev in events) ev.SendCommand(command, sender);
                return Step.Next;
            }

            static void Collect(Node node, bool descendants, List<StrandEvent> into)
            {
                foreach (var child in node.GetChildren())
                {
                    if (child is StrandEvent ev) into.Add(ev);
                    else if (descendants && Activity.IsProcessing(child)) Collect(child, true, into);
                }
            }
        }

        sealed class ChangeScene : Instruction
        {
            public static readonly ChangeScene Shared = new ChangeScene();

            protected override Step Enter(InstructionContext ctx)
            {
                string path = ctx.Text("scene");
                if (!ResourceLoader.Exists(path)) throw new StrandException(ErrorCodes.InvalidValue, $"Change scene: there is no scene at '{path}'");
                var error = ((SceneTree)Godot.Engine.GetMainLoop()).ChangeSceneToFile(path);
                if (error != Error.Ok) throw new StrandException(ErrorCodes.InvalidValue, $"Change scene: {path} could not be opened ({error})");
                return Step.Next;
            }
        }

        sealed class ReloadScene : Instruction
        {
            public static readonly ReloadScene Shared = new ReloadScene();

            protected override Step Enter(InstructionContext ctx)
            {
                var error = ((SceneTree)Godot.Engine.GetMainLoop()).ReloadCurrentScene();
                if (error != Error.Ok) throw new StrandException(ErrorCodes.InvalidValue, $"Reload scene: the scene could not be reloaded ({error})");
                return Step.Next;
            }
        }

        sealed class KeepMoving : Instruction
        {
            Node? node;
            double last;

            protected override Step Enter(InstructionContext ctx)
            {
                node = Targets.Node(ctx, "target");
                if (!(node is Node3D) && !(node is Node2D) && !(node is Control))
                    throw new StrandException(ErrorCodes.InvalidValue, $"Keep moving: {node.Name} is not a 2D, 3D or UI node");
                last = ctx.Now("game");
                return Step.Running;
            }

            protected override Step Tick(InstructionContext ctx)
            {
                if (!GodotObject.IsInstanceValid(node)) return Step.Next; // freed meanwhile
                double now = ctx.Now("game");
                float dt = (float)(now - last);
                last = now;
                var step = V3(ctx.Vector("velocity")) * dt;
                bool self = ctx.Enum("space") == "self";
                switch (node)
                {
                    case Node3D n3:
                        if (self) n3.TranslateObjectLocal(step); else n3.GlobalPosition += step;
                        break;
                    case Node2D n2:
                        var flat = new Vector2(step.X, step.Y);
                        if (self) n2.Position += flat.Rotated(n2.Rotation); else n2.GlobalPosition += flat;
                        break;
                    case Control ui:
                        ui.Position += new Vector2(step.X, step.Y);
                        break;
                }
                return Step.Running;
            }
        }

        sealed class SetProperty : Instruction
        {
            public static readonly SetProperty Shared = new SetProperty();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                string property = ctx.Text("property");
                var current = Properties.Get(ctx, node, property);
                node.SetIndexed(property, StrandVariants.ToVariantLike(ctx.Any("value"), current.VariantType));
                return Step.Next;
            }
        }

        sealed class CallMethod : Instruction
        {
            public static readonly CallMethod Shared = new CallMethod();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                string method = ctx.Text("method");
                if (!node.HasMethod(method)) throw new StrandException(ErrorCodes.InvalidValue, $"Call method: {node.Name} has no method '{method}'");
                node.Callv(method, Arguments(ctx));
                return Step.Next;
            }
        }

        sealed class EmitSignal : Instruction
        {
            public static readonly EmitSignal Shared = new EmitSignal();

            protected override Step Enter(InstructionContext ctx)
            {
                var node = Targets.Node(ctx, "target");
                string signal = ctx.Text("signal");
                if (!node.HasSignal(signal)) throw new StrandException(ErrorCodes.InvalidValue, $"Emit signal: {node.Name} has no signal '{signal}'");
                var args = Arguments(ctx);
                var all = new Variant[args.Count];
                for (int i = 0; i < all.Length; i++) all[i] = args[i];
                node.EmitSignal(signal, all);
                return Step.Next;
            }
        }

        static Godot.Collections.Array Arguments(NodeContext ctx)
        {
            var array = new Godot.Collections.Array();
            foreach (var v in ctx.Values("args")) array.Add(StrandVariants.ToVariant(v));
            return array;
        }
    }

    /// <summary>Reading node properties by name or sub-path ("position:x").</summary>
    public static class Properties
    {
        public static Variant Get(NodeContext ctx, Node node, string property)
        {
            if (property.Length == 0) throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: choose a property");
            var value = node.GetIndexed(property);
            if (value.VariantType == Variant.Type.Nil && !Has(node, property))
                throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {node.Name} has no property '{property}'");
            return value;
        }

        /// <summary>True when the node lists the property (the part before ':' for sub-paths).</summary>
        public static bool Has(Node node, string property)
        {
            int colon = property.IndexOf(':');
            string name = colon >= 0 ? property.Substring(0, colon) : property;
            foreach (var info in node.GetPropertyList())
                if (info["name"].AsString() == name) return true;
            return false;
        }
    }

    /// <summary>Turning nodes on and off: visibility plus processing.</summary>
    public static class Activity
    {
        static readonly StringName SavedMode = "_strand_process_mode";

        /// <summary>Shows or hides a node and turns its processing on or off (its previous process mode comes back).</summary>
        public static void SetActive(Node node, bool active)
        {
            SetVisible(node, active);
            if (active)
            {
                if (node.ProcessMode != Node.ProcessModeEnum.Disabled) return;
                node.ProcessMode = node.HasMeta(SavedMode) ? (Node.ProcessModeEnum)(int)node.GetMeta(SavedMode) : Node.ProcessModeEnum.Inherit;
                node.RemoveMeta(SavedMode);
            }
            else if (node.ProcessMode != Node.ProcessModeEnum.Disabled)
            {
                node.SetMeta(SavedMode, (int)node.ProcessMode);
                node.ProcessMode = Node.ProcessModeEnum.Disabled;
            }
        }

        /// <summary>Sets Visible on 2D, 3D and UI nodes. Returns false for nodes that cannot be seen.</summary>
        public static bool SetVisible(Node node, bool visible)
        {
            switch (node)
            {
                case CanvasItem ci: ci.Visible = visible; return true;
                case Node3D n3: n3.Visible = visible; return true;
                case CanvasLayer layer: layer.Visible = visible; return true;
                default: return false;
            }
        }

        /// <summary>True when the node's processing is on (process mode Disabled, here or inherited, turns it off).</summary>
        public static bool IsProcessing(Node node)
        {
            for (Node? n = node; n != null; n = n.GetParent())
            {
                var mode = n.ProcessMode;
                if (mode == Node.ProcessModeEnum.Disabled) return false;
                if (mode != Node.ProcessModeEnum.Inherit) return true;
            }
            return true;
        }

        /// <summary>In the tree, visible (when it can be seen) and processing.</summary>
        public static bool IsActive(Node node)
        {
            if (!node.IsInsideTree() || !IsProcessing(node)) return false;
            return node switch
            {
                CanvasItem ci => ci.IsVisibleInTree(),
                Node3D n3 => n3.IsVisibleInTree(),
                _ => true,
            };
        }
    }

    /// <summary>Reads and writes the color of whatever draws a node.</summary>
    public static class Tint
    {
        static readonly StringName OwnMaterial = "_strand_material";

        /// <summary>
        /// The color of a node: modulate for 2D, UI, Sprite3D and Label3D; light color for lights; the
        /// albedo of a 3D mesh or CSG shape, which gets its own copy of the material first so other
        /// nodes keep theirs. <paramref name="owner"/> is the object whose color changes (for tweens).
        /// </summary>
        public static bool TryGet(Node node, out GodotObject owner, out Func<Color> get, out Action<Color> set)
        {
            switch (node)
            {
                case CanvasItem ci:
                    owner = ci; get = () => ci.Modulate; set = c => ci.Modulate = c;
                    return true;
                case SpriteBase3D sprite:
                    owner = sprite; get = () => sprite.Modulate; set = c => sprite.Modulate = c;
                    return true;
                case Label3D label:
                    owner = label; get = () => label.Modulate; set = c => label.Modulate = c;
                    return true;
                case Light3D light:
                    owner = light; get = () => light.LightColor; set = c => light.LightColor = c;
                    return true;
                case GeometryInstance3D geometry:
                    var material = OwnMaterialOf(geometry);
                    owner = material;
                    get = () => material.AlbedoColor;
                    set = c =>
                    {
                        material.AlbedoColor = c;
                        if (c.A < 0.999f && material.Transparency == BaseMaterial3D.TransparencyEnum.Disabled)
                            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    };
                    return true;
                default:
                    owner = node; get = () => Colors.White; set = _ => { };
                    return false;
            }
        }

        static BaseMaterial3D OwnMaterialOf(GeometryInstance3D geometry)
        {
            if (geometry.MaterialOverride is BaseMaterial3D current && current.HasMeta(OwnMaterial)) return current;
            Material? source = geometry.MaterialOverride;
            if (source == null && geometry is MeshInstance3D mesh && mesh.Mesh != null && mesh.Mesh.GetSurfaceCount() > 0)
                source = mesh.GetActiveMaterial(0);
            if (source == null && geometry is CsgPrimitive3D csg) source = csg.Get("material").AsGodotObject() as Material;
            var copy = source is BaseMaterial3D b ? (BaseMaterial3D)b.Duplicate() : new StandardMaterial3D();
            copy.SetMeta(OwnMaterial, true);
            geometry.MaterialOverride = copy;
            return copy;
        }
    }
}
