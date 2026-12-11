#if TOOLS
#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Strand.Values;
using T = Strand.GodotEngine.Editing.StrandEditorTheme;

namespace Strand.GodotEngine.Editing
{
    /// <summary>
    /// Turns a node into its sentence title (catalog-v0 summary templates) as BBCode, with values
    /// colored: "Move [b]Door[/b] by [b](0, 3, 0)[/b] in [b]1.5[/b] s".
    /// </summary>
    internal static class StrandSentences
    {
        public static string Node(JObject node, NodeDescriptor d, Func<int, string?> reference, int depth = 0)
        {
            var parameters = node.Get("params") as JObject;
            object? Raw(string name)
            {
                var p = d.Param(name);
                return parameters != null && parameters.Has(name) ? parameters.Get(name) : (p != null ? DefaultOf(p) : null);
            }
            bool IsDefault(string name)
            {
                var p = d.Param(name);
                if (p == null || parameters == null || !parameters.Has(name)) return true;
                var v = parameters.Get(name);
                if (v is JObject o && o.Has("signal")) return false;
                return p.Default != null && JsonValue.DeepEquals(JsonModel.ToJson(v), p.Default);
            }
            string Display(string name)
            {
                var p = d.Param(name);
                return p == null ? T.Colored("{" + name + "}", T.MissingHex) : Value(Raw(name), p, reference, depth);
            }

            string template = d.Summary ?? Fallback(d);
            List<SummaryPart> parts;
            try { parts = SummaryTemplate.Render(template, Display, IsDefault); }
            catch (FormatException) { return T.Escape(d.Title); }
            var sb = new System.Text.StringBuilder();
            foreach (var part in parts) sb.Append(part.IsValue ? part.Text : T.Escape(part.Text));
            return sb.ToString();
        }

        static string Fallback(NodeDescriptor d)
        {
            var sb = new System.Text.StringBuilder(d.Title.Replace("{", "{{").Replace("[", "[["));
            int shown = 0;
            foreach (var p in d.Params)
            {
                if (p.Type == ParamType.Instructions || shown >= 2) continue;
                sb.Append(shown == 0 ? " " : ", ").Append('{').Append(p.Name).Append('}');
                shown++;
            }
            return sb.ToString();
        }

        public static object? DefaultOf(ParamDescriptor p) =>
            p.Default != null ? JsonModel.From(p.Default) : (p.Type == ParamType.String ? "" : null);

        /// <summary>The BBCode display of one parameter value.</summary>
        public static string Value(object? v, ParamDescriptor? p, Func<int, string?> reference, int depth)
        {
            var type = p?.Type ?? ParamType.Any;
            string value = T.ValueHex;
            switch (v)
            {
                case JObject o when o.Str("signal") is string id:
                {
                    if (!StrandCatalog.Current.TryGet(id, NodeKind.Signal, out var sd)) return T.Colored(T.Escape(id), T.MissingHex);
                    string inner = depth >= 2 ? T.Escape(sd.Title) : Node(o, sd, reference, depth + 1);
                    return T.Colored(inner, T.SignalHex, bold: true);
                }
                case JObject o:
                {
                    string? path = o.Str("object") ?? o.Str("asset");
                    return T.Colored(T.Escape(ObjectName(path, reference)), T.ObjectHex, bold: true);
                }
                case null:
                    if (type == ParamType.Object) return T.Colored("Self", T.ObjectHex, bold: true);
                    if (type == ParamType.Asset) return T.Colored(p != null ? "(" + T.Nicify(p.Label ?? p.Name).ToLowerInvariant() + ")" : "(none)", T.MissingHex);
                    if (type == ParamType.Conditions) return T.Colored("[i]always[/i]", T.MutedHex);
                    return T.Colored("nothing", value, bold: true);
                case string s:
                    if (type == ParamType.Enum) return T.Colored(T.Escape(p?.OptionLabel(s) is string l && l != s ? l : T.Nicify(s)), value, bold: true);
                    if (type == ParamType.Color) return ColorSwatch(s);
                    if (s.Length == 0)
                        return p != null && p.Required ? T.Colored("(" + T.Nicify(p.Label ?? p.Name).ToLowerInvariant() + ")", T.MissingHex)
                            : T.Colored("“”", value, bold: true);
                    string hint = p?.Hint ?? "";
                    string shown = s.Length > 28 ? s.Substring(0, 27) + "…" : s;
                    bool bare = type == ParamType.String && (hint.Length > 0 || p?.Name == "name");
                    return T.Colored(T.Escape(bare ? shown : "“" + shown + "”"), value, bold: true);
                case double d:
                    return T.Colored(NumberText.Format(d), value, bold: true);
                case bool b:
                    return T.Colored(b ? "true" : "false", value, bold: true);
                case List<object?> list:
                    if (type == ParamType.Conditions) return Conditions(list, reference, depth);
                    if (type == ParamType.Instructions)
                        return T.Colored(list.Count == 0 ? "nothing" : list.Count == 1 ? "1 instruction" : list.Count + " instructions", T.MutedHex);
                    if (type == ParamType.Values || type == ParamType.Any && list.Exists(x => !(x is double)))
                    {
                        var items = new List<string>();
                        foreach (var item in list) items.Add(Value(item, null, reference, depth));
                        return items.Count == 0 ? T.Colored("“”", value) : string.Join(T.Colored(" + ", T.MutedHex), items);
                    }
                    return T.Colored("(" + string.Join(", ", list.ConvertAll(x => x is double n ? NumberText.Format(n) : "?")) + ")", value, bold: true);
                default:
                    return T.Colored("?", T.MissingHex);
            }
        }

        static string Conditions(List<object?> list, Func<int, string?> reference, int depth)
        {
            var parts = new List<string>();
            int enabled = 0;
            foreach (var item in list)
            {
                if (!(item is JObject c) || c.Get("enabled") is bool on && !on) continue;
                enabled++;
                if (parts.Count >= 2) continue;
                string type = c.Str("type") ?? "";
                string sentence = StrandCatalog.Current.TryGet(type, NodeKind.Condition, out var cd)
                    ? (depth >= 2 ? T.Escape(cd.Title) : Node(c, cd, reference, depth + 1))
                    : T.Colored(T.Escape(type), T.MissingHex);
                if (c.Get("negate") is bool n && n) sentence = T.Colored("not", T.MissingHex, bold: true) + " " + sentence;
                parts.Add(sentence);
            }
            if (enabled == 0) return T.Colored("[i]always[/i]", T.MutedHex);
            string text = string.Join(" and ", parts);
            if (enabled > parts.Count) text += T.Colored($" +{enabled - parts.Count} more", T.MutedHex);
            return text;
        }

        static string ColorSwatch(string hex)
        {
            ColorText.TryParse(hex, out var r, out var g, out var b, out _);
            string swatch = T.ToHex(new Godot.Color((float)r, (float)g, (float)b));
            return $"[color={swatch}]■[/color] " + T.Colored(T.Escape(hex.ToUpperInvariant()), T.ValueHex, bold: true);
        }

        static string ObjectName(string? path, Func<int, string?> reference)
        {
            if (path == null || path == Targets.Self) return "Self";
            if (path == Targets.Target) return "Target";
            if (path.StartsWith("#", StringComparison.Ordinal) && int.TryParse(path.Substring(1), out int i))
                return reference(i) ?? "(missing)";
            if (path.StartsWith("res://", StringComparison.Ordinal)) return path.Substring(path.LastIndexOf('/') + 1);
            return path;
        }
    }
}
#endif
