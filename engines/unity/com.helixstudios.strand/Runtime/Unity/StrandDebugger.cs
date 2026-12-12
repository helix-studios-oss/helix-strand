#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Json;
using Strand.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strand.Unity
{
    /// <summary>What a trace entry records.</summary>
    public enum StrandTraceKind { RunStart, RunEnd, Dropped, Queued, Enter, Exit, Skip, Cancel, Log, Check, Held }

    /// <summary>One entry of the Strand trace: a run starting or ending, a node entered or finished, a log…</summary>
    public sealed class StrandTraceEntry
    {
        internal StrandTraceEntry(StrandTraceKind kind, StrandEventRecord ev) { Kind = kind; Event = ev; }

        /// <summary>Position in the whole recording, from 1.</summary>
        public long Index { get; internal set; }
        public StrandTraceKind Kind { get; }
        public StrandEventRecord Event { get; }
        public double Time { get; internal set; }
        public long Frame { get; internal set; }
        public int Run { get; internal set; }
        /// <summary>The node's document path, such as instructions/2/then/0.</summary>
        public string? Path { get; internal set; }
        /// <summary>The node id, for enter and check.</summary>
        public string? Type { get; internal set; }
        /// <summary>exit: the node's result. check: the Condition's result.</summary>
        public bool? Ok { get; internal set; }
        public string? Jump { get; internal set; }
        /// <summary>run-end: completed, stopped, canceled or error.</summary>
        public string? Status { get; internal set; }
        public string? Reason { get; internal set; }
        /// <summary>log: the message. run-end with an error: what went wrong.</summary>
        public string? Text { get; internal set; }
        public string? Level { get; internal set; }
        /// <summary>run-start: the name of the run's Target, if any.</summary>
        public string? Target { get; internal set; }
    }

    /// <summary>A loaded Event as the debugger knows it, kept after the Event is unloaded.</summary>
    public sealed class StrandEventRecord
    {
        readonly Dictionary<string, StrandNodeMark> marks = new Dictionary<string, StrandNodeMark>();

        internal StrandEventRecord(int key, EventInstance instance)
        {
            Key = key;
            Instance = instance;
            Component = instance.Owner as StrandEvent;
            ObjectName = Component != null ? Component.name : instance.Owner?.ToString() ?? "(none)";
            EventName = string.IsNullOrEmpty(instance.Document.Name) ? "Event" : instance.Document.Name!;
            EventId = instance.Document.Id;
            DocumentJson = Component != null ? Component.Document : null;
        }

        /// <summary>A number for this Event, unique in the recording.</summary>
        public int Key { get; }
        public EventInstance Instance { get; }
        /// <summary>The component; null once it is destroyed.</summary>
        public StrandEvent? Component { get; }
        public string ObjectName { get; }
        public string EventName { get; }
        public string EventId { get; }
        /// <summary>The document when the Event was loaded.</summary>
        public string? DocumentJson { get; }
        public string Title => ObjectName + " › " + EventName;

        public int Started { get; internal set; }
        public int Completed { get; internal set; }
        public int Stopped { get; internal set; }
        public int Canceled { get; internal set; }
        public int Errors { get; internal set; }
        public int Dropped { get; internal set; }
        /// <summary>The number of the last run that started.</summary>
        public int LastRun { get; internal set; }
        /// <summary>The last error: where (a path) and what.</summary>
        public string? LastErrorAt { get; internal set; }
        public string? LastError { get; internal set; }

        /// <summary>The last result of each node, by path: what the Inspector shows on its cards.</summary>
        public IReadOnlyDictionary<string, StrandNodeMark> Marks => marks;

        internal void Mark(string path, StrandMarkKind kind, int run, double time) => marks[path] = new StrandNodeMark(kind, run, time);
    }

    public enum StrandMarkKind { Ok, False, Skipped, Canceled, Error, CheckTrue, CheckFalse }

    /// <summary>The last thing that happened to a node.</summary>
    public readonly struct StrandNodeMark
    {
        public StrandNodeMark(StrandMarkKind kind, int run, double time) { Kind = kind; Run = run; Time = time; }
        public StrandMarkKind Kind { get; }
        public int Run { get; }
        public double Time { get; }
    }

    /// <summary>A run held before an Instruction by a breakpoint or a step.</summary>
    public readonly struct StrandHeldRun
    {
        public StrandHeldRun(Run run, StrandEventRecord ev, string path) { Run = run; Event = ev; Path = path; }
        public Run Run { get; }
        public StrandEventRecord Event { get; }
        public string Path { get; }
    }

    /// <summary>
    /// The Strand debugger's runtime side, used by the Debugger window and the Inspector: records
    /// traces, keeps the last result of every node, holds runs at breakpoints and steps through
    /// them. Works in the Editor only. Recording everything costs time and memory; with
    /// <see cref="RecordAll"/> off only watched Events are traced.
    /// </summary>
    public static class StrandDebugger
    {
        /// <summary>The most entries kept; older ones are dropped.</summary>
        public const int Capacity = 20000;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly StrandTraceEntry?[] ring = new StrandTraceEntry?[Capacity];
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<EventInstance, StrandEventRecord> records = new Dictionary<EventInstance, StrandEventRecord>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandEventRecord> recordList = new List<StrandEventRecord>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandHeldRun> held = new List<StrandHeldRun>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<string> liveBreakpoints = new HashSet<string>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<EventInstance, int> watchers = new Dictionary<EventInstance, int>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Host? host;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Run? stepping;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static long total;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static int version;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static bool recordAll;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Action<StrandHeldRun>? paused;

        /// <summary>Trace every Event (the Debugger window turns it on), not only watched ones.</summary>
        public static bool RecordAll
        {
            get => recordAll;
            set
            {
                recordAll = value;
                if (host != null) host.TraceAllEvents = value;
            }
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static bool pauseOnError;

        /// <summary>Pause the Editor when a run ends with an error.</summary>
        public static bool PauseOnError { get => pauseOnError; set => pauseOnError = value; }

        /// <summary>Changes on every new entry, record or hold, so windows know when to redraw.</summary>
        public static int Version => version;

        /// <summary>Entries recorded since Play mode started, including the dropped ones.</summary>
        public static long Total => total;

        /// <summary>Every Event loaded since Play mode started, in load order.</summary>
        public static IReadOnlyList<StrandEventRecord> Events => recordList;

        /// <summary>The runs held before an Instruction right now.</summary>
        public static IReadOnlyList<StrandHeldRun> Held => held;

        /// <summary>True while a step is under way: the stepped run will be held at its next Instruction.</summary>
        public static bool IsStepping => stepping != null;

        /// <summary>Raised when a run is held at a breakpoint or after a step.</summary>
        public static event Action<StrandHeldRun> Paused
        {
            add => paused += value;
            remove => paused -= value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            // A new Play session: forget the last one. RecordAll and PauseOnError belong to the Editor.
            Clear();
            records.Clear();
            recordList.Clear();
            watchers.Clear();
            liveBreakpoints.Clear();
            held.Clear();
            stepping = null;
            host = null;
            paused = null;
            version++;
        }

        /// <summary>Copies the kept entries, oldest first.</summary>
        public static void CopyEntries(List<StrandTraceEntry> into)
        {
            long kept = Math.Min(total, Capacity);
            for (long i = total - kept; i < total; i++)
                if (ring[i % Capacity] is StrandTraceEntry e) into.Add(e);
        }

        /// <summary>Forgets the recorded entries (not the Events or their marks).</summary>
        public static void Clear()
        {
            Array.Clear(ring, 0, ring.Length);
            total = 0;
            version++;
        }

        /// <summary>What the debugger knows about a loaded Event, or null.</summary>
        public static StrandEventRecord? RecordOf(EventInstance? instance) =>
            instance != null && records.TryGetValue(instance, out var r) ? r : null;

        /// <summary>
        /// Traces this Event even when <see cref="RecordAll"/> is off, for an Inspector that shows it.
        /// Call again with false when done.
        /// </summary>
        public static void Watch(EventInstance instance, bool on)
        {
            watchers.TryGetValue(instance, out int count);
            count = Math.Max(0, count + (on ? 1 : -1));
            if (count == 0) watchers.Remove(instance); else watchers[instance] = count;
            instance.Traced = count > 0;
        }

        // ------------------------------------------------------------------ breakpoints and stepping

        /// <summary>
        /// Turns a breakpoint on or off for the running Event only (the document's own
        /// <c>breakpoint</c> flags are read when it loads).
        /// </summary>
        public static void SetLiveBreakpoint(EventInstance instance, string path, bool on)
        {
            string key = LiveKey(instance, path);
            if (on) liveBreakpoints.Add(key); else liveBreakpoints.Remove(key);
            version++;
        }

        /// <summary>True if the node at this path has a breakpoint in the running Event.</summary>
        public static bool HasBreakpoint(EventInstance instance, string path, CompiledNode? node = null)
        {
            if (liveBreakpoints.Contains(LiveKey(instance, path))) return true;
            if (liveBreakpoints.Contains(LiveKey(instance, path) + "|off")) return false;
            return node != null && node.Data.Breakpoint;
        }

        /// <summary>True if a document breakpoint at this path was removed for this Play session.</summary>
        public static bool IsMuted(EventInstance instance, string path) => liveBreakpoints.Contains(LiveKey(instance, path) + "|off");

        /// <summary>Removes a breakpoint that the document itself sets, for this Play session.</summary>
        public static void MuteDocumentBreakpoint(EventInstance instance, string path, bool muted)
        {
            string key = LiveKey(instance, path) + "|off";
            if (muted) liveBreakpoints.Add(key); else liveBreakpoints.Remove(key);
            version++;
        }

        static string LiveKey(EventInstance instance, string path) =>
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(instance).ToString(CultureInfo.InvariantCulture) + "|" + path;

        /// <summary>Lets every held run go on and unpauses.</summary>
        public static void Continue()
        {
            stepping = null;
            ResumeAll();
        }

        /// <summary>Lets the first held run go on to its next Instruction, where it is held again.</summary>
        public static void Step()
        {
            if (held.Count == 0) return;
            var first = held[0];
            stepping = first.Run;
            held.RemoveAt(0);
            first.Run.Resume();
            version++;
        }

        /// <summary>Cancels the held runs (reason "stopped").</summary>
        public static void StopHeld()
        {
            stepping = null;
            var runs = held.ConvertAll(h => h.Run);
            held.Clear();
            foreach (var run in runs) run.Cancel(CancelReasons.Stopped);
            version++;
        }

        static void ResumeAll()
        {
            var runs = held.ConvertAll(h => h.Run);
            held.Clear();
            foreach (var run in runs) run.Resume();
            version++;
        }

        // ------------------------------------------------------------------ recording

        internal static void Attach(Host target)
        {
            host = target;
            target.Tracer = OnTrace;
            target.TraceAllEvents = recordAll;
            target.TraceConditions = true;
            target.BreakHandler = OnBreak;
            target.RunFailed += OnRunFailed;
        }

        static StrandEventRecord Record(EventInstance instance)
        {
            if (records.TryGetValue(instance, out var r)) return r;
            r = new StrandEventRecord(recordList.Count + 1, instance);
            records[instance] = r;
            recordList.Add(r);
            return r;
        }

        /// <summary>Called by the runner when an Event loads, so it is listed even before it runs.</summary>
        internal static void OnLoaded(EventInstance instance)
        {
            if (host == null) return;
            Record(instance);
            version++;
        }

        static void Add(StrandTraceEntry entry)
        {
            entry.Index = ++total;
            ring[(total - 1) % Capacity] = entry;
            version++;
        }

        static void OnTrace(TraceEvent e)
        {
            var record = Record(e.Event);
            var entry = new StrandTraceEntry(Map(e.Kind), record)
            {
                Time = e.Time, Frame = e.Frame, Run = e.Run ?? 0, Path = e.Path, Type = e.Type, Ok = e.Ok,
                Jump = e.Jump, Status = e.Status, Reason = e.Reason, Text = e.Text, Level = e.Level,
            };
            int run = e.Run ?? 0;
            switch (e.Kind)
            {
                case TraceKind.RunStart:
                    record.Started++;
                    record.LastRun = run;
                    var started = Find(e.Event, run);
                    if (started?.Args.Target is Object target && target != null) entry.Target = target.name;
                    break;
                case TraceKind.RunEnd:
                    switch (e.Status)
                    {
                        case "completed": record.Completed++; break;
                        case "stopped": record.Stopped++; break;
                        case "canceled": record.Canceled++; break;
                        default:
                            record.Errors++;
                            var failed = Find(e.Event, run);
                            if (failed != null)
                            {
                                record.LastErrorAt = failed.ErrorAt;
                                record.LastError = Describe(failed);
                                entry.Path = failed.ErrorAt;
                                entry.Text = record.LastError;
                                if (failed.ErrorAt != null) record.Mark(failed.ErrorAt, StrandMarkKind.Error, run, e.Time);
                            }
                            break;
                    }
                    break;
                case TraceKind.RequestDropped: record.Dropped++; break;
                case TraceKind.Exit: if (e.Path != null) record.Mark(e.Path, e.Ok == false ? StrandMarkKind.False : StrandMarkKind.Ok, run, e.Time); break;
                case TraceKind.Skip: if (e.Path != null) record.Mark(e.Path, StrandMarkKind.Skipped, run, e.Time); break;
                case TraceKind.Cancel: if (e.Path != null) record.Mark(e.Path, StrandMarkKind.Canceled, run, e.Time); break;
                case TraceKind.Check: if (e.Path != null) record.Mark(e.Path, e.Ok == true ? StrandMarkKind.CheckTrue : StrandMarkKind.CheckFalse, run, e.Time); break;
            }
            Add(entry);
        }

        static Run? Find(EventInstance ev, int id)
        {
            foreach (var r in ev.ActiveRuns) if (r.Id == id) return r;
            return null;
        }

        static bool OnBreak(Run run, string path, CompiledNode node)
        {
            bool stop = ReferenceEquals(run, stepping) || HasBreakpoint(run.Event, path, node);
            if (!stop) return false;
            stepping = null;
            var record = Record(run.Event);
            var hold = new StrandHeldRun(run, record, path);
            held.Add(hold);
            Add(new StrandTraceEntry(StrandTraceKind.Held, record) { Time = run.Host.Time, Frame = run.Host.Frame, Run = run.Id, Path = path, Type = node.Descriptor.Id });
            Debug.Break(); // pauses the Editor at the end of this frame
            try { paused?.Invoke(hold); }
            catch (Exception e) { Debug.LogException(e); }
            return true;
        }

        static void OnRunFailed(Run run)
        {
            if (PauseOnError) Debug.Break();
        }

        /// <summary>A run's error in words: "Undefined variable: global.keys".</summary>
        public static string Describe(Run run)
        {
            string code = run.Reason ?? "error";
            string words = code switch
            {
                ErrorCodes.UndefinedVariable => "Undefined variable",
                ErrorCodes.BudgetExceeded => "Too many steps without waiting (a loop with no Wait?)",
                ErrorCodes.Exception => "A node threw an exception (see the Console)",
                _ => char.ToUpperInvariant(code[0]) + code.Substring(1).Replace('-', ' '),
            };
            return string.IsNullOrEmpty(run.ErrorMessage) || run.ErrorMessage == code ? words : words + ": " + run.ErrorMessage;
        }

        static StrandTraceKind Map(TraceKind kind) => kind switch
        {
            TraceKind.RunStart => StrandTraceKind.RunStart,
            TraceKind.RunEnd => StrandTraceKind.RunEnd,
            TraceKind.RequestDropped => StrandTraceKind.Dropped,
            TraceKind.RequestQueued => StrandTraceKind.Queued,
            TraceKind.Enter => StrandTraceKind.Enter,
            TraceKind.Exit => StrandTraceKind.Exit,
            TraceKind.Skip => StrandTraceKind.Skip,
            TraceKind.Cancel => StrandTraceKind.Cancel,
            TraceKind.Check => StrandTraceKind.Check,
            _ => StrandTraceKind.Log,
        };

        public static string NameOf(StrandTraceKind kind) => kind switch
        {
            StrandTraceKind.RunStart => "run-start",
            StrandTraceKind.RunEnd => "run-end",
            StrandTraceKind.Dropped => "request-dropped",
            StrandTraceKind.Queued => "request-queued",
            StrandTraceKind.Enter => "enter",
            StrandTraceKind.Exit => "exit",
            StrandTraceKind.Skip => "skip",
            StrandTraceKind.Cancel => "cancel",
            StrandTraceKind.Check => "check",
            StrandTraceKind.Held => "held",
            _ => "log",
        };

        // ------------------------------------------------------------------ saving

        /// <summary>
        /// The recording as a strand.trace/0 document: the Events (with their documents) and the
        /// entries. Agents read it with the MCP server's trace_read tool.
        /// </summary>
        public static string ToJson(string engine = "unity")
        {
            var entries = new List<StrandTraceEntry>();
            CopyEntries(entries);
            var events = new List<JsonValue>();
            foreach (var r in recordList)
            {
                var props = new List<KeyValuePair<string, JsonValue>>
                {
                    P("key", JsonValue.FromNumber(r.Key)),
                    P("object", JsonValue.FromString(r.ObjectName)),
                    P("name", JsonValue.FromString(r.EventName)),
                    P("id", JsonValue.FromString(r.EventId)),
                    P("runs", JsonValue.FromObject(new List<KeyValuePair<string, JsonValue>>
                    {
                        P("started", JsonValue.FromNumber(r.Started)), P("completed", JsonValue.FromNumber(r.Completed)),
                        P("stopped", JsonValue.FromNumber(r.Stopped)), P("canceled", JsonValue.FromNumber(r.Canceled)),
                        P("errors", JsonValue.FromNumber(r.Errors)), P("dropped", JsonValue.FromNumber(r.Dropped)),
                    })),
                };
                if (r.LastError != null) props.Add(P("lastError", JsonValue.FromString((r.LastErrorAt != null ? r.LastErrorAt + ": " : "") + r.LastError)));
                if (r.DocumentJson != null)
                {
                    try { props.Add(P("document", JsonValue.Parse(r.DocumentJson))); }
                    catch (JsonParseException) { }
                }
                events.Add(JsonValue.FromObject(props));
            }
            var list = new List<JsonValue>(entries.Count);
            foreach (var e in entries) list.Add(EntryJson(e));
            return JsonValue.FromObject(new List<KeyValuePair<string, JsonValue>>
            {
                P("format", JsonValue.FromString("strand.trace/0")),
                P("engine", JsonValue.FromString(engine)),
                P("saved", JsonValue.FromString(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture))),
                P("dropped", JsonValue.FromNumber(Math.Max(0, total - Capacity))),
                P("events", JsonValue.FromArray(events)),
                P("entries", JsonValue.FromArray(list)),
            }).ToString();
        }

        static JsonValue EntryJson(StrandTraceEntry e)
        {
            var props = new List<KeyValuePair<string, JsonValue>>
            {
                P("e", JsonValue.FromNumber(e.Event.Key)),
                P("ev", JsonValue.FromString(NameOf(e.Kind))),
                P("t", JsonValue.FromNumber(Math.Round(e.Time, 4))),
                P("f", JsonValue.FromNumber(e.Frame)),
            };
            if (e.Run != 0) props.Add(P("run", JsonValue.FromNumber(e.Run)));
            Add(props, "path", e.Path);
            Add(props, "type", e.Type);
            if (e.Ok is bool ok) props.Add(P("ok", JsonValue.FromBool(ok)));
            Add(props, "jump", e.Jump);
            Add(props, "status", e.Status);
            Add(props, "reason", e.Reason);
            Add(props, "text", e.Text);
            Add(props, "level", e.Level);
            Add(props, "target", e.Target);
            return JsonValue.FromObject(props);
        }

        static void Add(List<KeyValuePair<string, JsonValue>> props, string name, string? value)
        {
            if (value != null) props.Add(P(name, JsonValue.FromString(value)));
        }

        static KeyValuePair<string, JsonValue> P(string name, JsonValue value) => new KeyValuePair<string, JsonValue>(name, value);
    }
}
