using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Strand.Catalog;

namespace Strand.Mcp;

/// <summary>
/// Renders an Event as the sentences the Inspector shows: "When On press &lt;Keyboard&gt;/space",
/// then numbered Instructions with their nested lists. Lets an agent (and the person it works for)
/// read a document without opening the engine.
/// </summary>
public static class Preview
{
    public static string Render(JsonObject ev, EngineCatalog catalog)
    {
        var sb = new StringBuilder();
        string name = ev["name"]?.GetValue<string>() ?? "Event";
        sb.Append("Event \"").Append(name).Append('"');
        if (ev["reentry"] is JsonObject reentry && reentry["policy"]?.GetValue<string>() is string policy) sb.Append(" (reentry: ").Append(policy).Append(')');
        if (ev["enabled"] is JsonValue en && en.TryGetValue<bool>(out var enabled) && !enabled) sb.Append(" [disabled]");
        sb.AppendLine();
        var triggers = ev["triggers"] as JsonArray ?? new JsonArray();
        sb.AppendLine(triggers.Count == 0 ? "When: (no Triggers: runs only when something calls it)" : "When:");
        foreach (var t in triggers) sb.Append("  - ").AppendLine(Sentence(t as JsonObject, catalog));
        sb.AppendLine("Do:");
        List(sb, ev["instructions"] as JsonArray, catalog, "  ");
        return sb.ToString().TrimEnd();
    }

    static void List(StringBuilder sb, JsonArray? list, EngineCatalog catalog, string indent)
    {
        if (list == null || list.Count == 0) { sb.Append(indent).AppendLine("(nothing)"); return; }
        for (int i = 0; i < list.Count; i++)
        {
            var node = list[i] as JsonObject;
            sb.Append(indent).Append(i + 1).Append(". ").AppendLine(Sentence(node, catalog));
            if (node == null || !catalog.ById.TryGetValue(Type(node), out var d)) continue;
            foreach (var p in Params(d))
            {
                if (p["type"]?.GetValue<string>() != "instructions") continue;
                var pname = p["name"]!.GetValue<string>();
                var nested = node["params"]?[pname] as JsonArray;
                if (Params(d).Count(x => x["type"]?.GetValue<string>() == "instructions") > 1 || pname != "then" && pname != "body")
                    sb.Append(indent).Append("   ").Append(pname).AppendLine(":");
                List(sb, nested, catalog, indent + "     ");
            }
        }
    }

    /// <summary>One node as a sentence, from its summary template (or its title).</summary>
    public static string Sentence(JsonObject? node, EngineCatalog catalog)
    {
        if (node == null) return "(not a node)";
        string type = Type(node);
        var prefix = new StringBuilder();
        if (node["enabled"] is JsonValue e && e.TryGetValue<bool>(out var on) && !on) prefix.Append("[off] ");
        if (node["negate"] is JsonValue n && n.TryGetValue<bool>(out var neg) && neg) prefix.Append("not ");
        string note = node["note"]?.GetValue<string>() is string s && s.Length > 0 ? $"  // {s}" : "";
        if (!catalog.ById.TryGetValue(type, out var d)) return $"{prefix}{type} (not in the {catalog.Engine} catalog){note}";
        var values = node["params"] as JsonObject;
        string template = d["summary"]?.GetValue<string>() ?? d["title"]?.GetValue<string>() ?? type;
        string text;
        try
        {
            text = SummaryTemplate.ToText(template, p => Display(Param(d, p), values?[p], values != null && values.ContainsKey(p), catalog),
                p => !(values != null && values.ContainsKey(p)) || IsDefault(Param(d, p), values[p]));
        }
        catch (FormatException) { text = d["title"]?.GetValue<string>() ?? type; }
        return prefix + text + note;
    }

    static JsonObject? Param(JsonObject d, string name) => Params(d).FirstOrDefault(p => p["name"]?.GetValue<string>() == name);

    static IEnumerable<JsonObject> Params(JsonObject d) => (d["params"] as JsonArray ?? new JsonArray()).OfType<JsonObject>();

    static string Type(JsonObject node) => node["type"]?.GetValue<string>() ?? node["signal"]?.GetValue<string>() ?? "(no type)";

    static bool IsDefault(JsonObject? p, JsonNode? value) =>
        p != null && p["default"] is JsonNode def && JsonNode.DeepEquals(def, value);

    static string Display(JsonObject? p, JsonNode? value, bool present, EngineCatalog catalog)
    {
        string type = p?["type"]?.GetValue<string>() ?? "any";
        if (!present) value = p?["default"]?.DeepClone();
        switch (type)
        {
            case "conditions":
            {
                var list = value as JsonArray;
                if (list == null || list.Count == 0) return "always";
                return string.Join(" and ", list.Select(c => Sentence(c as JsonObject, catalog)));
            }
            case "instructions":
                return "…";
        }
        if (value == null) return type switch { "object" => "Self", "asset" => "(none)", _ => "(empty)" };
        if (value is JsonObject o)
        {
            if (o["signal"] is JsonNode || o["type"] is JsonNode) return "(" + Sentence(o, catalog) + ")";
            if (o["object"]?.GetValue<string>() is string obj) return obj == "target" ? "Target" : obj.StartsWith('#') ? "object " + obj : obj;
            if (o["asset"]?.GetValue<string>() is string asset) return asset.StartsWith('#') ? "asset " + asset : asset;
            return o.ToJsonString();
        }
        if (value is JsonArray a)
        {
            if (a.All(x => x is JsonValue v && v.TryGetValue<double>(out _)))
                return "(" + string.Join(", ", a.Select(x => Num(x!.GetValue<double>()))) + ")";
            return "[" + string.Join(", ", a.Select(x => Display(null, x, true, catalog))) + "]";
        }
        var jv = (JsonValue)value;
        if (jv.TryGetValue<bool>(out var b)) return b ? "true" : "false";
        if (jv.TryGetValue<double>(out var d)) return Num(d);
        if (jv.TryGetValue<string>(out var s))
        {
            if (type == "enum" && p?["optionLabels"]?[s]?.GetValue<string>() is string label) return label;
            return s.Length == 0 ? "\"\"" : s;
        }
        return value.ToJsonString();
    }

    static string Num(double d) => d.ToString("0.####", CultureInfo.InvariantCulture);
}
