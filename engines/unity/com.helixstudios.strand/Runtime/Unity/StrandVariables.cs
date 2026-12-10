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

    public enum StrandVariableType { Number, Text, Bool, Vector2, Vector3 }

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

        public Value ToValue() => type switch
        {
            StrandVariableType.Number => Value.FromNumber(number),
            StrandVariableType.Text => Value.FromText(text ?? ""),
            StrandVariableType.Bool => Value.FromBool(flag),
            StrandVariableType.Vector2 => Value.FromVector(vector.x, vector.y),
            _ => Value.FromVector(vector.x, vector.y, vector.z),
        };

        /// <summary>A short text for a value, as shown in Inspectors.</summary>
        public static string Describe(Value value) => value.Kind switch
        {
            ValueKind.Number => NumberText.Format(value.AsNumber),
            ValueKind.Text => "\"" + value.AsText + "\"",
            ValueKind.Bool => value.AsBool ? "true" : "false",
            ValueKind.Vector => "(" + string.Join(", ", ToStrings(value.AsVector)) + ")",
            ValueKind.Null => "null",
            _ => value.ToText(),
        };

        static IEnumerable<string> ToStrings(IReadOnlyList<double> v)
        {
            foreach (var d in v) yield return NumberText.Format(d);
        }
    }
}
