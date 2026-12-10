using System.Text.Json;
using System.Text.Json.Nodes;
using Strand.Catalog;
using Strand.Documents;
using StrandJson = Strand.Json.JsonValue;

namespace Strand.Mcp;

/// <summary>Reading Event documents that agents pass as JSON objects or as JSON text.</summary>
public static class Documents
{
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The JSON text of a document given as an object, or as a string that holds JSON.</summary>
    public static string Text(JsonNode node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) ? s : node.ToJsonString();

    public static string Text(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString() ?? "" : element.GetRawText();

    public static JsonObject Object(JsonElement element)
    {
        try { return JsonNode.Parse(Text(element)) as JsonObject ?? throw new ToolError("The document must be a JSON object."); }
        catch (JsonException e) { throw new ToolError("The document is not valid JSON: " + e.Message); }
    }

    public static string Format(JsonNode node) => node.ToJsonString(Pretty);

    /// <summary>Removes null properties, so results only show what is set.</summary>
    public static JsonNode Clean(JsonNode node)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) o.Remove(key);
                foreach (var (_, v) in o) Clean(v!);
                break;
            case JsonArray a:
                foreach (var item in a) if (item != null) Clean(item);
                break;
        }
        return node;
    }

    /// <summary>Validates a document against an engine's catalog. Returns the problems, empty when valid.</summary>
    public static JsonArray Validate(JsonObject document, NodeCatalog catalog)
    {
        var problems = new JsonArray();
        EventDocument doc;
        try { doc = EventDocument.FromJson(StrandJson.Parse(document.ToJsonString())); }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            problems.Add(new JsonObject { ["path"] = "", ["code"] = ProblemCodes.InvalidFormat, ["message"] = e.Message });
            return problems;
        }
        foreach (var p in Validator.Validate(doc, catalog))
            problems.Add(new JsonObject { ["path"] = p.Path, ["code"] = p.Code, ["message"] = p.Message });
        return problems;
    }

    /// <summary>Lints that are not errors: deprecated nodes and Events that can never start.</summary>
    public static JsonArray Advice(JsonObject document, EngineCatalog catalog)
    {
        var advice = new JsonArray();
        void Walk(JsonNode? node, string path)
        {
            switch (node)
            {
                case JsonObject o:
                    string? type = o["type"]?.GetValue<string>() ?? o["signal"]?.GetValue<string>();
                    if (type != null && catalog.ById.TryGetValue(type, out var d))
                    {
                        if (d["deprecated"]?.GetValue<string>() is string note) advice.Add($"{path}: {type} is deprecated. {note}");
                        if (o["type"] != null && d["kind"]?.GetValue<string>() == "signal")
                            advice.Add($"{path}: {type} is a Signal. Write it as {{\"signal\": \"{type}\", \"params\": {{…}}}}, not with \"type\".");
                    }
                    foreach (var (k, v) in o) Walk(v, path.Length == 0 ? k : path + "/" + k);
                    break;
                case JsonArray a:
                    for (int i = 0; i < a.Count; i++) Walk(a[i], path + "/" + i);
                    break;
            }
        }
        Walk(document, "");
        if (document["triggers"] is not JsonArray t || t.Count == 0)
            advice.Add("The Event has no Triggers, so it only runs when another node starts it.");
        if (document["instructions"] is not JsonArray ins || ins.Count == 0)
            advice.Add("The Event has no Instructions, so it does nothing.");
        return advice;
    }
}
