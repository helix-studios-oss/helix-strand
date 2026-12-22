using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Documents;
using Strand.Values;

namespace Strand.Runtime
{
    /// <summary>
    /// Loads Event documents and drives them with ticks (execution §2). An engine adapter owns one
    /// Host per world and calls <see cref="Tick"/> once per frame.
    /// </summary>
    public sealed class Host
    {
        readonly List<EventInstance> events = new List<EventInstance>();
        readonly List<Run> resumeBuffer = new List<Run>();
        readonly List<EventInstance> eventBuffer = new List<EventInstance>();
        static readonly Comparison<Run> BySeq = (a, b) => a.Seq.CompareTo(b.Seq);
        long runSeq;

        public Host(NodeCatalog? catalog = null)
        {
            Catalog = catalog ?? NodeCatalog.CreateCore();
            Variables.Changed += OnVariableChanged;
        }

        // Variable changes waiting for the next on-change dispatch (execution §13.1).
        sealed class PendingChange
        {
            public VariableScope Scope;
            public string Name = "";
            public object? Owner;
            public Value Previous;
            public Value Value;
            public long LoadLimit;
        }

        readonly List<PendingChange> pendingChanges = new List<PendingChange>();
        readonly List<PendingChange> dispatchBuffer = new List<PendingChange>();
        long loadSeq;

        void OnVariableChanged(VariableChange change)
        {
            var owner = change.Scope == VariableScope.Global ? null : change.Owner;
            foreach (var p in pendingChanges)
            {
                if (p.Scope == change.Scope && p.Name == change.Name && Equals(p.Owner, owner))
                {
                    p.Value = change.Value;
                    p.LoadLimit = loadSeq;
                    return;
                }
            }
            pendingChanges.Add(new PendingChange { Scope = change.Scope, Name = change.Name, Owner = owner, Previous = change.Previous, Value = change.Value, LoadLimit = loadSeq });
        }

        void DispatchChanges()
        {
            if (pendingChanges.Count == 0) return;
            dispatchBuffer.Clear();
            dispatchBuffer.AddRange(pendingChanges);
            pendingChanges.Clear();
            eventBuffer.Clear();
            eventBuffer.AddRange(events);
            foreach (var change in dispatchBuffer)
            {
                if (change.Previous == change.Value) continue;
                string scope = change.Scope == VariableScope.Global ? "global" : "local";
                var args = new RunArgs(null, null, new Dictionary<string, Value> { ["value"] = change.Value, ["previous"] = change.Previous });
                foreach (var ev in eventBuffer)
                {
                    if (ev.LoadSeq > change.LoadLimit || ev.IsDestroyed) continue;
                    if (change.Scope == VariableScope.Local && !Equals(ev.LocalScope, change.Owner)) continue;
                    ev.Fire(CoreIds.OnChange, args, t =>
                        t.TryGetLiteral("scope", out var s) && s.ToText() == scope &&
                        t.TryGetLiteral("name", out var n) && n.ToText() == change.Name);
                }
            }
            dispatchBuffer.Clear();
            eventBuffer.Clear();
        }

        public NodeCatalog Catalog { get; }
        /// <summary>Game time in seconds.</summary>
        public double Time { get; private set; }
        /// <summary>Unscaled time in seconds.</summary>
        public double RealTime { get; private set; }
        /// <summary>Number of ticks so far.</summary>
        public long Frame { get; private set; }
        public Variables Variables { get; } = new Variables();
        public IReadOnlyList<EventInstance> Events => events;

        /// <summary>Receives trace events (execution §11). Null turns tracing off at no cost.</summary>
        public Action<TraceEvent>? Tracer { get; set; }

        /// <summary>
        /// True (the default) traces every Event. False traces only Events whose
        /// <see cref="EventInstance.Traced"/> is on, so an editor can watch one Event cheaply.
        /// </summary>
        public bool TraceAllEvents { get; set; } = true;

