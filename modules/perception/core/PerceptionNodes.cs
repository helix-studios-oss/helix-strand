using System;
using Strand.Catalog;
using Strand.Modules.Behavior;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Perception
{
    /// <summary>Node ids of the perception module.</summary>
    public static class PerceptionIds
    {
        public const string MakeNoise = "perception.noise.make@1";
        public const string SetAwareness = "perception.awareness.set@1";
        public const string AddAwareness = "perception.awareness.add@1";
        public const string Forget = "perception.awareness.forget@1";
        public const string Share = "perception.awareness.share@1";
        public const string SetSense = "perception.sense.set@1";
        public const string Tamper = "perception.evidence.tamper@1";
        public const string Restore = "perception.evidence.restore@1";
        public const string SetAmbientLight = "perception.light.set-ambient@1";
        public const string SetAmbientDin = "perception.din.set-ambient@1";

        public const string AwarenessIs = "perception.awareness.is@1";
        public const string Sees = "perception.sense.sees@1";
        public const string IsLit = "perception.light.is-lit@1";
        public const string IsTampered = "perception.evidence.is-tampered@1";

        public const string Awareness = "perception.awareness.value@1";
        public const string Stage = "perception.awareness.stage@1";
        public const string LastKnown = "perception.awareness.last-known@1";
        public const string LastHeard = "perception.sense.last-heard@1";
        public const string Scent = "perception.scent.follow@1";
        public const string LightAt = "perception.light.at@1";
        public const string DinAt = "perception.din.at@1";

        public const string OnChange = "perception.awareness.on-change@1";
        public const string OnHear = "perception.sense.on-hear@1";
        public const string OnNotice = "perception.evidence.on-notice@1";
    }

    /// <summary>Adds the perception nodes to a catalog. Engines call it from their node provider.</summary>
    public static class PerceptionNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- awareness
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.SetAwareness, "Set awareness", () => new AwarenessStep(AwarenessStep.Mode.Set),
                    Agent(), Target(), Number("value", 1).WithDescription("0 to 1: 0.2 suspicious, 0.6 alert, 1 aware."))
                .WithDescription("Sets what a guard knows about a target, as if it just sensed it where it is now. Stage Triggers fire when the stage changes.")
                .WithIcon("gauge").WithSummary("Set awareness of {agent} about {target} to {value}"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.AddAwareness, "Add awareness", () => new AwarenessStep(AwarenessStep.Mode.Add),
                    Agent(), Target(), Number("amount", 0.25).WithDescription("Added to its awareness (0 to 1). Negative lowers it."))
                .WithDescription("Raises (or lowers) what a guard knows about a target, as if it just sensed it where it is now.")
                .WithIcon("trending-up").WithSummary("Add {amount} to awareness of {agent} about {target}"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.Forget, "Forget target", () => new AwarenessStep(AwarenessStep.Mode.Forget), Agent(), Target())
                .WithDescription("Clears what a guard knows about a target: awareness 0 and no last known position.")
                .WithIcon("rotate-ccw").WithSummary("{agent} forgets {target}"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.Share, "Alert others", () => new ShareStep(), Agent(),
                    Number("radius", 15).WithDescription("Guards within this distance hear it, in meters. Walls do not matter: it is a shout or a radio."),
                    Number("amount", 1).WithLabel("Share").WithDescription("How much of its awareness they take: 1 all of it, 0.5 half."))
                .WithDescription("Shares what a guard knows with the guards near it: each takes its awareness of every target (when higher than its own) and where it last was. Their stage Triggers fire. Finishes with ok = false when nobody was near.")
                .WithIcon("users").WithSummary("{agent} alerts guards within {radius} m"));
            catalog.Add(NodeDescriptor.ForCondition(PerceptionIds.AwarenessIs, "Awareness is at least",
                    c => (int)StageOf(c) >= Array.IndexOf(Stages, c.Enum("stage")),
                    Agent(), Target(), StageParam("alert", false))
                .WithDescription("True when a guard's awareness of a target has reached a stage: suspicious (0.2), alert (0.6) or aware (1).")
                .WithIcon("gauge").WithSummary("{agent} is at least {stage} about {target}"));
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.Awareness, "Awareness", ParamType.Number,
                    c => Value.FromNumber(Service(c).AwarenessOf(c.RequireObject("agent"), c.RequireObject("target"))?.Value ?? 0), Agent(), Target())
                .WithDescription("How much a guard knows about a target, 0 to 1.")
                .WithIcon("gauge").WithSummary("awareness of {agent} about {target}"));
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.Stage, "Awareness stage", ParamType.String,
                    c => Value.FromText(PerceptionService.Name(StageOf(c))), Agent(), Target())
                .WithDescription("none, suspicious, alert or aware.")
                .WithIcon("tag").WithSummary("stage of {agent} about {target}"));
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.LastKnown, "Last known position", ParamType.Vector3, c =>
                    {
                        var service = Service(c);
                        var agent = c.RequireObject("agent");
                        return (service.AwarenessOf(agent, c.RequireObject("target"))?.LastKnown ?? PositionOf(service, agent)).ToValue();
                    },
                    Agent(), Target())
                .WithDescription("Where the guard last sensed the target: saw it, felt it, heard it or smelled its trail. Its own position if never. Move there to search.")
                .WithIcon("map-pin").WithSummary("where {agent} last sensed {target}"));
            catalog.Add(NodeDescriptor.Trigger(PerceptionIds.OnChange, "When awareness changes", StageParam("any", true))
                .WithDescription("Fires on a guard's own Events when its awareness of a target reaches a new stage, going up or down. Target is that target. Args: stage, previous, awareness.")
                .WithIcon("activity").WithSummary("When awareness[ becomes {stage}]"));

            // ---- senses
            catalog.Add(NodeDescriptor.ForCondition(PerceptionIds.Sees, "Sees",
                    c => Service(c).AwarenessOf(c.RequireObject("agent"), c.RequireObject("target"))?.Seen ?? false, Agent(), Target())
                .WithDescription("True when the guard's sight caught the target on the last frame (in its view, lit enough, not behind a wall). Unlike Behavior's Can see, light, cover and camouflage count.")
                .WithIcon("eye").WithSummary("{agent} sees {target}"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.SetSense, "Turn a sense on or off", () => new SenseStep(), Agent(),
                    Enum("sense", "sight", "sight", "hearing", "smell", "feel"),
                    Bool("on", false).WithDescription("On gives the sense back (if its Strand Perception has it)."))
                .WithDescription("Blinds, deafens or numbs a guard (a flashbang, earplugs, sleep), or gives the sense back.")
                .WithIcon("toggle-right").WithSummary("Turn {sense} of {agent}[ on: {on}]"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.MakeNoise, "Make a noise", () => new NoiseStep(),
                    Object("at").WithDescription("Where the noise comes from. It is the Target of the runs it starts, and when guards watch it (the player's footsteps, a shot) their awareness of it rises."),
                    Number("radius", 10).WithDescription("How far it is heard, in meters: less through walls and over din, more by keen ears."),
                    String("tag", "noise").WithDescription("A name for the sound, such as shot, stone or alarm. \"When it hears\" can filter by it."))
                .WithDescription("Makes a noise for the Perception module. Guards that hear it remember where (Last heard position) and fire \"When it hears\"; a noise made by a target they watch raises their awareness up to alert. Finishes with ok = false when nobody heard it.")
                .WithIcon("megaphone").WithSummary("Make a “{tag}” noise at {at}[ heard up to {radius} m]"));
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.LastHeard, "Last heard position", ParamType.Vector3, c =>
                    {
                        var service = Service(c);
                        var agent = c.RequireObject("agent");
                        return (service.TryGetPerceiver(agent, out var p) && p.LastHeard is Point3 at ? at : PositionOf(service, agent)).ToValue();
                    },
                    Agent())
                .WithDescription("Where the guard last heard a noise. Its own position if it never heard one.")
                .WithIcon("audio-lines").WithSummary("where {agent} last heard a noise"));
            catalog.Add(NodeDescriptor.Trigger(PerceptionIds.OnHear, "When it hears",
                    String("tag", "").WithDescription("Only noises with this tag (footsteps, shot…). Empty means any noise."))
                .WithDescription("Fires on a guard's own Events when it hears a noise. Footsteps of the targets it watches are noises too (tag footsteps). Target is the object that made it. Args: tag, position, loudness (0 to 1), distance.")
                .WithIcon("ear").WithSummary("When it hears[ “{tag}”]"));
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.Scent, "Scent to follow", ParamType.Vector3, c =>
                    {
                        var service = Service(c);
                        var agent = c.RequireObject("agent");
                        var target = c.RequireObject("target");
                        return (service.ScentToFollow(agent, target) ?? service.AwarenessOf(agent, target)?.LastKnown ?? PositionOf(service, agent)).ToValue();
                    },
                    Agent(), Target())
                .WithDescription("The freshest point of the target's scent trail within the guard's smell range. Moving there again and again follows the trail to the target. Its last known position (or its own) when it smells nothing.")
                .WithIcon("wind").WithSummary("scent of {target} for {agent}"));

            // ---- light and din
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.LightAt, "Light on", ParamType.Number,
                    c => Value.FromNumber(Service(c).LightOn(c.RequireObject("object"))), Object("object"))
                .WithDescription("How lit an object is, 0 (pitch dark) to 1: the ambient light plus every light that reaches it.")
                .WithIcon("lightbulb").WithSummary("light on {object}"));
            catalog.Add(NodeDescriptor.ForCondition(PerceptionIds.IsLit, "Is in light",
                    c => Service(c).LightOn(c.RequireObject("object")) >= c.Number("light"),
                    Object("object"), Number("light", 0.4).WithLabel("At least").WithDescription("0 to 1."))
                .WithDescription("True when an object stands in light at least this bright. Hide in the shadows when it is false.")
                .WithIcon("lightbulb").WithSummary("{object} is in light[ of at least {light}]"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.SetAmbientLight, "Set ambient light", () => new AmbientStep(light: true),
                    Number("light", 0.25).WithDescription("0 pitch dark (only lights show you), 1 broad daylight."))
                .WithDescription("Sets the light everywhere, added to the lights' own: lower it at night.")
                .WithIcon("lightbulb").WithSummary("Set ambient light to {light}"));
            catalog.Add(NodeDescriptor.ForSignal(PerceptionIds.DinAt, "Din at", ParamType.Number,
                    c =>
                    {
                        var service = Service(c);
                        return Value.FromNumber(service.DinAt(PositionOf(service, c.RequireObject("object"))));
                    }, Object("object"))
                .WithDescription("How loud the place is, 0 to 1: noises are heard that much less far there.")
                .WithIcon("volume-2").WithSummary("din at {object}"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.SetAmbientDin, "Set background din", () => new AmbientStep(light: false),
                    Number("din", 0).WithDescription("0 silent, 0.5 a storm (noises carry half as far), 1 nothing is heard."))
                .WithDescription("Sets the din everywhere (rain, an alarm): noises are heard less far. Loud places add their own with Strand Din.")
                .WithIcon("volume-2").WithSummary("Set background din to {din}"));

            // ---- evidence
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.Tamper, "Tamper with evidence", () => new EvidenceStep(tamper: true), Evidence())
                .WithDescription("Marks an object as tampered with (a door left open, a stolen painting, a knocked-out guard): guards that see it notice it. Finishes with ok = false when it already was.")
                .WithIcon("triangle-alert").WithSummary("Tamper with {evidence}"));
            catalog.Add(NodeDescriptor.Instruction(PerceptionIds.Restore, "Restore evidence", () => new EvidenceStep(tamper: false), Evidence())
                .WithDescription("Puts the object back as it was: nobody notices it any more. Tampering with it again is noticed again. Finishes with ok = false when it was not tampered with.")
                .WithIcon("archive-restore").WithSummary("Restore {evidence}"));
            catalog.Add(NodeDescriptor.ForCondition(PerceptionIds.IsTampered, "Evidence is tampered",
                    c => Service(c).TryGetEvidence(c.RequireObject("evidence"), out var e) && e.Tampered, Evidence())
                .WithDescription("True while the object is tampered with.")
                .WithIcon("triangle-alert").WithSummary("{evidence} is tampered with"));
            catalog.Add(NodeDescriptor.Trigger(PerceptionIds.OnNotice, "When it notices evidence")
                .WithDescription("Fires on a guard's own Events when it sees a tampered object for the first time (again after each new tamper). Target is the object. Args: position.")
                .WithIcon("scan-eye").WithSummary("When it notices evidence"));
            return catalog;
        }

        static readonly string[] Stages = { "none", "suspicious", "alert", "aware" };

        static ParamDescriptor Agent() => Object("agent").WithDescription("The guard. Self by default.");
        static ParamDescriptor Target() => Object("target").WithDescription("What it senses, such as the player.");
        static ParamDescriptor Evidence() => Object("evidence").WithDescription("The object. Self by default.");

        static ParamDescriptor StageParam(string fallback, bool any)
        {
            var p = any ? Enum("stage", fallback, "any", "none", "suspicious", "alert", "aware").WithOptionLabel("any", "any stage")
                : Enum("stage", fallback, "suspicious", "alert", "aware");
            return p.WithDescription("Suspicious from 0.2, alert from 0.6, aware at 1.");
        }

        static AwarenessStage StageOf(NodeContext c) =>
            Service(c).AwarenessOf(c.RequireObject("agent"), c.RequireObject("target"))?.Stage ?? AwarenessStage.None;

        internal static PerceptionService Service(NodeContext c) => PerceptionService.Of(c.Host);

        internal static Point3 PositionOf(PerceptionService service, object obj)
        {
            service.World.TryGetPosition(obj, out var p);
            return p;
        }
    }

    sealed class AwarenessStep : Instruction
    {
        public enum Mode { Set, Add, Forget }

        readonly Mode mode;

        public AwarenessStep(Mode mode) { this.mode = mode; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = PerceptionNodes.Service(ctx);
            var agent = ctx.RequireObject("agent");
            var target = ctx.RequireObject("target");
            if (mode == Mode.Forget) service.ForgetTarget(agent, target);
            else
            {
                double now = service.AwarenessOf(agent, target)?.Value ?? 0;
                service.SetAwareness(agent, target, mode == Mode.Set ? ctx.Number("value") : now + ctx.Number("amount"));
            }
            return Step.Next;
        }
    }

    sealed class ShareStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx) =>
            PerceptionNodes.Service(ctx).Share(ctx.RequireObject("agent"), Math.Max(0, ctx.Number("radius")), Math.Max(0, ctx.Number("amount"))) > 0 ? Step.Next : Step.Fail;
    }

    sealed class SenseStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            var p = PerceptionNodes.Service(ctx).Perceiver(ctx.RequireObject("agent"));
            string sense = ctx.Enum("sense");
            if (ctx.Bool("on")) p.off.Remove(sense);
            else p.off.Add(sense);
            return Step.Next;
        }
    }

    sealed class NoiseStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            var service = PerceptionNodes.Service(ctx);
            var source = ctx.RequireObject("at");
            int heard = service.MakeNoise(source, PerceptionNodes.PositionOf(service, source), Math.Max(0, ctx.Number("radius")), ctx.Text("tag"));
            return heard > 0 ? Step.Next : Step.Fail;
        }
    }

    sealed class AmbientStep : Instruction
    {
        readonly bool light;

        public AmbientStep(bool light) { this.light = light; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = PerceptionNodes.Service(ctx);
            double v = Math.Max(0, Math.Min(1, ctx.Number(light ? "light" : "din")));
            if (light) service.AmbientLight = v;
            else service.AmbientDin = v;
            return Step.Next;
        }
    }

    sealed class EvidenceStep : Instruction
    {
        readonly bool tamper;

        public EvidenceStep(bool tamper) { this.tamper = tamper; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = PerceptionNodes.Service(ctx);
            var obj = ctx.RequireObject("evidence");
            return (tamper ? service.Tamper(obj) : service.Restore(obj)) ? Step.Next : Step.Fail;
        }
    }
}
