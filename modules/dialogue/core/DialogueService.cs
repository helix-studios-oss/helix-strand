using System;
using System.Collections.Generic;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Dialogue
{
    /// <summary>One line on screen: who says it and what.</summary>
    public sealed class DialogueLine
    {
        internal DialogueLine(object? speaker, string name, string text, double seconds)
        {
            Speaker = speaker;
            Name = name;
            Text = text;
            Seconds = seconds;
        }

        /// <summary>The engine object that speaks, or null for narration.</summary>
        public object? Speaker { get; }
        /// <summary>The name to show ("" for narration).</summary>
        public string Name { get; }
        public string Text { get; }
        /// <summary>Seconds after which the line goes on by itself; 0 waits for the player.</summary>
        public double Seconds { get; }
    }

    /// <summary>
    /// The engine's dialogue box. Engines implement it (Unity: Strand Dialogue UI). The view calls
    /// <see cref="DialogueService.Continue"/> when the player is done with a line and
    /// <see cref="DialogueService.Choose"/> when they pick an option.
    /// </summary>
    public interface IDialogueView
    {
        void ShowLine(DialogueLine line);
        /// <summary>Shows the options; the last line stays on screen above them.</summary>
        void ShowChoices(IReadOnlyList<string> options);
        /// <summary>Clears the box between lines (the conversation is still open).</summary>
        void ClearLine();
        /// <summary>The conversation ended: hide everything.</summary>
        void Hide();
    }

    /// <summary>
    /// The conversation of one Host. Only one run talks at a time: dialogue nodes of other runs wait
    /// until the conversation ends. The conversation ends when the run that started it ends, or with
    /// "End conversation". Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class DialogueService
    {
        readonly Host host;
        readonly HashSet<(EventInstance, Catalog.CompiledNode)> usedOnce = new HashSet<(EventInstance, Catalog.CompiledNode)>();
        readonly List<string> scripted = new List<string>();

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
        public IReadOnlyList<string> Options => options;
        readonly List<string> options = new List<string>();

        internal bool LineDone { get; private set; }
        internal int Chosen { get; private set; } = -1;

        /// <summary>
        /// Without a view, lines go on by themselves on the next tick and menus pick the first option,
        /// or the next text of <see cref="Script"/>. Simulators and tests use this.
        /// </summary>
        public bool Headless => View == null;

        /// <summary>Option texts to pick, in order, when headless. An entry that matches no option picks the first.</summary>
        public void Script(params string[] choices) => scripted.AddRange(choices);

        /// <summary>Raised when a conversation starts or ends, for engines (to pause player controls).</summary>
        public event Action<bool>? OpenChanged;

        /// <summary>Raised for every line shown, with or without a view (transcripts, simulators, logs).</summary>
        public event Action<DialogueLine>? LineShown;

        /// <summary>Raised when the player (or a headless pick) chooses an option: its index and text.</summary>
        public event Action<int, string>? OptionPicked;

        // ---- for views

        /// <summary>The player is done with the line on screen.</summary>
        public void Continue() => LineDone = true;

        /// <summary>The player picked an option (an index into <see cref="Options"/>).</summary>
        public void Choose(int index)
        {
            if (index < 0 || index >= options.Count) return;
            Chosen = index;
            OptionPicked?.Invoke(index, options[index]);
        }

        // ---- for nodes

        /// <summary>True when this run may talk now (no conversation, or its own).</summary>
        internal bool TryEnter(Run run)
        {
            if (Owner != null && Owner != run) return false;
            if (Owner == null)
            {
                Owner = run;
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
            LineShown?.Invoke(line);
            View?.ShowLine(line);
        }

        internal void LineFinished()
        {
            Line = null;
            View?.ClearLine();
        }

        internal void ShowChoices(List<string> texts)
        {
            options.Clear();
            options.AddRange(texts);
            Chosen = -1;
            if (View != null)
            {
                View.ShowChoices(options);
                return;
            }
            int pick = 0;
            if (scripted.Count > 0)
            {
                int i = options.IndexOf(scripted[0]);
                scripted.RemoveAt(0);
                if (i >= 0) pick = i;
            }
            Choose(pick);
        }

        internal void ChoicesFinished()
        {
            options.Clear();
            Line = null;
            View?.ClearLine();
        }

        /// <summary>The Option node a Choice is about to run (it skips its own Conditions then).</summary>
        internal Catalog.CompiledNode? PickedOption { get; set; }

        internal bool WasUsed(EventInstance ev, Catalog.CompiledNode option) => usedOnce.Contains((ev, option));
        internal void MarkUsed(EventInstance ev, Catalog.CompiledNode option) => usedOnce.Add((ev, option));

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

        internal static Value Text(string s) => Value.FromText(s);
    }
}
