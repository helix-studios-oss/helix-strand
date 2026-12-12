#nullable enable
using System;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// A number set in the Inspector: a constant, or a Strand variable read while playing (a global one, or a
    /// local one of this object or another). When the variable is missing or not a number, the constant is used.
    /// Modules read bound numbers again every frame, so changing the variable changes the setting.
    /// </summary>
    [Serializable]
    public sealed class StrandNumber
    {
        public enum Source { Constant, GlobalVariable, LocalVariable }

        [SerializeField] Source source = Source.Constant;
        [SerializeField] float value;
        [SerializeField] string variable = "";
        [Tooltip("Local variable: whose. Empty: this object.")]
        [SerializeField] GameObject? owner;

        public StrandNumber() { }
        public StrandNumber(float value) => this.value = value;

        /// <summary>True when it reads a variable.</summary>
        public bool IsBound => source != Source.Constant && !string.IsNullOrEmpty(variable);

        public Source From => source;

        public string Variable => variable;

        /// <summary>The constant (and the fallback of a variable). Setting it makes the number a constant.</summary>
        public float Constant
        {
            get => value;
            set
            {
                source = Source.Constant;
                this.value = value;
            }
        }

        public void BindGlobal(string name, float fallback)
        {
            source = Source.GlobalVariable;
            variable = name;
            value = fallback;
        }

        public void BindLocal(string name, float fallback, GameObject? of = null)
        {
            source = Source.LocalVariable;
            variable = name;
            value = fallback;
            owner = of;
        }

        /// <summary>The number now; <paramref name="self"/> owns local variables when no owner is set.</summary>
        public double Get(GameObject? self)
        {
            if (!IsBound) return value;
            var host = StrandRunner.Host;
            if (host == null) return value;
            object? whose = owner != null ? owner : self;
            Value v = default;
            bool found = source == Source.GlobalVariable
                ? host.Variables.TryGet(VariableScope.Global, variable, out v)
                : whose != null && host.Variables.TryGet(VariableScope.Local, variable, out v, whose);
            return found && v.Kind == ValueKind.Number ? v.AsNumber : value;
        }

        public override string ToString() => source switch
        {
            Source.GlobalVariable => "global " + variable,
            Source.LocalVariable => "local " + variable,
            _ => value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        public static implicit operator StrandNumber(float v) => new StrandNumber(v);
    }
}
