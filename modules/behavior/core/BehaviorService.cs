using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Behavior
{
    /// <summary>
    /// The agents of one Host: their states, senses, memory and movement orders. It checks sight
    /// Triggers and "While in state" Triggers at the end of every tick. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class BehaviorService
    {
        const int MaxNestedChanges = 16;

        readonly Host host;
        readonly Dictionary<object, AgentState> agents = new Dictionary<object, AgentState>();
        readonly List<AgentState> order = new List<AgentState>();
        readonly ConditionalWeakTable<EventInstance, object?[]> agentOf = new ConditionalWeakTable<EventInstance, object?[]>();
        readonly Dictionary<string, List<object>> taggedThisTick = new Dictionary<string, List<object>>(StringComparer.Ordinal);
        readonly List<EventInstance> eventBuffer = new List<EventInstance>();
        readonly HashSet<object> seenNow = new HashSet<object>();
        readonly List<object> lost = new List<object>();
        int nestedChanges;

        BehaviorService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
            host.RunEnded += OnRunEnded;
        }

        /// <summary>A sub-behavior run ended: tell the "Run behavior" waiting for it.</summary>
        static void OnRunEnded(Run run)
        {
            if (run.Parent != null || !(run.Args.Params is StateRunParams { Waiter: SubCall call })) return;
            call.Ended++;
            if (run.Status == RunStatus.Error || run.Status == RunStatus.Canceled || !run.Ok) call.Failed = true;
        }

        public static BehaviorService Of(Host host) => host.Service(h => new BehaviorService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleWorld"/>.</summary>
        public IBehaviorWorld World { get; set; } = new SimpleWorld();

        /// <summary>Random numbers for wandering. Engines may replace it; simulations keep the seed for repeatable runs.</summary>
        public Random Random { get; set; } = new Random(1);

        /// <summary>The Option "Do the best option" is about to run, so it does not check its Conditions again.</summary>
        internal CompiledNode? PickedOption { get; set; }

        /// <summary>Agents in the order they appeared.</summary>
        public IReadOnlyList<AgentState> Agents => order;

        /// <summary>Raised after an agent's state changes, for debuggers and views.</summary>
        public event Action<AgentState>? StateChanged;

        // ---- agents

        public AgentState Agent(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (!agents.TryGetValue(obj, out var agent))
            {
                agent = new AgentState(obj);
                agents[obj] = agent;
                order.Add(agent);
            }
            return agent;
        }

        public bool TryGetAgent(object obj, out AgentState agent) => agents.TryGetValue(obj, out agent!);

        /// <summary>Forgets an agent: its state, memory and movement.</summary>
        public void Forget(object obj)
        {
            if (!agents.TryGetValue(obj, out var agent)) return;
            agents.Remove(obj);
            order.Remove(agent);
            foreach (var other in order) other.seen.Remove(obj);
        }

        /// <summary>The object an Event belongs to (its Self).</summary>
        public object? AgentOf(EventInstance ev)
        {
            if (!agentOf.TryGetValue(ev, out var box))
            {
                var self = host.ResolveObject(ev, RunArgs.Empty, null);
                box = new[] { self != null ? World.AgentFor(self) : null };
                agentOf.Add(ev, box);
            }
            return box[0];
        }

        // ---- states

        /// <summary>
        /// Changes an agent's state: stops the runs the old state's Triggers started, fires "When a state
        /// ends", then "When a state starts". Returns false when the agent is already in that state and
        /// <paramref name="restart"/> is false.
        /// </summary>
        public bool SetState(object obj, string state, bool restart = false)
        {
            state ??= "";
            var agent = Agent(obj);
            if (agent.State == state && !restart) return false;
            if (nestedChanges >= MaxNestedChanges)
                throw new StrandException(ErrorCodes.InvalidValue,
                    $"{host.NameOf(obj)} changed state {MaxNestedChanges} times in a row without waiting: check the Triggers of '{state}'");
            nestedChanges++;
            try
            {
                long seq = ++agent.ChangeSeq;
                string old = agent.State;
                if (old.Length > 0)
                {
                    StopStateRuns(agent);
                    var exitArgs = new Dictionary<string, Value> { ["state"] = Value.FromText(old), ["next"] = Value.FromText(state) };
                    FireOn(agent, BehaviorIds.OnExit, old, exitArgs);
                    if (agent.ChangeSeq != seq) return true; // a "When a state ends" Event changed the state: that change wins
                }
                agent.Previous = old;
                agent.State = state;
                agent.EnteredAt = host.Time;
                agent.Epoch++;
                agent.whileFired.Clear();
                StateChanged?.Invoke(agent);
                if (state.Length > 0)
                {
                    var enterArgs = new StateRunParams(agent, agent.Epoch) { ["state"] = Value.FromText(state), ["previous"] = Value.FromText(old) };
                    FireOn(agent, BehaviorIds.OnEnter, state, enterArgs);
                }
                return true;
            }
            finally
            {
                nestedChanges--;
            }
        }

        /// <summary>Goes back to the previous state. Returns false when there is none.</summary>
        public bool GoBack(object obj)
        {
            var agent = Agent(obj);
            if (agent.Previous.Length == 0 || agent.Previous == agent.State) return false;
            return SetState(obj, agent.Previous);
        }

        public double SecondsInState(object obj) =>
            agents.TryGetValue(obj, out var agent) && agent.State.Length > 0 ? host.Time - agent.EnteredAt : 0;

        void StopStateRuns(AgentState agent)
        {
            foreach (var ev in new List<EventInstance>(host.Events))
            {
                if (ev.ActiveRuns.Count == 0) continue;
                var runs = new List<Run>(ev.ActiveRuns);
                foreach (var run in runs)
                    if (run.Args.Params is StateRunParams p && p.Agent == agent && p.Epoch == agent.Epoch)
                        run.Cancel(CancelReasons.Stopped);
            }
        }

        void FireOn(AgentState agent, string trigger, string state, IReadOnlyDictionary<string, Value> parameters)
        {
            host.FireAll(trigger, (ev, node) => Equals(AgentOf(ev), agent.Object) && Matches(node, "state", state),
                _ => new RunArgs(null, null, parameters));
        }

        static bool Matches(CompiledNode trigger, string param, string value)
        {
            if (!trigger.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == value;
        }

        // ---- senses

        /// <summary>
        /// True when the viewer sees the target: within range, inside the field of view and with nothing
        /// in between. Range and angle 0 mean the viewer's own senses. Remembers where it saw it.
        /// </summary>
        public bool CanSee(object viewer, object target, double range = 0, double angle = 0)
        {
            if (Equals(viewer, target) || !World.IsPresent(viewer) || !World.IsPresent(target)) return false;
            if (!World.TryGetPosition(viewer, out var from) || !World.TryGetPosition(target, out var to)) return false;
            var senses = World.SensesOf(viewer);
            if (range <= 0) range = senses.SightRange;
            if (angle <= 0) angle = senses.SightAngle;
            if (Point3.Distance(from, to) > range) return false;
            if (angle < 360 && Point3.FlatAngle(World.Forward(viewer), to - from) > angle / 2) return false;
            var eyes = from + Point3.Up * senses.EyeHeight;
            if (!World.HasLineOfSight(viewer, eyes, target)) return false;
            Agent(viewer).seen[target] = new Sighting(to, host.Time);
            return true;
        }

        /// <summary>Where the viewer last saw the target, or null if it never saw it.</summary>
        public Point3? LastSeen(object viewer, object target) =>
            agents.TryGetValue(viewer, out var agent) && agent.seen.TryGetValue(target, out var s) ? s.Position : (Point3?)null;

        /// <summary>
        /// Makes a noise: agents within <paramref name="radius"/> (times their hearing) remember it, and
        /// their "When it hears" Triggers fire with the source as Target. The source does not hear itself.
        /// Returns how many agents heard it.
        /// </summary>
        public int MakeNoise(object? source, Point3 position, double radius, string kind)
        {
            kind ??= "";
            int heard = 0;
            var listeners = new HashSet<object>();
            foreach (var agent in order)
                if (Hears(agent.Object, source, position, radius)) listeners.Add(agent.Object);
            foreach (var ev in host.Events)
            {
                if (!ev.IsEnabled || !ev.Listens(BehaviorIds.OnHear)) continue;
                var obj = AgentOf(ev);
                if (obj != null && Hears(obj, source, position, radius)) listeners.Add(obj);
            }
            foreach (var obj in listeners)
            {
                var agent = Agent(obj);
                agent.LastHeard = position;
                agent.LastHeardKind = kind;
                agent.LastHeardAt = host.Time;
                heard++;
            }
            if (listeners.Count == 0) return 0;
            host.FireAll(BehaviorIds.OnHear, (ev, node) =>
            {
                var obj = AgentOf(ev);
                return obj != null && listeners.Contains(obj) && Matches(node, "kind", kind);
            }, ev =>
            {
                World.TryGetPosition(AgentOf(ev)!, out var at);
                return new RunArgs(null, source, new Dictionary<string, Value>
                {
                    ["kind"] = Value.FromText(kind),
                    ["position"] = position.ToValue(),
                    ["distance"] = Value.FromNumber(Point3.Distance(at, position)),
                });
            });
            return heard;
        }

        bool Hears(object listener, object? source, Point3 position, double radius)
        {
            if (Equals(listener, source) || !World.IsPresent(listener) || !World.TryGetPosition(listener, out var at)) return false;
            return Point3.Distance(at, position) <= radius * Math.Max(0, World.SensesOf(listener).Hearing);
        }

        // ---- movement orders

        /// <summary>Gives an agent a new movement order. The order it had before ends (its Instruction fails).</summary>
        internal MoveOrder BeginMove(object obj)
        {
            var agent = Agent(obj);
            if (agent.Move != null) agent.Move.Ended = true;
            agent.Move = new MoveOrder();
            return agent.Move;
        }

        /// <summary>Ends an order. If it is still the agent's current order, the agent stops.</summary>
        internal void EndMove(object obj, MoveOrder order)
        {
            order.Ended = true;
            if (agents.TryGetValue(obj, out var agent) && agent.Move == order)
            {
                agent.Move = null;
                if (World.Exists(obj)) World.Halt(obj);
            }
        }

        /// <summary>Stops whatever movement the agent was following.</summary>
        public void StopMoving(object obj)
        {
            if (agents.TryGetValue(obj, out var agent) && agent.Move != null)
            {
                agent.Move.Ended = true;
                agent.Move = null;
            }
            if (World.Exists(obj)) World.Halt(obj);
        }

        public bool IsMoving(object obj) => agents.TryGetValue(obj, out var agent) && agent.Move != null;

        // ---- every tick

        void OnTicked(double dt)
        {
            taggedThisTick.Clear();
            for (int i = order.Count - 1; i >= 0; i--)
                if (!World.Exists(order[i].Object)) Forget(order[i].Object);

            foreach (var agent in order.ToArray())
            {
                if (agent.StartState == null) continue;
                string start = agent.StartState;
                agent.StartState = null;
                if (agent.State.Length == 0 && start.Length > 0) SetState(agent.Object, start);
            }

            // Who thinks this tick: "While in state" fires only for them.
            foreach (var agent in order)
            {
                agent.Thinks = agent.ThinkRequested
                    || agent.ThinkEvery == 0
                    || (agent.ThinkEvery > 0 && host.Time >= agent.NextThink - 1e-9);
                agent.ThinkRequested = false;
                if (agent.Thinks && agent.ThinkEvery > 0) agent.NextThink = host.Time + agent.ThinkEvery;
            }

            eventBuffer.Clear();
            eventBuffer.AddRange(host.Events);
            foreach (var ev in eventBuffer)
            {
                if (!ev.IsEnabled || ev.IsDestroyed) continue;
                bool sight = ev.Listens(BehaviorIds.OnSee) || ev.Listens(BehaviorIds.OnLoseSight);
                bool whileIn = ev.Listens(BehaviorIds.WhileIn);
                if (!sight && !whileIn) continue;
                var obj = AgentOf(ev);
                if (obj == null || !World.IsPresent(obj)) continue;
                if (sight) CheckSight(ev, obj);
                if (whileIn && ev.IsEnabled) FireWhileIn(ev, obj);
            }
            eventBuffer.Clear();
        }

        void CheckSight(EventInstance ev, object viewer)
        {
            var agent = Agent(viewer);
            foreach (var node in ev.Compiled.Triggers)
            {
                string id = node.Descriptor.Id;
                if (!node.Enabled || (id != BehaviorIds.OnSee && id != BehaviorIds.OnLoseSight)) continue;
                string tag = node.TryGetLiteral("tag", out var t) && t.Kind == ValueKind.Text ? t.AsText : "";
                double range = node.TryGetLiteral("range", out var r) && r.Kind == ValueKind.Number ? r.AsNumber : 0;
                double angle = node.TryGetLiteral("angle", out var a) && a.Kind == ValueKind.Number ? a.AsNumber : 0;
                if (!agent.visible.TryGetValue(node, out var before))
                {
                    before = new HashSet<object>();
                    agent.visible[node] = before;
                }
                seenNow.Clear();
                foreach (var candidate in Tagged(tag))
                    if (CanSee(viewer, candidate, range, angle)) seenNow.Add(candidate);

                if (id == BehaviorIds.OnSee)
                {
                    foreach (var seen in seenNow)
                    {
                        if (before.Contains(seen)) continue;
                        World.TryGetPosition(seen, out var at);
                        FireSight(ev, node, seen, tag, at);
                        if (!ev.IsEnabled) break;
                    }
                }
                else
                {
                    lost.Clear();
                    foreach (var was in before) if (!seenNow.Contains(was)) lost.Add(was);
                    foreach (var gone in lost)
                    {
                        var at = LastSeen(viewer, gone) ?? Point3.Zero;
                        FireSight(ev, node, gone, tag, at);
                        if (!ev.IsEnabled) break;
                    }
                }
                before.Clear();
                foreach (var seen in seenNow) before.Add(seen);
            }
        }

        void FireSight(EventInstance ev, CompiledNode node, object target, string tag, Point3 at)
        {
            var parameters = new Dictionary<string, Value>
            {
                ["tag"] = Value.FromText(tag),
                ["position"] = at.ToValue(),
            };
            ev.Fire(node.Descriptor.Id, new RunArgs(null, target, parameters), n => n == node);
        }

        IEnumerable<object> Tagged(string tag)
        {
            if (!taggedThisTick.TryGetValue(tag, out var list))
            {
                list = new List<object>(World.Tagged(tag));
                taggedThisTick[tag] = list;
            }
            return list;
        }

        void FireWhileIn(EventInstance ev, object obj)
        {
            if (!agents.TryGetValue(obj, out var agent) || agent.State.Length == 0 || !agent.Thinks) return;
            int epoch = agent.Epoch;
            foreach (var node in ev.Compiled.Triggers)
            {
                if (agent.Epoch != epoch) return; // the state changed: the next tick fires the new state's Triggers
                if (!node.Enabled || node.Descriptor.Id != BehaviorIds.WhileIn || !Matches(node, "state", agent.State)) continue;
                // A busy Event that ignores new requests would only drop this one: skip it quietly.
                if (ev.Policy == Strand.Documents.ReentryPolicy.Ignore && ev.ActiveRuns.Count > 0) continue;
                double every = node.TryGetLiteral("every", out var e) && e.Kind == ValueKind.Number ? e.AsNumber : 0;
                if (every > 0 && agent.whileFired.TryGetValue(node, out double last) && host.Time - last < every - 1e-9) continue;
                agent.whileFired[node] = host.Time;
                var parameters = new StateRunParams(agent, agent.Epoch)
                {
                    ["state"] = Value.FromText(agent.State),
                    ["seconds"] = Value.FromNumber(host.Time - agent.EnteredAt),
                };
                ev.Fire(BehaviorIds.WhileIn, new RunArgs(null, null, parameters), n => n == node);
                if (!ev.IsEnabled) return;
            }
        }
    }
}