        /// <summary>
        /// Also trace each Condition checked, with its result (trace kind <c>check</c>). Off by default:
        /// it is a debugging aid, not part of the conformance traces.
        /// </summary>
        public bool TraceConditions { get; set; }

        /// <summary>
        /// Called before each Instruction starts, with the run, the node's path and the node. Returning
        /// true holds the run there, before the node starts, until <see cref="Run.Resume"/>: a
        /// breakpoint. Null (the default) costs nothing.
        /// </summary>
        public Func<Run, string, CompiledNode, bool>? BreakHandler { get; set; }

        /// <summary>Receives messages from log nodes: the run, the text and the level (info, warning, error).</summary>
        public Action<Run, string, string>? LogHandler { get; set; }

        /// <summary>Raised when a node implementation throws an unexpected exception.</summary>
        public event Action<Run, Exception>? NodeException;

        /// <summary>
        /// Raised when a run ends with an error (status <c>error</c>), after <see cref="NodeException"/>
        /// for exceptions. <see cref="Run.Reason"/> is the error code; <see cref="Run.ErrorAt"/> and
        /// <see cref="Run.ErrorMessage"/> say where and what.
        /// </summary>
        public event Action<Run>? RunFailed;


        internal void Emit(TraceEvent e)
        {
            var tracer = Tracer;
            if (tracer == null) return;
            e.Time = Time;
            e.Frame = Frame;
            tracer(e);
        }

        internal void ReportException(Run run, Exception e) => NodeException?.Invoke(run, e);

        internal void ReportFailure(Run run) => RunFailed?.Invoke(run);

        /// <summary>Raised when any run ends, however it ended. Modules use it to close what a run opened (a dialogue box).</summary>
        public event Action<Run>? RunEnded;

        internal void ReportEnded(Run run) => RunEnded?.Invoke(run);

        /// <summary>
        /// Raised at the end of every tick, after the on-tick Triggers (execution §2, step 5). Modules
        /// use it for work that happens every frame, such as senses and timers, and may fire their own
        /// Triggers from it. The argument is the tick's game delta time.
        /// </summary>
        public event Action<double>? Ticked;

        // ---- engine objects

        /// <summary>
        /// Turns an Object parameter into an engine object: the Event, the run's Args and the reference
        /// (null means the Event's owner; <c>self</c>, <c>target</c>, <c>#index</c> or a name). Engine
        /// adapters set it; without one, only the owner and the Target are found.
        /// </summary>
        public Func<EventInstance, RunArgs, Reference?, object?>? ObjectResolver { get; set; }

        // Objects held as values (format §3: an object reference whose path starts with '@').
        sealed class SameObject : IEqualityComparer<object>
        {
            public new bool Equals(object? a, object? b) => ReferenceEquals(a, b);
            public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }

        readonly Dictionary<object, int> handleIds = new Dictionary<object, int>(new SameObject());
        readonly Dictionary<int, object> handles = new Dictionary<int, object>();
        int lastHandle;

        /// <summary>
        /// An engine object as a value that variables and lists can keep: an object reference
        /// <c>{ "object": "@n" }</c> that names this object while the Host lives (null gives Null).
        /// The same object always gives the same value, so values compare equal.
        /// </summary>
        public Value ObjectValue(object? obj)
        {
            if (obj == null) return Value.Null;
            if (!handleIds.TryGetValue(obj, out int id))
            {
                id = ++lastHandle;
                handleIds[obj] = id;
                handles[id] = obj;
            }
            return Value.FromReference(new Reference("object", "@" + id));
        }

