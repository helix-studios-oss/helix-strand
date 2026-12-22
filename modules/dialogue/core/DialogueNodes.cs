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
        public const string RandomLine = "dialogue.line.random@1";
        public const string Choice = "dialogue.choice.menu@1";
        public const string Option = "dialogue.choice.option@1";
        public const string Bubble = "dialogue.bubble.say@1";
        public const string Visit = "dialogue.tag.visit@1";
        public const string Forget = "dialogue.tag.forget@1";
        public const string Visited = "dialogue.tag.visited@1";
        public const string SetStyle = "dialogue.conversation.set-style@1";
        public const string End = "dialogue.conversation.end@1";
        public const string IsOpen = "dialogue.conversation.is-open@1";
        public const string OnStart = "dialogue.conversation.on-start@1";
        public const string OnEnd = "dialogue.conversation.on-end@1";
        public const string OnLine = "dialogue.line.on-line@1";
    }

    /// <summary>Adds the dialogue nodes to a catalog. Engines call it from their node provider.</summary>
    public static class DialogueNodes
    {
        static readonly string[] Styles = { "classic", "chat", "pixel", "neon" };

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Say, "Say", () => new LineStep(narrate: false),
                    Object("speaker").WithDescription("Who speaks. The name shown is its Strand Speaker name (or its actor's), or the object's name."),
                    String("text", null).WithHint("multiline").WithDescription("The line. **bold**, *italic* and <color=#F59E0B>color</color> work; {name} puts in a variable (local, else global)."),
                    String("name", "").WithLabel("Show as").WithDescription("A name to show instead of the speaker's."),
                    Number("seconds", 0).WithLabel("Auto continue").WithDescription("Seconds after which the line goes on by itself. 0 waits for Until."),
                    String("expression", "").WithDescription("The portrait to show: an expression of the speaker's actor (happy, angry…). Empty: its usual one."),
                    Asset("voice").WithHint("audio").WithDescription("A voice clip played with the line."),
                    String("gesture", "").WithDescription("An Animator state the speaker plays while it talks (on its Speaker's gesture layer, whose mask decides which bones move)."),
                    Enum("until", "input", "input", "voice", "gesture").WithLabel("Until")
                        .WithOptionLabel("input", "the player continues").WithOptionLabel("voice", "the voice ends").WithOptionLabel("gesture", "the gesture ends")
                        .WithDescription("What ends the line when Auto continue is 0."),
                    Object("shot").WithLabel("Camera").WithDescription("A camera shot shown during the line. Empty: the speaker's Strand Speaker shot, if it has one."),
                    String("tag", "").WithDescription("Marks this tag visited when the line shows (see Was visited)."))
                .WithDescription("Shows a line in the dialogue box and waits until the player continues. Opens the conversation if none is open; while another Event is talking, waits for it to end.")
                .WithIcon("message-circle").WithSummary("{speaker}[ as {name}] says “{text}”[ ({expression})][ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Narrate, "Narrate", () => new LineStep(narrate: true),
                    String("text", null).WithHint("multiline").WithDescription("The line. **bold**, *italic*, <color=…> and {variables} work."),
                    Number("seconds", 0).WithLabel("Auto continue").WithDescription("Seconds after which the line goes on by itself. 0 waits for Until."),
                    Asset("voice").WithHint("audio").WithDescription("A voice clip played with the line."),
                    Enum("until", "input", "input", "voice").WithLabel("Until")
                        .WithOptionLabel("input", "the player continues").WithOptionLabel("voice", "the voice ends"),
                    String("tag", "").WithDescription("Marks this tag visited when the line shows."))
                .WithDescription("Shows a line with no speaker (a narrator, a sign, a thought) and waits until the player continues.")
                .WithIcon("book-text").WithSummary("Narrate “{text}”[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.RandomLine, "Random line", () => RandomStep.Shared,
                    Instructions("lines").WithDescription("The lines to pick from: each Instruction inside is one (a Say, or anything else)."),
                    Enum("order", "no-repeat", "random", "no-repeat", "each-once")
                        .WithOptionLabel("random", "any").WithOptionLabel("no-repeat", "not the same twice in a row").WithOptionLabel("each-once", "each once, then again")
                        .WithDescription("How it picks."))
                .WithDescription("Runs one of the Instructions inside, picked at random: greetings and barks that do not sound the same every time.")
                .WithIcon("shuffle").WithSummary("One random line[ ({order})]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Choice, "Choice", () => new ChoiceStep(),
                    Instructions("options").WithDescription("Option nodes. Each one shows a text; the chosen one runs its Instructions."),
                    Number("seconds", 0).WithLabel("Timer").WithDescription("Seconds to choose. 0: no timer."),
                    Enum("timeout", "first", "first", "last", "random", "none").WithLabel("When time runs out")
                        .WithOptionLabel("none", "pick none (ok = false)").WithDescription("What is picked when the timer ends."),
                    Enum("unavailable", "hide", "hide", "show").WithLabel("Unavailable options")
                        .WithOptionLabel("show", "show them greyed out").WithDescription("Options whose Show when is false: hidden, or shown but not pickable."),
                    Bool("hideSeen", false).WithLabel("Hide picked ones").WithDescription("Hides the options the player picked before (in any conversation, saved)."),
                    Bool("skipSingle", false).WithLabel("Pick a lone option").WithDescription("With only one option to pick, picks it without showing the menu."),
                    Bool("shuffle", false).WithDescription("Shows the options in a random order."))
                .WithDescription("Lets the player choose one of the Options inside it, below the last line. Runs the chosen Option, then goes on. Finishes with ok = false when no option can be picked (or the timer ran out with none). Put it in a While to come back to the menu, and leave with Break.")
                .WithIcon("messages-square").WithSummary("Let the player choose[ in {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Option, "Option", () => new OptionStep(),
                    String("text", null).WithDescription("The answer. {variables} and markup work."),
                    Conditions("when").WithLabel("Show when").WithDescription("The option can be picked only when these are true."),
                    Enum("repeat", "always", "always", "once").WithOptionLabel("always", "every time").WithOptionLabel("once", "only once")
                        .WithDescription("\"only once\" hides the option after the player picks it (saved)."),
                    String("tag", "").WithDescription("Marks this tag visited when the player picks it."),
                    Instructions("then").WithDescription("What happens when the player picks it."))
                .WithDescription("One answer of a Choice. Outside a Choice it runs like an If.")
                .WithIcon("message-square-reply").WithSummary("Option “{text}”[ ({repeat})]"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Bubble, "Bubble", () => new BubbleStep(),
                    Object("speaker").WithDescription("Over whose head."),
                    String("text", null).WithHint("multiline").WithDescription("What it says. {variables} and markup work."),
                    Number("seconds", 3).WithDescription("How long the bubble stays."),
                    Bool("wait", false).WithLabel("Wait for it").WithDescription("Waits until the bubble goes."))
                .WithDescription("A speech bubble over a character's head that does not stop the game or open a conversation: barks, villagers chatting, a hint.")
                .WithIcon("message-square-text").WithSummary("{speaker} bubbles “{text}”"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Visit, "Mark visited", () => TagStep.VisitShared,
                    String("tag", null).WithDescription("Any name: met-bram, told-the-secret…"))
                .WithDescription("Marks a tag visited. Lines and options mark their own tag too. Saved with the Save module.")
                .WithIcon("book-marked").WithSummary("Mark “{tag}” visited"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.Forget, "Forget visited", () => TagStep.ForgetShared,
                    String("tag", "").WithDescription("The tag to forget. Empty: every tag and every picked option."))
                .WithDescription("Forgets a visited tag, so the conversation acts as if it never happened.")
                .WithIcon("undo-2").WithSummary("Forget[ “{tag}”] visited"));
            catalog.Add(NodeDescriptor.ForCondition(DialogueIds.Visited, "Was visited", c => DialogueService.Of(c.Host).Visited(c.Text("tag")),
                    String("tag", null))
                .WithDescription("True when a tag was visited: a line or an option with that tag was shown or picked, or Mark visited ran. \"Already said\", \"met before\".")
                .WithIcon("book-marked").WithSummary("“{tag}” was visited"));
            catalog.Add(NodeDescriptor.Instruction(DialogueIds.SetStyle, "Dialogue style", () => StyleStep.Shared,
                    Enum("style", "classic", Styles).WithDescription("classic: a box at the bottom; chat: message bubbles; pixel: a retro box; neon: glowing lines."))
                .WithDescription("Changes how the dialogue box looks, from now on. Saved with the Save module.")
                .WithIcon("palette").WithSummary("Dialogue style {style}"));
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
            catalog.Add(NodeDescriptor.Trigger(DialogueIds.OnLine, "When a line shows")
                .WithDescription("Fires for every line of a conversation. Target is the speaker (none for narration). Args: name, text, tag.")
                .WithIcon("message-circle").WithSummary("When a line shows"));
            return catalog;
        }

        internal static string SeenKey(EventInstance ev, string optionText) => ev.Document.Id + "/" + optionText;
    }

    sealed class LineStep : Instruction
    {
        readonly bool narrate;
        DialogueLine? line;
        double until;

        public LineStep(bool narrate) { this.narrate = narrate; }

        // An empty Object parameter resolves to the Event's owner; these two mean "none" when empty.
        static object? Optional(InstructionContext ctx, string name) => ctx.Reference(name) == null ? null : ctx.ResolveObject(name);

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
                string text = DialogueService.Expand(ctx.Text("text"), ctx.Host, ctx.Event.Owner);
                line = narrate
                    ? new DialogueLine(null, "", text, seconds, voice: Optional(ctx, "voice"), until: ctx.Enum("until"), tag: ctx.Text("tag"))
                    : new DialogueLine(speaker, name, text, seconds, ctx.Text("expression"), Optional(ctx, "voice"), ctx.Text("gesture"),
                        ctx.Enum("until"), Optional(ctx, "shot"), ctx.Text("tag"));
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

    sealed class RandomStep : Instruction
    {
        public static readonly RandomStep Shared = new RandomStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var usable = new List<int>();
            int count = ctx.ChildCount("lines");
            for (int i = 0; i < count; i++) if (ctx.Child("lines", i).Node.Enabled) usable.Add(i);
            if (usable.Count == 0) return Step.Fail;
            var service = DialogueService.Of(ctx.Host);
            var memory = service.RandomMemory;
            var key = (ctx.Event, ctx.Node);
            if (!memory.TryGetValue(key, out var state)) state = (-1, new List<int>());
            string order = ctx.Enum("order");
            int pick;
            if (order == "each-once")
            {
                state.Left.RemoveAll(i => !usable.Contains(i));
                var from = state.Left;
                if (from.Count == 0)
                {
                    state.Left.AddRange(usable);
                    // A new round does not start with the line the last one ended on.
                    from = new List<int>(state.Left);
                    if (from.Count > 1) from.Remove(state.Last);
                }
                pick = from[service.Next(from.Count)];
                state.Left.Remove(pick);
            }
            else
            {
                var from = new List<int>(usable);
                if (order == "no-repeat" && from.Count > 1) from.Remove(state.Last);
                pick = from[service.Next(from.Count)];
            }
            memory[key] = (pick, state.Left);
            return Step.PushOne("lines", pick);
        }
    }

    sealed class ChoiceStep : Instruction
    {
        readonly List<int> indexes = new List<int>();
        bool showing;
        double deadline;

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
                var shown = new List<DialogueOption>();
                bool hideSeen = ctx.Bool("hideSeen"), showUnavailable = ctx.Enum("unavailable") == "show";
                int count = ctx.ChildCount("options");
                for (int i = 0; i < count; i++)
                {
                    var option = ctx.Child("options", i);
                    if (!option.Node.Enabled || option.Node.Descriptor.Id != DialogueIds.Option) continue;
                    string raw = option.Text("text");
                    bool seen = service.WasSeen(DialogueNodes.SeenKey(ctx.Event, raw));
                    if (seen && (hideSeen || option.Enum("repeat") == "once")) continue;
                    bool available = option.Check("when");
                    if (!available && !showUnavailable) continue;
                    indexes.Add(i);
                    shown.Add(new DialogueOption(DialogueService.Expand(raw, ctx.Host, ctx.Event.Owner), available, seen));
                }
                if (ctx.Bool("shuffle"))
                    for (int i = shown.Count - 1; i > 0; i--)
                    {
                        int j = service.Next(i + 1);
                        (shown[i], shown[j]) = (shown[j], shown[i]);
                        (indexes[i], indexes[j]) = (indexes[j], indexes[i]);
                    }
                int pickable = shown.FindAll(o => o.Enabled).Count;
                if (pickable == 0) return Step.Fail;
                if (ctx.Bool("skipSingle") && pickable == 1)
                    return Run(ctx, service, indexes[shown.FindIndex(o => o.Enabled)]);
                showing = true;
                double seconds = System.Math.Max(0, ctx.Number("seconds"));
                deadline = seconds > 0 ? ctx.Now("real") + seconds : double.PositiveInfinity;
                service.ShowChoices(shown, seconds);
            }
            if (service.Chosen < 0)
            {
                if (ctx.Now("real") < deadline) return Step.Running;
                int pick = TimeoutPick(ctx.Enum("timeout"), service);
                if (pick < 0)
                {
                    service.ChoicesFinished();
                    return Step.Fail;
                }
                service.Choose(pick);
            }
            service.Picked(service.Chosen);
            int chosen = indexes[service.Chosen];
            service.ChoicesFinished();
            return Run(ctx, service, chosen);
        }

        static int TimeoutPick(string mode, DialogueService service)
        {
            var enabled = new List<int>();
            for (int i = 0; i < service.Options.Count; i++) if (service.Options[i].Enabled) enabled.Add(i);
            if (enabled.Count == 0 || mode == "none") return -1;
            return mode == "last" ? enabled[enabled.Count - 1] : mode == "random" ? enabled[service.Next(enabled.Count)] : enabled[0];
        }

        static Step Run(InstructionContext ctx, DialogueService service, int child)
        {
            service.PickedOption = ctx.Child("options", child).Node;
            return Step.PushOne("options", child);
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
            if (fromChoice) service.MarkSeen(DialogueNodes.SeenKey(ctx.Event, ctx.Text("text")));
            service.Visit(ctx.Text("tag"));
            return Step.Push("then");
        }
    }

    sealed class BubbleStep : Instruction
    {
        double until;

        protected override Step Enter(InstructionContext ctx)
        {
            double seconds = System.Math.Max(0.1, ctx.Number("seconds"));
            DialogueService.Of(ctx.Host).Bubble(ctx.RequireObject("speaker"), DialogueService.Expand(ctx.Text("text"), ctx.Host, ctx.Event.Owner), seconds);
            if (!ctx.Bool("wait")) return Step.Next;
            until = ctx.Now("game") + seconds;
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx) => ctx.Now("game") >= until ? Step.Next : Step.Running;
    }

    sealed class TagStep : Instruction
    {
        public static readonly TagStep VisitShared = new TagStep(true);
        public static readonly TagStep ForgetShared = new TagStep(false);
        readonly bool visit;

        TagStep(bool visit) { this.visit = visit; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = DialogueService.Of(ctx.Host);
            if (visit) service.Visit(ctx.Text("tag"));
            else service.Forget(ctx.Text("tag"));
            return Step.Next;
        }
    }

    sealed class StyleStep : Instruction
    {
        public static readonly StyleStep Shared = new StyleStep();

        protected override Step Enter(InstructionContext ctx)
        {
            DialogueService.Of(ctx.Host).Style = ctx.Enum("style");
            return Step.Next;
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
