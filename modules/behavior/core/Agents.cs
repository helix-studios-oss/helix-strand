using System.Collections.Generic;
using Strand.Catalog;
using Strand.Values;

namespace Strand.Modules.Behavior
{
    /// <summary>Where and when an agent last saw something.</summary>
    public readonly struct Sighting
    {
        public Sighting(Point3 position, double time)
        {
            Position = position;
            Time = time;
        }

        public Point3 Position { get; }
        public double Time { get; }
    }

    /// <summary>
    /// What the Behavior module keeps about one agent: its state, its memory of what it saw and heard,
    /// and its movement order. Any object becomes an agent the first time a Behavior node uses it.
    /// </summary>
    public sealed class AgentState
    {
        internal AgentState(object obj) { Object = obj; }

        public object Object { get; }

        /// <summary>The current state ("" before the first change).</summary>
        public string State { get; internal set; } = "";

        /// <summary>The state before the current one ("" if none).</summary>
        public string Previous { get; internal set; } = "";

        /// <summary>Game time when the current state started.</summary>
        public double EnteredAt { get; internal set; }

        /// <summary>The name of the last option "Do the best option" picked for this agent.</summary>
        public string LastDecision { get; internal set; } = "";

        /// <summary>Where the agent last heard a noise, and its kind, or null if it never heard one.</summary>
        public Point3? LastHeard { get; internal set; }
        public string LastHeardKind { get; internal set; } = "";
        public double LastHeardAt { get; internal set; }

        /// <summary>A state to enter on the first tick, set by engines (an agent component's start state).</summary>
        public string? StartState { get; set; }

        /// <summary>Last sighting of each object this agent saw.</summary>
        public IReadOnlyDictionary<object, Sighting> Seen => seen;

        internal readonly Dictionary<object, Sighting> seen = new Dictionary<object, Sighting>();

        /// <summary>Objects each sight Trigger saw on the previous tick.</summary>
        internal readonly Dictionary<CompiledNode, HashSet<object>> visible = new Dictionary<CompiledNode, HashSet<object>>();

        /// <summary>When each "While in state" Trigger last fired in this state.</summary>
        internal readonly Dictionary<CompiledNode, double> whileFired = new Dictionary<CompiledNode, double>();

        /// <summary>Changes with every state change: runs of the state carry the epoch they started in.</summary>
        internal int Epoch;
        internal long ChangeSeq;
        internal MoveOrder? Move;
    }

    /// <summary>The movement an Instruction gives an agent. Only the newest one moves it.</summary>
    internal sealed class MoveOrder
    {
        public bool Ended;
    }

    /// <summary>Run parameters of runs started by a state's Triggers: leaving the state stops them.</summary>
    internal sealed class StateRunParams : Dictionary<string, Value>
    {
        public StateRunParams(AgentState agent, int epoch)
        {
            Agent = agent;
            Epoch = epoch;
        }

        public AgentState Agent { get; }
        public int Epoch { get; }
    }
}
