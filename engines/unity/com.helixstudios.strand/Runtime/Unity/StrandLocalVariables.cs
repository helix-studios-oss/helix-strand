#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;

namespace Strand.Unity
{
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
                if (!string.IsNullOrEmpty(v.name)) host.Variables.Set(VariableScope.Local, v.name, v.ToValue(host), gameObject);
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
}
