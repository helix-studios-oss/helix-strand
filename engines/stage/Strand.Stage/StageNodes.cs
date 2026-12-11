using System;
using System.Collections.Generic;
using System.Numerics;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Stage
{
    /// <summary>
    /// The <c>stage</c> catalog: Triggers, Instructions, Conditions and Signals of scene objects.
    /// Object parameters left empty mean the Event's object. Positions are pixels with y down.
    /// </summary>
    public static class StageNodes
    {
        public const string OnEnter = "stage.physics.on-enter@1";
        public const string OnExit = "stage.physics.on-exit@1";
        public const string OnClick = "stage.pointer.on-click@1";

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Triggers
            catalog.Add(NodeDescriptor.Trigger(OnEnter, "On enter", Tag(""))
                .WithDescription("Fires when another object's collider starts to overlap this object's collider (area or solid). The other object becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnExit, "On exit", Tag(""))
                .WithDescription("Fires when another object's collider stops overlapping this object's collider, or goes away. The other object becomes the run's Target."));
            catalog.Add(NodeDescriptor.Trigger(OnClick, "On click")
                .WithDescription("Fires when this object is clicked or tapped: pressed and released over it. The front-most object with this Trigger gets the click."));

            // Instructions
            catalog.Add(NodeDescriptor.Instruction("stage.object.set-active@1", "Set active", () => SetActive.Shared, Object("target"), Bool("active"))
                .WithDescription("Turns an object and its children on or off. While off they are not drawn, do not collide and their Events stop."));
            catalog.Add(NodeDescriptor.Instruction("stage.object.set-visible@1", "Set visible", () => SetVisible.Shared, Object("target"), Bool("visible"))
                .WithDescription("Shows or hides an object and its children. They keep running their Events and colliding while hidden."));
            catalog.Add(NodeDescriptor.Instruction("stage.object.destroy@1", "Destroy", () => DestroyObject.Shared, Object("target"), Number("delay", 0))
                .WithDescription("Removes an object and its children from the scene at the end of the frame, or after a delay in seconds."));
            catalog.Add(NodeDescriptor.Instruction("stage.object.spawn@1", "Spawn", () => Spawn.Shared,
                    Object("template").WithDescription("The object to copy, usually an inactive one kept as a template."),
                    Object("at"), Vector3("offset"))
                .WithDescription("Adds an active copy of an object (its children and Events too) at another object's position and rotation plus an offset in pixels."));
            catalog.Add(NodeDescriptor.Instruction("stage.object.set-color@1", "Set color", () => SetColor.Shared, Object("target"), Color("color", "#FFFFFF"))
                .WithDescription("Changes the fill color of a shape or the tint of a sprite. Its alpha also fades the object's text and children."));
            catalog.Add(NodeDescriptor.Instruction("stage.ui.show-message@1", "Show message", () => ShowMessage.Shared,
                    Any("text", Json.JsonValue.FromString("")), Number("seconds", 3))
                .WithDescription("Shows a message at the bottom of the screen."));
            catalog.Add(NodeDescriptor.Instruction("stage.ui.set-text@1", "Set text", () => SetText.Shared, Object("target"), Any("text", Json.JsonValue.FromString("")))
                .WithDescription("Changes the text an object shows. Use it for scores, timers and labels."));
            catalog.Add(NodeDescriptor.Instruction("stage.event.send-command@1", "Send command", () => SendCommand.Shared,
                    Object("target"), String("command", null).WithHint("command-name"),
                    Bool("children").WithDescription("Also send it to the Events of the target's children, for example to every answer button of a panel."))
                .WithDescription("Runs the On command Triggers with this name on every Event of the target. This Event's object becomes their Target."));
            catalog.Add(NodeDescriptor.Instruction("stage.scene.load@1", "Load scene", () => LoadScene.Shared, String("scene", null).WithHint("scene-path")
                    .WithDescription("A scene file, relative to this one, such as level-2.scene.json."))
                .WithDescription("Switches to another scene at the end of the frame. Global variables keep their values."));
            catalog.Add(NodeDescriptor.Instruction("stage.scene.reload@1", "Reload scene", () => ReloadScene.Shared)
                .WithDescription("Loads the current scene again at the end of the frame, for a Play again button. Global variables keep their values: reset them in an On start Event."));
            catalog.Add(NodeDescriptor.Instruction("stage.object.keep-moving@1", "Keep moving", () => new KeepMoving(),
                    Object("target"), Vector3("velocity", 0, 1, 0), Enum("space", "world", "world", "self"))
                .WithDescription("Moves an object every frame at a velocity in pixels per second (y points down), until the run ends. Self space turns the velocity with the object. Solid objects stop at other solid objects. The velocity is read every frame, so it can come from a Signal."));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition("stage.object.is-active@1", "Is active",
                    c => StageWorld.Of(c).Object(c, "target").ActiveInHierarchy, Object("target"))
                .WithDescription("True when the object and its parents are active."));
            catalog.Add(NodeDescriptor.ForCondition("stage.object.has-tag@1", "Has tag",
                    c => StageWorld.Of(c).Object(c, "target").HasTag(c.Text("tag")), Object("target"), Tag("player"))
                .WithDescription("True when the object has a tag, such as player or enemy (case does not matter)."));
            catalog.Add(NodeDescriptor.ForCondition("stage.physics.is-touching@1", "Is touching", IsTouching, Object("target"), Tag(""))
                .WithDescription("True when the object's collider overlaps or touches another collider (with the tag, if one is given). Handy to check for ground under a player."));
            catalog.Add(NodeDescriptor.ForCondition("stage.random.chance@1", "Chance",
                    c => StageWorld.Of(c).Random.NextDouble() * 100.0 < c.Number("percent"), Number("percent", 50))
                .WithDescription("True this percent of the times it is checked: drops, critical hits, random events."));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal("stage.object.position@1", "Position", ParamType.Vector3, c =>
                {
                    var p = StageWorld.Of(c).Object(c, "target").WorldPosition;
                    return Value.FromVector(p.X, p.Y, 0);
                }, Object("target"))
                .WithDescription("The position of an object on screen, in pixels (x, y, 0)."));
            catalog.Add(NodeDescriptor.ForSignal("stage.object.name@1", "Name", ParamType.String,
                c => Value.FromText(StageWorld.Of(c).Object(c, "target").Name), Object("target")));
            catalog.Add(NodeDescriptor.ForSignal("stage.random.number@1", "Random number", ParamType.Number, c =>
                {
                    var random = StageWorld.Of(c).Random;
                    double min = c.Number("min"), max = c.Number("max");
                    if (max < min) (min, max) = (max, min);
                    if (c.Bool("whole"))
                    {
                        long lo = (long)Math.Ceiling(min), hi = (long)Math.Floor(max);
                        return Value.FromNumber(hi < lo ? lo : lo + (long)Math.Floor(random.NextDouble() * (hi - lo + 1)));
                    }
                    return Value.FromNumber(min + (max - min) * random.NextDouble());
                }, Number("min", 0), Number("max", 1), Bool("whole").WithDescription("Only whole numbers, both ends included (1 to 6 rolls a die)."))
                .WithDescription("A new random number each time it is read."));
            catalog.Add(NodeDescriptor.ForSignal("stage.math.vector@1", "Vector", ParamType.Vector3,
                    c => Value.FromVector(c.Number("x"), c.Number("y"), c.Number("z")), Number("x"), Number("y"), Number("z"))
                .WithDescription("Builds a position or direction from three numbers, so each one can come from a Signal (a random x, a variable…)."));
            Present(catalog);
            return catalog;
        }

        static ParamDescriptor Tag(string defaultValue) => String("tag", defaultValue).WithHint("tag")
            .WithDescription(defaultValue.Length == 0 ? "Only objects with this tag. Empty accepts any object." : "A tag of the object, such as player.");

        static bool IsTouching(NodeContext c)
        {
            var world = StageWorld.Of(c);
            var obj = world.Object(c, "target");
            string tag = c.Text("tag");
            foreach (var other in world.Overlapping(obj, slack: 0.5f))
                if (tag.Length == 0 || other.HasTag(tag)) return true;
            return false;
        }

        static void Present(NodeCatalog catalog)
        {
            void P(string id, string icon, string summary)
            {
                if (catalog.TryGet(id, out var d)) d.WithIcon(icon).WithSummary(summary);
            }
            P(OnEnter, "log-in", "On enter[ with tag {tag}]");
            P(OnExit, "log-out", "On exit[ with tag {tag}]");
            P(OnClick, "mouse-pointer-click", "On click");
            P("stage.object.set-active@1", "power", "Set {target} active: {active}");
            P("stage.object.set-visible@1", "eye", "Set {target} visible: {visible}");
            P("stage.object.destroy@1", "trash-2", "Destroy {target}[ after {delay} s]");
            P("stage.object.spawn@1", "copy-plus", "Spawn {template} at {at}[ + {offset}]");
            P("stage.object.set-color@1", "palette", "Set color of {target} to {color}");
            P("stage.ui.show-message@1", "message-square", "Show message {text}[ for {seconds} s]");
            P("stage.ui.set-text@1", "text-cursor-input", "Set text of {target} to {text}");
            P("stage.event.send-command@1", "send", "Send {command} to {target}[ and children: {children}]");
            P("stage.scene.load@1", "clapperboard", "Load scene {scene}");
            P("stage.scene.reload@1", "refresh-cw", "Reload this scene");
            P("stage.object.keep-moving@1", "move-right", "Keep moving {target} at {velocity} per second[ ({space} space)]");
            P("stage.object.is-active@1", "eye", "{target} is active");
            P("stage.object.has-tag@1", "tag", "{target} has tag {tag}");
            P("stage.physics.is-touching@1", "boxes", "{target} is touching[ tag {tag}]");
            P("stage.random.chance@1", "dices", "{percent}% chance");
            P("stage.object.position@1", "map-pin", "Position of {target}");
            P("stage.object.name@1", "type", "Name of {target}");
            P("stage.random.number@1", "dices", "Random {min} to {max}[ whole: {whole}]");
            P("stage.math.vector@1", "move-3d", "({x}, {y}, {z})");
        }

        internal static Vector2 V2(IReadOnlyList<double> v) => new Vector2((float)v[0], v.Count > 1 ? (float)v[1] : 0f);

        sealed class SetActive : Instruction
        {
            public static readonly SetActive Shared = new SetActive();

            protected override Step Enter(InstructionContext ctx)
            {
                StageWorld.Of(ctx).Object(ctx, "target").SetActive(ctx.Bool("active"));
                return Step.Next;
            }
        }

        sealed class SetVisible : Instruction
        {
            public static readonly SetVisible Shared = new SetVisible();

            protected override Step Enter(InstructionContext ctx)
            {
                StageWorld.Of(ctx).Object(ctx, "target").Visible = ctx.Bool("visible");
                return Step.Next;
            }
        }

        sealed class DestroyObject : Instruction
        {
            public static readonly DestroyObject Shared = new DestroyObject();

            protected override Step Enter(InstructionContext ctx)
            {
                var world = StageWorld.Of(ctx);
                world.Destroy(world.Object(ctx, "target"), ctx.Number("delay"));
                return Step.Next;
            }
        }

        sealed class Spawn : Instruction
        {
            public static readonly Spawn Shared = new Spawn();

            protected override Step Enter(InstructionContext ctx)
            {
                var world = StageWorld.Of(ctx);
                var template = world.Object(ctx, "template");
                var at = world.Object(ctx, "at");
                world.Spawn(template, at.WorldPosition + V2(ctx.Vector("offset")), at.WorldRotation);
                return Step.Next;
            }
        }

        sealed class SetColor : Instruction
        {
            public static readonly SetColor Shared = new SetColor();

            protected override Step Enter(InstructionContext ctx)
            {
                var obj = StageWorld.Of(ctx).Object(ctx, "target");
                obj.Color = StageColor.Parse(ctx.Color("color"), obj.Color);
                return Step.Next;
            }
        }

        sealed class ShowMessage : Instruction
        {
            public static readonly ShowMessage Shared = new ShowMessage();

            protected override Step Enter(InstructionContext ctx)
            {
                StageWorld.Of(ctx).ShowMessage(ctx.Any("text").ToText(), ctx.Number("seconds"));
                return Step.Next;
            }
        }

        sealed class SetText : Instruction
        {
            public static readonly SetText Shared = new SetText();

            protected override Step Enter(InstructionContext ctx)
            {
                StageWorld.Of(ctx).Object(ctx, "target").Text = ctx.Any("text").ToText();
                return Step.Next;
            }
        }

        sealed class SendCommand : Instruction
        {
            public static readonly SendCommand Shared = new SendCommand();

            protected override Step Enter(InstructionContext ctx)
            {
                var world = StageWorld.Of(ctx);
                var target = world.Object(ctx, "target");
                string command = ctx.Text("command");
                var sender = (ctx.Event.Owner as StageEvent)?.Object;
                var events = new List<StageEvent>();
                Collect(target, ctx.Bool("children"), events);
                foreach (var ev in events) ev.Instance?.SendCommand(command, sender);
                return Step.Next;
            }

            static void Collect(StageObject obj, bool children, List<StageEvent> into)
            {
                into.AddRange(obj.Events);
                if (!children) return;
                foreach (var child in obj.Children)
                    if (!child.IsDestroyed && child.ActiveSelf) Collect(child, true, into);
            }
        }

        sealed class LoadScene : Instruction
        {
            public static readonly LoadScene Shared = new LoadScene();

            protected override Step Enter(InstructionContext ctx)
            {
                var world = StageWorld.Of(ctx);
                string path = ctx.Text("scene");
                if (!System.IO.File.Exists(world.AssetPath(path)))
                    throw new StrandException(ErrorCodes.InvalidValue, $"Load scene: there is no scene file at '{path}'");
                world.RequestScene(path);
                return Step.Next;
            }
        }

        sealed class ReloadScene : Instruction
        {
            public static readonly ReloadScene Shared = new ReloadScene();

            protected override Step Enter(InstructionContext ctx)
            {
                StageWorld.Of(ctx).RequestReload();
                return Step.Next;
            }
        }

        sealed class KeepMoving : Instruction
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
                var step = V2(ctx.Vector("velocity")) * dt;
                if (ctx.Enum("space") == "self")
                {
                    double a = obj.WorldRotation * Math.PI / 180;
                    float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                    step = new Vector2(step.X * cos - step.Y * sin, step.X * sin + step.Y * cos);
                }
                obj.World.Move(obj, step);
                return Step.Running;
            }
        }
    }
}
