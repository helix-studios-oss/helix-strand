#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Tween
{
    /// <summary>The <c>tween</c> module: animate position, rotation, scale, color and alpha with easing.</summary>
    public sealed class TweenModule : IStrandNodeProvider
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] Modes = { "wait", "continue" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] Clocks = { "game", "real" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] Spaces = { "world", "local" };

        public void AddNodes(NodeCatalog catalog)
        {
            Add(catalog, "tween.transform.move-to@1", "Move to", "move", "Move {target} to {position} in {duration} s",
                "Moves an object to a position.", () => new MoveTo(absolute: true), Vector3("position"), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.move-by@1", "Move by", "move-3d", "Move {target} by {offset} in {duration} s",
                "Moves an object by an offset from where it is. It adds to other movement, so a zigzag and a fall can run together.", () => new MoveTo(absolute: false), Vector3("offset", 0, 1, 0), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.rotate-to@1", "Rotate to", "rotate-3d", "Rotate {target} to {angles} in {duration} s",
                "Rotates an object to Euler angles.", () => new RotateTo(absolute: true), Vector3("angles"), Enum("space", "world", Spaces));
            Add(catalog, "tween.transform.rotate-by@1", "Rotate by", "rotate-cw", "Rotate {target} by {angles} in {duration} s",
                "Rotates an object by Euler angles; several full turns work.", () => new RotateTo(absolute: false), Vector3("angles", 0, 90, 0), Enum("space", "local", "local", "world"));
            Add(catalog, "tween.transform.scale-to@1", "Scale to", "scaling", "Scale {target} to {scale} in {duration} s",
                "Changes an object's local scale.", () => new ScaleTo(), Vector3("scale", 1, 1, 1));
            Add(catalog, "tween.renderer.color-to@1", "Color to", "palette", "Tint {target} to {color} in {duration} s",
                "Changes the color of a Renderer, SpriteRenderer or UI Graphic.", () => new ColorTo(), Color("color", "#FFFFFF"));
            Add(catalog, "tween.renderer.fade@1", "Fade", "blend", "Fade {target} to {alpha} in {duration} s",
                "Changes opacity: a CanvasGroup, a UI Graphic, a SpriteRenderer or a Renderer's color alpha.", () => new Fade(), Number("alpha", 0));

            catalog.Add(NodeDescriptor.Instruction("tween.control.stop@1", "Stop tweens", () => StopTweens.Shared, Object("target"))
                .WithDescription("Stops every tween of an object where it is.")
                .WithIcon("circle-stop").WithSummary("Stop tweens of {target}"));
            catalog.Add(NodeDescriptor.ForCondition("tween.control.is-tweening@1", "Is tweening",
                    c => StrandTweens.IsTweening(Targets.GameObject(c, "target")), Object("target"))
                .WithDescription("True while a tween is animating the object.")
                .WithIcon("activity").WithSummary("{target} is tweening"));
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
            ps.Add(Enum("clock", "game", Clocks).WithDescription("Real time ignores Time.timeScale, for pause menus."));
            catalog.Add(NodeDescriptor.Instruction(id, title, factory, ps.ToArray())
                .WithDescription(description)
                .WithIcon(icon)
                .WithSummary(summary + "[ {ease}][ {mode}][ ({clock} time)]"));
        }

        internal static Vector3 V3(IReadOnlyList<double> v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);
    }

    /// <summary>Shared logic of tween Instructions: duration, ease, clock and wait mode.</summary>
    public abstract class TweenInstruction : Instruction
    {
        TweenHandle? handle;

        protected abstract TweenHandle Begin(InstructionContext ctx, GameObject target, double duration, string ease, bool realTime);

        protected override Step Enter(InstructionContext ctx)
        {
            var target = Targets.GameObject(ctx, "target");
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

        protected override TweenHandle Begin(InstructionContext ctx, GameObject target, double duration, string ease, bool realTime)
        {
            var t = target.transform;
            bool local = ctx.Enum("space") == "local";
            if (!absolute)
            {
                // Move by adds its offset bit by bit, so it combines with other movement on the same
                // object (Keep moving, Move with input, physics) instead of overriding it.
                var offset = TweenModule.V3(ctx.Vector("offset"));
                float applied = 0;
                return StrandTweens.Start(t, "move-by", duration, ease, realTime, k =>
                {
                    var step = offset * (k - applied);
                    applied = k;
                    if (local) t.localPosition += step; else t.position += step;
                });
            }
            Vector3 from = local ? t.localPosition : t.position;
            Vector3 to = TweenModule.V3(ctx.Vector("position"));
            return StrandTweens.Start(t, "position", duration, ease, realTime, k =>
            {
                var p = UnityEngine.Vector3.LerpUnclamped(from, to, k);
                if (local) t.localPosition = p; else t.position = p;
            });
        }
    }

    sealed class RotateTo : TweenInstruction
    {
        readonly bool absolute;
        public RotateTo(bool absolute) { this.absolute = absolute; }

        protected override TweenHandle Begin(InstructionContext ctx, GameObject target, double duration, string ease, bool realTime)
        {
            var t = target.transform;
            bool local = ctx.Enum("space") == "local";
            var angles = TweenModule.V3(ctx.Vector("angles"));
            if (absolute)
            {
                Quaternion from = local ? t.localRotation : t.rotation, to = Quaternion.Euler(angles);
                return StrandTweens.Start(t, "rotation", duration, ease, realTime, k =>
                {
                    var r = Quaternion.SlerpUnclamped(from, to, k);
                    if (local) t.localRotation = r; else t.rotation = r;
                });
            }
            float applied = 0;
            var space = local ? Space.Self : Space.World;
            return StrandTweens.Start(t, "rotation", duration, ease, realTime, k =>
            {
                t.Rotate(angles * (k - applied), space); // incremental, so full turns work
                applied = k;
            });
        }
    }

    sealed class ScaleTo : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, GameObject target, double duration, string ease, bool realTime)
        {
            var t = target.transform;
            Vector3 from = t.localScale, to = TweenModule.V3(ctx.Vector("scale"));
            return StrandTweens.Start(t, "scale", duration, ease, realTime, k => t.localScale = UnityEngine.Vector3.LerpUnclamped(from, to, k));
        }
    }

    /// <summary>Reads and writes the color of whatever draws an object.</summary>
    static class Tint
    {
        public static bool TryGet(GameObject go, out UnityEngine.Object owner, out Func<Color> get, out Action<Color> set)
        {
            if (go.TryGetComponent<SpriteRenderer>(out var sprite))
            {
                owner = sprite; get = () => sprite.color; set = c => sprite.color = c;
                return true;
            }
#if STRAND_UGUI
            if (go.TryGetComponent<UnityEngine.UI.Graphic>(out var graphic))
            {
                owner = graphic; get = () => graphic.color; set = c => graphic.color = c;
                return true;
            }
#endif
            if (go.TryGetComponent<Renderer>(out var renderer))
            {
                var material = renderer.material; // instance, so other objects keep their color
                string property = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                owner = renderer; get = () => material.GetColor(property); set = c => material.SetColor(property, c);
                return true;
            }
            owner = go; get = () => UnityEngine.Color.white; set = _ => { };
            return false;
        }
    }

    sealed class ColorTo : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, GameObject target, double duration, string ease, bool realTime)
        {
            if (!Tint.TryGet(target, out var owner, out var get, out var set))
                throw new StrandException(ErrorCodes.InvalidValue, $"Color to: {target.name} has no Renderer, SpriteRenderer or UI Graphic");
            ColorText.TryParse(ctx.Color("color"), out var r, out var g, out var b, out var a);
            Color from = get(), to = new Color((float)r, (float)g, (float)b, (float)a);
            return StrandTweens.Start(owner, "color", duration, ease, realTime, k => set(UnityEngine.Color.LerpUnclamped(from, to, k)));
        }
    }

    sealed class Fade : TweenInstruction
    {
        protected override TweenHandle Begin(InstructionContext ctx, GameObject target, double duration, string ease, bool realTime)
        {
            float to = Mathf.Clamp01((float)ctx.Number("alpha"));
            if (target.TryGetComponent<CanvasGroup>(out var group))
            {
                float from = group.alpha;
                return StrandTweens.Start(group, "alpha", duration, ease, realTime, k => group.alpha = Mathf.LerpUnclamped(from, to, k));
            }
            if (!Tint.TryGet(target, out var owner, out var get, out var set))
                throw new StrandException(ErrorCodes.InvalidValue, $"Fade: {target.name} has no CanvasGroup, Graphic or Renderer");
            float start = get().a;
            return StrandTweens.Start(owner, "color", duration, ease, realTime, k =>
            {
                var c = get();
                c.a = Mathf.LerpUnclamped(start, to, k);
                set(c);
            });
        }
    }

    sealed class StopTweens : Instruction
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly StopTweens Shared = new StopTweens();

        protected override Step Enter(InstructionContext ctx)
        {
            var go = Targets.GameObject(ctx, "target");
            StrandTweens.Kill(go);
            return Step.Next;
        }
    }
}