        /// <summary>
        /// Turns object references that depend on the run (<c>self</c>, <c>target</c>, <c>#index</c>, a name)
        /// into object values, so they keep naming the same object once stored. Lists are pinned item by item.
        /// </summary>
        public Value Pin(EventInstance ev, RunArgs args, Value value)
        {
            if (value.Kind == ValueKind.Reference)
            {
                var r = value.AsReference;
                if (r.Kind != "object" || r.Path.StartsWith("@")) return value;
                return ObjectValue(ResolveObject(ev, args, r));
            }
            if (value.Kind != ValueKind.List) return value;
            var list = value.AsList;
            Value[]? pinned = null;
            for (int i = 0; i < list.Count; i++)
            {
                var p = Pin(ev, args, list[i]);
                if (pinned == null && !p.Equals(list[i]))
                {
                    pinned = new Value[list.Count];
                    for (int j = 0; j < i; j++) pinned[j] = list[j];
                }
                if (pinned != null) pinned[i] = p;
            }
            return pinned == null ? value : Value.FromList(pinned);
        }

        /// <summary>
        /// Whether an engine object still exists (not destroyed). Engine adapters set it; object values
        /// of objects that are gone then name nothing.
        /// </summary>
        public Func<object, bool>? ObjectAlive { get; set; }

        /// <summary>
        /// Forgets the held objects that are gone (see <see cref="ObjectAlive"/>), so they are not kept
        /// forever. Engines call it now and then, for example when a scene unloads.
        /// </summary>
        public void ForgetObjects()
        {
            if (ObjectAlive == null) return;
            List<object>? gone = null;
            foreach (var pair in handleIds)
                if (!ObjectAlive(pair.Key)) (gone ??= new List<object>()).Add(pair.Key);
            if (gone == null) return;
            foreach (var obj in gone)
            {
                handles.Remove(handleIds[obj]);
                handleIds.Remove(obj);
            }
        }

        /// <summary>The object an object value names (see <see cref="ObjectValue"/>), or null for any other value.</summary>
        public object? ObjectOf(Value value)
        {
            if (value.Kind != ValueKind.Reference) return null;
            var r = value.AsReference;
            return r.Kind == "object" && r.Path.StartsWith("@") && int.TryParse(r.Path.Substring(1), out int id)
                && handles.TryGetValue(id, out var held) && (ObjectAlive == null || ObjectAlive(held)) ? held : null;
        }

        /// <summary>How many objects are held as values.</summary>
        public int ObjectValueCount => handles.Count;

        /// <summary>Random numbers for nodes that shuffle or pick (engines may replace it, for example with a seed).</summary>
        public Random Random { get; set; } = new Random();

        /// <summary>The engine object a reference names for an Event and run Args, or null when there is none.</summary>
        public object? ResolveObject(EventInstance ev, RunArgs args, Reference? reference)
        {
            if (reference != null && reference.Path.StartsWith("@")) return ObjectOf(Value.FromReference(reference));
            if (ObjectResolver != null) return ObjectResolver(ev, args, reference);
            string path = reference?.Path ?? "self";
            return path == "self" ? ev.Owner : path == "target" ? args.Target : null;
        }

        /// <summary>A short name for an engine object, for logs and messages. Engine adapters may set it.</summary>
        public Func<object, string>? ObjectNamer { get; set; }

        public string NameOf(object? obj) => obj == null ? "nothing" : ObjectNamer?.Invoke(obj) ?? obj.ToString() ?? "?";

        // ---- module services

        readonly Dictionary<Type, object> services = new Dictionary<Type, object>();

        /// <summary>
        /// The Host's instance of a module service (an inventory, a quest journal…), created on first use.
        /// Each Host has its own, so state never leaks between Hosts.
        /// </summary>
        public T Service<T>(Func<Host, T> create) where T : class
        {
            if (services.TryGetValue(typeof(T), out var existing)) return (T)existing;
            var service = create(this) ?? throw new InvalidOperationException("The service factory returned null");
            services[typeof(T)] = service;
            return service;
        }

        public bool TryGetService<T>(out T service) where T : class
        {
            if (services.TryGetValue(typeof(T), out var existing)) { service = (T)existing; return true; }
            service = null!;
            return false;
        }

