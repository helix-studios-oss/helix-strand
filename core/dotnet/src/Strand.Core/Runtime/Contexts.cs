using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Values;

namespace Strand.Runtime
{
    /// <summary>
    /// What a node sees while it runs: the Host, the run's Args and its own parameters. Parameter
    /// readers evaluate Signals and check the value against the parameter's type; a mismatch ends the
    /// run with error <c>invalid-value</c>. Contexts are reused: do not keep them after the call.
    /// </summary>
    public class NodeContext
    {
        internal Run run = null!;
        internal CompiledNode node = null!;

        internal void Bind(Run r, CompiledNode n)
        {
            run = r;
            node = n;
        }

        public Host Host => run.Host;
        public EventInstance Event => run.Event;
        public Run Run => run;
        public RunArgs Args => run.Args;
        public CompiledNode Node => node;

        /// <summary>The current time of a clock: <c>game</c> or <c>real</c>.</summary>
        public double Now(string clock) => clock == "real" ? Host.RealTime : Host.Time;

        public Value Any(string name) => Read(name);

        public double Number(string name)
        {
            var v = Read(name);
            return v.Kind == ValueKind.Number ? v.AsNumber : throw Mismatch(name, "number", v);
        }

        /// <summary>A number truncated toward zero (format §3).</summary>
        public long Integer(string name)
        {
            double d = Number(name);
            if (double.IsNaN(d)) return 0;
            if (d >= long.MaxValue) return long.MaxValue;
            if (d <= long.MinValue) return long.MinValue;
            return (long)Math.Truncate(d);
        }

        public string Text(string name)
        {
            var v = Read(name);
            return v.Kind == ValueKind.Text ? v.AsText : throw Mismatch(name, "string", v);
        }

        public bool Bool(string name)
        {
            var v = Read(name);
            return v.Kind == ValueKind.Bool ? v.AsBool : throw Mismatch(name, "bool", v);
        }

        public string Enum(string name) => Text(name);

        public IReadOnlyList<double> Vector(string name)
        {
            var v = Read(name);
            return v.Kind == ValueKind.Vector ? v.AsVector : throw Mismatch(name, "vector", v);
        }

        /// <summary>A color as <c>#RRGGBB</c> or <c>#RRGGBBAA</c>.</summary>
        public string Color(string name) => Text(name);

        /// <summary>An object or asset reference, or null. Engine adapters resolve it.</summary>
        public Reference? Reference(string name)
        {
            var v = Read(name);
            if (v.IsNull) return null;
            return v.Kind == ValueKind.Reference ? v.AsReference : throw Mismatch(name, "reference", v);
        }

        /// <summary>
        /// The engine object an Object parameter names (through <see cref="Runtime.Host.ObjectResolver"/>),
        /// or null when it is not found.
        /// </summary>
        public object? ResolveObject(string name) => Host.ResolveObject(Event, Args, Reference(name));

        /// <summary>Like <see cref="ResolveObject"/>, but ends the run with <c>invalid-value</c> when nothing is found.</summary>
        public object RequireObject(string name)
        {
            var reference = Reference(name);
            var found = Host.ResolveObject(Event, Args, reference);
            if (found != null) return found;
            string path = reference?.Path ?? "self";
            string what = path == "target" ? "this run has no Target object" : path == "self" ? "this Event has no owner object" : $"object '{path}' was not found";
            throw new StrandException(ErrorCodes.InvalidValue, $"{node.Descriptor.Title}: {what}");
        }

        // ---- nested nodes (menus and other compound nodes)

        NodeContext? child;

        /// <summary>How many nodes a nested Instructions parameter holds.</summary>
        public int ChildCount(string listParam) => NodeList(listParam, ParamType.Instructions).Length;

        /// <summary>
        /// A context for reading the parameters of one node of a nested Instructions list without running
        /// it: its Signals are evaluated in this run, and <c>Check</c> evaluates its Conditions. Valid until
        /// the next call to Child. Use <see cref="Step.PushOne"/> to run it.
        /// </summary>
        public NodeContext Child(string listParam, int index)
        {
            var nodes = NodeList(listParam, ParamType.Instructions);
            if (index < 0 || index >= nodes.Length) throw new ArgumentOutOfRangeException(nameof(index));
            child ??= new NodeContext();
            child.Bind(run, nodes[index]);
            return child;
        }

        public IReadOnlyList<Value> Values(string name)
        {
            var v = Read(name);
            if (v.Kind == ValueKind.List) return v.AsList;
            if (v.Kind == ValueKind.Vector)
            {
                var vector = v.AsVector;
                var items = new Value[vector.Count];
                for (int i = 0; i < items.Length; i++) items[i] = Value.FromNumber(vector[i]);
                return items;
            }
            throw Mismatch(name, "values", v);
        }

