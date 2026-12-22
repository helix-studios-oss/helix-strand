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
                if (!string.IsNullOrEmpty(v.name)) host.Variables.Set(VariableScope.Global, v.name, v.ToValue(host));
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
