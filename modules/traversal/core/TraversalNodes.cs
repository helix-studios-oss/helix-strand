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
            return catalog;
        }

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

    sealed class LetGoStep : Instruction
    {
        public static readonly LetGoStep Shared = new LetGoStep();

        protected override Step Enter(InstructionContext ctx) =>
            TraversalService.Of(ctx.Host).LetGo(ctx.RequireObject("character"), "let-go", Strand.Modules.Character.Vec3.Zero) ? Step.Next : Step.Fail;
    }
}
