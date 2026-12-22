#nullable enable
using System.Globalization;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// Ties a UI control to a Strand variable, both ways: moving the control changes the variable, and an
    /// Event that changes the variable moves the control. Works with a Slider (number), Toggle (bool),
    /// Dropdown (the chosen option's number, from 0, or its text) and Input Field (text, or a number when
    /// the variable holds one), from uGUI or TextMeshPro. Options menus need no Events at all.
    /// </summary>
    [AddComponentMenu("Strand/Bound Control")]
    public sealed class StrandBoundControl : MonoBehaviour
    {
        public enum Scope { Global, Local }

        [Tooltip("Global: a Global Variable. Local: a Local Variable of the Owner.")]
        [SerializeField] Scope scope = Scope.Global;
        [Tooltip("The variable's name.")]
        [SerializeField] string variable = "";
        [Tooltip("Local only: the object whose Local Variables it uses. Empty: this object.")]
        [SerializeField] GameObject? owner;
        [Tooltip("Dropdown only: the variable holds the option's text instead of its number.")]
        [SerializeField] bool optionText;

        Component? control;
        Value lastControl, lastVariable;
        bool started;

        void OnEnable() => started = false;

        void Update()
        {
            var host = StrandRunner.Host;
            if (host == null || string.IsNullOrEmpty(variable)) return;
            control ??= FindControl();
            if (control == null) return;

            var vars = host.Variables;
            var varScope = scope == Scope.Local ? VariableScope.Local : VariableScope.Global;
            object? who = scope == Scope.Local ? (owner != null ? owner : gameObject) : null;
            vars.TryGet(varScope, variable, out var current, who);
            var shown = Read(control);

            if (!started)
            {
                started = true;
                if (!current.IsNull) Write(control, current);
                else Store(host, varScope, who, current, shown);
                lastControl = Read(control);
                lastVariable = vars.TryGet(varScope, variable, out var now, who) ? now : Value.Null;
                return;
            }
            if (shown != lastControl)
            {
                Store(host, varScope, who, current, shown);
                lastControl = shown;
                vars.TryGet(varScope, variable, out lastVariable, who);
            }
            else if (current != lastVariable)
            {
                Write(control, current);
                lastControl = Read(control);
                lastVariable = current;
            }
        }

        void Store(Host host, VariableScope varScope, object? who, Value current, Value shown)
        {
            // Keep the variable's type: an Input Field over a number variable writes a number.
            if (current.Kind == ValueKind.Number && shown.Kind == ValueKind.Text)
            {
                if (!double.TryParse(shown.AsText, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return;
                shown = Value.FromNumber(n);
            }
            if (!current.IsNull && current.TypeName != shown.TypeName) return;
            host.Variables.Set(varScope, variable, shown, who);
        }

        Component? FindControl()
        {
            foreach (var c in GetComponents<Component>())
            {
#if STRAND_UGUI
                if (c is UnityEngine.UI.Slider || c is UnityEngine.UI.Toggle || c is UnityEngine.UI.Dropdown || c is UnityEngine.UI.InputField) return c;
#endif
                var type = c.GetType().Name;
                if (type == "TMP_InputField" || type == "TMP_Dropdown") return c;
            }
            Debug.LogWarning($"[Strand] Bound Control on {name}: add it next to a Slider, Toggle, Dropdown or Input Field.", this);
            enabled = false;
            return null;
        }

        Value Read(Component c)
        {
            switch (c)
            {
#if STRAND_UGUI
                case UnityEngine.UI.Slider s: return Value.FromNumber(s.value);
                case UnityEngine.UI.Toggle t: return Value.FromBool(t.isOn);
                case UnityEngine.UI.Dropdown d:
                    return optionText ? Value.FromText(d.value >= 0 && d.value < d.options.Count ? d.options[d.value].text : "") : Value.FromNumber(d.value);
                case UnityEngine.UI.InputField f: return Value.FromText(f.text);
#endif
            }
            // TextMeshPro, by reflection so Strand needs no package.
            var type = c.GetType();
            if (type.Name == "TMP_InputField") return Value.FromText(type.GetProperty("text")?.GetValue(c) as string ?? "");
            int index = type.GetProperty("value")?.GetValue(c) is int i ? i : 0;
            if (!optionText) return Value.FromNumber(index);
            var options = type.GetProperty("options")?.GetValue(c) as System.Collections.IList;
            var option = options != null && index >= 0 && index < options.Count ? options[index] : null;
            return Value.FromText(option?.GetType().GetProperty("text")?.GetValue(option) as string ?? "");
        }

        void Write(Component c, Value v)
        {
            switch (c)
            {
#if STRAND_UGUI
                case UnityEngine.UI.Slider s: if (v.Kind == ValueKind.Number) s.SetValueWithoutNotify((float)v.AsNumber); return;
                case UnityEngine.UI.Toggle t: if (v.Kind == ValueKind.Bool) t.SetIsOnWithoutNotify(v.AsBool); return;
                case UnityEngine.UI.Dropdown d:
                    int at = optionText ? d.options.FindIndex(o => o.text == v.ToText()) : v.Kind == ValueKind.Number ? (int)v.AsNumber : -1;
                    if (at >= 0 && at < d.options.Count) d.SetValueWithoutNotify(at);
                    return;
                case UnityEngine.UI.InputField f: if (!f.isFocused) f.SetTextWithoutNotify(Text(v)); return;
#endif
            }
            var type = c.GetType();
            if (type.Name == "TMP_InputField")
            {
                if (type.GetProperty("isFocused")?.GetValue(c) is true) return;
                type.GetMethod("SetTextWithoutNotify", new[] { typeof(string) })?.Invoke(c, new object[] { Text(v) });
                return;
            }
            int index = -1;
            if (!optionText && v.Kind == ValueKind.Number) index = (int)v.AsNumber;
            else if (optionText && type.GetProperty("options")?.GetValue(c) is System.Collections.IList options)
                for (int k = 0; k < options.Count; k++)
                    if (options[k]?.GetType().GetProperty("text")?.GetValue(options[k]) as string == v.ToText()) { index = k; break; }
            if (index >= 0) type.GetMethod("SetValueWithoutNotify", new[] { typeof(int) })?.Invoke(c, new object[] { index });
        }

        static string Text(Value v) => v.Kind == ValueKind.Number ? v.AsNumber.ToString(CultureInfo.InvariantCulture) : v.ToText();
    }
}
