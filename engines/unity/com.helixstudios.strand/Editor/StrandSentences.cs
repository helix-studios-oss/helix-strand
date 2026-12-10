#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Strand.Values;
using UnityEngine;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Turns a node into its sentence title (catalog-v0 summary templates), with values colored:
    /// "Move <b>Door</b> by <b>(0, 3, 0)</b> in <b>1.5</b> s".
    /// </summary>
    internal static class StrandSentences
    {
        public static string Node(JObject node, NodeDescriptor d, Func<int, UnityEngine.Object?> reference, int depth = 0)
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
                if (p == null) return true;
                if (parameters == null || !parameters.Has(name)) return true;
                var v = parameters.Get(name);
                if (v is JObject o && o.Has("signal")) return false;
                return p.Default != null && JsonValue.DeepEquals(JsonModel.ToJson(v), p.Default);
            }
            string Display(string name)
            {
                var p = d.Param(name);
                return p == null ? S.Colored("{" + name + "}", S.MissingHex) : Value(Raw(name), p, reference, depth);
            }

            string template = d.Summary ?? Fallback(d);
            List<SummaryPart> parts;
            try { parts = SummaryTemplate.Render(template, Display, IsDefault); }
            catch (FormatException) { return S.Escape(d.Title); }
            var sb = new System.Text.StringBuilder();
            foreach (var part in parts) sb.Append(part.IsValue ? part.Text : S.Escape(part.Text));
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

        public static object? DefaultOf(ParamDescriptor p) => p.Default != null ? JsonModel.From(p.Default) : (p.Type == ParamType.String ? "" : null);

        /// <summary>The rich-text display of one parameter value.</summary>
        public static string Value(object? v, ParamDescriptor? p, Func<int, UnityEngine.Object?> reference, int depth)
        {
            var type = p?.Type ?? ParamType.Any;
            string value = S.ValueHex;
            switch (v)
            {
                case JObject o when o.Str("signal") is string id:
                {
                    if (!StrandCatalog.Current.TryGet(id, NodeKind.Signal, out var sd)) return S.Colored(S.Escape(id), S.MissingHex);
                    string inner = depth >= 2 ? S.Escape(sd.Title) : Node(o, sd, reference, depth + 1);
                    return S.Colored(inner, S.SignalHex, bold: true);
                }
                case JObject o:
                {
                    string? path = o.Str("object") ?? o.Str("asset");
                    return S.Colored(S.Escape(ObjectName(path, reference)), S.ObjectHex, bold: true);
                }
                case null:
                    if (type == ParamType.Object) return S.Colored("Self", S.ObjectHex, bold: true);
                    if (type == ParamType.Asset) return S.Colored(p != null ? "(" + S.Nicify(p.Label ?? p.Name).ToLowerInvariant() + ")" : "(none)", S.MissingHex);
                    if (type == ParamType.Conditions) return S.Colored("<i>always</i>", S.MutedHex);
                    return S.Colored("nothing", value, bold: true);
                case string s:
                    if (type == ParamType.Enum) return S.Colored(S.Escape(p?.OptionLabel(s) is string l && l != s ? l : S.Nicify(s)), value, bold: true);
                    if (type == ParamType.Color) return ColorSwatch(s);
                    if (s.Length == 0)
                        return p != null && p.Required ? S.Colored("(" + S.Nicify(p.Label ?? p.Name).ToLowerInvariant() + ")", S.MissingHex)
                            : S.Colored("“”", value, bold: true);
                    string hint = p?.Hint ?? "";
                    string shown = StrandFieldDrawers.Describe(p?.Hint, s);
                    if (shown.Length > 28) shown = shown.Substring(0, 27) + "…";
                    bool bare = type == ParamType.String && (hint.Length > 0 || p?.Name == "name");
                    return S.Colored(S.Escape(bare ? shown : "“" + shown + "”"), value, bold: true);
                case double d:
                    return S.Colored(NumberText.Format(d), value, bold: true);
                case bool b:
                    return S.Colored(b ? "true" : "false", value, bold: true);
                case List<object?> list:
                    if (type == ParamType.Conditions) return Conditions(list, reference, depth, p?.Name == "conditions" ? " and " : " and ");
                    if (type == ParamType.Instructions)
                        return S.Colored(list.Count == 0 ? "nothing" : list.Count == 1 ? "1 instruction" : list.Count + " instructions", S.MutedHex);
                    if (type == ParamType.Values || type == ParamType.Any && list.Exists(x => !(x is double)))
                    {
                        var items = new List<string>();
                        foreach (var item in list) items.Add(Value(item, null, reference, depth));
                        return items.Count == 0 ? S.Colored("“”", value) : string.Join(S.Colored(" + ", S.MutedHex), items);
                    }
                    return S.Colored("(" + string.Join(", ", list.ConvertAll(x => x is double n ? NumberText.Format(n) : "?")) + ")", value, bold: true);
                default:
                    return S.Colored("?", S.MissingHex);
            }
        }

        static string Conditions(List<object?> list, Func<int, UnityEngine.Object?> reference, int depth, string joiner)
        {
            if (list.Count == 0) return S.Colored("<i>always</i>", S.MutedHex);
            var parts = new List<string>();
            int enabled = 0;
            foreach (var item in list)
            {
                if (!(item is JObject c) || c.Get("enabled") is bool on && !on) continue;
                enabled++;
                if (parts.Count >= 2) continue;
                string type = c.Str("type") ?? "";
                string sentence = StrandCatalog.Current.TryGet(type, NodeKind.Condition, out var cd)
                    ? (depth >= 2 ? S.Escape(cd.Title) : Node(c, cd, reference, depth + 1))
                    : S.Colored(S.Escape(type), S.MissingHex);
                if (c.Get("negate") is bool n && n) sentence = S.Colored("not", S.MissingHex, bold: true) + " " + sentence;
                parts.Add(sentence);
            }
            if (enabled == 0) return S.Colored("<i>always</i>", S.MutedHex);
            string text = string.Join(S.Escape(joiner), parts);
            if (enabled > parts.Count) text += S.Colored($" +{enabled - parts.Count} more", S.MutedHex);
            return text;
        }

        static string ColorSwatch(string hex)
        {
            ColorText.TryParse(hex, out var r, out var g, out var b, out var a);
            string swatch = "#" + ColorUtility.ToHtmlStringRGB(new Color((float)r, (float)g, (float)b));
            return $"<color={swatch}>■</color> " + S.Colored(S.Escape(hex.ToUpperInvariant()), S.ValueHex, bold: true);
        }

        static string ObjectName(string? path, Func<int, UnityEngine.Object?> reference)
        {
            if (path == null || path == Targets.Self) return "Self";
            if (path == Targets.Target) return "Target";
            if (path.StartsWith("#") && int.TryParse(path.Substring(1), out int i))
            {
                var obj = reference(i);
                return obj != null ? obj.name : "(missing)";
            }
            return path;
        }
    }
}
