using System.Collections.Generic;
using Strand.Json;
using Strand.Runtime;

namespace Strand.Diagnostics
{
    /// <summary>
    /// Kinds of trace events. <see cref="Check"/> is only emitted when <see cref="Host.TraceConditions"/>
    /// is on; conformance traces never contain it.
    /// </summary>
    public enum TraceKind { RunStart, RunEnd, RequestDropped, RequestQueued, Enter, Exit, Skip, Cancel, Log, Check }

    /// <summary>
    /// One trace event (execution §11). Hosts only create these while a tracer is attached, so
    /// tracing costs nothing when it is off.
    /// </summary>
    public sealed class TraceEvent
    {
        internal TraceEvent(TraceKind kind, EventInstance source) { Kind = kind; Event = source; }

        public TraceKind Kind { get; }
        public EventInstance Event { get; }
        public double Time { get; internal set; }
        public long Frame { get; internal set; }
        public int? Run { get; internal set; }
        public string? Path { get; internal set; }
        public string? Type { get; internal set; }
        public bool? Ok { get; internal set; }
        public string? Jump { get; internal set; }
        public string? Status { get; internal set; }
        public string? Reason { get; internal set; }
        public string? Text { get; internal set; }
        public string? Level { get; internal set; }

        public string Name => NameOf(Kind);

        public static string NameOf(TraceKind kind) => kind switch
        {
            TraceKind.RunStart => "run-start",
            TraceKind.RunEnd => "run-end",
            TraceKind.RequestDropped => "request-dropped",
            TraceKind.RequestQueued => "request-queued",
            TraceKind.Enter => "enter",
            TraceKind.Exit => "exit",
            TraceKind.Skip => "skip",
            TraceKind.Cancel => "cancel",
            TraceKind.Check => "check",
            _ => "log",
        };

        /// <summary>Reads a field by its trace name (<c>ev</c>, <c>t</c>, <c>f</c>, <c>run</c>, <c>path</c>…).</summary>
        public bool TryGetField(string name, out JsonValue value)
        {
            JsonValue? v = name switch
            {
                "ev" => JsonValue.FromString(Name),
                "t" => JsonValue.FromNumber(Time),
                "f" => JsonValue.FromNumber(Frame),
                "run" => Run is int r ? JsonValue.FromNumber(r) : null,
                "path" => Str(Path),
                "type" => Str(Type),
                "ok" => Ok is bool b ? JsonValue.FromBool(b) : null,
                "jump" => Str(Jump),
                "status" => Str(Status),
                "reason" => Str(Reason),
                "text" => Str(Text),
                "level" => Str(Level),
                _ => null,
            };
            value = v ?? JsonValue.Null;
            return v != null;
        }

        static readonly string[] FieldNames = { "ev", "run", "path", "type", "ok", "jump", "status", "reason", "text", "level", "t", "f" };

        public JsonValue ToJson()
        {
            var props = new List<KeyValuePair<string, JsonValue>>();
            foreach (var field in FieldNames)
                if (TryGetField(field, out var v)) props.Add(new KeyValuePair<string, JsonValue>(field, v));
            return JsonValue.FromObject(props);
        }

        public override string ToString() => ToJson().ToString();

        static JsonValue? Str(string? s) => s == null ? null : JsonValue.FromString(s);
    }
}