        /// <summary>Evaluates a Conditions parameter with AND semantics (execution §8).</summary>
        public bool Check(string name) => run.CheckAll(NodeList(name, ParamType.Conditions));

        /// <summary>Evaluates a Conditions parameter with OR semantics.</summary>
        public bool CheckAny(string name)
        {
            foreach (var c in NodeList(name, ParamType.Conditions)) if (run.CheckOne(c)) return true;
            return false;
        }

        internal CompiledNode[] NodeList(string name, ParamType expected)
        {
            int index = IndexOf(name);
            var pdef = node.Descriptor.Params[index];
            if (pdef.Type != expected) throw new InvalidOperationException($"{node.Descriptor.Id}.{name} is not a {ParamDescriptor.TypeName(expected)} list");
            return node.Param(index).Nodes;
        }

        Value Read(string name)
        {
            int index = IndexOf(name);
            var pdef = node.Descriptor.Params[index];
            var v = run.Evaluate(node.Param(index));
            if (!Fits(v, pdef)) throw Mismatch(name, ParamDescriptor.TypeName(pdef.Type), v);
            return v;
        }

        static bool Fits(Value v, ParamDescriptor pdef)
        {
            switch (pdef.Type)
            {
                case ParamType.Number:
                case ParamType.Integer: return v.Kind == ValueKind.Number;
                case ParamType.String: return v.Kind == ValueKind.Text;
                case ParamType.Bool: return v.Kind == ValueKind.Bool;
                case ParamType.Enum:
                    if (v.Kind != ValueKind.Text) return false;
                    foreach (var allowed in pdef.EnumValues) if (allowed == v.AsText) return true;
                    return false;
                case ParamType.Values: return v.Kind == ValueKind.List || v.Kind == ValueKind.Vector;
                case ParamType.Vector2: return v.Kind == ValueKind.Vector && v.AsVector.Count == 2;
                case ParamType.Vector3: return v.Kind == ValueKind.Vector && v.AsVector.Count == 3;
                case ParamType.Color: return v.Kind == ValueKind.Text && Catalog.ColorText.IsValid(v.AsText);
                case ParamType.Object:
                case ParamType.Asset: return v.IsNull || v.Kind == ValueKind.Reference;
                default: return true;
            }
        }

        int IndexOf(string name)
        {
            int index = node.Descriptor.IndexOf(name);
            if (index < 0) throw new ArgumentException($"{node.Descriptor.Id} has no parameter '{name}'", nameof(name));
            return index;
        }

        StrandException Mismatch(string name, string expected, Value actual) =>
            new StrandException(ErrorCodes.InvalidValue, $"{node.Descriptor.Id}.{name}: expected {expected}, got {actual.TypeName}");
    }

    /// <summary>The context of an Instruction: adds the previous result and logging.</summary>
    public sealed class InstructionContext : NodeContext
    {
        /// <summary>The result of the previous node in the list (how Else and Else If work).</summary>
        public Result Prev { get; internal set; }

        /// <summary>
        /// In <see cref="Instruction.ChildEnded"/>: whether the list that just ended finished with
        /// ok = true, that is, the ok of its last node (true for an empty list). Selectors use it to
        /// know if the child they ran worked.
        /// </summary>
        public bool ChildOk { get; internal set; } = true;

        /// <summary>
        /// Runs a nested Instructions list, or only its node <paramref name="index"/>, as a branch: on its own,
        /// beside this run, so several can go on at once (Parallel, time limits). It starts at once and goes
        /// on in later ticks by itself; read <see cref="Run.IsActive"/> and <see cref="Run.Ok"/> to know when
        /// and how it ended, and <see cref="Run.Cancel"/> it to stop it. Branches end with this run.
        /// </summary>
        public Run Branch(string listParam, int index = -1)
        {
            var nodes = NodeList(listParam, ParamType.Instructions);
            if (index >= nodes.Length) throw new ArgumentOutOfRangeException(nameof(index));
            string path = (Event.Compiled.PathOf(node) ?? "instructions") + "/" + listParam;
            return index < 0 ? Event.StartBranch(run, nodes, 0, nodes.Length, path) : Event.StartBranch(run, nodes, index, index + 1, path);
        }

        /// <summary>Sends a message to the Host's log handler and emits a <c>log</c> trace event.</summary>
        public void Log(string text, string level = "info")
        {
            Host.LogHandler?.Invoke(run, text, level);
            if (Event.Tracing) Host.Emit(new TraceEvent(TraceKind.Log, Event) { Run = run.Id, Text = text, Level = level });
        }
    }
}
