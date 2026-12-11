#if TOOLS
#nullable enable
using Godot;

namespace Strand.GodotEngine.Editing
{
    /// <summary>Shows the sentence editor at the top of a Strand Event's Inspector and hides its raw Document text.</summary>
    [Tool]
    public partial class StrandInspectorPlugin : EditorInspectorPlugin
    {
        public override bool _CanHandle(GodotObject @object) => StrandEditorTheme.HasScript(@object, "StrandEvent");

        public override void _ParseBegin(GodotObject @object)
        {
            if (@object is Node node) AddCustomControl(new StrandEventEditor().Setup(node));
        }

        public override bool _ParseProperty(GodotObject @object, Variant.Type type, string name, PropertyHint hintType, string hintString,
            PropertyUsageFlags usageFlags, bool wide) => name == "Document";
    }
}
#endif
