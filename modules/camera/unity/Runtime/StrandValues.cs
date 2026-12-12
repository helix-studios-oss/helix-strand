#nullable enable
using System;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// A number set in the Inspector: a constant, or a Strand variable read while playing (a global one, or a
    /// local one of this object or another). When the variable is missing or not a number, the constant is used.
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

        /// <summary>True when it reads a variable, so the camera reads it again every frame.</summary>
        public bool IsBound => source != Source.Constant && !string.IsNullOrEmpty(variable);

        /// <summary>The constant (and the fallback of a variable).</summary>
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

        public double Get(GameObject self)
        {
            if (!IsBound) return value;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null) return value;
            bool found = source == Source.GlobalVariable
                ? host.Variables.TryGet(VariableScope.Global, variable, out var v)
                : host.Variables.TryGet(VariableScope.Local, variable, out v, owner != null ? owner : self);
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

    /// <summary>What a shot follows or looks at: the player, this object, another object, or nothing.</summary>
    [Serializable]
    public sealed class ShotTarget
    {
        public enum Mode { None, Player, Self, Object }

        [SerializeField] Mode mode;
        [SerializeField] Transform? target;

        public ShotTarget() { }
        public ShotTarget(Mode mode) => this.mode = mode;

        /// <summary>
        /// Finds the player. The Character module sets it (the character the player controls); without it, the
        /// GameObject tagged Player.
        /// </summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static Func<GameObject?>? PlayerResolver;

        public Mode Kind { get => mode; set => mode = value; }

        public Transform? Target
        {
            get => target;
            set
            {
                target = value;
                mode = value != null ? Mode.Object : Mode.None;
            }
        }

        public static GameObject? FindPlayer()
        {
            var found = PlayerResolver?.Invoke();
            if (found != null) return found;
            var tagged = GameObject.FindWithTag("Player");
            return tagged != null ? tagged : null;
        }

        public GameObject? Resolve(GameObject self) => mode switch
        {
            Mode.Player => FindPlayer(),
            Mode.Self => self,
            Mode.Object => target != null ? target.gameObject : null,
            _ => null,
        };

        public override string ToString() => mode switch
        {
            Mode.Player => "Player",
            Mode.Self => "Self",
            Mode.Object => target != null ? target.name : "(none)",
            _ => "None",
        };
    }
}