        // ---- firing Triggers from modules

        readonly Stack<List<EventInstance>> fireBuffers = new Stack<List<EventInstance>>();

        /// <summary>
        /// Fires a Trigger type on every loaded Event. <paramref name="match"/> chooses which Triggers
        /// fire (it receives the Event and the Trigger node, to read its literal parameters);
        /// <paramref name="args"/> builds the run's Args for each Event. Returns how many Triggers fired.
        /// </summary>
        public int FireAll(string triggerType, Func<EventInstance, CompiledNode, bool>? match, Func<EventInstance, RunArgs> args)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            // A fired run can fire again before this loop ends, so each call has its own buffer.
            var buffer = fireBuffers.Count > 0 ? fireBuffers.Pop() : new List<EventInstance>();
            buffer.AddRange(events);
            int fired = 0;
            try
            {
                foreach (var ev in buffer)
                {
                    if (!ev.IsEnabled || ev.IsDestroyed || !ev.Listens(triggerType)) continue;
                    var e = ev;
                    fired += ev.Fire(triggerType, args(ev), match == null ? null : t => match(e, t));
                }
            }
            finally
            {
                buffer.Clear();
                fireBuffers.Push(buffer);
            }
            return fired;
        }

        internal long NextRunSeq() => ++runSeq;

        public IReadOnlyList<Problem> Validate(EventDocument document) => Validator.Validate(document, Catalog);

        /// <summary>
        /// Validates, compiles and adds an Event. If the document is enabled, the Event is enabled now,
        /// which fires its on-start Triggers. Throws <see cref="ValidationException"/> if invalid.
        /// </summary>
        public EventInstance Load(EventDocument document, object? owner = null) => Load(document, owner, null);

        /// <summary>Loads an Event whose local variables are keyed by <paramref name="localScope"/> instead of its owner.</summary>
        public EventInstance Load(EventDocument document, object? owner, object? localScope)
        {
            var compiled = Validator.Compile(document, Catalog);
            var ev = new EventInstance(this, compiled, owner, localScope) { LoadSeq = ++loadSeq };
            events.Add(ev);
            if (document.Enabled) ev.Enable();
            return ev;
        }

        public EventInstance Load(string json, object? owner = null) => Load(EventDocument.Parse(json), owner);

        /// <summary>Destroys an Event: cancels its runs with reason <c>destroyed</c> and removes it.</summary>
        public void Unload(EventInstance ev)
        {
            ev.Destroy();
            events.Remove(ev);
        }

        /// <summary>Delivers a command to every loaded Event, in load order.</summary>
        public void SendCommand(string command, object? target = null, IReadOnlyDictionary<string, Value>? parameters = null)
        {
            foreach (var ev in events.ToArray()) ev.SendCommand(command, target, parameters);
        }

        /// <summary>
        /// Advances the clocks, resumes the runs suspended before this tick in start order, fires
        /// on-change Triggers for variables changed since the last tick, fires on-tick Triggers, then
        /// raises <see cref="Ticked"/> for modules (execution §2).
        /// </summary>
        public void Tick(double deltaTime, double? realDeltaTime = null)
        {
            if (deltaTime < 0 || double.IsNaN(deltaTime)) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            Time += deltaTime;
            RealTime += realDeltaTime ?? deltaTime;
            Frame++;

            resumeBuffer.Clear();
            foreach (var ev in events) ev.CollectSuspended(resumeBuffer, Frame);
            resumeBuffer.Sort(BySeq);
            foreach (var run in resumeBuffer) if (run.IsActive) run.Drive(resume: true);
            resumeBuffer.Clear();

            DispatchChanges();

            eventBuffer.Clear();
            eventBuffer.AddRange(events);
            foreach (var ev in eventBuffer) ev.Fire(CoreIds.OnTick, RunArgs.Empty);
            eventBuffer.Clear();

            Ticked?.Invoke(deltaTime);
        }
    }
}
