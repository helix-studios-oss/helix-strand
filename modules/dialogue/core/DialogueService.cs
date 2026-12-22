using System;
using System.Collections.Generic;
using System.Text;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Dialogue
{
    /// <summary>One line on screen: who says it and what, and how it is shown.</summary>
    public sealed class DialogueLine
    {
        internal DialogueLine(object? speaker, string name, string text, double seconds, string expression = "", object? voice = null,
            string gesture = "", string until = "input", object? shot = null, string tag = "")
        {
            Speaker = speaker;
            Name = name;
            Text = text;
            Seconds = seconds;
            Expression = expression;
            Voice = voice;
            Gesture = gesture;
            Until = until;
            Shot = shot;
            Tag = tag;
        }

        /// <summary>The engine object that speaks, or null for narration.</summary>
        public object? Speaker { get; }
        /// <summary>The name to show ("" for narration).</summary>
        public string Name { get; }
        /// <summary>The text, with variables already put in. It may hold markup: **bold**, *italic*, &lt;color=…&gt;.</summary>
        public string Text { get; }
        /// <summary>Seconds after which the line goes on by itself; 0 waits for <see cref="Until"/>.</summary>
        public double Seconds { get; }
        /// <summary>The portrait to show: an expression of the speaker's actor ("" is its usual one).</summary>
        public string Expression { get; }
        /// <summary>A voice clip to play (an engine asset), or null.</summary>
        public object? Voice { get; }
        /// <summary>An animation state the speaker plays while it talks ("" none).</summary>
        public string Gesture { get; }
        /// <summary>What ends the line when <see cref="Seconds"/> is 0: input (the player), voice (its clip ends) or gesture (its animation ends).</summary>
        public string Until { get; }
        /// <summary>A camera shot to show during the line (null: the speaker's own, if it has one).</summary>
        public object? Shot { get; }
        /// <summary>A tag marked visited when the line shows ("" none).</summary>
        public string Tag { get; }
    }

    /// <summary>An option of a Choice as the box shows it.</summary>
    public sealed class DialogueOption
    {
        internal DialogueOption(string text, bool enabled, bool seen)
        {
            Text = text;
            Enabled = enabled;
            Seen = seen;
        }

        public string Text { get; }
        /// <summary>False for an option shown but not available now (its conditions are false): it cannot be picked.</summary>
        public bool Enabled { get; }
        /// <summary>True when the player picked it before.</summary>
        public bool Seen { get; }
    }

    /// <summary>A line or a picked option in the history of the conversation.</summary>
    public sealed class DialogueEntry
    {
        internal DialogueEntry(string name, string text, bool choice)
        {
            Name = name;
            Text = text;
            Choice = choice;
        }

        public string Name { get; }
        public string Text { get; }
        /// <summary>True for an option the player picked.</summary>
        public bool Choice { get; }
    }

    /// <summary>
    /// The engine's dialogue box. Engines implement it (Unity: Strand Dialogue UI). The view calls
    /// <see cref="DialogueService.Continue"/> when the player is done with a line and
    /// <see cref="DialogueService.Choose"/> when they pick an option.
    /// </summary>
    public interface IDialogueView
    {
        void ShowLine(DialogueLine line);
        /// <summary>Shows the options; the last line stays on screen above them. <paramref name="seconds"/> &gt; 0: a timer runs.</summary>
        void ShowChoices(IReadOnlyList<DialogueOption> options, double seconds);
        /// <summary>Clears the box between lines (the conversation is still open).</summary>
        void ClearLine();
        /// <summary>The conversation ended: hide everything.</summary>
        void Hide();
        /// <summary>A bubble over a speaker's head, outside any conversation; it goes after <paramref name="seconds"/>.</summary>
        void ShowBubble(object speaker, string text, double seconds);
    }

    /// <summary>
    /// The conversation of one Host. Only one run talks at a time: dialogue nodes of other runs wait
    /// until the conversation ends. The conversation ends when the run that started it ends, or with
    /// "End conversation". Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class DialogueService
    {
        public const int HistoryLimit = 100;

        readonly Host host;
        readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> scripted = new List<string>();
        readonly List<DialogueEntry> history = new List<DialogueEntry>();
        Random random = new Random(1);

        DialogueService(Host host)
        {
            this.host = host;
            host.RunEnded += run => { if (run == Owner) End(); };
        }

        public static DialogueService Of(Host host) => host.Service(h => new DialogueService(h));

        public IDialogueView? View { get; set; }

        /// <summary>The run that is talking, or null when no conversation is open.</summary>
        public Run? Owner { get; private set; }
        public bool IsOpen => Owner != null;

        /// <summary>The line on screen, or null.</summary>
        public DialogueLine? Line { get; private set; }

        /// <summary>The options on screen, or an empty list.</summary>
        public IReadOnlyList<DialogueOption> Options => options;
        readonly List<DialogueOption> options = new List<DialogueOption>();

        /// <summary>The lines and picked options of the conversation, oldest first (the last <see cref="HistoryLimit"/>).</summary>
        public IReadOnlyList<DialogueEntry> History => history;

        /// <summary>How the box looks: classic, chat, pixel or neon (engines may know more).</summary>
        public string Style
        {
            get => style;
            set { if (style != value) { style = value ?? "classic"; StyleChanged?.Invoke(style); } }
        }
        string style = "classic";

        /// <summary>Seeds the random lines, so a run replays the same picks.</summary>
        public int Seed { set => random = new Random(value); }

        internal bool LineDone { get; private set; }
        internal int Chosen { get; private set; } = -1;

        /// <summary>
        /// Without a view, lines go on by themselves on the next tick and menus pick the first option,
        /// or the next text of <see cref="Script"/>. Simulators and tests use this.
        /// </summary>
        public bool Headless => View == null;

        /// <summary>Option texts to pick, in order, when headless. An entry that matches no option picks the first; "" lets the timer run out.</summary>
        public void Script(params string[] choices) => scripted.AddRange(choices);

        /// <summary>Raised when a conversation starts or ends, for engines (to pause player controls).</summary>
        public event Action<bool>? OpenChanged;

        /// <summary>Raised for every line shown, with or without a view (transcripts, simulators, logs).</summary>
        public event Action<DialogueLine>? LineShown;

        /// <summary>Raised when the player (or a headless pick) chooses an option: its index and text.</summary>
        public event Action<int, string>? OptionPicked;

        /// <summary>Raised for every bubble, with or without a view: the speaker and the text.</summary>
        public event Action<object, string>? BubbleShown;

        public event Action<string>? StyleChanged;

        // ---- for views

        /// <summary>The player is done with the line on screen (or its voice or gesture ended).</summary>
        public void Continue() => LineDone = true;

        /// <summary>The player picked an option (an index into <see cref="Options"/>). Options that are not available cannot be picked.</summary>
        public void Choose(int index)
        {
            if (index < 0 || index >= options.Count || !options[index].Enabled || Chosen >= 0) return;
            Chosen = index;
            OptionPicked?.Invoke(index, options[index].Text);
        }

        // ---- tags and seen options (saved with the Save module)

        /// <summary>Marks a tag visited: a line or an option that was reached, or anything an Event wants to remember.</summary>
        public void Visit(string tag) { if (!string.IsNullOrEmpty(tag)) visited.Add(tag); }

        public bool Visited(string tag) => visited.Contains(tag);

        /// <summary>Forgets a visited tag ("" forgets all of them and every seen option).</summary>
        public void Forget(string tag)
        {
            if (string.IsNullOrEmpty(tag)) { visited.Clear(); seen.Clear(); }
            else visited.Remove(tag);
        }

        public IEnumerable<string> VisitedTags => visited;

        internal bool WasSeen(string key) => seen.Contains(key);
        internal void MarkSeen(string key) => seen.Add(key);

        /// <summary>What the Save module keeps: visited tags, seen options and the style.</summary>
        public JsonValue Write()
        {
            var tags = new List<JsonValue>();
            foreach (var t in visited) tags.Add(JsonValue.FromString(t));
            var keys = new List<JsonValue>();
            foreach (var k in seen) keys.Add(JsonValue.FromString(k));
            return JsonValue.FromObject(new[]
            {
                new KeyValuePair<string, JsonValue>("visited", JsonValue.FromArray(tags)),
                new KeyValuePair<string, JsonValue>("seen", JsonValue.FromArray(keys)),
                new KeyValuePair<string, JsonValue>("style", JsonValue.FromString(style)),
            });
        }

        public void Read(JsonValue data)
        {
            visited.Clear();
            seen.Clear();
            foreach (var p in data.Properties)
            {
                if (p.Key == "visited") foreach (var t in p.Value.Items) { if (t.Kind == JsonKind.String) visited.Add(t.AsString); }
                else if (p.Key == "seen") foreach (var k in p.Value.Items) { if (k.Kind == JsonKind.String) seen.Add(k.AsString); }
                else if (p.Key == "style" && p.Value.Kind == JsonKind.String) Style = p.Value.AsString;
            }
        }

        // ---- for nodes

        /// <summary>True when this run may talk now (no conversation, or its own).</summary>
        internal bool TryEnter(Run run)
        {
            if (Owner != null && Owner != run) return false;
            if (Owner == null)
            {
                Owner = run;
                history.Clear();
                OpenChanged?.Invoke(true);
                host.FireAll(DialogueIds.OnStart, null, _ => new RunArgs(null, run.Event.Owner, null));
            }
            return true;
        }

        internal void ShowLine(DialogueLine line)
        {
            Line = line;
            LineDone = false;
            options.Clear();
            Visit(line.Tag);
            Remember(new DialogueEntry(line.Name, line.Text, false));
            LineShown?.Invoke(line);
            View?.ShowLine(line);
            host.FireAll(DialogueIds.OnLine, null, _ => new RunArgs(null, line.Speaker, new Dictionary<string, Value>
            {
                ["name"] = Value.FromText(line.Name),
                ["text"] = Value.FromText(line.Text),
                ["tag"] = Value.FromText(line.Tag),
            }));
        }

        internal void LineFinished()
        {
            Line = null;
            View?.ClearLine();
        }

        /// <summary>
        /// Shows options. Headless: picks the next scripted text (an entry of "" lets the timer run out),
        /// else the first option that can be picked.
        /// </summary>
        internal void ShowChoices(List<DialogueOption> list, double seconds)
        {
            options.Clear();
            options.AddRange(list);
            Chosen = -1;
            if (View != null)
            {
                View.ShowChoices(options, seconds);
                return;
            }
            int pick = -1;
            if (scripted.Count > 0)
            {
                string want = scripted[0];
                scripted.RemoveAt(0);
                if (want.Length == 0 && seconds > 0) return;
                for (int i = 0; i < options.Count; i++)
                    if (options[i].Enabled && options[i].Text == want) { pick = i; break; }
            }
            if (pick < 0) pick = options.FindIndex(o => o.Enabled);
            Choose(pick);
        }

        internal void Picked(int index)
        {
            if (index >= 0 && index < options.Count) Remember(new DialogueEntry("", options[index].Text, true));
        }

        internal void ChoicesFinished()
        {
            options.Clear();
            Line = null;
            View?.ClearLine();
        }

        /// <summary>The Option node a Choice is about to run (it skips its own Conditions then).</summary>
        internal Catalog.CompiledNode? PickedOption { get; set; }

        internal int Next(int count) => random.Next(count);

        /// <summary>Random lines: per Event and node, the last pick and the picks left for "each once".</summary>
        internal Dictionary<(EventInstance, Catalog.CompiledNode), (int Last, List<int> Left)> RandomMemory { get; } =
            new Dictionary<(EventInstance, Catalog.CompiledNode), (int, List<int>)>();

        /// <summary>A bubble over a speaker's head: it does not open a conversation or wait.</summary>
        public void Bubble(object speaker, string text, double seconds)
        {
            BubbleShown?.Invoke(speaker, text);
            View?.ShowBubble(speaker, text, seconds);
        }

        /// <summary>Ends the conversation now: hides the box and fires "When a conversation ends".</summary>
        public void End()
        {
            if (Owner == null) return;
            var owner = Owner;
            Owner = null;
            Line = null;
            options.Clear();
            View?.Hide();
            OpenChanged?.Invoke(false);
            host.FireAll(DialogueIds.OnEnd, null, _ => new RunArgs(null, owner.Event.Owner, null));
        }

        /// <summary>The name shown for a speaker object (Unity: its Strand Speaker name, else the object's name).</summary>
        public Func<object, string>? SpeakerName { get; set; }

        internal string NameOf(object? speaker, string name) =>
            name.Length > 0 ? name : speaker == null ? "" : SpeakerName?.Invoke(speaker) ?? host.NameOf(speaker);

        void Remember(DialogueEntry entry)
        {
            history.Add(entry);
            if (history.Count > HistoryLimit) history.RemoveAt(0);
        }

        /// <summary>
        /// Puts variables into a text: {name} is the Event owner's local variable, else the global one;
        /// {global.name} and {local.name} pick the scope. Unknown names stay as they are; {{ and }} write { and }.
        /// </summary>
        public static string Expand(string text, Host host, object? owner)
        {
            if (text.IndexOf('{') < 0) return text;
            var sb = new StringBuilder(text.Length + 16);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '{' && i + 1 < text.Length && text[i + 1] == '{') { sb.Append('{'); i++; continue; }
                if (ch == '}' && i + 1 < text.Length && text[i + 1] == '}') { sb.Append('}'); i++; continue; }
                int close = ch == '{' ? text.IndexOf('}', i + 1) : -1;
                if (close < 0) { sb.Append(ch); continue; }
                string key = text.Substring(i + 1, close - i - 1).Trim();
                if (TryVariable(key, host, owner, out var value)) sb.Append(value.ToText());
                else sb.Append(text, i, close - i + 1);
                i = close;
            }
            return sb.ToString();
        }

        static bool TryVariable(string key, Host host, object? owner, out Value value)
        {
            value = Value.Null;
            if (key.Length == 0) return false;
            if (key.StartsWith("global.", StringComparison.Ordinal)) return host.Variables.TryGet(VariableScope.Global, key.Substring(7), out value);
            if (key.StartsWith("local.", StringComparison.Ordinal)) return owner != null && host.Variables.TryGet(VariableScope.Local, key.Substring(6), out value, owner);
            return (owner != null && host.Variables.TryGet(VariableScope.Local, key, out value, owner)) || host.Variables.TryGet(VariableScope.Global, key, out value);
        }
    }
}
