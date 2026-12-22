using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Behavior
{
    public static partial class BehaviorIds
    {
        public const string Sequence = "behavior.tree.sequence@1";
        public const string RandomTry = "behavior.tree.random@1";
        public const string Parallel = "behavior.tree.parallel@1";
        public const string Invert = "behavior.tree.invert@1";
        public const string Force = "behavior.tree.force@1";
        public const string RepeatUntil = "behavior.tree.repeat-until@1";
        public const string Cooldown = "behavior.tree.cooldown@1";
        public const string TimeLimit = "behavior.tree.time-limit@1";
        public const string OnlyWhile = "behavior.tree.only-while@1";
    }

    public static partial class BehaviorNodes
    {
        /// <summary>Behavior tree pieces: composites and decorators made of Instruction lists.</summary>
        static void AddTree(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Sequence, "Do in order", () => new SequenceStep(),
                    Bool("shuffle", false).WithLabel("Random order").WithDescription("Runs them in a new random order each time."),
                    Instructions("steps").WithDescription("Run one after the other."))
                .WithDescription("Runs the Instructions inside it one after the other and stops at the first one that finishes with ok = false (\"walk to the well; if that works, fill the bucket; if that works, water the plants\"). Finishes with ok = true when all worked. A behavior tree's Sequence.")
                .WithIcon("list-checks").WithSummary("Do in order[ (random order: {shuffle})]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.RandomTry, "Try in random order", () => new RandomTryStep(),
                    Instructions("options").WithDescription("Tried one after the other, in a new random order each time."))
                .WithDescription("Like \"Try in order\", in a random order: it runs the Instructions inside it one at a time and stops at the first one that finishes with ok = true. Finishes with ok = false when none works. A behavior tree's Random Selector.")
                .WithIcon("shuffle").WithSummary("Try in random order until one works"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Parallel, "Do at the same time", () => new ParallelStep(),
                    Enum("until", "all", "all", "first")
                        .WithOptionLabel("all", "all finish").WithOptionLabel("first", "the first one finishes")
                        .WithLabel("Until").WithDescription("all: it waits for every one and works when all worked. first: it finishes with the first one to end, with its result, and stops the others."),
                    Instructions("branches").WithDescription("Each one starts at once and goes on beside the others."))
                .WithDescription("Starts every Instruction inside it at once, each going on by itself (\"walk to the door while calling out\", \"chase while a timer runs\"). A behavior tree's Parallel.")
                .WithIcon("split").WithSummary("Do at the same time until {until}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Invert, "Invert", () => new InvertStep(),
                    Instructions("steps").WithDescription("Run in order; their result is turned around."))
                .WithDescription("Runs the Instructions inside it and finishes with the opposite of their result: ok = true when they failed, ok = false when they worked.")
                .WithIcon("flip-horizontal-2").WithSummary("Invert the result"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Force, "Finish with", () => new ForceStep(),
                    Enum("result", "success", "success", "failure")
                        .WithOptionLabel("success", "ok").WithOptionLabel("failure", "not ok")
                        .WithLabel("Result").WithDescription("The result it always finishes with."),
                    Instructions("steps").WithDescription("Run in order."))
                .WithDescription("Runs the Instructions inside it and always finishes with the same result, whatever theirs was: an optional step in \"Do in order\" (always ok), or one that must not count (always not ok).")
                .WithIcon("circle-check").WithSummary("Finish with {result}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.RepeatUntil, "Repeat until", () => new RepeatUntilStep(),
                    Enum("until", "failure", "failure", "success")
                        .WithOptionLabel("failure", "it fails").WithOptionLabel("success", "it works")
                        .WithLabel("Until").WithDescription("When to stop: the first time the Instructions fail, or the first time they work."),
                    Integer("max", 0).WithLabel("At most").WithDescription("Times at most. 0: no limit."),
                    Instructions("steps").WithDescription("Run again and again, one round per tick."))
                .WithDescription("Runs the Instructions inside it again and again, one round per tick, until they fail or until they work. Finishes with ok = true when that happens, and with ok = false after \"At most\" rounds without it.")
                .WithIcon("repeat-2").WithSummary("Repeat until {until}[ (at most {max})]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Cooldown, "Cooldown", () => new CooldownStep(),
                    Number("seconds", 5).WithDescription("Seconds after it last finished before it runs again."),
                    Instructions("steps").WithDescription("Run in order when the cooldown is over."))
                .WithDescription("Runs the Instructions inside it only if they last finished at least that many seconds ago (for this agent). Otherwise it finishes at once with ok = false, so \"Try in order\" goes on to something else. Finishes with their result.")
                .WithIcon("timer").WithSummary("At most every {seconds} s"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.TimeLimit, "Time limit", () => new TimeLimitStep(),
                    Number("seconds", 5).WithDescription("How long they may take."),
                    Instructions("steps").WithDescription("Run in order."))
                .WithDescription("Runs the Instructions inside it and stops them when they take longer than that many seconds, finishing with ok = false. Finishes with their result when they end in time.")
                .WithIcon("hourglass").WithSummary("With a time limit of {seconds} s"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.OnlyWhile, "Only while", () => new OnlyWhileStep(),
                    Conditions("while").WithLabel("While").WithDescription("Checked when it starts and on every tick."),
                    Instructions("steps").WithDescription("Run in order while the Conditions are true."))
                .WithDescription("Runs the Instructions inside it while its Conditions stay true, and stops them the moment one turns false (\"chase only while it can see the player\"), finishing with ok = false. Finishes with their result when they end first.")
                .WithIcon("shield-check").WithSummary("Only while true"));
        }

        /// <summary>The indices of a list's enabled nodes, shuffled when asked.</summary>
        internal static List<int> Order(InstructionContext ctx, string list, bool shuffle)
        {
            var order = new List<int>();
            int count = ctx.ChildCount(list);
            for (int i = 0; i < count; i++) if (ctx.Child(list, i).Node.Enabled) order.Add(i);
            if (shuffle)
            {
                var random = Service(ctx).Random;
                for (int i = order.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
            }
            return order;
        }
    }

    sealed class SequenceStep : Instruction
    {
        List<int> order = null!;
        int index;

        protected override Step Enter(InstructionContext ctx)
        {
            order = BehaviorNodes.Order(ctx, "steps", ctx.Bool("shuffle"));
            index = -1;
            return Next();
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
        {
            if (outcome != ListOutcome.Done) return Propagate(outcome);
            return ctx.ChildOk ? Next() : Step.Fail;
        }

        Step Next() => ++index < order.Count ? Step.PushOne("steps", order[index]) : Step.Next;
    }

    sealed class RandomTryStep : Instruction
    {
        List<int> order = null!;
        int index;

        protected override Step Enter(InstructionContext ctx)
        {
            order = BehaviorNodes.Order(ctx, "options", shuffle: true);
            index = -1;
            return Next();
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
        {
            if (outcome != ListOutcome.Done) return Propagate(outcome);
            return ctx.ChildOk ? Step.Next : Next();
        }

        Step Next() => ++index < order.Count ? Step.PushOne("options", order[index]) : Step.Fail;
    }

    sealed class ParallelStep : Instruction
    {
        readonly List<Run> branches = new List<Run>();
        bool first;

        protected override Step Enter(InstructionContext ctx)
        {
            first = ctx.Enum("until") == "first";
            branches.Clear();
            foreach (int i in BehaviorNodes.Order(ctx, "branches", shuffle: false)) branches.Add(ctx.Branch("branches", i));
            return Settle();
        }

        protected override Step Tick(InstructionContext ctx) => Settle();

        protected override void Cancel(InstructionContext ctx) => StopAll();

        Step Settle()
        {
            if (branches.Count == 0) return Step.Next;
            bool allOk = true, anyActive = false;
            foreach (var branch in branches)
            {
                if (branch.IsActive) { anyActive = true; continue; }
                bool ok = branch.Status == RunStatus.Completed && branch.Ok;
                if (first)
                {
                    StopAll();
                    return ok ? Step.Next : Step.Fail;
                }
                allOk &= ok;
            }
            if (anyActive) return Step.Running;
            return allOk ? Step.Next : Step.Fail;
        }

        void StopAll()
        {
            foreach (var branch in branches) if (branch.IsActive) branch.Cancel(CancelReasons.Parent);
        }
    }

    sealed class InvertStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx) => Step.Push("steps");

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome) =>
            outcome == ListOutcome.Done ? (ctx.ChildOk ? Step.Fail : Step.Next) : Propagate(outcome);
    }

    sealed class ForceStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx) => Step.Push("steps");

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome) =>
            outcome == ListOutcome.Done ? (ctx.Enum("result") == "success" ? Step.Next : Step.Fail) : Propagate(outcome);
    }

    sealed class RepeatUntilStep : Instruction
    {
        long rounds;

        protected override Step Enter(InstructionContext ctx)
        {
            rounds = 0;
            return Step.Push("steps");
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
        {
            if (outcome == ListOutcome.Break) return Step.Next;
            if (outcome == ListOutcome.Stop) return Propagate(outcome);
            rounds++;
            bool worked = ctx.ChildOk;
            if (outcome == ListOutcome.Done && worked == (ctx.Enum("until") == "success")) return Step.Next;
            long max = ctx.Integer("max");
            if (max > 0 && rounds >= max) return Step.Fail;
            return Step.Running; // the next round starts on the next tick
        }

        protected override Step Tick(InstructionContext ctx) => Step.Push("steps");
    }

    sealed class CooldownStep : Instruction
    {
        object? agent;

        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            agent = service.AgentOf(ctx.Event);
            if (agent != null && service.Agent(agent).cooldowns.TryGetValue(ctx.Node, out double last)
                && ctx.Now("game") - last < ctx.Number("seconds") - 1e-9)
                return Step.Fail;
            return Step.Push("steps");
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
        {
            if (agent != null) BehaviorNodes.Service(ctx).Agent(agent).cooldowns[ctx.Node] = ctx.Now("game");
            return outcome == ListOutcome.Done ? (ctx.ChildOk ? Step.Next : Step.Fail) : Propagate(outcome);
        }
    }

    /// <summary>Runs its list as a branch and stops it when a check says so (Time limit, Only while).</summary>
    abstract class WatchStep : Instruction
    {
        Run? branch;

        protected sealed override Step Enter(InstructionContext ctx)
        {
            if (!Start(ctx)) return Step.Fail;
            branch = ctx.Branch("steps");
            return Settle(ctx);
        }

        protected sealed override Step Tick(InstructionContext ctx) => Settle(ctx);

        protected sealed override void Cancel(InstructionContext ctx)
        {
            if (branch != null && branch.IsActive) branch.Cancel(CancelReasons.Parent);
        }

        Step Settle(InstructionContext ctx)
        {
            if (branch == null) return Step.Fail;
            if (!branch.IsActive) return branch.Status == RunStatus.Completed && branch.Ok ? Step.Next : Step.Fail;
            if (Holds(ctx)) return Step.Running;
            branch.Cancel(CancelReasons.Parent);
            return Step.Fail;
        }

        /// <summary>False to finish at once with ok = false.</summary>
        protected abstract bool Start(InstructionContext ctx);

        /// <summary>Checked on every tick while the list runs: false stops it.</summary>
        protected abstract bool Holds(InstructionContext ctx);
    }

    sealed class TimeLimitStep : WatchStep
    {
        double until;

        protected override bool Start(InstructionContext ctx)
        {
            until = ctx.Now("game") + Math.Max(0, ctx.Number("seconds"));
            return true;
        }

        protected override bool Holds(InstructionContext ctx) => ctx.Now("game") < until;
    }

    sealed class OnlyWhileStep : WatchStep
    {
        protected override bool Start(InstructionContext ctx) => ctx.Check("while");

        protected override bool Holds(InstructionContext ctx) => ctx.Check("while");
    }
}
