using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Strand.Json
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>
    /// A parsed JSON value. Objects keep their property order, so documents can be rewritten without
    /// reordering and validation reports problems in document order. Kept dependency-free on purpose:
    /// engines ship different JSON libraries and the core must not conflict with any of them.
    /// </summary>
    public sealed class JsonValue
    {
        public static readonly JsonValue Null = new JsonValue(JsonKind.Null);
        public static readonly JsonValue True = new JsonValue(JsonKind.Bool) { boolean = true };
        public static readonly JsonValue False = new JsonValue(JsonKind.Bool);
        static readonly IReadOnlyList<JsonValue> NoItems = new JsonValue[0];
        static readonly IReadOnlyList<KeyValuePair<string, JsonValue>> NoProperties = new KeyValuePair<string, JsonValue>[0];

        bool boolean;
        double number;
        string? text;
        List<JsonValue>? items;
        List<KeyValuePair<string, JsonValue>>? properties;

        JsonValue(JsonKind kind) { Kind = kind; }

        public JsonKind Kind { get; }

        public static JsonValue FromBool(bool value) => value ? True : False;
        public static JsonValue FromNumber(double value) => new JsonValue(JsonKind.Number) { number = value };
        public static JsonValue FromString(string value) => new JsonValue(JsonKind.String) { text = value ?? throw new ArgumentNullException(nameof(value)) };
        public static JsonValue FromArray(IEnumerable<JsonValue> values) => new JsonValue(JsonKind.Array) { items = new List<JsonValue>(values) };
        public static JsonValue FromObject(IEnumerable<KeyValuePair<string, JsonValue>> values) => new JsonValue(JsonKind.Object) { properties = new List<KeyValuePair<string, JsonValue>>(values) };

        public bool IsNull => Kind == JsonKind.Null;
        public bool AsBool => Kind == JsonKind.Bool ? boolean : throw WrongKind(JsonKind.Bool);
        public double AsNumber => Kind == JsonKind.Number ? number : throw WrongKind(JsonKind.Number);
        public string AsString => Kind == JsonKind.String ? text! : throw WrongKind(JsonKind.String);
        public IReadOnlyList<JsonValue> Items => items ?? NoItems;
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Properties => properties ?? NoProperties;

        /// <summary>The property with this name, or null when absent or when this is not an object.</summary>
        public JsonValue? this[string name] => TryGet(name, out var value) ? value : null;

        public bool TryGet(string name, out JsonValue value)
        {
            if (properties != null)
            {
                for (int i = properties.Count - 1; i >= 0; i--) // last duplicate wins, like JavaScript
                {
                    if (properties[i].Key == name) { value = properties[i].Value; return true; }
                }
            }
            value = Null;
            return false;
        }

        public string? GetString(string name) => TryGet(name, out var v) && v.Kind == JsonKind.String ? v.text : null;
        public bool GetBool(string name, bool fallback) => TryGet(name, out var v) && v.Kind == JsonKind.Bool ? v.boolean : fallback;

        public static JsonValue Parse(string json) => new JsonReader(json).ReadDocument();

        /// <summary>Structural equality; numbers compare as doubles.</summary>
        public static bool DeepEquals(JsonValue a, JsonValue b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case JsonKind.Null: return true;
                case JsonKind.Bool: return a.boolean == b.boolean;
                case JsonKind.Number: return a.number.Equals(b.number);
                case JsonKind.String: return a.text == b.text;
                case JsonKind.Array:
                    if (a.Items.Count != b.Items.Count) return false;
                    for (int i = 0; i < a.Items.Count; i++) if (!DeepEquals(a.Items[i], b.Items[i])) return false;
                    return true;
                default:
                    if (a.Properties.Count != b.Properties.Count) return false;
                    foreach (var p in a.Properties)
                    {
                        if (!b.TryGet(p.Key, out var other) || !DeepEquals(p.Value, other)) return false;
                    }
                    return true;
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            Write(sb, this);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, JsonValue v)
        {
            switch (v.Kind)
            {
                case JsonKind.Null: sb.Append("null"); break;
                case JsonKind.Bool: sb.Append(v.boolean ? "true" : "false"); break;
                case JsonKind.Number: sb.Append(Values.NumberText.Format(v.number)); break;
                case JsonKind.String: WriteString(sb, v.text!); break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (int i = 0; i < v.Items.Count; i++) { if (i > 0) sb.Append(','); Write(sb, v.Items[i]); }
                    sb.Append(']');
                    break;
                default:
                    sb.Append('{');
                    for (int i = 0; i < v.Properties.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteString(sb, v.Properties[i].Key);
                        sb.Append(':');
                        Write(sb, v.Properties[i].Value);
                    }
                    sb.Append('}');
                    break;
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        InvalidOperationException WrongKind(JsonKind expected) => new InvalidOperationException($"JSON value is {Kind}, not {expected}");
    }

    public sealed class JsonParseException : FormatException
    {
        public JsonParseException(string message, int position) : base($"{message} at position {position}") { Position = position; }
        public int Position { get; }
    }

    sealed class JsonReader
    {
        readonly string s;
        int i;
        int depth;
        const int MaxDepth = 256;

        public JsonReader(string json) { s = json ?? throw new ArgumentNullException(nameof(json)); }

        public JsonValue ReadDocument()
        {
            if (s.Length > 0 && s[0] == '﻿') i = 1; // byte order mark
            var value = ReadValue();
            SkipWhitespace();
            if (i < s.Length) throw Error("Unexpected text after the JSON value");
            return value;
        }

        JsonValue ReadValue()
        {
            SkipWhitespace();
            if (i >= s.Length) throw Error("Unexpected end of JSON");
            char c = s[i];
            switch (c)
            {
                case '{': return ReadObject();
                case '[': return ReadArray();
                case '"': return JsonValue.FromString(ReadString());
                case 't': Expect("true"); return JsonValue.True;
                case 'f': Expect("false"); return JsonValue.False;
                case 'n': Expect("null"); return JsonValue.Null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                    throw Error($"Unexpected character '{c}'");
            }
        }

        JsonValue ReadObject()
        {
            Enter();
            i++; // {
            var props = new List<KeyValuePair<string, JsonValue>>();
            SkipWhitespace();
            if (Peek() == '}') { i++; depth--; return JsonValue.FromObject(props); }
            for (;;)
            {
                SkipWhitespace();
                if (Peek() != '"') throw Error("Expected a property name");
                string key = ReadString();
                SkipWhitespace();
                if (Peek() != ':') throw Error("Expected ':'");
                i++;
                props.Add(new KeyValuePair<string, JsonValue>(key, ReadValue()));
                SkipWhitespace();
                char c = Peek();
                i++;
                if (c == ',') continue;
                if (c == '}') break;
                throw Error("Expected ',' or '}'");
            }
            depth--;
            return JsonValue.FromObject(props);
        }

        JsonValue ReadArray()
        {
            Enter();
            i++; // [
            var items = new List<JsonValue>();
            SkipWhitespace();
            if (Peek() == ']') { i++; depth--; return JsonValue.FromArray(items); }
            for (;;)
            {
                items.Add(ReadValue());
                SkipWhitespace();
                char c = Peek();
                i++;
                if (c == ',') continue;
                if (c == ']') break;
                throw Error("Expected ',' or ']'");
            }
            depth--;
            return JsonValue.FromArray(items);
        }

        string ReadString()
        {
            i++; // opening quote
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    if (i >= s.Length) break;
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw Error("Invalid \\u escape");
                            sb.Append((char)code);
                            i += 4;
                            break;
                        default: throw Error($"Invalid escape '\\{e}'");
                    }
                }
                else if (c < 0x20) throw Error("Control character in string");
                else sb.Append(c);
            }
            throw Error("Unterminated string");
        }

        JsonValue ReadNumber()
        {
            int start = i;
            if (Peek() == '-') i++;
            if (Peek() == '0') i++;
            else if (IsDigit(Peek())) while (IsDigit(Peek())) i++;
            else throw Error("Invalid number");
            if (Peek() == '.')
            {
                i++;
                if (!IsDigit(Peek())) throw Error("Invalid number");
                while (IsDigit(Peek())) i++;
            }
            if (Peek() == 'e' || Peek() == 'E')
            {
                i++;
                if (Peek() == '+' || Peek() == '-') i++;
                if (!IsDigit(Peek())) throw Error("Invalid number");
                while (IsDigit(Peek())) i++;
            }
            double value = double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            return JsonValue.FromNumber(value);
        }

        void Expect(string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw Error($"Expected '{word}'");
            i += word.Length;
        }

        void Enter()
        {
            if (++depth > MaxDepth) throw Error("JSON nested too deeply");
        }

        char Peek() => i < s.Length ? s[i] : '\0';
        static bool IsDigit(char c) => c >= '0' && c <= '9';

        void SkipWhitespace()
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        JsonParseException Error(string message) => new JsonParseException(message, i);
    }
}
