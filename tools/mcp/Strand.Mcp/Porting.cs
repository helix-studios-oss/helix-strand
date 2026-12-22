using System.Text.Json.Nodes;

namespace Strand.Mcp;

/// <summary>
/// Moves Event documents between engines with a strand.port/0 map (port/&lt;from&gt;-to-&lt;to&gt;.json):
/// engine node ids are renamed, with their renamed params. Core and module nodes keep their ids.
/// The same rules as tools/godot/port.py.
/// </summary>
public static class Porting
{
    public sealed record Result(JsonObject Document, List<string> Renamed, List<string> Checks);

    public static IEnumerable<string> Pairs() =>
        Knowledge.ResourceNames("port/").Select(n => n["port/".Length..].Replace(".json", ""));

    public static Result Port(JsonObject document, string from, string to)
    {
        string name = $"{from.Trim().ToLowerInvariant()}-to-{to.Trim().ToLowerInvariant()}";
        string json = Knowledge.Resource($"port/{name}.json")
            ?? throw new ToolError($"No port from {from} to {to}. Available: {string.Join(", ", Pairs())}.");
        var map = JsonNode.Parse(json)!["nodes"]!.AsObject();
        var renamed = new List<string>();
        var checks = new List<string>();

        JsonObject? Rule(string? id) => id != null && map[id] is JsonObject r ? r : null;

        JsonObject PortParams(JsonObject parameters, JsonObject? rule)
        {
            var names = rule?["params"] as JsonObject;
            var result = new JsonObject();
            foreach (var (key, value) in parameters)
            {
                if (rule?["unsupported"] is JsonArray unsupported && unsupported.Any(p => p!.GetValue<string>() == key))
                {
                    checks.Add($"Review '{key}' on {rule["id"]}: this option is unavailable in {to}.");
                    continue;
                }
                string newKey = names?[key]?.GetValue<string>() ?? key;
                result[newKey] = PortValue(value);
            }
            return result;
        }

        JsonNode? PortValue(JsonNode? value)
        {
            switch (value)
            {
                case JsonArray list:
                    return new JsonArray(list.Select(PortValue).ToArray());
                case JsonObject o when o.ContainsKey("type"):
                    return PortNode(o);
                case JsonObject o when o["signal"]?.GetValue<string>() is string signal:
                {
                    var rule = Rule(signal);
                    var copy = Apply(o, rule, "signal", signal);
                    return copy;
                }
                default:
                    return value?.DeepClone();
            }
        }

        JsonObject Apply(JsonObject node, JsonObject? rule, string idKey, string id)
        {
            var copy = new JsonObject();
            foreach (var (key, value) in node)
            {
                if (key == "params" && value is JsonObject ps) copy[key] = PortParams(ps, rule);
                else if (key == idKey && rule != null) copy[key] = rule["id"]!.GetValue<string>();
                else copy[key] = key == "params" ? value?.DeepClone() : PortValue(value);
            }
            if (rule != null)
            {
                renamed.Add($"{id} → {rule["id"]!.GetValue<string>()}");
                if (rule["check"]?.GetValue<string>() is string check && !checks.Contains(check)) checks.Add(check);
            }
            return copy;
        }

        JsonObject PortNode(JsonObject node)
        {
            string type = node["type"]?.GetValue<string>() ?? "";
            return Apply(node, Rule(type), "type", type);
        }

        var result = new JsonObject();
        foreach (var (key, value) in document)
            result[key] = key is "triggers" or "instructions" && value is JsonArray a
                ? new JsonArray(a.Select(n => n is JsonObject o ? (JsonNode)PortNode(o) : n?.DeepClone()).ToArray())
                : value?.DeepClone();
        return new Result(result, renamed, checks);
    }
}
