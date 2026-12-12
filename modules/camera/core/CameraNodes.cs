using System;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Camera
{
    /// <summary>Node ids of the camera module (spec: modules/camera/spec/camera-v0.md).</summary>
    public static class CameraIds
    {
        public const string Activate = "camera.shot.activate@1";
        public const string Release = "camera.shot.release@1";
        public const string SetPriority = "camera.shot.set-priority@1";
        public const string SetFollow = "camera.shot.set-follow@1";
        public const string SetLookAt = "camera.shot.set-look-at@1";
        public const string ClearLookAt = "camera.shot.clear-look-at@1";
        public const string Orbit = "camera.shot.orbit@1";
        public const string SwitchShoulder = "camera.shot.switch-shoulder@1";
        public const string Zoom = "camera.shot.zoom@1";
        public const string Shake = "camera.effect.shake@1";
        public const string StopShake = "camera.effect.stop-shake@1";
        public const string Kick = "camera.effect.kick@1";
        public const string SetDefaultBlend = "camera.brain.set-default-blend@1";
        public const string IsLive = "camera.shot.is-live@1";
        public const string IsCurrent = "camera.shot.is-current@1";
        public const string IsBlending = "camera.brain.is-blending@1";
        public const string Current = "camera.brain.current@1";
        public const string Fov = "camera.shot.fov@1";
        public const string OnShotChange = "camera.event.on-shot-change@1";
        public const string OnBlendEnd = "camera.event.on-blend-end@1";
        public const string OnLive = "camera.event.on-live@1";
        public const string OnNotLive = "camera.event.on-not-live@1";
    }

    /// <summary>Adds the camera module's nodes to a catalog.</summary>
    public static class CameraNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(CameraIds.Activate, "Show shot", () => ActivateStep.Shared, Shot(), BlendKind(), Duration())
                .WithDescription("Makes a shot live and puts it first among the shots of its priority, so the camera blends to it (unless a live shot has a higher priority). Blend: how to change to it; Usual takes the shot's Blend in or the brain's default.")
                .WithIcon("video").WithSummary("Show {shot}[ ({blend}, {duration} s)]"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.Release, "Release shot", () => ReleaseStep.Shared, Shot(), BlendKind(), Duration())
                .WithDescription("Makes a shot no longer live: the camera blends to the live shot with the highest priority. Blend: how to change to it. Finishes with ok = false when the shot was not live.")
                .WithIcon("video-off").WithSummary("Release {shot}[ ({blend}, {duration} s)]"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.SetPriority, "Set shot priority", () => SetPriorityStep.Shared, Shot(),
                    Integer("priority", 10).WithDescription("Among live shots the highest priority is shown."))
                .WithDescription("Changes a shot's priority. The camera changes shot when this makes another live shot the highest.")
                .WithIcon("list-ordered").WithSummary("Set priority of {shot} to {priority}"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.SetFollow, "Set what the shot follows", () => SetFollowStep.Shared, Shot(),
                    Object("target").WithDescription("The object to follow."))
                .WithDescription("Changes what a shot follows: the player, a vehicle, a projectile for a moment.")
                .WithIcon("footprints").WithSummary("{shot} follows {target}"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.SetLookAt, "Set what the shot looks at", () => SetLookAtStep.Shared, Shot(),
                    Object("target").WithDescription("The object to aim at or keep in view."))
                .WithDescription("Changes what a shot aims at (Fixed, Track, Rail) or keeps in view (Lock-on: the enemy). Group shots add it to the objects they frame.")
                .WithIcon("crosshair").WithSummary("{shot} looks at {target}"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.ClearLookAt, "Stop looking at", () => ClearLookAtStep.Shared, Shot())
                .WithDescription("Clears what a shot looks at: a Lock-on shot goes back to following from behind, a Fixed shot looks along its forward.")
                .WithIcon("circle-off").WithSummary("{shot} stops looking at anything"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.Orbit, "Turn orbit", () => OrbitStep.Shared, Shot(),
                    Number("yaw", 0).WithDescription("Degrees around the target; 0 looks along world +Z."),
                    Number("pitch", 15).WithDescription("Degrees below the horizon (negative looks up)."),
                    Enum("mode", "to", "to", "by").WithOptionLabel("to", "to").WithOptionLabel("by", "by").WithDescription("To: turn to these angles. By: turn by them."))
                .WithDescription("Turns an Orbit or First person shot to an angle, or by an angle. Use it to look behind the player or to recenter.")
                .WithIcon("rotate-3d").WithSummary("Turn {shot} {mode} yaw {yaw}, pitch {pitch}"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.SwitchShoulder, "Switch shoulder", () => SwitchShoulderStep.Shared, Shot())
                .WithDescription("Puts an over-the-shoulder shot on the other shoulder (its Side changes sign).")
                .WithIcon("flip-horizontal-2").WithSummary("Switch {shot} to the other shoulder"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.Zoom, "Zoom", () => new ZoomStep(), Shot(),
                    Number("fov", 40).WithLabel("Field of view").WithDescription("Vertical field of view, degrees. Smaller zooms in."),
                    Number("duration", 0.3).WithDescription("Seconds; 0 changes it at once."),
                    Curve(),
                    Enum("mode", "wait", "wait", "continue").WithOptionLabel("wait", "and wait").WithOptionLabel("continue", "and continue"))
                .WithDescription("Changes a shot's field of view, at once or over time: aim zoom, a dramatic push-in.")
                .WithIcon("zoom-in").WithSummary("Zoom {shot} to {fov}°[ in {duration} s][ {curve}][ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.Shake, "Shake camera", () => ShakeStep.Shared,
                    Enum("preset", "hit", "light", "hit", "explosion", "rumble", "custom")
                        .WithOptionLabel("light", "Light").WithOptionLabel("hit", "Hit").WithOptionLabel("explosion", "Explosion").WithOptionLabel("rumble", "Rumble").WithOptionLabel("custom", "Custom"),
                    Number("trauma", 0.5).WithDescription("Custom: 0..1; it adds up with shakes already going (at most 1)."),
                    Number("amplitude", 0.25).WithDescription("Custom: meters of movement at full trauma."),
                    Number("angle", 3).WithDescription("Custom: degrees of turning at full trauma."),
                    Number("frequency", 15).WithDescription("Custom: how fast it shakes, per second."),
                    Number("decay", 1.5).WithDescription("Custom: trauma lost per second."))
                .WithDescription("Shakes the camera: hits, explosions, an earthquake. Shakes add up and fade out by themselves. The preset sets the values; Custom uses the numbers.")
                .WithIcon("vibrate").WithSummary("Shake the camera ({preset})"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.StopShake, "Stop shaking", () => StopShakeStep.Shared)
                .WithDescription("Ends any camera shake at once.")
                .WithIcon("vibrate-off").WithSummary("Stop shaking the camera"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.Kick, "Kick camera", () => KickStep.Shared,
                    Number("pitch", 2).WithDescription("Degrees up."),
                    Number("yaw", 0).WithDescription("Degrees to the right (negative: left)."),
                    Number("fov", 0).WithLabel("Field of view").WithDescription("Degrees wider (a punch). Negative narrows it."),
                    Number("recover", 0.25).WithDescription("Seconds to ease back."))
                .WithDescription("A recoil: turns the camera up (and sideways), widens it, and eases back. For shots, heavy landings and punches.")
                .WithIcon("arrow-up-from-dot").WithSummary("Kick the camera up {pitch}°[, {yaw}° sideways][, field of view +{fov}°]"));
            catalog.Add(NodeDescriptor.Instruction(CameraIds.SetDefaultBlend, "Set default blend", () => SetDefaultBlendStep.Shared,
                    Curve(), Duration())
                .WithDescription("Changes how the camera changes shot when neither the Instruction nor the shot says.")
                .WithIcon("blend").WithSummary("Blend shots {curve} in {duration} s"));

            catalog.Add(NodeDescriptor.ForCondition(CameraIds.IsLive, "Shot is live", c => CameraService.Of(c.Host).Shot(c.RequireObject("shot")).Live, Shot())
                .WithDescription("True while a shot is live (shown, or waiting for higher-priority shots to be released).")
                .WithIcon("video").WithSummary("{shot} is live"));
            catalog.Add(NodeDescriptor.ForCondition(CameraIds.IsCurrent, "Shot is shown", c =>
                    {
                        var service = CameraService.Of(c.Host);
                        return service.Current != null && Equals(service.Current.Object, c.RequireObject("shot"));
                    }, Shot())
                .WithDescription("True while the camera shows this shot, or blends to it.")
                .WithIcon("monitor-play").WithSummary("{shot} is shown"));
            catalog.Add(NodeDescriptor.ForCondition(CameraIds.IsBlending, "Camera is blending", c => CameraService.Of(c.Host).IsBlending)
                .WithDescription("True while the camera blends from one shot to another.")
                .WithIcon("blend").WithSummary("The camera is blending"));
            catalog.Add(NodeDescriptor.ForSignal(CameraIds.Current, "Shown shot", ParamType.String, c =>
                    {
                        var current = CameraService.Of(c.Host).Current;
                        return current != null ? Value.FromText(c.Host.NameOf(current.Object)) : Value.EmptyText;
                    })
                .WithDescription("The name of the shot the camera shows; empty when none is live.")
                .WithIcon("monitor-play").WithSummary("the shown shot"));
            catalog.Add(NodeDescriptor.ForSignal(CameraIds.Fov, "Field of view", ParamType.Number, c =>
                    Value.FromNumber(CameraService.Of(c.Host).Shot(c.RequireObject("shot")).Fov), Shot())
                .WithDescription("A shot's field of view now, in degrees.")
                .WithIcon("scan").WithSummary("field of view of {shot}"));

            catalog.Add(NodeDescriptor.Trigger(CameraIds.OnShotChange, "When the shot changes")
                .WithDescription("Fires on the camera's Events (the object with the Strand Camera Brain) when it changes to another shot. Target is the new shot. Args: from, to (shot names).")
                .WithIcon("clapperboard").WithSummary("When the camera changes shot"));
            catalog.Add(NodeDescriptor.Trigger(CameraIds.OnBlendEnd, "When the blend ends")
                .WithDescription("Fires on the camera's Events when a blend to a shot finishes. Target is the shot. Args: shot.")
                .WithIcon("check-check").WithSummary("When the camera finishes blending"));
            catalog.Add(NodeDescriptor.Trigger(CameraIds.OnLive, "When this shot goes live")
                .WithDescription("Fires on a shot's own Events when it becomes live.")
                .WithIcon("video").WithSummary("When this shot goes live"));
            catalog.Add(NodeDescriptor.Trigger(CameraIds.OnNotLive, "When this shot is released")
                .WithDescription("Fires on a shot's own Events when it stops being live.")
                .WithIcon("video-off").WithSummary("When this shot is released"));
            return catalog;
        }

        static ParamDescriptor Shot() => Object("shot").WithDescription("The object with the Strand Shot. Self by default.");

        static ParamDescriptor BlendKind() => Enum("blend", "usual", "usual", "cut", "linear", "ease-in-out", "ease-in", "ease-out")
            .WithOptionLabel("usual", "Usual").WithOptionLabel("cut", "Cut").WithOptionLabel("linear", "Linear")
            .WithOptionLabel("ease-in-out", "Ease in and out").WithOptionLabel("ease-in", "Ease in").WithOptionLabel("ease-out", "Ease out");

        static ParamDescriptor Curve() => Enum("curve", "ease-in-out", "ease-in-out", "linear", "ease-in", "ease-out", "cut")
            .WithOptionLabel("cut", "Cut").WithOptionLabel("linear", "Linear")
            .WithOptionLabel("ease-in-out", "Ease in and out").WithOptionLabel("ease-in", "Ease in").WithOptionLabel("ease-out", "Ease out");

        static ParamDescriptor Duration() => Number("duration", 0.6).WithDescription("Seconds the blend lasts.");

        internal static Blend? ReadBlend(NodeContext ctx)
        {
            string kind = ctx.Enum("blend");
            if (kind == "usual" || kind.Length == 0) return null;
            Blend.TryParse(kind, out var curve);
            return new Blend(ctx.Number("duration"), curve);
        }

        internal static Blend ReadCurveBlend(NodeContext ctx)
        {
            Blend.TryParse(ctx.Enum("curve"), out var curve);
            return new Blend(ctx.Number("duration"), curve);
        }
    }

    sealed class ActivateStep : Instruction
    {
        public static readonly ActivateStep Shared = new ActivateStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).Activate(ctx.RequireObject("shot"), CameraNodes.ReadBlend(ctx));
            return Step.Next;
        }
    }

    sealed class ReleaseStep : Instruction
    {
        public static readonly ReleaseStep Shared = new ReleaseStep();

        protected override Step Enter(InstructionContext ctx) =>
            CameraService.Of(ctx.Host).Release(ctx.RequireObject("shot"), CameraNodes.ReadBlend(ctx)) ? Step.Next : Step.Fail;
    }

    sealed class SetPriorityStep : Instruction
    {
        public static readonly SetPriorityStep Shared = new SetPriorityStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).SetPriority(ctx.RequireObject("shot"), (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, ctx.Integer("priority"))));
            return Step.Next;
        }
    }

    sealed class SetFollowStep : Instruction
    {
        public static readonly SetFollowStep Shared = new SetFollowStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).Shot(ctx.RequireObject("shot")).Settings.Follow = ctx.RequireObject("target");
            return Step.Next;
        }
    }

    sealed class SetLookAtStep : Instruction
    {
        public static readonly SetLookAtStep Shared = new SetLookAtStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var settings = CameraService.Of(ctx.Host).Shot(ctx.RequireObject("shot")).Settings;
            var target = ctx.RequireObject("target");
            if (settings.Kind == ShotKind.Group)
            {
                if (!settings.Targets.Contains(target)) settings.Targets.Add(target);
            }
            else settings.LookAt = target;
            return Step.Next;
        }
    }

    sealed class ClearLookAtStep : Instruction
    {
        public static readonly ClearLookAtStep Shared = new ClearLookAtStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var settings = CameraService.Of(ctx.Host).Shot(ctx.RequireObject("shot")).Settings;
            settings.LookAt = null;
            if (settings.Kind == ShotKind.Group) settings.Targets.Clear();
            return Step.Next;
        }
    }

    sealed class OrbitStep : Instruction
    {
        public static readonly OrbitStep Shared = new OrbitStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).Orbit(ctx.RequireObject("shot"), ctx.Number("yaw"), ctx.Number("pitch"), ctx.Enum("mode") == "by");
            return Step.Next;
        }
    }

    sealed class SwitchShoulderStep : Instruction
    {
        public static readonly SwitchShoulderStep Shared = new SwitchShoulderStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).SwitchShoulder(ctx.RequireObject("shot"));
            return Step.Next;
        }
    }

    sealed class ZoomStep : Instruction
    {
        object? shot;
        int token;

        protected override Step Enter(InstructionContext ctx)
        {
            var service = CameraService.Of(ctx.Host);
            shot = ctx.RequireObject("shot");
            var blend = CameraNodes.ReadCurveBlend(ctx);
            token = service.Zoom(shot, ctx.Number("fov"), blend.Duration, blend.Curve);
            if (ctx.Enum("mode") == "continue") return Step.Next;
            return service.IsZooming(shot, token) ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) =>
            shot != null && CameraService.Of(ctx.Host).IsZooming(shot, token) ? Step.Running : Step.Next;

        protected override void Cancel(InstructionContext ctx)
        {
            if (shot != null) CameraService.Of(ctx.Host).StopZoom(shot, token);
        }
    }

    sealed class ShakeStep : Instruction
    {
        public static readonly ShakeStep Shared = new ShakeStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = CameraService.Of(ctx.Host);
            switch (ctx.Enum("preset"))
            {
                case "light": service.Shake(0.3, 0.08, 1, 12, 1.5); break;
                case "explosion": service.Shake(1, 0.6, 6, 14, 0.9); break;
                case "rumble": service.Shake(0.45, 0.12, 1.5, 6, 0.35); break;
                case "custom":
                    service.Shake(ctx.Number("trauma"), ctx.Number("amplitude"), ctx.Number("angle"), ctx.Number("frequency"), ctx.Number("decay"));
                    break;
                default: service.Shake(0.5, 0.25, 3, 18, 1.8); break;
            }
            return Step.Next;
        }
    }

    sealed class StopShakeStep : Instruction
    {
        public static readonly StopShakeStep Shared = new StopShakeStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).StopShake();
            return Step.Next;
        }
    }

    sealed class KickStep : Instruction
    {
        public static readonly KickStep Shared = new KickStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).Kick(ctx.Number("pitch"), ctx.Number("yaw"), ctx.Number("fov"), ctx.Number("recover"));
            return Step.Next;
        }
    }

    sealed class SetDefaultBlendStep : Instruction
    {
        public static readonly SetDefaultBlendStep Shared = new SetDefaultBlendStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CameraService.Of(ctx.Host).DefaultBlend = CameraNodes.ReadCurveBlend(ctx);
            return Step.Next;
        }
    }
}
