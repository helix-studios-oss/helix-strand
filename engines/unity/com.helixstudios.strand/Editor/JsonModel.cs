#nullable enable
using System.Collections.Generic;
using System.Text;
using Strand.Json;
using Strand.Values;

namespace Strand.Unity.Editing
{
    /// <summary>A mutable JSON object that keeps its key order (the editor's working copy of a document).</summary>
    internal sealed class JObject
    {
        readonly List<string> keys = new List<string>();
        readonly Dictionary<string, object?> map = new Dictionary<string, object?>();

        public IReadOnlyList<string> Keys => keys;
        public int Count => keys.Count;
        public bool Has(string key) => map.ContainsKey(key);
        public object? Get(string key) => map.TryGetValue(key, out var v) ? v : null;
        public string? Str(string key) => Get(key) as string;

        public void Set(string key, object? value)
        {
            if (!map.ContainsKey(key)) keys.Add(key);
            map[key] = value;
        }

        public void Remove(string key)
        {
            if (map.Remove(key)) keys.Remove(key);
        }

        public JObject Obj(string key)
        {
            if (Get(key) is JObject o) return o;
            var created = new JObject();
            Set(key, created);
            return created;
        }

        public List<object?> Arr(string key)
        {
            if (Get(key) is List<object?> a) return a;
            var created = new List<object?>();
            Set(key, created);
            return created;
        }
    }

    /// <summary>
    /// Converts between Strand JSON and the editor model: <see cref="JObject"/>, <c>List&lt;object?&gt;</c>,
    /// <c>double</c>, <c>string</c>, <c>bool</c> and null. Writes indented JSON so documents diff well.
    /// </summary>
    internal static class JsonModel
    {
        public static object? Parse(string json) => From(JsonValue.Parse(json));

        public static object? From(JsonValue v)
        {
            switch (v.Kind)
            {
                case JsonKind.Null: return null;
                case JsonKind.Bool: return v.AsBool;
                case JsonKind.Number: return v.AsNumber;
                case JsonKind.String: return v.AsString;
                case JsonKind.Array:
                {
                    var list = new List<object?>(v.Items.Count);
                    foreach (var item in v.Items) list.Add(From(item));
                    return list;
                }
                default:
                {
                    var o = new JObject();
                    foreach (var p in v.Properties) o.Set(p.Key, From(p.Value));
                    return o;
                }
            }
        }

        /// <summary>Converts back to a core JSON value.</summary>
        public static JsonValue ToJson(object? v)
        {
            switch (v)
            {
                case null: return JsonValue.Null;
                case bool b: return JsonValue.FromBool(b);
                case double d: return JsonValue.FromNumber(d);
                case string s: return JsonValue.FromString(s);
                case List<object?> list: return JsonValue.FromArray(list.ConvertAll(ToJson));
                case JObject o:
                {
                    var props = new List<KeyValuePair<string, JsonValue>>();
                    foreach (var k in o.Keys) props.Add(new KeyValuePair<string, JsonValue>(k, ToJson(o.Get(k))));
                    return JsonValue.FromObject(props);
                }
                default: return JsonValue.Null;
            }
        }

        public static object? Clone(object? v)
        {
            switch (v)
            {
                case JObject o:
                {
                    var copy = new JObject();
                    foreach (var k in o.Keys) copy.Set(k, Clone(o.Get(k)));
                    return copy;
                }
                case List<object?> list:
                {
                    var copy = new List<object?>(list.Count);
                    foreach (var item in list) copy.Add(Clone(item));
                    return copy;
                }
                default: return v;
            }
        }

        public static string Write(object? value)
        {
            var sb = new StringBuilder();
            Write(sb, value, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        public static string WriteCompact(object? value)
        {
            var sb = new StringBuilder();
            Write(sb, value, -1);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object? v, int indent)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case double d: sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : NumberText.Format(d)); break;
                case string s: sb.Append(JsonValue.FromString(s).ToString()); break;
                case List<object?> list:
                {
                    if (list.Count == 0) { sb.Append("[]"); break; }
                    bool inline = indent < 0 || list.TrueForAll(x => !(x is JObject) && !(x is List<object?>));
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(inline ? ", " : ",");
                        if (!inline) NewLine(sb, indent + 1);
                        Write(sb, list[i], inline ? -1 : indent + 1);
                    }
                    if (!inline) NewLine(sb, indent);
                    sb.Append(']');
                    break;
                }
                case JObject o:
                {
                    if (o.Count == 0) { sb.Append("{}"); break; }
                    sb.Append('{');
                    for (int i = 0; i < o.Keys.Count; i++)
                    {
                        if (i > 0) sb.Append(indent < 0 ? ", " : ",");
                        if (indent >= 0) NewLine(sb, indent + 1);
                        sb.Append(JsonValue.FromString(o.Keys[i]).ToString()).Append(": ");
                        Write(sb, o.Get(o.Keys[i]), indent < 0 ? -1 : indent + 1);
                    }
                    if (indent >= 0) NewLine(sb, indent);
                    sb.Append('}');
                    break;
                }
                default: sb.Append("null"); break;
            }
        }

        static void NewLine(StringBuilder sb, int indent) => sb.Append('\n').Append(' ', indent * 2);
    }
}
