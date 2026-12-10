using System.Globalization;
using System.Text.Json.Nodes;

namespace Strand.Mcp;

/// <summary>
/// Reads strand.trace/0 files, which the Unity Debugger saves after every Play session
/// (Library/Strand/trace.json): the Events with their documents, and the entries (runs, step
/// results, Condition checks, logs, errors). Each entry is written as a line an agent can read.
/// </summary>
static class Traces
{
    public sealed record Filter(string Object, string Event, int Run, bool ErrorsOnly, bool EveryStep, int Limit);

    public static JsonObject Read(JsonObject trace, EngineCatalog catalog, Filter filter)
    {
        if (trace["format"]?.GetValue<string>() != "strand.trace/0") throw new ToolError("This is not a Strand trace (format strand.trace/0).");
        var events = new Dictionary<int, JsonObject>();
        var summary = new JsonArray();
        foreach (var e in (trace["events"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
        {
            int key = e["key"]?.GetValue<int>() ?? 0;
            events[key] = e;
            summary.Add(new JsonObject
            {
                ["event"] = Title(e),
                ["id"] = e["id"]?.GetValue<string>(),
                ["runs"] = e["runs"]?.DeepClone(),
                ["last_error"] = e["lastError"]?.GetValue<string>(),
            });
        }

        var lines = new List<JsonObject>();
        foreach (var entry in (trace["entries"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
        {
            int key = entry["e"]?.GetValue<int>() ?? 0;
            events.TryGetValue(key, out var ev);
            string kind = entry["ev"]?.GetValue<string>() ?? "";
            if (!filter.EveryStep && kind == "enter") continue;
            if (filter.Run > 0 && (entry["run"]?.GetValue<int>() ?? 0) != filter.Run) continue;
            if (filter.Object.Length > 0 && !Contains(ev?["object"], filter.Object)) continue;
            if (filter.Event.Length > 0 && !Contains(ev?["name"], filter.Event) && !Contains(ev?["id"], filter.Event)) continue;
            if (filter.ErrorsOnly && !IsProblem(entry)) continue;
            lines.Add(new JsonObject
            {
                ["t"] = entry["t"]?.DeepClone(),
                ["event"] = ev != null ? Title(ev) : "?",
                ["run"] = entry["run"]?.DeepClone(),
                ["what"] = Describe(entry, ev, catalog),
                ["path"] = entry["path"]?.GetValue<string>(),
            });
        }
        int limit = Math.Clamp(filter.Limit, 1, 2000);
        var shown = lines.Skip(Math.Max(0, lines.Count - limit)).Select(l => (JsonNode)l).ToArray();
        return new JsonObject
        {
            ["saved"] = trace["saved"]?.DeepClone(),
            ["engine"] = trace["engine"]?.DeepClone(),
            ["dropped_before_start"] = trace["dropped"]?.DeepClone(),
            ["events"] = summary,
            ["matching_entries"] = lines.Count,
            ["note"] = lines.Count > shown.Length ? $"Showing the last {shown.Length} of {lines.Count}. Narrow with object, event, run or errors_only, or raise limit." : null,
            ["entries"] = new JsonArray(shown),
        };
    }

    static bool Contains(JsonNode? value, string text) =>
        value?.GetValue<string>() is string s && s.Contains(text, StringComparison.OrdinalIgnoreCase);

    static bool IsProblem(JsonObject entry) =>
        entry["ev"]?.GetValue<string>() == "run-end" && entry["status"]?.GetValue<string>() == "error"
        || entry["ev"]?.GetValue<string>() == "log" && entry["level"]?.GetValue<string>() is "error" or "warning"
        || entry["ev"]?.GetValue<string>() == "request-dropped";

    static string Title(JsonObject ev) => $"{ev["object"]?.GetValue<string>()} › {ev["name"]?.GetValue<string>()}";

    static string Describe(JsonObject entry, JsonObject? ev, EngineCatalog catalog)
    {
        string? path = entry["path"]?.GetValue<string>();
        string Node() => path == null ? "" : Sentence(ev, path, catalog);
        string run = entry["run"]?.ToString() ?? "";
        bool? ok = entry["ok"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
        string? jump = entry["jump"]?.GetValue<string>();
        string? text = entry["text"]?.GetValue<string>();
        return (entry["ev"]?.GetValue<string>() ?? "") switch
        {
            "run-start" => $"Run {run} started" + (entry["target"]?.GetValue<string>() is string t ? $" (Target: {t})" : ""),
            "run-end" => entry["status"]?.GetValue<string>() switch
            {
                "completed" => $"Run {run} finished",
                "stopped" => $"Run {run} stopped by Stop",
                "canceled" => $"Run {run} canceled ({entry["reason"]?.GetValue<string>()})",
                _ => $"Run {run} FAILED" + (path != null ? " at " + Node() : "") + (text != null ? ": " + text : ""),
            },
            "request-dropped" => "Trigger ignored: the Event was already running (reentry)",
            "request-queued" => "Trigger queued until the current run ends",
            "enter" => "start " + Node(),
            "exit" => (ok == false ? "false: " : "done: ") + Node() + (jump != null && jump != "next" ? $" (then {jump})" : ""),
            "skip" => "skipped (disabled): " + Node(),
            "cancel" => "canceled: " + Node(),
            "check" => $"condition {Node()} was {(ok == true ? "true" : "false")}",
            "held" => "paused at a breakpoint before " + Node(),
            "log" => $"log ({entry["level"]?.GetValue<string>() ?? "info"}): {text}",
            var other => other,
        };
    }

    /// <summary>"3. If (keys) ≥ 1": the node at a path of the Event's document, as the Inspector reads it.</summary>
    static string Sentence(JsonObject? ev, string path, EngineCatalog catalog)
    {
        JsonNode? current = ev?["document"];
        var parts = path.Split('/');
        for (int i = 0; i < parts.Length && current != null; i++)
        {
            if (current is JsonArray list)
                current = int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0 && n < list.Count ? list[n] : null;
            else if (current is JsonObject obj)
                current = i == 0 ? obj[parts[i]] : obj["params"]?[parts[i]];
            else current = null;
        }
        string number = "";
        int slash = path.LastIndexOf('/');
        if (slash >= 0 && int.TryParse(path[(slash + 1)..], out int index) && !path.Contains("/conditions/") && !path.StartsWith("triggers", StringComparison.Ordinal))
            number = (index + 1).ToString(CultureInfo.InvariantCulture) + ". ";
        return current is JsonObject node ? number + Preview.Sentence(node, catalog) : $"{number}({path})";
    }
}
