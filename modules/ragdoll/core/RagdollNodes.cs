using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Ragdoll
{
    /// <summary>Node ids of the ragdoll module (spec: modules/ragdoll/spec/ragdoll-v0.md).</summary>
    public static class RagdollIds
    {
        public const string Hit = "ragdoll.action.hit@1";
        public const string Fall = "ragdoll.action.fall@1";
        public const string GetUp = "ragdoll.action.get-up@1";
        public const string Limp = "ragdoll.action.limp@1";
        public const string Unlimp = "ragdoll.action.unlimp@1";

        public const string ModeIs = "ragdoll.state.mode-is@1";
        public const string IsDown = "ragdoll.state.is-down@1";
        public const string Mode = "ragdoll.state.mode@1";

        public const string OnChange = "ragdoll.event.on-change@1";
        public const string OnHit = "ragdoll.event.on-hit@1";
        public const string OnGetUp = "ragdoll.event.on-get-up@1";
    }

    /// <summary>Adds the ragdoll module's nodes to a catalog. It needs the character module's nodes too.</summary>
    public static class RagdollNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(RagdollIds.Hit, "Ragdoll hit", () => HitStep.Shared, Character(),
                    Number("force", 120).WithLabel("Force").WithDescription("Impulse in kg·m/s. By default 40 swings a limb and 260 knocks the body down (the character's Reactions)."),
                    From())
                .WithDescription("Hits a character's body: depending on the force nothing happens, a limb swings for a moment or the whole body falls and is pushed. Finishes with ok = false when it caused nothing (too weak, already down, no ragdoll).")
                .WithIcon("zap").WithSummary("hit {character} with {force}[ from {from}]"));
            catalog.Add(NodeDescriptor.Instruction(RagdollIds.Fall, "Fall limp", () => FallStep.Shared, Character(),
                    Number("force", 0).WithLabel("Force").WithDescription("Impulse in kg·m/s that pushes the body as it falls. 0: it only keeps the speed it had."),
                    From(),
                    Bool("stayDown", false).WithLabel("Stay down").WithDescription("On: it never gets up by itself (a death); only Get up brings it back."))
                .WithDescription("Drops a character's whole body with its ragdoll, whatever the force (a death, an explosion, a trap). It gets up by itself once still, unless Stay down. Finishes with ok = false when it has no ragdoll or another module holds it (a ladder).")
                .WithIcon("person-standing").WithSummary("{character} falls limp[ ({force})][, stays down: {stayDown}]"));
            catalog.Add(NodeDescriptor.Instruction(RagdollIds.GetUp, "Get up", () => new GetUpStep(), Character(),
                    Bool("wait", true).WithLabel("Wait until it stands").WithDescription("On: goes on when the get-up ends and the character moves again."))
                .WithDescription("Makes a fallen character get up now, even if it was told to stay down (a revive): it stands where the body lies, from its back or its belly, and is held still for the get-up. Finishes with ok = false when it is not down.")
                .WithIcon("arrow-up").WithSummary("{character} gets up"));
            catalog.Add(NodeDescriptor.Instruction(RagdollIds.Limp, "Go limp", () => LimpStep.Shared, Character(), Part())
                .WithDescription("Leaves a part of the body to physics while the rest stays animated (a wounded arm, a stunned upper body), until Stop going limp. Finishes with ok = false while the body is down or getting up.")
                .WithIcon("bone").WithSummary("{character}'s {part} goes limp"));
            catalog.Add(NodeDescriptor.Instruction(RagdollIds.Unlimp, "Stop going limp", () => UnlimpStep.Shared, Character())
                .WithDescription("Gives the limp part back to the animation, blending from where physics left it. Finishes with ok = false when no part was limp.")
                .WithIcon("bone").WithSummary("{character} stops going limp"));

            catalog.Add(NodeDescriptor.ForCondition(RagdollIds.ModeIs, "Ragdoll is", c => Service(c).ModeOf(c.RequireObject("character")) == ParseMode(c.Enum("mode")),
                    Character(), ModeParam("full", false))
                .WithDescription("True while a character's ragdoll is in that mode: off (animated), partial (a part swings), full (lies limp) or recovering (getting up).")
                .WithIcon("person-standing").WithSummary("{character}'s ragdoll is {mode}"));
            catalog.Add(NodeDescriptor.ForCondition(RagdollIds.IsDown, "Is down", c =>
                    {
                        var who = c.RequireObject("character");
                        var mode = Service(c).ModeOf(who);
                        return mode == RagdollMode.Full || (Service(c).Get(who) is RagdollBody b && b.GettingUp > 0);
                    }, Character())
                .WithDescription("True while a character lies limp or is getting up: it cannot be controlled.")
                .WithIcon("person-standing").WithSummary("{character} is down"));
            catalog.Add(NodeDescriptor.ForSignal(RagdollIds.Mode, "Ragdoll mode", ParamType.String,
                    c => Value.FromText(RagdollStateMachine.Name(Service(c).ModeOf(c.RequireObject("character")))), Character())
                .WithDescription("off, partial, full or recovering.")
                .WithIcon("person-standing").WithSummary("{character}'s ragdoll mode"));

            catalog.Add(NodeDescriptor.Trigger(RagdollIds.OnChange, "When the ragdoll changes", ModeParam("any", true))
                .WithDescription("Fires on a character's own Events when its ragdoll changes mode: a limb starts to swing, the body falls, it starts to get up, it is animated again. Args: mode, previous.")
                .WithIcon("person-standing").WithSummary("When the ragdoll becomes[ {mode}]"));
            catalog.Add(NodeDescriptor.Trigger(RagdollIds.OnHit, "When the body is hit")
                .WithDescription("Fires on a character's own Events for every Ragdoll hit, even one too weak to do anything. Args: reaction (off, partial or full), force.")
                .WithIcon("zap").WithSummary("When the body is hit"));
            catalog.Add(NodeDescriptor.Trigger(RagdollIds.OnGetUp, "When it gets up")
                .WithDescription("Fires on a character's own Events when its fallen body starts to get up. Args: faceUp (true: from its back).")
                .WithIcon("arrow-up").WithSummary("When it gets up"));
            return catalog;
        }

        static ParamDescriptor Character() => Object("character").WithDescription("The character. Self by default.");

        static ParamDescriptor From() => Object("from").WithLabel("From")
            .WithDescription("The hit comes from this object and pushes away from it. Empty: from the front, pushing it backwards.");

        static ParamDescriptor Part() => Enum("part", "upper-body", "left-arm", "right-arm", "both-arms", "upper-body")
            .WithOptionLabel("left-arm", "Left arm").WithOptionLabel("right-arm", "Right arm").WithOptionLabel("both-arms", "Both arms")
            .WithOptionLabel("upper-body", "Head and arms");

        static ParamDescriptor ModeParam(string def, bool any)
        {
            var p = any
                ? Enum("mode", def, "any", "off", "partial", "full", "recovering").WithOptionLabel("any", "Any change")
                : Enum("mode", def, "off", "partial", "full", "recovering");
            return p.WithOptionLabel("off", "Off (animated)").WithOptionLabel("partial", "Partial (a part swings)")
                .WithOptionLabel("full", "Full (lies limp)").WithOptionLabel("recovering", "Recovering (getting up)");
        }

        static RagdollMode ParseMode(string name) => name switch
        {
            "partial" => RagdollMode.Partial,
            "full" => RagdollMode.Full,
            "recovering" => RagdollMode.Recovering,
            _ => RagdollMode.Off,
        };

        internal static RagdollService Service(NodeContext c) => RagdollService.Of(c.Host);

        /// <summary>The push of a hit of <paramref name="force"/>: away from <c>from</c>, or backwards.</summary>
        internal static Vec3 Push(NodeContext c, object character, double force)
        {
            var characters = Service(c).Characters;
            Vec3 direction = -characters.World.Forward(character);
            if (c.Reference("from") != null && characters.World.TryGetPosition(c.RequireObject("from"), out var from) &&
                characters.World.TryGetPosition(character, out var at))
            {
                var away = (at - from).Flat;
                if (away.Length > 1e-6) direction = away.Normalized;
            }
            return (direction.Flat.Normalized + Vec3.Up * 0.2) * force;
        }
    }

    sealed class HitStep : Instruction
    {
        public static readonly HitStep Shared = new HitStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var who = ctx.RequireObject("character");
            var push = RagdollNodes.Push(ctx, who, System.Math.Max(0, ctx.Number("force")));
            return RagdollNodes.Service(ctx).Hit(who, push) != RagdollMode.Off ? Step.Next : Step.Fail;
        }
    }

    sealed class FallStep : Instruction
    {
        public static readonly FallStep Shared = new FallStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var who = ctx.RequireObject("character");
            var push = RagdollNodes.Push(ctx, who, System.Math.Max(0, ctx.Number("force")));
            return RagdollNodes.Service(ctx).Fall(who, push, ctx.Bool("stayDown")) ? Step.Next : Step.Fail;
        }
    }

    sealed class GetUpStep : Instruction
    {
        RagdollBody? body;

        protected override Step Enter(InstructionContext ctx)
        {
            var who = ctx.RequireObject("character");
            var service = RagdollNodes.Service(ctx);
            if (!service.GetUp(who)) return Step.Fail;
            body = service.Get(who);
            return ctx.Bool("wait") && body != null && body.GettingUp > 0 ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) => body == null || body.GettingUp <= 0 ? Step.Next : Step.Running;
    }

    sealed class LimpStep : Instruction
    {
        public static readonly LimpStep Shared = new LimpStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var chain = RagdollStateMachine.ParseChain(ctx.Enum("part")) ?? RagdollChain.UpperBody;
            return RagdollNodes.Service(ctx).Limp(ctx.RequireObject("character"), chain) ? Step.Next : Step.Fail;
        }
    }

    sealed class UnlimpStep : Instruction
    {
        public static readonly UnlimpStep Shared = new UnlimpStep();

        protected override Step Enter(InstructionContext ctx) =>
            RagdollNodes.Service(ctx).Unlimp(ctx.RequireObject("character")) ? Step.Next : Step.Fail;
    }
}
