#nullable enable
using Godot;

namespace Strand.Modules.Save
{
    /// <summary>
    /// Save State: marks the node above it (its parent) as part of save files. Choose what to keep: the
    /// node's Local Variables, its position, rotation and scale, and whether it is active. The id links
    /// the node to its entry in the file; left empty, it is the node's path in the scene.
    /// </summary>
    [GlobalClass, Icon("res://addons/strand/icons/strand-save-state.svg")]
    public partial class StrandSaveState : Node
    {
        public const string Group = "strand_save_state";

        /// <summary>The node's key in save files. Empty: its path in the scene, such as "Level/Key".</summary>
        [Export] public string Id { get; set; } = "";

        [Export] public bool LocalVariables { get; set; } = true;

        [Export] public bool TransformState { get; set; }

        [Export] public bool ActiveState { get; set; }

        /// <summary>The node whose state is saved: the parent.</summary>
        public Node? Subject => GetParent();

        /// <summary>The key of this node in save files.</summary>
        public string Key
        {
            get
            {
                if (Id.Length > 0) return Id;
                var subject = Subject;
                if (subject == null || !subject.IsInsideTree()) return "";
                var scene = subject.GetTree().CurrentScene;
                return scene != null && (scene == subject || scene.IsAncestorOf(subject))
                    ? scene.GetPathTo(subject).ToString()
                    : subject.GetPath().ToString();
            }
        }

        public override void _EnterTree() => AddToGroup(Group);
    }
}
