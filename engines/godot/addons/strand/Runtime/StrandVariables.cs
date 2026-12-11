#nullable enable
using Godot;
using Strand.Runtime;
using Strand.Values;

namespace Strand.GodotEngine
{
    /// <summary>
    /// Variables with their first values. Local: they belong to this node's parent, and every Event on
    /// that node reads and writes them with scope "local"; they are set when the parent enters the
    /// game. Global: values shared by every Event, set the first time (a scene loaded again keeps
    /// what the game changed). Each value's type gives the variable's type: a number, text, a bool, a
    /// Vector2 or a Vector3.
    /// </summary>
    [GlobalClass, Icon("res://addons/strand/icons/strand-variables.svg")]
    public partial class StrandVariables : Node
    {
        public enum VariableScope { Local, Global }

        [Export] public VariableScope Scope { get; set; } = VariableScope.Local;

        [Export] public Godot.Collections.Dictionary<string, Variant> Variables { get; set; } = new Godot.Collections.Dictionary<string, Variant>();

        Node? owner;

        public override void _EnterTree()
        {
            if (Godot.Engine.IsEditorHint()) return;
            var host = StrandRunner.EnsureHost();
            if (Scope == VariableScope.Global)
            {
                foreach (var pair in Variables)
                {
                    if (pair.Key.Length == 0 || host.Variables.TryGet(Runtime.VariableScope.Global, pair.Key, out _)) continue;
                    var value = StrandVariants.ToValue(pair.Value);
                    if (!value.IsNull) host.Variables.Set(Runtime.VariableScope.Global, pair.Key, value);
                }
                return;
            }
            if (owner != null) return; // only the first time; moving the node keeps the values
            owner = GetParent();
            foreach (var pair in Variables)
            {
                var value = StrandVariants.ToValue(pair.Value);
                if (pair.Key.Length > 0 && !value.IsNull) host.Variables.Set(Runtime.VariableScope.Local, pair.Key, value, owner);
            }
        }

        public override void _Notification(int what)
        {
            if ((long)what == NotificationPredelete && owner != null && !Godot.Engine.IsEditorHint())
                StrandRunner.Host?.Variables.ForgetOwner(owner);
        }

        /// <summary>The current value of a variable of this scope (of the parent node, for Local).</summary>
        public bool TryGetValue(string name, out Value value)
        {
            value = Value.Null;
            var host = StrandRunner.Host;
            if (host == null) return false;
            return Scope == VariableScope.Global
                ? host.Variables.TryGet(Runtime.VariableScope.Global, name, out value)
                : host.Variables.TryGet(Runtime.VariableScope.Local, name, out value, GetParent());
        }

        /// <summary>Sets a variable of this scope while the game runs.</summary>
        public void SetValue(string name, Value value)
        {
            var host = StrandRunner.EnsureHost();
            if (Scope == VariableScope.Global) host.Variables.Set(Runtime.VariableScope.Global, name, value);
            else host.Variables.Set(Runtime.VariableScope.Local, name, value, GetParent());
        }

        /// <summary>The value of a global variable as a Godot value (for GDScript and C# game code).</summary>
        public static Variant GetGlobal(string name) =>
            StrandRunner.Host is { } host && host.Variables.TryGet(Runtime.VariableScope.Global, name, out var v) ? StrandVariants.ToVariant(v) : default;

        /// <summary>Sets a global variable from a Godot value.</summary>
        public static void SetGlobal(string name, Variant value) =>
            StrandRunner.EnsureHost().Variables.Set(Runtime.VariableScope.Global, name, StrandVariants.ToValue(value));
    }
}
