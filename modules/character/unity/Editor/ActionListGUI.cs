#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;

namespace Strand.Modules.Character.Editing
{
    /// <summary>
    /// Draws a list of character actions ([SerializeReference] CharacterActionType) like Game Creator's lists:
    /// one foldout per action with its type's icon, name and id, its settings, and an Add Action button with a
    /// searchable list of the action types.
    /// </summary>
    static class ActionListGUI
    {
        public static void Draw(SerializedProperty list, AdvancedDropdownState state) =>
            StrandInspector.TypeList(list, typeof(CharacterActionType), "Action", "id", state);

        /// <summary>The ids of the actions of a character (its sets and its own).</summary>
        public static List<string> IdsOf(StrandCharacter? character)
        {
            var ids = new List<string>();
            if (character == null) return ids;
            foreach (var a in character.Actions.All())
                if (!string.IsNullOrEmpty(a.id) && !ids.Contains(a.id)) ids.Add(a.id);
            return ids;
        }
    }
}
