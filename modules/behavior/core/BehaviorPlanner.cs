using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Behavior
{
    public static partial class BehaviorIds
    {
        public const string Plan = "behavior.plan.make@1";
        public const string Goal = "behavior.plan.goal@1";
        public const string Action = "behavior.plan.action@1";
        public const string CurrentGoal = "behavior.plan.current-goal@1";
        public const string CurrentPlan = "behavior.plan.current@1";
        public const string Believes = "behavior.belief.is@1";
        public const string SetBelief = "behavior.belief.set@1";

        /// <summary>Plans look at most this many states before they give up.</summary>
        public const int PlanSearchLimit = 4096;

        /// <summary>"Plan and act" plans again at most this many times when an action fails or the world changes.</summary>
        public const int Replans = 3;
    }

    public static partial class BehaviorNodes
    {
        /// <summary>The goal planner: goals and actions over the agent's beliefs (GOAP).</summary>
        static void AddPlanner(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Plan, "Plan and act", () => new PlanStep(),
                    Instructions("goals").WithDescription("Goal nodes: what the agent wants, and how much."),
                    Instructions("actions").WithDescription("Action nodes: what the agent can do, what each needs and what it gives."))
                .WithDescription("Lets the agent find its own way to a goal. It takes the goal with the highest weight that is possible and not reached yet, finds the cheapest chain of Actions whose needs and gives lead from what the agent believes now to what the goal wants, and does them one after the other. When an action works, what it gives becomes a belief. When an action fails, or its needs no longer hold, it plans again (up to 3 times). Finishes with ok = true when the goal is reached, and ok = false when no goal has a plan.")
                .WithIcon("route").WithSummary("Plan and act"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Goal, "Goal", () => new NoStep(),
                    String("name", null).WithDescription("A name to recognize the goal (Current goal)."),
                    Number("weight", 1).WithDescription("How much the agent wants it now. The highest weight with a plan wins. Can be a Signal, such as hunger."),
                    String("wants", "").WithDescription("The beliefs it wants, separated by commas: \"has-food, !hungry\". A ! asks for the belief to be false."),
                    Conditions("when").WithLabel("Possible when").WithDescription("The goal is only considered when these are true."))
                .WithDescription("One goal of \"Plan and act\". Elsewhere it does nothing.")
                .WithIcon("target").WithSummary("Goal {name}[ ({wants})]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Action, "Action", () => new PlanActionStep(),
                    String("name", null).WithDescription("A name to recognize the action (Current plan)."),
                    Number("cost", 1).WithDescription("How costly it is. Plans take the cheapest chain."),
                    String("needs", "").WithDescription("Beliefs that must hold before it, separated by commas: \"has-axe, !tired\"."),
                    String("gives", "").WithDescription("Beliefs it makes true (or false, with !) when it works: \"has-wood\"."),
                    Conditions("when").WithLabel("Possible when").WithDescription("Checked when planning and again before it runs."),
                    Instructions("then").WithLabel("Do").WithDescription("What the agent does. It works when its last Instruction works."))
                .WithDescription("One action of \"Plan and act\". Elsewhere it runs like an If: when its Conditions are false it finishes with ok = false. Finishes with the result of its last Instruction.")
                .WithIcon("hammer").WithSummary("Action {name}[: {needs}][ gives {gives}]"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.CurrentGoal, "Current goal", ParamType.String,
                    c => Value.FromText(Service(c).Agent(AgentArg(c)).Goal), Object("agent").WithDescription("The agent. Self by default."))
                .WithDescription("The name of the goal the agent's \"Plan and act\" is working on, or empty.")
                .WithIcon("target").WithSummary("current goal of {agent}"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.CurrentPlan, "Current plan", ParamType.String,
                    c => Value.FromText(string.Join(" > ", Service(c).Agent(AgentArg(c)).Plan)), Object("agent").WithDescription("The agent. Self by default."))
                .WithDescription("The names of the actions of the agent's current plan, in order, joined by \" > \". Empty without a plan.")
                .WithIcon("route").WithSummary("current plan of {agent}"));
            catalog.Add(NodeDescriptor.ForCondition(BehaviorIds.Believes, "Believes",
                    c => Beliefs.Get(c.Host, AgentArg(c), c.Text("belief")),
                    String("belief", "").WithDescription("The belief's name."),
                    Object("agent").WithDescription("The agent. Self by default."))
                .WithDescription("True when the agent believes it: its local variable of that name is true (or a number other than 0). Beliefs are the agent's local variables, so its Blackboard shows them.")
                .WithIcon("lightbulb").WithSummary("{agent} believes {belief}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.SetBelief, "Set belief", () => new SetBeliefStep(),
                    String("belief", "").WithDescription("The belief's name."),
                    Bool("value", true).WithDescription("True: the agent believes it. False: it no longer does."),
                    Object("agent").WithDescription("The agent. Self by default."))
                .WithDescription("Sets one of the agent's beliefs: a true/false local variable of the agent that goals and actions read. Senses and other Events use it to tell the planner what changed (\"sees-enemy\").")
                .WithIcon("lightbulb").WithSummary("Set belief {belief} to {value}"));
        }
    }

    /// <summary>Beliefs: the agent's local variables read as true/false.</summary>
    public static class Beliefs
    {
        public static bool Get(Host host, object agent, string name)
        {
            if (!host.Variables.TryGet(VariableScope.Local, name, out var v, agent)) return false;
            return v.Kind == ValueKind.Bool ? v.AsBool : v.Kind == ValueKind.Number && v.AsNumber != 0;
        }

        public static void Set(Host host, object agent, string name, bool value)
        {
            if (host.Variables.TryGet(VariableScope.Local, name, out var v, agent) && v.Kind == ValueKind.Number)
                host.Variables.Set(VariableScope.Local, name, Value.FromNumber(value ? 1 : 0), agent);
            else
            {
                if (v.Kind != ValueKind.Null && v.Kind != ValueKind.Bool) host.Variables.Remove(VariableScope.Local, name, agent);
                host.Variables.Set(VariableScope.Local, name, Value.FromBool(value), agent);
            }
        }

        /// <summary>Reads "a, !b, not c" as (name, wanted value) pairs.</summary>
        public static List<(string Name, bool Value)> Parse(string text)
        {
            var list = new List<(string, bool)>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (var raw in text.Split(','))
            {
                string part = raw.Trim();
                bool value = true;
                if (part.StartsWith("!")) { value = false; part = part.Substring(1).Trim(); }
                else if (part.StartsWith("not ", StringComparison.OrdinalIgnoreCase)) { value = false; part = part.Substring(4).Trim(); }
                if (part.Length > 0) list.Add((part, value));
            }
            return list;
        }
    }

    sealed class NoStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx) => Step.Next;
    }

    sealed class SetBeliefStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            Beliefs.Set(ctx.Host, BehaviorNodes.AgentArg(ctx), ctx.Text("belief"), ctx.Bool("value"));
            return Step.Next;
        }
    }

    sealed class PlanActionStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            bool picked = service.PickedOption == ctx.Node;
            service.PickedOption = null;
            if (!picked && !ctx.Check("when")) return Step.Fail;
            return Step.Push("then");
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome) =>
            outcome == ListOutcome.Done ? (ctx.ChildOk ? Step.Next : Step.Fail) : Propagate(outcome);
    }

    /// <summary>
    /// A small GOAP planner: beliefs are bits of a 64-bit state, a cheapest-first search finds the
    /// chain of actions from the current state to the goal.
    /// </summary>
    sealed class PlanStep : Instruction
    {
        struct Need { public ulong Mask, Value; }

        sealed class ActionInfo
        {
            public int Index;
            public string Name = "";
            public double Cost;
            public Need Needs;
            public Need Gives;
            public List<(string Name, bool Value)> GivesList = null!;
        }

        sealed class GoalInfo
        {
            public string Name = "";
            public double Weight;
            public Need Wants;
        }

        readonly List<string> names = new List<string>();
        readonly List<ActionInfo> plan = new List<ActionInfo>();
        object agent = null!;
        AgentState state = null!;
        GoalInfo? goal;
        int step;
        int replans;

        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            agent = service.AgentOf(ctx.Event) ?? throw new StrandException(ErrorCodes.InvalidValue, "Plan and act needs an agent: put it in an Event of an object");
            state = service.Agent(agent);
            replans = 0;
            return Begin(ctx);
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
        {
            if (outcome != ListOutcome.Done) { Clear(); return Propagate(outcome); }
            if (!ctx.ChildOk) return Again(ctx);
            foreach (var (name, value) in plan[step].GivesList) Beliefs.Set(ctx.Host, agent, name, value);
            step++;
            return Continue(ctx);
        }

        protected override void Cancel(InstructionContext ctx) => Clear();

        Step Begin(InstructionContext ctx)
        {
            if (!MakePlan(ctx)) { Clear(); return Step.Fail; }
            return Continue(ctx);
        }

        Step Again(InstructionContext ctx)
        {
            if (++replans > BehaviorIds.Replans) { Clear(); return Step.Fail; }
            return Begin(ctx);
        }

        Step Continue(InstructionContext ctx)
        {
            ulong now = Current(ctx);
            if (step >= plan.Count)
            {
                if (goal != null && Holds(now, goal.Wants)) { Clear(); return Step.Next; }
                return Again(ctx);
            }
            var action = plan[step];
            // The world may have changed since planning: plan again when the next action no longer fits.
            if (!Holds(now, action.Needs) || !ctx.Child("actions", action.Index).Check("when")) return Again(ctx);
            state.PlanStep = step;
            BehaviorNodes.Service(ctx).PickedOption = ctx.Child("actions", action.Index).Node;
            return Step.PushOne("actions", action.Index);
        }

        void Clear()
        {
            if (state == null) return;
            state.Goal = "";
            state.plan.Clear();
            state.PlanStep = -1;
        }

        bool MakePlan(InstructionContext ctx)
        {
            names.Clear();
            var actions = new List<ActionInfo>();
            int count = ctx.ChildCount("actions");
            for (int i = 0; i < count; i++)
            {
                var a = ctx.Child("actions", i);
                if (!a.Node.Enabled || a.Node.Descriptor.Id != BehaviorIds.Action || !a.Check("when")) continue;
                var gives = Beliefs.Parse(a.Text("gives"));
                actions.Add(new ActionInfo
                {
                    Index = i,
                    Name = a.Text("name"),
                    Cost = Math.Max(0.001, a.Number("cost")),
                    Needs = Bits(Beliefs.Parse(a.Text("needs"))),
                    Gives = Bits(gives),
                    GivesList = gives,
                });
            }

            var goals = new List<GoalInfo>();
            count = ctx.ChildCount("goals");
            for (int i = 0; i < count; i++)
            {
                var g = ctx.Child("goals", i);
                if (!g.Node.Enabled || g.Node.Descriptor.Id != BehaviorIds.Goal || !g.Check("when")) continue;
                double weight = g.Number("weight");
                if (double.IsNaN(weight)) continue;
                goals.Add(new GoalInfo { Name = g.Text("name"), Weight = weight, Wants = Bits(Beliefs.Parse(g.Text("wants"))) });
            }
            // Highest weight first; the first in the list on a tie.
            var sorted = new List<GoalInfo>(goals);
            sorted.Sort((x, y) => y.Weight.CompareTo(x.Weight) != 0 ? y.Weight.CompareTo(x.Weight) : goals.IndexOf(x).CompareTo(goals.IndexOf(y)));

            ulong start = Current(ctx);
            foreach (var g in sorted)
            {
                if (Holds(start, g.Wants)) continue; // already reached
                var found = Search(start, g.Wants, actions);
                if (found == null) continue;
                goal = g;
                plan.Clear();
                plan.AddRange(found);
                step = 0;
                state.Goal = g.Name;
                state.plan.Clear();
                foreach (var a in plan) state.plan.Add(a.Name);
                state.PlanStep = 0;
                return true;
            }
            goal = null;
            plan.Clear();
            return false;
        }

        /// <summary>Cheapest-first search from <paramref name="start"/> to a state where <paramref name="wants"/> holds.</summary>
        static List<ActionInfo>? Search(ulong start, Need wants, List<ActionInfo> actions)
        {
            var cost = new Dictionary<ulong, double> { [start] = 0 };
            var from = new Dictionary<ulong, (ulong State, ActionInfo Action)>();
            var open = new List<ulong> { start };
            var closed = new HashSet<ulong>();
            int looked = 0;
            while (open.Count > 0 && looked++ < BehaviorIds.PlanSearchLimit)
            {
                int best = 0;
                for (int i = 1; i < open.Count; i++) if (cost[open[i]] < cost[open[best]]) best = i;
                ulong s = open[best];
                open.RemoveAt(best);
                if (!closed.Add(s)) continue;
                if (Holds(s, wants))
                {
                    var path = new List<ActionInfo>();
                    while (from.TryGetValue(s, out var link)) { path.Add(link.Action); s = link.State; }
                    path.Reverse();
                    return path;
                }
                foreach (var a in actions)
                {
                    if (!Holds(s, a.Needs)) continue;
                    ulong next = (s & ~a.Gives.Mask) | a.Gives.Value;
                    if (next == s || closed.Contains(next)) continue;
                    double c = cost[s] + a.Cost;
                    if (cost.TryGetValue(next, out double known) && known <= c) continue;
                    cost[next] = c;
                    from[next] = (s, a);
                    open.Add(next);
                }
            }
            return null;
        }

        static bool Holds(ulong state, Need need) => (state & need.Mask) == need.Value;

        Need Bits(List<(string Name, bool Value)> list)
        {
            var need = new Need();
            foreach (var (name, value) in list)
            {
                int bit = names.IndexOf(name);
                if (bit < 0)
                {
                    if (names.Count == 64) throw new StrandException(ErrorCodes.InvalidValue, "Plan and act: more than 64 beliefs");
                    bit = names.Count;
                    names.Add(name);
                }
                need.Mask |= 1UL << bit;
                if (value) need.Value |= 1UL << bit;
            }
            return need;
        }

        ulong Current(InstructionContext ctx)
        {
            ulong s = 0;
            for (int i = 0; i < names.Count; i++) if (Beliefs.Get(ctx.Host, agent, names[i])) s |= 1UL << i;
            return s;
        }
    }
}
