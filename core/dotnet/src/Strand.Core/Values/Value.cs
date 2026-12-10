using System;
using System.Collections.Generic;
using System.Text;
using Strand.Json;

namespace Strand.Values
{
    public enum ValueKind { Null, Number, Bool, Text, Vector, List, Reference }

    /// <summary>A reference to an asset or a scene object, resolved by the Host (format §3).</summary>
    public sealed class Reference : IEquatable<Reference>
    {
        public Reference(string kind, string path) { Kind = kind; Path = path; }
        /// <summary><c>asset</c> or <c>object</c>.</summary>
        public string Kind { get; }
        public string Path { get; }
        public bool Equals(Reference? other) => other != null && other.Kind == Kind && other.Path == Path;
        public override bool Equals(object? obj) => obj is Reference r && Equals(r);
        public override int GetHashCode() => (Kind, Path).GetHashCode();
        public override string ToString() => $"{Kind}:{Path}";
    }

    /// <summary>
    /// A runtime value. A struct so numbers and booleans never allocate. Vectors and lists are
    /// immutable by convention: nodes must not modify the arrays they receive.
    /// </summary>
    public readonly struct Value : IEquatable<Value>
    {
        readonly double number;
        readonly object? obj;

        Value(ValueKind kind, double number, object? obj) { Kind = kind; this.number = number; this.obj = obj; }

        public ValueKind Kind { get; }

        public static readonly Value Null = default;
        public static readonly Value True = new Value(ValueKind.Bool, 1, null);
        public static readonly Value False = new Value(ValueKind.Bool, 0, null);
        public static readonly Value EmptyText = new Value(ValueKind.Text, 0, "");

        public static Value FromNumber(double value) => new Value(ValueKind.Number, value, null);
        public static Value FromBool(bool value) => value ? True : False;
        public static Value FromText(string value) => new Value(ValueKind.Text, 0, value ?? throw new ArgumentNullException(nameof(value)));
        public static Value FromVector(params double[] components) => new Value(ValueKind.Vector, 0, components ?? throw new ArgumentNullException(nameof(components)));
        public static Value FromList(IReadOnlyList<Value> items) => new Value(ValueKind.List, 0, items ?? throw new ArgumentNullException(nameof(items)));
        public static Value FromReference(Reference reference) => new Value(ValueKind.Reference, 0, reference ?? throw new ArgumentNullException(nameof(reference)));

        public bool IsNull => Kind == ValueKind.Null;
        public double AsNumber => Kind == ValueKind.Number ? number : throw WrongKind(ValueKind.Number);
        public bool AsBool => Kind == ValueKind.Bool ? number != 0 : throw WrongKind(ValueKind.Bool);
        public string AsText => Kind == ValueKind.Text ? (string)obj! : throw WrongKind(ValueKind.Text);
        public IReadOnlyList<double> AsVector => Kind == ValueKind.Vector ? (double[])obj! : throw WrongKind(ValueKind.Vector);
        public IReadOnlyList<Value> AsList => Kind == ValueKind.List ? (IReadOnlyList<Value>)obj! : throw WrongKind(ValueKind.List);
        public Reference AsReference => Kind == ValueKind.Reference ? (Reference)obj! : throw WrongKind(ValueKind.Reference);

        /// <summary>The variable type used by strict variables (execution §13).</summary>
        public string TypeName => Kind switch
        {
            ValueKind.Null => "null",
            ValueKind.Number => "number",
            ValueKind.Bool => "bool",
            ValueKind.Text => "string",
            ValueKind.Vector => "vector" + ((double[])obj!).Length,
            ValueKind.List => "list",
            _ => "reference",
        };

        /// <summary>Text conversion of execution §12.</summary>
        public string ToText()
        {
            switch (Kind)
            {
                case ValueKind.Null: return "null";
                case ValueKind.Number: return NumberText.Format(number);
                case ValueKind.Bool: return number != 0 ? "true" : "false";
                case ValueKind.Text: return (string)obj!;
                case ValueKind.Vector:
                {
                    var v = (double[])obj!;
                    var sb = new StringBuilder("(");
                    for (int i = 0; i < v.Length; i++) { if (i > 0) sb.Append(", "); sb.Append(NumberText.Format(v[i])); }
                    return sb.Append(')').ToString();
                }
                case ValueKind.List:
                {
                    var list = (IReadOnlyList<Value>)obj!;
                    var sb = new StringBuilder("(");
                    for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(list[i].ToText()); }
                    return sb.Append(')').ToString();
                }
                default: return obj!.ToString()!;
            }
        }

