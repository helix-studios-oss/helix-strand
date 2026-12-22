#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>Paths of the package's icons, for <see cref="IconAttribute"/>.</summary>
    public static class StrandIconPaths
    {
        public const string Folder = "Packages/com.helixstudios.strand/Editor/Icons/";
    }

    public enum StrandVariableType { Number, Text, Bool, Vector2, Vector3, Object, List }

    /// <summary>A named, typed variable with its first value, as edited in the Inspector.</summary>
    [Serializable]
    public sealed class StrandVariable
    {
        public string name = "";
        public StrandVariableType type;
        public double number;
        public string text = "";
        public bool flag;
        public Vector3 vector;
        /// <summary>The object of an Object variable.</summary>
        public UnityEngine.Object? reference;
        /// <summary>The first items of a List variable (objects; Events add any value).</summary>
        public List<UnityEngine.Object?> items = new List<UnityEngine.Object?>();

        /// <summary>The first value. Objects need the Host, which turns them into object values.</summary>
        public Value ToValue(Host? host = null)
        {
            switch (type)
            {
                case StrandVariableType.Number: return Value.FromNumber(number);
                case StrandVariableType.Text: return Value.FromText(text ?? "");
                case StrandVariableType.Bool: return Value.FromBool(flag);
                case StrandVariableType.Vector2: return Value.FromVector(vector.x, vector.y);
                case StrandVariableType.Vector3: return Value.FromVector(vector.x, vector.y, vector.z);
                case StrandVariableType.Object: return host != null ? host.ObjectValue(Unwrap(reference)) : Value.Null;
                default:
                    var list = new List<Value>();
                    if (host != null && items != null)
                        foreach (var item in items)
                            if (item != null) list.Add(host.ObjectValue(Unwrap(item)));
                    return Value.FromList(list.ToArray());
            }
        }

        // A component dragged into the field stands for its GameObject, as Object parameters do.
        static UnityEngine.Object? Unwrap(UnityEngine.Object? obj) => obj is Component c && c != null ? c.gameObject : obj != null ? obj : null;

        /// <summary>A short text for a value, as shown in Inspectors; objects by name.</summary>
        public static string Describe(Value value)
        {
            switch (value.Kind)
            {
                case ValueKind.Number: return NumberText.Format(value.AsNumber);
                case ValueKind.Text: return "\"" + value.AsText + "\"";
                case ValueKind.Bool: return value.AsBool ? "true" : "false";
                case ValueKind.Vector: return "(" + string.Join(", ", ToStrings(value.AsVector)) + ")";
                case ValueKind.Null: return "none";
                case ValueKind.Reference:
                    if (value.AsReference.Kind != "object" || !value.AsReference.Path.StartsWith("@")) return value.ToText();
                    var obj = StrandRunner.Host?.ObjectOf(value);
                    return obj is UnityEngine.Object u && u != null ? u.name : "(gone)";
                case ValueKind.List:
                    var parts = new List<string>();
                    foreach (var item in value.AsList)
                    {
                        if (parts.Count == 6) { parts.Add("…"); break; }
                        parts.Add(Describe(item));
                    }
                    return "[" + string.Join(", ", parts) + "]";
                default: return value.ToText();
            }
        }

        static IEnumerable<string> ToStrings(IReadOnlyList<double> v)
        {
            foreach (var d in v) yield return NumberText.Format(d);
        }
    }
}
