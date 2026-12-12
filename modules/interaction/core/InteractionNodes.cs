using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Interaction
{
    /// <summary>Node ids of the interaction module (spec: modules/interaction/spec/interaction-v0.md).</summary>
    public static class InteractionIds
    {
        public const string Interact = "interaction.action.interact@1";
        public const string Release = "interaction.action.release@1";
        public const string SetSwitch = "interaction.action.set-switch@1";
        public const string SetEnabled = "interaction.action.set-enabled@1";

        public const string IsInteracting = "interaction.state.is-interacting@1";
        public const string IsCarrying = "interaction.state.is-carrying@1";
        public const string IsHidden = "interaction.state.is-hidden@1";
        public const string IsOn = "interaction.state.is-on@1";
        public const string HasFocus = "interaction.state.has-focus@1";
        public const string FocusVerb = "interaction.state.focus-verb@1";

        public const string OnUse = "interaction.event.on-use@1";
        public const string OnStart = "interaction.event.on-start@1";
        public const string OnEnd = "interaction.event.on-end@1";
        public const string OnFocus = "interaction.event.on-focus@1";
        public const string OnUnfocus = "interaction.event.on-unfocus@1";
    }

    /// <summary>Adds the interaction module's nodes to a catalog. It needs the character module's nodes too.</summary>
    public static class InteractionNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(InteractionIds.Interact, "Interact", () => new InteractStep(), Character(),
                    Object("with").WithLabel("With").WithDescription("The interactive. Empty: what the character has in focus (or put down what it carries)."),
                    Bool("wait", true).WithLabel("Wait until it ends").WithDescription("On: goes on when the hand is back (or, for seats, cover and pushing, when it lets go)."))
                .WithDescription("Makes a character use an interactive the way the player does with the interact button: it walks to it, turns, reaches with its hand, and presses, pulls, turns, picks up, sits, takes cover or starts pushing. Finishes with ok = false when there is nothing to use, it is disabled, the character is busy or its hands are full.")
                .WithIcon("hand").WithSummary("{character} interacts[ with {with}]"));
            catalog.Add(NodeDescriptor.Instruction(InteractionIds.Release, "Let go", () => ReleaseStep.Shared, Character())
                .WithDescription("Makes a character stop what it holds: it stands up, leaves cover or stops pushing, or puts down what it carries. Finishes with ok = false when it holds nothing.")
                .WithIcon("hand").WithSummary("{character} lets go"));
            catalog.Add(NodeDescriptor.Instruction(InteractionIds.SetSwitch, "Set switch", () => SetSwitchStep.Shared,
                    Object("switch").WithDescription("A Switch interactive."),
                    Bool("on", true).WithLabel("On"))
                .WithDescription("Turns a switch on or off from a script, without anyone pulling it (no When used). Finishes with ok = false when the object is not a switch.")
                .WithIcon("toggle-right").WithSummary("{switch} on: {on}"));
            catalog.Add(NodeDescriptor.Instruction(InteractionIds.SetEnabled, "Set interactive enabled", () => SetEnabledStep.Shared,
                    Object("interactive").WithDescription("The interactive."),
                    Bool("enabled", true).WithLabel("Enabled"))
                .WithDescription("Lets characters use an interactive, or not (a locked door, a used lever). Finishes with ok = false when the object is not an interactive.")
                .WithIcon("lock").WithSummary("{interactive} enabled: {enabled}"));

            catalog.Add(NodeDescriptor.ForCondition(InteractionIds.IsInteracting, "Is interacting", c =>
                    {
                        var run = Who(c).Current;
                        string kind = c.Enum("kind");
                        return run != null && (kind == "any" || kind == Interactive.Name(run.Item.Kind));
                    }, Character(), Kind())
                .WithDescription("True while a character walks to, uses or holds an interactive (sitting, in cover, pushing).")
                .WithIcon("hand").WithSummary("{character} is interacting[ ({kind})]"));
            catalog.Add(NodeDescriptor.ForCondition(InteractionIds.IsCarrying, "Is carrying", c =>
                    {
                        var carrying = Who(c).Carrying;
                        var what = Optional(c, "what");
                        return carrying != null && (what == null || Equals(carrying.Object, what));
                    }, Character(), Object("what").WithDescription("Only this object. Empty: anything."))
                .WithDescription("True while a character carries something it picked up.")
                .WithIcon("package").WithSummary("{character} carries[ {what}]"));
            catalog.Add(NodeDescriptor.ForCondition(InteractionIds.IsHidden, "Is hidden", c => Who(c).Hidden, Character())
                .WithDescription("True while a character is in cover. Senses that respect cover do not see it.")
                .WithIcon("eye-off").WithSummary("{character} is hidden"));
            catalog.Add(NodeDescriptor.ForCondition(InteractionIds.IsOn, "Switch is on", c => Service(c).World.Describe(c.RequireObject("switch"))?.On == true,
                    Object("switch").WithDescription("A Switch interactive."))
                .WithDescription("True while a switch is on.")
                .WithIcon("toggle-right").WithSummary("{switch} is on"));
            catalog.Add(NodeDescriptor.ForCondition(InteractionIds.HasFocus, "Has something in focus", c => Who(c).Focus != null, Character())
                .WithDescription("True while there is an interactive the character would use with the interact button.")
                .WithIcon("scan-eye").WithSummary("{character} has something in focus"));
            catalog.Add(NodeDescriptor.ForSignal(InteractionIds.FocusVerb, "Focus verb", ParamType.String, c => Value.FromText(Who(c).Focus?.VerbOrDefault ?? ""), Character())
                .WithDescription("What the interact button would do now: Press, Pull, Pick up, Sit… Empty when nothing is in focus. Show it in a prompt.")
                .WithIcon("message-square").WithSummary("verb of {character}'s focus"));

            catalog.Add(NodeDescriptor.Trigger(InteractionIds.OnUse, "When used")
                .WithDescription("Fires on the interactive's own Events when a character uses it: the button is pressed, the switch flips, the thing is picked up, the seat taken. Target is the character. Args: kind, on (a switch's new state).")
                .WithIcon("hand").WithSummary("When used"));
            catalog.Add(NodeDescriptor.Trigger(InteractionIds.OnStart, "When it starts an interaction", Kind())
                .WithDescription("Fires on a character's own Events when it starts an interaction (before walking to it). Target is the interactive. Args: kind.")
                .WithIcon("hand").WithSummary("When it starts to interact[ ({kind})]"));
            catalog.Add(NodeDescriptor.Trigger(InteractionIds.OnEnd, "When an interaction ends", Kind())
                .WithDescription("Fires on a character's own Events when an interaction ends or it puts down what it carried. Target is the interactive. Args: kind, how (done, released, dropped, interrupted or gone).")
                .WithIcon("circle-check").WithSummary("When an interaction ends[ ({kind})]"));
            catalog.Add(NodeDescriptor.Trigger(InteractionIds.OnFocus, "When something comes into focus", Kind())
                .WithDescription("Fires on a character's own Events when an interactive becomes the one the interact button would use. Target is the interactive. Args: verb. Show a prompt here.")
                .WithIcon("scan-eye").WithSummary("When something comes into focus[ ({kind})]"));
            catalog.Add(NodeDescriptor.Trigger(InteractionIds.OnUnfocus, "When focus is lost", Kind())
                .WithDescription("Fires on a character's own Events when the interactive in focus is no longer it. Target is that interactive. Args: verb. Hide the prompt here.")
                .WithIcon("eye-off").WithSummary("When focus is lost[ ({kind})]"));
            return catalog;
        }

        static ParamDescriptor Character() => Object("character").WithDescription("The character. Self by default.");

        static ParamDescriptor Kind() => Enum("kind", "any", "any", "use", "button", "switch", "wheel", "pick", "carry", "push", "seat", "cover")
            .WithOptionLabel("any", "Anything").WithOptionLabel("use", "Use").WithOptionLabel("button", "Button").WithOptionLabel("switch", "Switch")
            .WithOptionLabel("wheel", "Wheel").WithOptionLabel("pick", "Pick up").WithOptionLabel("carry", "Carry").WithOptionLabel("push", "Push")
            .WithOptionLabel("seat", "Seat").WithOptionLabel("cover", "Cover");

        /// <summary>The object a parameter names, or null when it is left empty (not the Event's owner).</summary>
        internal static object? Optional(NodeContext c, string name) => c.Reference(name) == null ? null : c.RequireObject(name);

        internal static InteractionService Service(NodeContext c) => InteractionService.Of(c.Host);

        internal static Interactor Who(NodeContext c) => Service(c).Get(c.RequireObject("character"));
    }

    sealed class InteractStep : Instruction
    {
        InteractionRun? run;

        protected override Step Enter(InstructionContext ctx)
        {
            run = InteractionNodes.Service(ctx).Interact(ctx.RequireObject("character"), InteractionNodes.Optional(ctx, "with"));
            if (run == null) return Step.Fail;
            return ctx.Bool("wait") && !run.Ended ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) => run == null || run.Ended ? Step.Next : Step.Running;
    }

    sealed class ReleaseStep : Instruction
    {
        public static readonly ReleaseStep Shared = new ReleaseStep();

        protected override Step Enter(InstructionContext ctx) =>
            InteractionNodes.Service(ctx).Release(ctx.RequireObject("character")) ? Step.Next : Step.Fail;
    }

    sealed class SetSwitchStep : Instruction
    {
        public static readonly SetSwitchStep Shared = new SetSwitchStep();

        protected override Step Enter(InstructionContext ctx) =>
            InteractionNodes.Service(ctx).SetOn(ctx.RequireObject("switch"), ctx.Bool("on")) ? Step.Next : Step.Fail;
    }

    sealed class SetEnabledStep : Instruction
    {
        public static readonly SetEnabledStep Shared = new SetEnabledStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var item = InteractionNodes.Service(ctx).World.Describe(ctx.RequireObject("interactive"));
            if (item == null) return Step.Fail;
            item.Enabled = ctx.Bool("enabled");
            return Step.Next;
        }
    }
}
