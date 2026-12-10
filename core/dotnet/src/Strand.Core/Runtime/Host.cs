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

        /// <summary>Receives messages from log nodes: the run, the text and the level (info, warning, error).</summary>
        public Action<Run, string, string>? LogHandler { get; set; }

        /// <summary>Raised when a node implementation throws an unexpected exception.</summary>
        public event Action<Run, Exception>? NodeException;

        internal bool Tracing => Tracer != null;

        internal void Emit(TraceEvent e)
        {
            var tracer = Tracer;
            if (tracer == null) return;
            e.Time = Time;
            e.Frame = Frame;
            tracer(e);
        }

        internal void ReportException(Run run, Exception e) => NodeException?.Invoke(run, e);

        internal long NextRunSeq() => ++runSeq;

        public IReadOnlyList<Problem> Validate(EventDocument document) => Validator.Validate(document, Catalog);

        /// <summary>
        /// Validates, compiles and adds an Event. If the document is enabled, the Event is enabled now,
        /// which fires its on-start Triggers. Throws <see cref="ValidationException"/> if invalid.
        /// </summary>
        public EventInstance Load(EventDocument document, object? owner = null)
        {
            var compiled = Validator.Compile(document, Catalog);
            var ev = new EventInstance(this, compiled, owner);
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
        /// Advances the clocks, resumes the runs suspended before this tick in start order, then fires
        /// on-tick Triggers (execution §2).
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

            eventBuffer.Clear();
            eventBuffer.AddRange(events);
            foreach (var ev in eventBuffer) ev.Fire(CoreIds.OnTick, RunArgs.Empty);
            eventBuffer.Clear();
        }
    }
}
