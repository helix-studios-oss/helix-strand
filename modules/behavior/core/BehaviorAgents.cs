using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Behavior
{
    public static partial class BehaviorIds
    {
        public const string Think = "behavior.agent.think@1";
        public const string RunBehavior = "behavior.agent.run@1";
        public const string OnRun = "behavior.agent.on-run@1";
    }

    public static partial class BehaviorNodes
    {
        /// <summary>The agent's think cycle and sub-behaviors.</summary>
        static void AddAgents(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Think, "Think now", () => new ThinkStep(),
                    Object("agent").WithDescription("The agent. Self by default."))
                .WithDescription("Makes the agent think on the next tick: its \"While in state\" Triggers fire then, even if its Think every says it is not time yet. Agents set to think only when told use it (after a noise, a hit, a new order).")
                .WithIcon("brain").WithSummary("{agent} thinks now"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.OnRun, "When told to run",
                    String("behavior", "").WithDescription("The behavior's name. \"Run behavior\" with this name starts it."))
                .WithDescription("Starts a sub-behavior: a piece of behavior kept in its own Event, run by \"Run behavior\" from the agent's other Events (or from a child object of the agent). The caller waits for it and goes on with its result. Args: behavior.")
                .WithIcon("workflow").WithSummary("When told to run {behavior}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.RunBehavior, "Run behavior", () => new RunBehaviorStep(),
                    String("behavior", "").WithDescription("The name in the \"When told to run\" Triggers to start."),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until it ends and finishes with its result. Off: goes on at once."),
                    Object("agent").WithDescription("The agent whose Events run it. Self by default."))
                .WithDescription("Runs a sub-behavior: fires the agent's \"When told to run\" Triggers with that name and waits for their runs to end. Finishes with ok = true when they all worked, and ok = false when one failed or none listens. Stopping this node stops them.")
                .WithIcon("workflow").WithSummary("Run behavior {behavior}"));
        }
    }

    sealed class ThinkStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            BehaviorNodes.Service(ctx).Agent(BehaviorNodes.AgentArg(ctx)).ThinkRequested = true;
            return Step.Next;
        }
    }

    /// <summary>What a "Run behavior" waits for: its runs carry it in their parameters.</summary>
    internal sealed class SubCall
    {
        public int Ended;
        public bool Failed;
    }

    sealed class RunBehaviorStep : Instruction
    {
        readonly List<Run> active = new List<Run>();
        SubCall? call;
        object agent = null!;

        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            agent = BehaviorNodes.AgentArg(ctx);
            string name = ctx.Text("behavior");
            var target = agent;
            call = new SubCall();
            var parameters = new StateRunParams(null, 0, call) { ["behavior"] = Value.FromText(name) };
            int fired = ctx.Host.FireAll(BehaviorIds.OnRun,
                (ev, node) => Equals(service.AgentOf(ev), target) && node.TryGetLiteral("behavior", out var v) && v.Kind == ValueKind.Text && v.AsText == name,
                _ => new RunArgs(null, null, parameters));
            if (fired == 0) return Step.Fail;
            if (!ctx.Bool("wait")) return Step.Next;
            return Settle(ctx);
        }

        protected override Step Tick(InstructionContext ctx) => Settle(ctx);

        protected override void Cancel(InstructionContext ctx)
        {
            Collect(ctx);
            foreach (var run in active) run.Cancel(CancelReasons.Parent);
        }

        Step Settle(InstructionContext ctx)
        {
            if (Collect(ctx) > 0) return Step.Running;
            return call!.Ended > 0 && !call.Failed ? Step.Next : Step.Fail;
        }

        int Collect(InstructionContext ctx)
        {
            active.Clear();
            var service = BehaviorNodes.Service(ctx);
            foreach (var ev in ctx.Host.Events)
            {
                if (ev.ActiveRuns.Count == 0 || !Equals(service.AgentOf(ev), agent)) continue;
                foreach (var run in ev.ActiveRuns)
                    if (run.Parent == null && run.Args.Params is StateRunParams p && p.Waiter == call) active.Add(run);
            }
            return active.Count;
        }
    }
}
