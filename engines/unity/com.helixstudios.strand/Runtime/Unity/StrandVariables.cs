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

    /// <summary>
    /// Local Variables: values that belong to this GameObject. Every Strand Event on the object reads
    /// and writes them with scope "local". They get these first values when the object wakes up.
    /// </summary>
    [AddComponentMenu("Strand/Local Variables")]
    [DefaultExecutionOrder(-900)]
    [Icon(StrandIconPaths.Folder + "strand-local-variables.png")]
    public sealed class StrandLocalVariables : MonoBehaviour
    {
        [SerializeField] List<StrandVariable> variables = new List<StrandVariable>();

        public List<StrandVariable> Variables => variables;

        void Awake()
        {
            var host = StrandRunner.EnsureHost();
            foreach (var v in variables)
                if (!string.IsNullOrEmpty(v.name)) host.Variables.Set(VariableScope.Local, v.name, v.ToValue(), gameObject);
        }

        void OnDestroy() => StrandRunner.Host?.Variables.ForgetOwner(gameObject);

        /// <summary>The current value of a local variable of this object while playing.</summary>
        public bool TryGet(string name, out Value value)
        {
            value = Value.Null;
            var host = StrandRunner.Host;
            return host != null && host.Variables.TryGet(VariableScope.Local, name, out value, gameObject);
        }

        /// <summary>Sets a local variable of this object while playing.</summary>
        public void Set(string name, Value value) => StrandRunner.EnsureHost().Variables.Set(VariableScope.Local, name, value, gameObject);

        public void SetNumber(string name, float value) => Set(name, Value.FromNumber(value));
        public void SetText(string name, string value) => Set(name, Value.FromText(value));
        public void SetBool(string name, bool value) => Set(name, Value.FromBool(value));
    }

    /// <summary>
    /// Global Variables: values shared by every Strand Event. Keep the asset in a Resources folder:
    /// Strand loads every Global Variables asset there when Play mode starts.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Global Variables", fileName = "Global Variables", order = 10)]
    [Icon(StrandIconPaths.Folder + "strand-global-variables.png")]
    public sealed class StrandGlobalVariables : ScriptableObject
    {
        [SerializeField] List<StrandVariable> variables = new List<StrandVariable>();

        public List<StrandVariable> Variables => variables;

        internal void ApplyTo(Host host)
        {
            foreach (var v in variables)
                if (!string.IsNullOrEmpty(v.name)) host.Variables.Set(VariableScope.Global, v.name, v.ToValue());
        }

        /// <summary>The current value of a global variable while playing.</summary>
        public static bool TryGet(string name, out Value value)
        {
            value = Value.Null;
            var host = StrandRunner.Host;
            return host != null && host.Variables.TryGet(VariableScope.Global, name, out value);
        }

        /// <summary>Sets a global variable while playing.</summary>
        public static void Set(string name, Value value) => StrandRunner.EnsureHost().Variables.Set(VariableScope.Global, name, value);
    }
}