        public override string ToString() => ToText();

        /// <summary>
        /// Converts a JSON literal: numbers, strings, booleans, null, arrays of numbers (vectors),
        /// other arrays (lists) and <c>{ "asset" }</c> / <c>{ "object" }</c> references. Returns false for
        /// other objects.
        /// </summary>
        public static bool TryFromJson(JsonValue json, out Value value)
        {
            switch (json.Kind)
            {
                case JsonKind.Null: value = Null; return true;
                case JsonKind.Bool: value = FromBool(json.AsBool); return true;
                case JsonKind.Number: value = FromNumber(json.AsNumber); return true;
                case JsonKind.String: value = FromText(json.AsString); return true;
                case JsonKind.Array:
                {
                    bool allNumbers = true;
                    foreach (var item in json.Items) if (item.Kind != JsonKind.Number) { allNumbers = false; break; }
                    if (allNumbers)
                    {
                        var v = new double[json.Items.Count];
                        for (int i = 0; i < v.Length; i++) v[i] = json.Items[i].AsNumber;
                        value = FromVector(v);
                        return true;
                    }
                    var list = new Value[json.Items.Count];
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (!TryFromJson(json.Items[i], out list[i])) { value = Null; return false; }
                    }
                    value = FromList(list);
                    return true;
                }
                default:
                    if (IsReference(json, out var reference)) { value = FromReference(reference!); return true; }
                    value = Null;
                    return false;
            }
        }

        public static bool IsReference(JsonValue json, out Reference? reference)
        {
            reference = null;
            if (json.Kind != JsonKind.Object || json.Properties.Count != 1) return false;
            var p = json.Properties[0];
            if ((p.Key == "asset" || p.Key == "object") && p.Value.Kind == JsonKind.String)
            {
                reference = new Reference(p.Key, p.Value.AsString);
                return true;
            }
            return false;
        }

        public JsonValue ToJson()
        {
            switch (Kind)
            {
                case ValueKind.Null: return JsonValue.Null;
                case ValueKind.Number: return JsonValue.FromNumber(number);
                case ValueKind.Bool: return JsonValue.FromBool(number != 0);
                case ValueKind.Text: return JsonValue.FromString((string)obj!);
                case ValueKind.Vector:
                {
                    var v = (double[])obj!;
                    var items = new JsonValue[v.Length];
                    for (int i = 0; i < v.Length; i++) items[i] = JsonValue.FromNumber(v[i]);
                    return JsonValue.FromArray(items);
                }
                case ValueKind.List:
                {
                    var list = (IReadOnlyList<Value>)obj!;
                    var items = new JsonValue[list.Count];
                    for (int i = 0; i < list.Count; i++) items[i] = list[i].ToJson();
                    return JsonValue.FromArray(items);
                }
                default:
                {
                    var r = (Reference)obj!;
                    return JsonValue.FromObject(new[] { new KeyValuePair<string, JsonValue>(r.Kind, JsonValue.FromString(r.Path)) });
                }
            }
        }

        public bool Equals(Value other)
        {
            if (Kind != other.Kind) return false;
            switch (Kind)
            {
                case ValueKind.Null: return true;
                case ValueKind.Number:
                case ValueKind.Bool: return number == other.number;
                case ValueKind.Text: return (string)obj! == (string)other.obj!;
                case ValueKind.Vector:
                {
                    var a = (double[])obj!; var b = (double[])other.obj!;
                    if (a.Length != b.Length) return false;
                    for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
                    return true;
                }
                case ValueKind.List:
                {
                    var a = (IReadOnlyList<Value>)obj!; var b = (IReadOnlyList<Value>)other.obj!;
                    if (a.Count != b.Count) return false;
                    for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) return false;
                    return true;
                }
                default: return Equals(obj, other.obj);
            }
        }

        public override bool Equals(object? obj) => obj is Value v && Equals(v);
        public override int GetHashCode() => Kind switch
        {
            ValueKind.Number or ValueKind.Bool => number.GetHashCode(),
            ValueKind.Null => 0,
            _ => obj!.GetHashCode(),
        };
        public static bool operator ==(Value a, Value b) => a.Equals(b);
        public static bool operator !=(Value a, Value b) => !a.Equals(b);

        InvalidOperationException WrongKind(ValueKind expected) => new InvalidOperationException($"Value is {Kind}, not {expected}");
    }
}
