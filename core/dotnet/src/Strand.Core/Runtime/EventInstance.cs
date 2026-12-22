using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Documents;
using Strand.Values;

namespace Strand.Runtime
{
    /// <summary>A loaded Event: its lifecycle (execution §3) and run requests with reentry (§4).</summary>
    public sealed class EventInstance
    {
        readonly List<Run> runs = new List<Run>();
        readonly Queue<RunArgs> queue = new Queue<RunArgs>();
        readonly int limit;
        int runNumber;
        bool started;

        internal EventInstance(Host host, CompiledEvent compiled, object? owner, object? localScope = null)
        {
            Host = host;
            Compiled = compiled;
            Owner = owner;
            LocalScope = localScope ?? owner;
            Policy = compiled.Document.Reentry.Policy;
            limit = compiled.Document.Reentry.EffectiveLimit;
        }

        public Host Host { get; }
        public CompiledEvent Compiled { get; }
        public EventDocument Document => Compiled.Document;
        /// <summary>The object that owns the Event: the Source of its runs and the owner of local variables.</summary>
        public object? Owner { get; }
        /// <summary>
        /// The key of the Event's local variables: by default its owner. Engines can share local
        /// variables between Events, for example every Event on the same game object.
        /// </summary>
        public object? LocalScope { get; }
        public ReentryPolicy Policy { get; }
        public bool IsEnabled { get; private set; }
        public bool IsDestroyed { get; private set; }
        /// <summary>Load order in its Host; on-change Triggers only see changes made after the Event was loaded.</summary>
        internal long LoadSeq { get; set; }
        public IReadOnlyList<Run> ActiveRuns => runs;

        /// <summary>Trace this Event even when <see cref="Host.TraceAllEvents"/> is off.</summary>
        public bool Traced { get; set; }

        internal bool Tracing => Host.Tracer != null && (Host.TraceAllEvents || Traced);
        public int QueuedRequests => queue.Count;

        public void Enable()
        {
            if (IsEnabled || IsDestroyed) return;
            IsEnabled = true;
            if (!started)
            {
                started = true;
                Fire(CoreIds.OnStart, RunArgs.Empty);
            }
        }

        public void Disable() => Shutdown(CancelReasons.Disabled);

        /// <summary>Cancels every run and discards queued requests. The Event stays enabled.</summary>
        public void Stop()
        {
            queue.Clear();
            CancelAll(CancelReasons.Stopped);
        }

        internal void Destroy()
        {
            Shutdown(CancelReasons.Destroyed);
            IsDestroyed = true;
        }

        void Shutdown(string reason)
        {
            if (!IsEnabled) return;
            IsEnabled = false;
            queue.Clear();
            CancelAll(reason);
        }

        void CancelAll(string reason)
        {
            if (runs.Count == 0) return;
            foreach (var run in runs.ToArray()) run.Cancel(reason);
        }

        /// <summary>
        /// Fires every enabled Trigger of the given type (that <paramref name="match"/> accepts), in
        /// document order. Each one requests a run. Returns the number of Triggers that fired.
        /// </summary>
        public int Fire(string triggerType, RunArgs args, Func<CompiledNode, bool>? match = null)
        {
            if (!IsEnabled) return 0;
            int fired = 0;
            foreach (var trigger in Compiled.TriggerArray)
            {
                if (!trigger.Enabled || trigger.Descriptor.Id != triggerType) continue;
                if (match != null && !match(trigger)) continue;
                fired++;
                Request(args.Source == null && Owner != null ? new RunArgs(Owner, args.Target, args.Params) : args);
            }
            return fired;
        }

        /// <summary>Delivers a command to this Event's <c>core.event.on-command@1</c> Triggers.</summary>
        /// <summary>True when the Event has an enabled Trigger of this type.</summary>
        public bool Listens(string triggerType)
        {
            foreach (var trigger in Compiled.TriggerArray)
                if (trigger.Enabled && trigger.Descriptor.Id == triggerType) return true;
            return false;
        }

        public int SendCommand(string command, object? target = null, IReadOnlyDictionary<string, Value>? parameters = null) =>
            Fire(CoreIds.OnCommand, new RunArgs(Owner, target, parameters), t => CommandOf(t) == command);

        static string? CommandOf(CompiledNode trigger) =>
            trigger.TryGetLiteral("command", out var v) && v.Kind == ValueKind.Text ? v.AsText : null;

        void Request(RunArgs args)
        {
            if (!IsEnabled) return;
            switch (Policy)
            {
                case ReentryPolicy.Ignore:
                    if (runs.Count > 0) { Trace(TraceKind.RequestDropped); return; }
                    break;
                case ReentryPolicy.Restart:
                    CancelAll(CancelReasons.Restart);
                    break;
                case ReentryPolicy.Queue:
                    if (runs.Count > 0)
                    {
                        if (queue.Count < limit) { queue.Enqueue(args); Trace(TraceKind.RequestQueued); }
                        else Trace(TraceKind.RequestDropped);
                        return;
                    }
                    break;
                case ReentryPolicy.Parallel:
                    if (runs.Count >= limit) { Trace(TraceKind.RequestDropped); return; }
                    break;
            }
            Start(args);
        }

        void Start(RunArgs args)
        {
            var run = new Run(this, ++runNumber, args, Host.NextRunSeq());
            runs.Add(run);
            if (Tracing) Host.Emit(new TraceEvent(TraceKind.RunStart, this) { Run = run.Id });
            run.Drive(resume: false);
        }

        /// <summary>
        /// Starts a branch of <paramref name="parent"/>: nodes <paramref name="start"/> to <paramref name="end"/>
        /// (excluded) of a nested list, run on their own beside it (execution §5.1). It counts as one of this
        /// Event's runs, takes the parent's Args, and is canceled when the parent ends.
        /// </summary>
        internal Run StartBranch(Run parent, CompiledNode[] list, int start, int end, string listPath)
        {
            var run = new Run(this, ++runNumber, parent, list, start, end, listPath, Host.NextRunSeq());
            runs.Add(run);
            if (Tracing) Host.Emit(new TraceEvent(TraceKind.RunStart, this) { Run = run.Id });
            run.Drive(resume: false);
            return run;
        }

        internal void OnRunEnded(Run run)
        {
            runs.Remove(run);
            if (Policy == ReentryPolicy.Queue && IsEnabled && queue.Count > 0 && runs.Count == 0)
                Start(queue.Dequeue());
        }

        internal void CollectSuspended(List<Run> into, long frame)
        {
            foreach (var run in runs) if (run.SuspendedFrame < frame) into.Add(run);
        }

        void Trace(TraceKind kind)
        {
            if (!Tracing) return;
            var e = new TraceEvent(kind, this);
            if (kind == TraceKind.RequestDropped) e.Reason = "busy";
            Host.Emit(e);
        }
    }

    /// <summary>Ids of the core Triggers the runtime fires itself.</summary>
    public static class CoreIds
    {
        public const string OnStart = "core.lifecycle.on-start@1";
        public const string OnTick = "core.lifecycle.on-tick@1";
        public const string OnCommand = "core.event.on-command@1";
        public const string OnChange = "core.variables.on-change@1";
    }
}
