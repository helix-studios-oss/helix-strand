using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Character
{
    public sealed partial class CharacterState
    {
        readonly HashSet<string> busy = new HashSet<string>();

        /// <summary>Seconds it stays invulnerable (Make invulnerable), whatever it does.</summary>
        public double InvulnerableLeft { get; set; }

        /// <summary>What it targets: the enemy it locks on, the person it talks to (Set target). Null: nothing.</summary>
        public object? Target { get; internal set; }

        /// <summary>Marks a body part busy or free: "left-arm", "right-arm" or "legs".</summary>
        public void SetBusy(string part, bool on)
        {
            if (on) busy.Add(part);
            else busy.Remove(part);
        }

        /// <summary>Whether a body part is busy: one of the parts, "arms" (either arm) or "any".</summary>
        public bool IsBusy(string part) => part switch
        {
            "any" => busy.Count > 0,
            "arms" => busy.Contains("left-arm") || busy.Contains("right-arm"),
            _ => busy.Contains(part),
        };
    }

    /// <summary>Invulnerability for a while, busy body parts and targets.</summary>
    public static class CharacterExtraNodes
    {
        public const string MakeInvulnerable = "character.state.make-invulnerable@1";
        public const string SetBusy = "character.busy.set@1";
        public const string IsBusy = "character.busy.is@1";
        public const string SetTarget = "character.target.set@1";
        public const string ClearTarget = "character.target.clear@1";
        public const string Target = "character.target.current@1";
        public const string HasTarget = "character.target.has@1";

        static readonly string[] Parts = { "arms", "left-arm", "right-arm", "legs", "all" };
        static readonly string[] CheckParts = { "any", "arms", "left-arm", "right-arm", "legs" };

        public static void AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(MakeInvulnerable, "Make invulnerable", () => new Run(c =>
                    CharacterNodes.State(c).InvulnerableLeft = Math.Max(0, c.Number("seconds"))),
                    Character(), Number("seconds", 2).WithDescription("0 ends it now."))
                .WithDescription("Hits miss the character for some seconds: after being hurt, while respawning, a power-up. Is invulnerable is true meanwhile.")
                .WithIcon("shield").WithSummary("{character} is invulnerable for {seconds} s"));
            catalog.Add(NodeDescriptor.Instruction(SetBusy, "Set busy", () => new Run(c =>
                    {
                        var state = CharacterNodes.State(c);
                        bool on = c.Bool("busy");
                        foreach (var part in Expand(c.Enum("part"))) state.SetBusy(part, on);
                    }),
                    Character(), Enum("part", "arms", Parts).WithOptionLabel("left-arm", "left arm").WithOptionLabel("right-arm", "right arm").WithOptionLabel("all", "whole body"),
                    Bool("busy", true))
                .WithDescription("Marks body parts of a character busy (or free again): its hands carry a box, its legs are in a trap. Check it with Is busy before using an item or climbing.")
                .WithIcon("hand").WithSummary("{part} of {character} busy: {busy}"));
            catalog.Add(NodeDescriptor.ForCondition(IsBusy, "Is busy", c => CharacterNodes.State(c).IsBusy(c.Enum("part")),
                    Character(), Enum("part", "arms", CheckParts).WithOptionLabel("any", "any part").WithOptionLabel("arms", "an arm").WithOptionLabel("left-arm", "left arm").WithOptionLabel("right-arm", "right arm"))
                .WithDescription("True while a body part of the character is marked busy with Set busy.")
                .WithIcon("hand").WithSummary("{part} of {character} is busy"));

            catalog.Add(NodeDescriptor.Instruction(SetTarget, "Set target", () => new Run(c =>
                    CharacterNodes.Service(c).SetTarget(CharacterNodes.State(c), c.RequireObject("target"))),
                    Character(), Object("target"))
                .WithDescription("Gives the character a target: the enemy it locks on, the one it talks to. Other Events read it with Target of.")
                .WithIcon("crosshair").WithSummary("{character} targets {target}"));
            catalog.Add(NodeDescriptor.Instruction(ClearTarget, "Clear target", () => new Run(c =>
                    CharacterNodes.Service(c).SetTarget(CharacterNodes.State(c), null)), Character())
                .WithDescription("The character targets nothing.")
                .WithIcon("x").WithSummary("{character} targets nothing"));
            catalog.Add(NodeDescriptor.ForSignal(Target, "Target of", ParamType.Object, c =>
                    {
                        var state = CharacterNodes.State(c);
                        return c.Host.ObjectValue(CharacterNodes.Service(c).TargetOf(state));
                    }, Character())
                .WithDescription("What the character targets, or nothing.")
                .WithIcon("crosshair").WithSummary("target of {character}"));
            catalog.Add(NodeDescriptor.ForCondition(HasTarget, "Has target", c => CharacterNodes.Service(c).TargetOf(CharacterNodes.State(c)) != null, Character())
                .WithDescription("True while the character has a target that still exists.")
                .WithIcon("crosshair").WithSummary("{character} has a target"));
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnTargetChange, "When the target changes")
                .WithDescription("Fires on a character's own Events when Set target or Clear target changes its target. Args: target (empty when cleared), previous.")
                .WithIcon("crosshair").WithSummary("When its target changes"));
        }

        static IEnumerable<string> Expand(string part) => part switch
        {
            "arms" => new[] { "left-arm", "right-arm" },
            "all" => new[] { "left-arm", "right-arm", "legs" },
            _ => new[] { part },
        };

        static ParamDescriptor Character() => Object("character").WithDescription("The character. Self by default.");

        sealed class Run : Instruction
        {
            readonly Action<InstructionContext> act;
            public Run(Action<InstructionContext> act) => this.act = act;

            protected override Step Enter(InstructionContext ctx)
            {
                act(ctx);
                return Step.Next;
            }
        }
    }
}
