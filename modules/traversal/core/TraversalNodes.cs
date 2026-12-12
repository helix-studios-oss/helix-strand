using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Traversal
{
    /// <summary>Node ids of the traversal module (spec: modules/traversal/spec/traversal-v0.md).</summary>
    public static class TraversalIds
    {
        public const string Grab = "traversal.action.grab@1";
        public const string LetGo = "traversal.action.let-go@1";
        public const string Is = "traversal.state.is@1";
        public const string Current = "traversal.state.current@1";
        public const string OnStart = "traversal.event.on-start@1";
        public const string OnEnd = "traversal.event.on-end@1";

        public const string Parkour = "traversal.action.parkour@1";
        public const string ParkourIs = "traversal.state.parkour-is@1";
        public const string ParkourMove = "traversal.state.parkour@1";
        public const string OnParkour = "traversal.event.on-parkour@1";
    }

    /// <summary>Adds the traversal module's nodes to a catalog. It needs the character module's nodes too.</summary>
    public static class TraversalNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(TraversalIds.Grab, "Grab", () => GrabStep.Shared, Character(),
                    Object("on").WithDescription("A climbable, a ledge or a zip line."))
                .WithDescription("Makes a character hold on to a climbable, a ledge or a zip line, at the point nearest to it. Most of the time characters grab them by themselves; use this when they should only grab on a button. Finishes with ok = false when the object is none of them.")
                .WithIcon("hand-grab").WithSummary("{character} grabs {on}"));
            catalog.Add(NodeDescriptor.Instruction(TraversalIds.LetGo, "Let go", () => LetGoStep.Shared, Character())
                .WithDescription("Makes a character let go of what it climbs, hangs from or rides. Finishes with ok = false when it holds nothing.")
                .WithIcon("hand").WithSummary("{character} lets go"));
            catalog.Add(NodeDescriptor.ForCondition(TraversalIds.Is, "Is traversing", c =>
                    {
                        var hold = TraversalService.Of(c.Host).HoldOf(c.RequireObject("character"));
                        string kind = c.Text("kind");
                        return hold != null && (kind == "any" || kind == Traversable.Name(hold.On.Kind));
                    }, Character(), Kind())
                .WithDescription("True while a character climbs, hangs from a ledge or rides a zip line.")
                .WithIcon("mountain").WithSummary("{character} is traversing[ ({kind})]"));
            catalog.Add(NodeDescriptor.ForSignal(TraversalIds.Current, "Traversing what", ParamType.String, c =>
                    {
                        var hold = TraversalService.Of(c.Host).HoldOf(c.RequireObject("character"));
                        return hold != null ? Value.FromText(Traversable.Name(hold.On.Kind)) : Value.EmptyText;
                    }, Character())
                .WithDescription("climb, hang or zipline while the character holds on to one; empty otherwise.")
                .WithIcon("mountain").WithSummary("what {character} is traversing"));
            catalog.Add(NodeDescriptor.Trigger(TraversalIds.OnStart, "When it grabs", Kind())
                .WithDescription("Fires on a character's own Events when it starts climbing, hanging or riding. Target is what it grabbed. Args: kind.")
                .WithIcon("hand-grab").WithSummary("When it grabs[ ({kind})]"));
            catalog.Add(NodeDescriptor.Trigger(TraversalIds.OnEnd, "When it lets go", Kind())
                .WithDescription("Fires on a character's own Events when it stops climbing, hanging or riding. Target is what it let go of. Args: kind, how (top, bottom, jump, drop, end, let-go or gone).")
                .WithIcon("hand").WithSummary("When it lets go[ ({kind})]"));

            catalog.Add(NodeDescriptor.Instruction(TraversalIds.Parkour, "Do parkour", () => new ParkourStep(), Character(),
                    Enum("button", "jump", "jump", "crouch").WithLabel("As if pressing").WithOptionLabel("jump", "Jump").WithOptionLabel("crouch", "Crouch")
                        .WithDescription("Jump: vault, climb onto or jump to a ledge. Crouch: slide under, drop to hang from the edge, or jump down."),
                    Bool("wait", true).WithLabel("Wait until it ends"))
                .WithDescription("Makes a character do the parkour move its jump or crouch button would do toward where it faces: vault, climb onto, slide under, jump up to a ledge, lower itself to hang from the edge under its feet, or jump down. The character needs parkour (Unity: Strand Parkour). Finishes with ok = false when there is nothing to do there or it is not on the ground.")
                .WithIcon("person-standing").WithSummary("{character} does parkour ({button})"));
            catalog.Add(NodeDescriptor.ForCondition(TraversalIds.ParkourIs, "Is doing parkour", c =>
                    {
                        var run = TraversalService.Of(c.Host).ParkourOf(c.RequireObject("character"));
                        string move = c.Text("move");
                        return run != null && (move == "any" || move == run.Name);
                    }, Character(), Move())
                .WithDescription("True while a character vaults, slides, climbs onto something or jumps to or drops to a ledge.")
                .WithIcon("person-standing").WithSummary("{character} is doing parkour[ ({move})]"));
            catalog.Add(NodeDescriptor.ForSignal(TraversalIds.ParkourMove, "Parkour move", ParamType.String, c =>
                    {
                        var run = TraversalService.Of(c.Host).ParkourOf(c.RequireObject("character"));
                        return run != null ? Value.FromText(run.Name) : Value.EmptyText;
                    }, Character())
                .WithDescription("vault, vault-over, slide, step-up, climb-up, ledge-grab, drop-to-ledge or jump-down while the character does it; empty otherwise.")
                .WithIcon("person-standing").WithSummary("{character}'s parkour move"));
            catalog.Add(NodeDescriptor.Trigger(TraversalIds.OnParkour, "When it does parkour", Move(),
                    Enum("when", "start", "any", "start", "end").WithOptionLabel("any", "Starts or ends").WithOptionLabel("start", "Starts").WithOptionLabel("end", "Ends"))
                .WithDescription("Fires on a character's own Events when a parkour move starts or ends (landed, standing on top, or hanging). Args: move, when.")
                .WithIcon("person-standing").WithSummary("When it does parkour[ ({move})]"));
            return catalog;
        }

        static ParamDescriptor Move() => Enum("move", "any", "any", "vault", "vault-over", "slide", "step-up", "climb-up", "ledge-grab", "drop-to-ledge", "jump-down")
            .WithOptionLabel("any", "Any move").WithOptionLabel("vault", "Vault").WithOptionLabel("vault-over", "Long vault").WithOptionLabel("slide", "Slide")
            .WithOptionLabel("step-up", "Step up").WithOptionLabel("climb-up", "Climb up").WithOptionLabel("ledge-grab", "Jump to a ledge")
            .WithOptionLabel("drop-to-ledge", "Drop to hang").WithOptionLabel("jump-down", "Jump down");

        static ParamDescriptor Character() => Object("character").WithDescription("The character. Self by default.");

        static ParamDescriptor Kind() => Enum("kind", "any", "any", "climb", "hang", "zipline")
            .WithOptionLabel("any", "Anything").WithOptionLabel("climb", "Climbing").WithOptionLabel("hang", "Hanging from a ledge").WithOptionLabel("zipline", "Riding a zip line");
    }

    sealed class GrabStep : Instruction
    {
        public static readonly GrabStep Shared = new GrabStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = TraversalService.Of(ctx.Host);
            var on = service.World.Describe(ctx.RequireObject("on"));
            if (on == null) return Step.Fail;
            return service.Grab(ctx.RequireObject("character"), on) ? Step.Next : Step.Fail;
        }
    }

    sealed class ParkourStep : Instruction
    {
        ParkourRun? run;

        protected override Step Enter(InstructionContext ctx)
        {
            var button = ctx.Text("button") == "crouch" ? ParkourButton.Crouch : ParkourButton.Jump;
            run = TraversalService.Of(ctx.Host).DoParkour(ctx.RequireObject("character"), button);
            if (run == null) return Step.Fail;
            return ctx.Bool("wait") && !run.Ended ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) => run == null || run.Ended ? Step.Next : Step.Running;
    }

    sealed class LetGoStep : Instruction
    {
        public static readonly LetGoStep Shared = new LetGoStep();

        protected override Step Enter(InstructionContext ctx) =>
            TraversalService.Of(ctx.Host).LetGo(ctx.RequireObject("character"), "let-go", Strand.Modules.Character.Vec3.Zero) ? Step.Next : Step.Fail;
    }
}
