using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Dialogue
{
    /// <summary>Node ids of the dialogue module (spec: modules/dialogue/spec/dialogue-v0.md).</summary>
    public static class DialogueIds
    {
        public const string Say = "dialogue.line.say@1";
        public const string Narrate = "dialogue.line.narrate@1";
        public const string Choice = "dialogue.choice.menu@1";
        public const string Option = "dialogue.choice.option@1";
        public const string End = "dialogue.conversation.end@1";
        public const string IsOpen = "dialogue.conversation.is-open@1";
        public const string OnStart = "dialogue.conversation.on-start@1";
        public const string OnEnd = "dialogue.conversation.on-end@1";
    }

    /// <summary>Adds the dialogue nodes to a catalog. Engines call it from their node provider.</summary>
    public static class DialogueNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Say, "Say", () => new LineStep(narrate: false),
                    Object("speaker").WithDescription("Who speaks. The name shown is its Strand Speaker name, or the object's name."),
                    String("text", null).WithHint("multiline"),
                    String("name", "").WithLabel("Show as").WithDescription("A name to show instead of the speaker's."),
                    Number("seconds", 0).WithLabel("Auto continue").WithDescription("Seconds after which the line goes on by itself. 0 waits for the player."))
                .WithDescription("Shows a line in the dialogue box and waits until the player continues. Opens the conversation if none is open; while another Event is talking, waits for it to end.")
                .WithIcon("message-circle").WithSummary("{speaker}[ as {name}] says “{text}”[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Narrate, "Narrate", () => new LineStep(narrate: true),
                    String("text", null).WithHint("multiline"),
                    Number("seconds", 0).WithLabel("Auto continue").WithDescription("Seconds after which the line goes on by itself. 0 waits for the player."))
                .WithDescription("Shows a line with no speaker (a narrator, a sign, a thought) and waits until the player continues.")
                .WithIcon("book-text").WithSummary("Narrate “{text}”[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Choice, "Choice", () => new ChoiceStep(),
                    Instructions("options").WithDescription("Option nodes. Each one shows a text; the chosen one runs its Instructions."))
                .WithDescription("Lets the player choose one of the Options inside it, below the last line. Options whose Conditions are false are not shown. Runs the chosen Option, then goes on. Finishes with ok = false when no option can be shown. Put it in a Repeat to come back to the menu, and leave with Break.")
                .WithIcon("messages-square").WithSummary("Let the player choose"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Option, "Option", () => new OptionStep(),
                    String("text", null),
                    Conditions("when").WithLabel("Show when").WithDescription("The option is shown only when these are true."),
                    Enum("repeat", "always", "always", "once").WithOptionLabel("always", "every time").WithOptionLabel("once", "only once")
                        .WithDescription("\"only once\" hides the option after the player picks it."),
                    Instructions("then").WithDescription("What happens when the player picks it."))
                .WithDescription("One answer of a Choice. Outside a Choice it runs like an If.")
                .WithIcon("message-square-reply").WithSummary("Option “{text}”[ ({repeat})]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.End, "End conversation", () => EndStep.Shared)
                .WithDescription("Closes the dialogue box now. The conversation also ends by itself when the run that started it ends.")
                .WithIcon("message-circle-x").WithSummary("End the conversation"));
            catalog.Add(NodeDescriptor.ForCondition(DialogueIds.IsOpen, "Conversation is open", c => DialogueService.Of(c.Host).IsOpen)
                .WithDescription("True while a conversation is open. Use it to pause player controls.")
                .WithIcon("message-circle").WithSummary("A conversation is open"));
            catalog.Add(NodeDescriptor.Trigger(DialogueIds.OnStart, "When a conversation starts")
                .WithDescription("Fires when a conversation opens. Target is the owner of the Event that talks.")
                .WithIcon("message-circle").WithSummary("When a conversation starts"));
            catalog.Add(NodeDescriptor.Trigger(DialogueIds.OnEnd, "When a conversation ends")
                .WithDescription("Fires when a conversation closes. Target is the owner of the Event that talked.")
                .WithIcon("message-circle-x").WithSummary("When a conversation ends"));
            return catalog;
        }
    }

    sealed class LineStep : Instruction
    {
        readonly bool narrate;
        DialogueLine? line;
        double until;

        public LineStep(bool narrate) { this.narrate = narrate; }

        protected override Step Enter(InstructionContext ctx)
        {
            line = null;
            return Tick(ctx);
        }

        protected override Step Tick(InstructionContext ctx)
        {
            var service = DialogueService.Of(ctx.Host);
            if (line == null)
            {
                if (!service.TryEnter(ctx.Run)) return Step.Running; // another Event is talking
                object? speaker = narrate ? null : ctx.RequireObject("speaker");
                string name = narrate ? "" : service.NameOf(speaker, ctx.Text("name"));
                double seconds = System.Math.Max(0, ctx.Number("seconds"));
                line = new DialogueLine(speaker, name, ctx.Text("text"), seconds);
                until = seconds > 0 ? ctx.Now("game") + seconds : double.PositiveInfinity;
                service.ShowLine(line);
                return Step.Running;
            }
            if (service.LineDone || service.Headless || ctx.Now("game") >= until)
            {
                service.LineFinished();
                return Step.Next;
            }
            return Step.Running;
        }
    }

    sealed class ChoiceStep : Instruction
    {
        readonly List<int> indexes = new List<int>();
        bool showing;

        protected override Step Enter(InstructionContext ctx)
        {
            showing = false;
            return Tick(ctx);
        }

        protected override Step Tick(InstructionContext ctx)
        {
            var service = DialogueService.Of(ctx.Host);
            if (!showing)
            {
                if (!service.TryEnter(ctx.Run)) return Step.Running;
                indexes.Clear();
                var texts = new List<string>();
                int count = ctx.ChildCount("options");
                for (int i = 0; i < count; i++)
                {
                    var option = ctx.Child("options", i);
                    if (!option.Node.Enabled || option.Node.Descriptor.Id != DialogueIds.Option) continue;
                    if (option.Enum("repeat") == "once" && service.WasUsed(ctx.Event, option.Node)) continue;
                    if (!option.Check("when")) continue;
                    indexes.Add(i);
                    texts.Add(option.Text("text"));
                }
                if (texts.Count == 0) return Step.Fail;
                showing = true;
                service.ShowChoices(texts);
            }
            if (service.Chosen < 0) return Step.Running;
            int chosen = indexes[service.Chosen];
            service.ChoicesFinished();
            service.PickedOption = ctx.Child("options", chosen).Node;
            return Step.PushOne("options", chosen);
        }
    }

    sealed class OptionStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            var service = DialogueService.Of(ctx.Host);
            bool fromChoice = service.PickedOption == ctx.Node;
            service.PickedOption = null;
            if (!fromChoice && !ctx.Check("when")) return Step.Fail;
            if (ctx.Enum("repeat") == "once") service.MarkUsed(ctx.Event, ctx.Node);
            return Step.Push("then");
        }
    }

    sealed class EndStep : Instruction
    {
        public static readonly EndStep Shared = new EndStep();

        protected override Step Enter(InstructionContext ctx)
        {
            DialogueService.Of(ctx.Host).End();
            return Step.Next;
        }
    }
}
