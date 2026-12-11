#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;
using Strand.GodotEngine;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Tween
{
    /// <summary>
    /// The <c>tween</c> module for Godot: animate position, rotation, scale, color and alpha of 2D, 3D
    /// and UI nodes with easing. Same node ids and parameters as in Unity. Angles are in degrees; 2D
    /// and UI nodes use x and y of vectors and the z angle.
    /// </summary>
    public sealed class TweenModule : IStrandNodeProvider, IStrandHostSetup
    {
        static readonly string[] Modes = { "wait", "continue" };
        static readonly string[] Clocks = { "game", "real" };
        static readonly string[] Spaces = { "world", "local" };

        public void AddNodes(NodeCatalog catalog)
        {
            Add(catalog, "tween.transform.move-to@1", "Move to", "move", "Move {target} to {position} in {duration} s",
                "Moves a node to a position.", () => new MoveTo(absolute: true), Vector3("position"), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.move-by@1", "Move by", "move-3d", "Move {target} by {offset} in {duration} s",
                "Moves a node by an offset from where it is. It adds to other movement, so a zigzag and a fall can run together.", () => new MoveTo(absolute: false), Vector3("offset", 0, 1, 0), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.rotate-to@1", "Rotate to", "rotate-3d", "Rotate {target} to {angles} in {duration} s",
                "Rotates a node to Euler angles in degrees (2D and UI nodes use z).", () => new RotateTo(absolute: true), Vector3("angles"), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.rotate-by@1", "Rotate by", "rotate-cw", "Rotate {target} by {angles} in {duration} s",
                "Rotates a node by Euler angles in degrees; several full turns work (2D and UI nodes use z).", () => new RotateTo(absolute: false), Vector3("angles", 0, 90, 0), Enum("space", "local", "local", "world"));
            Add(catalog, "tween.transform.scale-to@1", "Scale to", "scaling", "Scale {target} to {scale} in {duration} s",
                "Changes a node's scale.", () => new ScaleTo(), Vector3("scale", 1, 1, 1));
            Add(catalog, "tween.renderer.color-to@1", "Color to", "palette", "Tint {target} to {color} in {duration} s",
                "Changes the color of a node: modulate for 2D, UI and sprites, albedo for 3D meshes, color for lights.", () => new ColorTo(), Color("color", "#FFFFFF"));
            Add(catalog, "tween.renderer.fade@1", "Fade", "blend", "Fade {target} to {alpha} in {duration} s",
                "Changes opacity: the modulate alpha of 2D and UI nodes (children included) or a 3D mesh's albedo alpha.", () => new Fade(), Number("alpha", 0));

            catalog.Add(NodeDescriptor.Instruction("tween.control.stop@1", "Stop tweens", () => StopTweens.Shared, Object("target"))
                .WithDescription("Stops every tween of a node where it is.")
                .WithIcon("circle-stop").WithSummary("Stop tweens of {target}"));
            catalog.Add(NodeDescriptor.ForCondition("tween.control.is-tweening@1", "Is tweening",
                    c => StrandTweens.IsTweening(Targets.Node(c, "target")), Object("target"))
                .WithDescription("True while a tween is animating the node.")
                .WithIcon("activity").WithSummary("{target} is tweening"));
        }

        public void SetUp(Host host) => StrandTweens.Reset();

        static void Add(NodeCatalog catalog, string id, string title, string icon, string summary, string description,
            Func<Instruction> factory, params ParamDescriptor[] specific)
        {
            var ps = new List<ParamDescriptor> { Object("target") };
            ps.AddRange(specific);
            ps.Add(Number("duration", 1));
            var ease = Enum("ease", Easing.Default, Easing.Names).WithHint("ease");
            foreach (var name in Easing.Names) ease.WithOptionLabel(name, Easing.Label(name));
            ps.Add(ease);
            ps.Add(Enum("mode", "wait", Modes)
                .WithOptionLabel("wait", "and wait").WithOptionLabel("continue", "without waiting")
                .WithDescription("Wait: the next Instruction starts when the tween ends. Continue: it starts at once."));
            ps.Add(Enum("clock", "game", Clocks).WithDescription("Real time keeps going while the game is paused, for pause menus."));
            catalog.Add(NodeDescriptor.Instruction(id, title, factory, ps.ToArray())
                .WithDescription(description)
                .WithIcon(icon)
                .WithSummary(summary + "[ {ease}][ {mode}][ ({clock} time)]"));
        }

        internal static Vector3 V3(IReadOnlyList<double> v) => new Vector3((float)v[0], (float)v[1], v.Count > 2 ? (float)v[2] : 0f);

        internal static StrandException NotSpatial(NodeContext ctx, Node node) =>
            new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {node.Name} is not a 2D, 3D or UI node");
    }

    /// <summary>Shared logic of tween Instructions: duration, ease, clock and wait mode.</summary>
    public abstract class TweenInstruction : Instruction
    {
        TweenHandle? handle;

        protected abstract TweenHandle Begin(InstructionContext ctx, Node target, double duration, string ease, bool realTime);

        protected override Step Enter(InstructionContext ctx)
        {
            var target = Targets.Node(ctx, "target");
            handle = Begin(ctx, target, Math.Max(0, ctx.Number("duration")), ctx.Enum("ease"), ctx.Enum("clock") == "real");
            return handle.Done || ctx.Enum("mode") == "continue" ? Step.Next : Step.Running;
        }

        protected override Step Tick(InstructionContext ctx) => handle == null || handle.Done ? Step.Next : Step.Running;

        // A canceled run stops the tween it was waiting for, so a restarted Event starts clean.
        protected override void Cancel(InstructionContext ctx) => handle?.Kill();
    }

    sealed class MoveTo : TweenInstruction
    {
        readonly bool absolute;
        public MoveTo(bool absolute) { this.absolute = absolute; }

        protected override TweenHandle Begin(InstructionContext ctx, Node target, double duration, string ease, bool realTime)
        {
            bool local = ctx.Enum("space") == "local";
            var v = TweenModule.V3(ctx.Vector(absolute ? "position" : "offset"));
            if (!absolute)
            {
                // Move by adds its offset bit by bit, so it combines with other movement on the same
                // node (Keep moving, Move with input, physics) instead of overriding it.
                float applied = 0;
                return target switch
                {
                    Node3D n3 => StrandTweens.Start(n3, n3, "move-by", duration, ease, realTime, k =>
                    {
                        var step = v * (k - applied);
                        applied = k;
                        if (local) n3.Position += step; else n3.GlobalPosition += step;
                    }),
                    Node2D n2 => StrandTweens.Start(n2, n2, "move-by", duration, ease, realTime, k =>
                    {
                        var step = new Vector2(v.X, v.Y) * (k - applied);
                        applied = k;
                        if (local) n2.Position += step; else n2.GlobalPosition += step;
                    }),
                    Control ui => StrandTweens.Start(ui, ui, "move-by", duration, ease, realTime, k =>
                    {
                        var step = new Vector2(v.X, v.Y) * (k - applied);
                        applied = k;
                        ui.Position += step;
                    }),
                    _ => throw TweenModule.NotSpatial(ctx, target),
                };
            }
            switch (target)
            {
                case Node3D n3:
                {
                    var from = local ? n3.Position : n3.GlobalPosition;
                    return StrandTweens.Start(n3, n3, "position", duration, ease, realTime, k =>
                    {
                        var p = from.Lerp(v, k);
                        if (local) n3.Position = p; else n3.GlobalPosition = p;
                    });
                }
                case Node2D n2:
                {
                    var from = local ? n2.Position : n2.GlobalPosition;
                    var to = new Vector2(v.X, v.Y);
                    return StrandTweens.Start(n2, n2, "position", duration, ease, realTime, k =>
                    {
                        var p = from.Lerp(to, k);
                        if (local) n2.Position = p; else n2.GlobalPosition = p;
                    });
                }
                case Control ui:
                {
                    var from = local ? ui.Position : ui.GlobalPosition;
                    var to = new Vector2(v.X, v.Y);
                    return StrandTweens.Start(ui, ui, "position", duration, ease, realTime, k =>
                    {
                        var p = from.Lerp(to, k);
                        if (local) ui.Position = p; else ui.GlobalPosition = p;
                    });
                }
                default:
                    throw TweenModule.NotSpatial(ctx, target);
            }
        }
    }

    sealed class RotateTo : TweenInstruction
    {
        readonly bool absolute;
        public RotateTo(bool absolute) { this.absolute = absolute; }

        protected override TweenHandle Begin(InstructionContext ctx, Node target, double duration, string ease, bool realTime)
        {
            bool local = ctx.Enum("space") == "local";
            var degrees = TweenModule.V3(ctx.Vector("angles"));
            var radians = degrees * (Mathf.Pi / 180f);
            float applied = 0;
            switch (target)
            {
                case Node3D n3 when absolute:
                {
                    var from = local ? n3.Quaternion : n3.GlobalBasis.GetRotationQuaternion();
                    var to = Quaternion.FromEuler(radians);
                    return StrandTweens.Start(n3, n3, "rotation", duration, ease, realTime, k =>
                    {
                        var q = from.Slerp(to, k);
                        if (local) n3.Quaternion = q;
                        else n3.GlobalBasis = new Basis(q).Scaled(n3.GlobalBasis.Scale);
                    });
                }
                case Node3D n3:
                    return StrandTweens.Start(n3, n3, "rotation", duration, ease, realTime, k =>
                    {
                        // Incremental, so full turns work.
                        var q = Quaternion.FromEuler(radians * (k - applied));
                        applied = k;
                        float angle = q.GetAngle();
                        if (angle < 1e-6f) return;
                        var axis = q.GetAxis().Normalized();
                        if (local) n3.RotateObjectLocal(axis, angle); else n3.GlobalRotate(axis, angle);
                    });
                case Node2D n2:
                {
                    float from = local ? n2.Rotation : n2.GlobalRotation;
                    return StrandTweens.Start(n2, n2, "rotation", duration, ease, realTime, k =>
                    {
                        if (absolute)
                        {
                            float r = Mathf.LerpAngle(from, radians.Z, k);
                            if (local) n2.Rotation = r; else n2.GlobalRotation = r;
                        }
                        else
                        {
                            n2.Rotation += radians.Z * (k - applied);
                            applied = k;
                        }
                    });
                }
                case Control ui:
                {
                    float from = ui.Rotation;
                    return StrandTweens.Start(ui, ui, "rotation", duration, ease, realTime, k =>
                    {
                        if (absolute) ui.Rotation = Mathf.LerpAngle(from, radians.Z, k);
                        else { ui.Rotation += radians.Z * (k - applied); applied = k; }
                    });
                }
                default:
                    throw TweenModule.NotSpatial(ctx, target);
            }
        }
    }

    sealed class ScaleTo : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, Node target, double duration, string ease, bool realTime)
        {
            var to = TweenModule.V3(ctx.Vector("scale"));
            switch (target)
            {
                case Node3D n3:
                {
                    var from = n3.Scale;
                    // A zero scale breaks a 3D basis, so the smallest scale is tiny instead.
                    return StrandTweens.Start(n3, n3, "scale", duration, ease, realTime, k => n3.Scale = SafeScale(from.Lerp(to, k)));
                }
                case Node2D n2:
                {
                    var from = n2.Scale;
                    var to2 = new Vector2(to.X, to.Y);
                    return StrandTweens.Start(n2, n2, "scale", duration, ease, realTime, k => n2.Scale = from.Lerp(to2, k));
                }
                case Control ui:
                {
                    var from = ui.Scale;
                    var to2 = new Vector2(to.X, to.Y);
                    return StrandTweens.Start(ui, ui, "scale", duration, ease, realTime, k => ui.Scale = from.Lerp(to2, k));
                }
                default:
                    throw TweenModule.NotSpatial(ctx, target);
            }
        }

        static Vector3 SafeScale(Vector3 s)
        {
            const float min = 1e-4f;
            static float F(float x) => Mathf.Abs(x) < min ? (x < 0 ? -min : min) : x;
            return new Vector3(F(s.X), F(s.Y), F(s.Z));
        }
    }

    sealed class ColorTo : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, Node target, double duration, string ease, bool realTime)
        {
            if (!Tint.TryGet(target, out var owner, out var get, out var set))
                throw new StrandException(ErrorCodes.InvalidValue, $"Color to: {target.Name} has no color (a 2D, UI, sprite, mesh or light node)");
            Color from = get(), to = StrandVariants.ToColor(ctx.Color("color"));
            return StrandTweens.Start(owner, target, "color", duration, ease, realTime, k => set(from.Lerp(to, k)));
        }
    }

    sealed class Fade : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, Node target, double duration, string ease, bool realTime)
        {
            float to = Mathf.Clamp((float)ctx.Number("alpha"), 0f, 1f);
            if (!Tint.TryGet(target, out var owner, out var get, out var set))
                throw new StrandException(ErrorCodes.InvalidValue, $"Fade: {target.Name} has no color (a 2D, UI, sprite or mesh node)");
            float start = get().A;
            return StrandTweens.Start(owner, target, "color", duration, ease, realTime, k =>
            {
                var c = get();
                c.A = Mathf.Lerp(start, to, k);
                set(c);
            });
        }
    }

    sealed class StopTweens : Instruction
    {
        public static readonly StopTweens Shared = new StopTweens();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandTweens.Kill(Targets.Node(ctx, "target"));
            return Step.Next;
        }
    }
}
