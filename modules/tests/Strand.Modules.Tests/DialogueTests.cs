using System.Linq;
using System.Collections.Generic;
using Strand.Modules.Dialogue;
using Strand.Runtime;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class DialogueTests
{
    readonly TestWorld world = new(DialogueNodes.AddTo);
    DialogueService Dialogue => DialogueService.Of(world.Host);

    static string Say(string text, string speaker = "null") =>
        "{\"type\":\"dialogue.line.say@1\",\"params\":{\"speaker\":" + speaker + ",\"text\":\"" + text + "\"}}";

    static string Option(string text, string then, string extra = "") =>
        "{\"type\":\"dialogue.choice.option@1\",\"params\":{\"text\":\"" + text + "\",\"then\":[" + then + "]" + extra + "}}";

    static string Choice(params string[] options) =>
        "{\"type\":\"dialogue.choice.menu@1\",\"params\":{\"options\":[" + string.Join(",", options) + "]}}";

    /// <summary>A view that records what it shows; the test plays the player.</summary>
    sealed class Screen : IDialogueView
    {
        public readonly List<string> Shown = new();
        public void ShowLine(DialogueLine line) => Shown.Add((line.Name.Length > 0 ? line.Name + ": " : "") + line.Text);
        public void ShowBubble(object speaker, string text, double seconds) => Shown.Add(text);
        public void ShowChoices(IReadOnlyList<DialogueOption> options, double seconds) => Shown.Add("[" + string.Join(" | ", options.Select(option => option.Text)) + "]");
        public void ClearLine() { }
        public void Hide() => Shown.Add("(hidden)");
    }

    string Shop => Say("Welcome!") + "," +
        """{"type":"core.control.repeat@1","params":{"count":10,"body":[""" +
            Choice(
                Option("Buy", Say("Here you go.") + "," + LogNode("bought")),
                Option("Secret", LogNode("secret"), ",\"when\":[{\"type\":\"core.logic.false@1\"}]"),
                Option("Ask about the bridge", Say("It's closed."), ",\"repeat\":\"once\""),
                Option("Bye", """{"type":"core.control.break@1"}""")) +
        "]}}," + Say("See you.");

    [Fact]
    public void AConversationWithAMenuLoop()
    {
        var screen = new Screen();
        Dialogue.View = screen;
        world.OnCommand("Merchant", "talk", Shop);
        world.Send("talk");
        Assert.True(Dialogue.IsOpen);
        Assert.Equal(new[] { "Merchant: Welcome!" }, screen.Shown);

        world.Tick(2);
        Assert.Single(screen.Shown); // waits for the player
        Dialogue.Continue();
        world.Tick();
        Assert.Equal("[Buy | Ask about the bridge | Bye]", screen.Shown[^1]);

        Dialogue.Choose(1); // ask about the bridge
        world.Tick();
        Assert.Equal("Merchant: It's closed.", screen.Shown[^1]);
        Dialogue.Continue();
        world.Tick();
        Assert.Equal("[Buy | Bye]", screen.Shown[^1]); // the "once" option is gone

        Dialogue.Choose(0);
        world.Tick();
        Dialogue.Continue();
        world.Tick();
        Assert.Equal(new[] { "bought" }, world.Log);
        Dialogue.Choose(1); // bye: break out of the repeat
        world.Tick();
        Assert.Equal("Merchant: See you.", screen.Shown[^1]);
        Dialogue.Continue();
        world.Tick();
        Assert.False(Dialogue.IsOpen);
        Assert.Equal("(hidden)", screen.Shown[^1]);
    }

    [Fact]
    public void HeadlessConversationsPlayThemselvesWithAScript()
    {
        Dialogue.Script("Ask about the bridge", "Buy", "Bye");
        world.OnCommand("Merchant", "talk", Shop);
        world.Send("talk");
        world.Tick(30);
        Assert.False(Dialogue.IsOpen);
        Assert.Equal(new[] { "bought" }, world.Log);
        Assert.Empty(world.Errors);
    }

    [Fact]
    public void AnotherEventWaitsUntilTheConversationEnds()
    {
        var screen = new Screen();
        Dialogue.View = screen;
        world.OnCommand("Guard", "a", Say("Halt!"));
        world.OnCommand("Bird", "b", Say("Tweet."));
        world.Send("a");
        world.Send("b");
        world.Tick(3);
        Assert.Equal(new[] { "Guard: Halt!" }, screen.Shown);
        Dialogue.Continue();
        world.Tick(); // Guard's run ends, the conversation closes
        world.Tick(); // the bird gets its turn
        Assert.Equal(new[] { "Guard: Halt!", "(hidden)", "Bird: Tweet." }, screen.Shown);
    }

    [Fact]
    public void StartAndEndTriggersAndTheIsOpenCondition()
    {
        world.On("Hero", DialogueIds.OnStart, "{}", LogNode("start"));
        world.On("Hero", DialogueIds.OnEnd, "{}", LogNode("end"));
        world.OnCommand("Hero", "check",
            """{"type":"core.control.if@1","params":{"conditions":[{"type":"dialogue.conversation.is-open@1"}],"then":[""" + LogNode("open") + "]}}");
        world.OnCommand("Sign", "read",
            """{"type":"dialogue.line.narrate@1","params":{"text":"Beware.","seconds":1}},""" +
            """{"type":"dialogue.conversation.end@1"},""" + LogNode("after end"));
        Dialogue.View = new Screen();
        world.Send("read");
        world.Send("check");
        world.Tick(5, 0.3); // the line goes on by itself after 1 s
        Assert.Equal(new[] { "start", "open", "end", "after end" }, world.Log);
    }

    [Fact]
    public void ACanceledRunClosesItsConversation()
    {
        var screen = new Screen();
        Dialogue.View = screen;
        var ev = world.OnCommand("Guard", "a", Say("Halt!", "{\"object\":\"Captain\"}") + "," + LogNode("never"));
        world.Send("a");
        Assert.Equal("Captain: Halt!", screen.Shown[0]);
        ev.Stop();
        Assert.False(Dialogue.IsOpen);
        Assert.Equal("(hidden)", screen.Shown[^1]);
        Assert.Empty(world.Log);
    }

    [Fact]
    public void AChoiceWithNothingToShowFails()
    {
        world.OnCommand("Hero", "a",
            Choice(Option("Hidden", LogNode("no"), ",\"when\":[{\"type\":\"core.logic.false@1\"}]")) + "," +
            """{"type":"core.control.else@1","params":{"then":[""" + LogNode("nothing to say") + "]}}");
        world.Send("a");
        world.Tick(2);
        Assert.Equal(new[] { "nothing to say" }, world.Log);
    }

    [Fact]
    public void AnOptionOutsideAChoiceRunsLikeAnIf()
    {
        world.OnCommand("Hero", "a",
            Option("x", LogNode("yes")) + "," + Option("y", LogNode("no"), ",\"when\":[{\"type\":\"core.logic.false@1\"}]"));
        world.Send("a");
        Assert.Equal(new[] { "yes" }, world.Log);
    }

    [Fact]
    public void SpeakerNamesComeFromTheEngine()
    {
        var screen = new Screen();
        Dialogue.View = screen;
        Dialogue.SpeakerName = o => o.ToString()!.ToUpperInvariant();
        world.OnCommand("Guard", "a", Say("Halt!") + "," +
            """{"type":"dialogue.line.say@1","params":{"text":"Psst.","name":"Someone"}}""");
        world.Send("a");
        Dialogue.Continue();
        world.Tick();
        Assert.Equal(new[] { "GUARD: Halt!", "Someone: Psst." }, screen.Shown);
    }
    [Fact]
    public void HeadlessConversationsReportLinesAndPicks()
    {
        var lines = new List<string>();
        var picks = new List<string>();
        Dialogue.LineShown += line => lines.Add(line.Text);
        Dialogue.OptionPicked += (i, text) => picks.Add(i + ":" + text);
        Dialogue.Script("Bye");
        world.OnCommand("Merchant", "talk", Shop);
        world.Send("talk");
        world.Tick(10);
        Assert.False(Dialogue.IsOpen);
        Assert.Equal(new[] { "Welcome!", "See you." }, lines);
        Assert.Equal(new[] { "2:Bye" }, picks);
    }
}
