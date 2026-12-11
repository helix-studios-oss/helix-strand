using System;
using System.Collections.Generic;
using Vec2 = System.Numerics.Vector2;
using Strand.Catalog;
using Strand.Modules.Tween;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Stage.Modules
{
    /// <summary>
    /// The <c>tween</c> module for Stage: animate position, rotation, scale, color and alpha of objects
    /// with easing. Same node ids and parameters as in Unity and Godot. Vectors use x and y (pixels,
    /// y down) and angles use z (degrees, clockwise).
    /// </summary>
    public sealed class TweenModule : IStageModule
    {
        static readonly string[] Modes = { "wait", "continue" };
        static readonly string[] Clocks = { "game", "real" };
        static readonly string[] Spaces = { "world", "local" };

        public void AddNodes(NodeCatalog catalog)
        {
            Add(catalog, "tween.transform.move-to@1", "Move to", "move", "Move {target} to {position} in {duration} s",
                "Moves an object to a position in pixels.", () => new MoveTo(absolute: true), Vector3("position"), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.move-by@1", "Move by", "move-3d", "Move {target} by {offset} in {duration} s",
                "Moves an object by an offset in pixels from where it is (y points down). It adds to other movement, so a zigzag and a fall can run together.", () => new MoveTo(absolute: false), Vector3("offset", 0, 1, 0), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.rotate-to@1", "Rotate to", "rotate-3d", "Rotate {target} to {angles} in {duration} s",
                "Rotates an object to an angle in degrees (z, clockwise).", () => new RotateTo(absolute: true), Vector3("angles"), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.rotate-by@1", "Rotate by", "rotate-cw", "Rotate {target} by {angles} in {duration} s",
                "Rotates an object by an angle in degrees (z, clockwise); several full turns work.", () => new RotateTo(absolute: false), Vector3("angles", 0, 90, 0), Enum("space", "local", "local", "world"));
            Add(catalog, "tween.transform.scale-to@1", "Scale to", "scaling", "Scale {target} to {scale} in {duration} s",
                "Changes an object's scale (x and y).", () => new ScaleTo(), Vector3("scale", 1, 1, 1));
            Add(catalog, "tween.renderer.color-to@1", "Color to", "palette", "Tint {target} to {color} in {duration} s",
                "Changes the fill color of a shape or the tint of a sprite.", () => new ColorTo(), Color("color", "#FFFFFF"));
            Add(catalog, "tween.renderer.fade@1", "Fade", "blend", "Fade {target} to {alpha} in {duration} s",
                "Changes opacity: the alpha of the object's color, which also fades its text and children.", () => new Fade(), Number("alpha", 0));

            catalog.Add(NodeDescriptor.Instruction("tween.control.stop@1", "Stop tweens", () => StopTweens.Shared, Object("target"))
                .WithDescription("Stops every tween of an object where it is.")
                .WithIcon("circle-stop").WithSummary("Stop tweens of {target}"));
            catalog.Add(NodeDescriptor.ForCondition("tween.control.is-tweening@1", "Is tweening",
                    c => Tweens.Of(c).IsTweening(StageWorld.Of(c).Object(c, "target")), Object("target"))
                .WithDescription("True while a tween is animating the object.")
                .WithIcon("activity").WithSummary("{target} is tweening"));
        }

        public void SetUp(StageWorld world)
        {
            var tweens = world.Host.Service(_ => new Tweens(world));
            world.Host.Ticked += _ => tweens.Step(world.DeltaTime, world.RealDeltaTime);
        }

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

        sealed class StopTweens : Instruction
        {
            public static readonly StopTweens Shared = new StopTweens();

            protected override Step Enter(InstructionContext ctx)
            {
                Tweens.Of(ctx).Kill(StageWorld.Of(ctx).Object(ctx, "target"));
                return Step.Next;
            }
        }
    }

    /// <summary>One running animation of a property of an object.</summary>
    public sealed class TweenHandle
    {
        internal StageObject Target = null!;
        internal string Property = "";
        internal double Elapsed;
        internal double Duration;
        internal string Ease = Easing.Default;
        internal bool RealTime;
        internal Action<float>? Apply;

        public bool Done { get; private set; }

        /// <summary>Jumps to the end value and finishes.</summary>
        public void Complete()
        {
            if (Done) return;
            if (!Target.IsDestroyed) Apply?.Invoke(1f);
            Done = true;
        }

        /// <summary>Stops where it is.</summary>
        public void Kill() => Done = true;

        internal void Step(double dt, double realDt)
        {
            if (Done) return;
            if (Target.IsDestroyed) { Done = true; return; }
            Elapsed += RealTime ? realDt : dt;
            double k = Duration <= 0 ? 1 : Math.Min(1, Elapsed / Duration);
            Apply?.Invoke((float)Easing.Evaluate(Ease, k));
            if (k >= 1) Done = true;
        }
    }

    /// <summary>The tweens of a world. A new tween of the same object and property replaces the running one.</summary>
    public sealed class Tweens
    {
        readonly List<TweenHandle> active = new List<TweenHandle>();
        readonly StageWorld world;

        internal Tweens(StageWorld world) { this.world = world; }

        public static Tweens Of(NodeContext ctx) => ctx.Event.Host.Service(_ => new Tweens(StageWorld.Of(ctx)));

        public TweenHandle Start(StageObject target, string property, double duration, string ease, bool realTime, Action<float> apply)
        {
            foreach (var t in active)
                if (t.Target == target && t.Property == property) t.Kill();
            var handle = new TweenHandle { Target = target, Property = property, Duration = duration, Ease = ease, RealTime = realTime, Apply = apply };
            active.Add(handle);
            if (duration <= 0) handle.Complete();
            return handle;
        }

        /// <summary>Stops every tween of an object, leaving it where it is.</summary>
        public int Kill(StageObject target)
        {
            int count = 0;
            foreach (var t in active)
                if (!t.Done && t.Target == target) { t.Kill(); count++; }
            return count;
        }

        public bool IsTweening(StageObject target)
        {
            foreach (var t in active)
                if (!t.Done && t.Target == target) return true;
            return false;
        }

        internal void Step(double dt, double realDt)
        {
            for (int i = 0; i < active.Count; i++)
            {
                try { active[i].Step(dt, realDt); }
                catch (Exception e) { active[i].Kill(); world.Log("error", $"Tween: {e.Message}"); }
            }
            active.RemoveAll(t => t.Done);
        }
    }

    /// <summary>Shared logic of tween Instructions: duration, ease, clock and wait mode.</summary>
    public abstract class TweenInstruction : Instruction
    {
        TweenHandle? handle;

        protected abstract TweenHandle Begin(InstructionContext ctx, Tweens tweens, StageObject target, double duration, string ease, bool realTime);

        protected override Step Enter(InstructionContext ctx)
        {
            var target = StageWorld.Of(ctx).Object(ctx, "target");
            handle = Begin(ctx, Tweens.Of(ctx), target, Math.Max(0, ctx.Number("duration")), ctx.Enum("ease"), ctx.Enum("clock") == "real");
            return handle.Done || ctx.Enum("mode") == "continue" ? Step.Next : Step.Running;
        }

        protected override Step Tick(InstructionContext ctx) => handle == null || handle.Done ? Step.Next : Step.Running;

        // A canceled run stops the tween it was waiting for, so a restarted Event starts clean.
        protected override void Cancel(InstructionContext ctx) => handle?.Kill();

        internal static Vec2 V2(IReadOnlyList<double> v) => new Vec2((float)v[0], v.Count > 1 ? (float)v[1] : 0f);
    }

    sealed class MoveTo : TweenInstruction
    {
        readonly bool absolute;
        public MoveTo(bool absolute) { this.absolute = absolute; }

        protected override TweenHandle Begin(InstructionContext ctx, Tweens tweens, StageObject target, double duration, string ease, bool realTime)
        {
            bool local = ctx.Enum("space") == "local";
            var v = V2(ctx.Vector(absolute ? "position" : "offset"));
            if (!absolute)
            {
                // Move by adds its offset bit by bit, so it combines with other movement on the same
                // object (Keep moving, Move with input) instead of overriding it.
                float applied = 0;
                return tweens.Start(target, "move-by", duration, ease, realTime, k =>
                {
                    var step = v * (k - applied);
                    applied = k;
                    if (local) target.Position += step; else target.WorldPosition += step;
                });
            }
            var from = local ? target.Position : target.WorldPosition;
            return tweens.Start(target, "position", duration, ease, realTime, k =>
            {
                var p = Vec2.Lerp(from, v, k);
                if (local) target.Position = p; else target.WorldPosition = p;
            });
        }
    }

    sealed class RotateTo : TweenInstruction
    {
        readonly bool absolute;
        public RotateTo(bool absolute) { this.absolute = absolute; }

        protected override TweenHandle Begin(InstructionContext ctx, Tweens tweens, StageObject target, double duration, string ease, bool realTime)
        {
            var angles = ctx.Vector("angles");
            float z = angles.Count > 2 ? (float)angles[2] : 0f;
            bool world = ctx.Enum("space") == "world";
            float from = world ? target.WorldRotation : target.Rotation;
            float to = absolute ? from + ShortestTurn(from, z) : from + z;
            return tweens.Start(target, "rotation", duration, ease, realTime, k =>
            {
                float a = from + (to - from) * k;
                if (world) target.WorldRotation = a; else target.Rotation = a;
            });
        }

        static float ShortestTurn(float from, float to)
        {
            float d = (to - from) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }
    }

    sealed class ScaleTo : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, Tweens tweens, StageObject target, double duration, string ease, bool realTime)
        {
            var from = target.Scale;
            var to = V2(ctx.Vector("scale"));
            return tweens.Start(target, "scale", duration, ease, realTime, k => target.Scale = Vec2.Lerp(from, to, k));
        }
    }

    sealed class ColorTo : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, Tweens tweens, StageObject target, double duration, string ease, bool realTime)
        {
            var from = target.Color;
            var to = StageColor.Parse(ctx.Color("color"), from);
            return tweens.Start(target, "color", duration, ease, realTime, k => target.Color = StageColor.Lerp(from, to, k));
        }
    }

    sealed class Fade : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, Tweens tweens, StageObject target, double duration, string ease, bool realTime)
        {
            float start = target.Color.A;
            float to = Math.Max(0f, Math.Min(1f, (float)ctx.Number("alpha")));
            return tweens.Start(target, "color", duration, ease, realTime, k => target.Color = target.Color.WithAlpha(start + (to - start) * k));
        }
    }
}
