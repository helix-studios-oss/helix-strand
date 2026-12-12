#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>The Action Set asset Inspector: its actions as a list like the Character's, and its idle gestures.</summary>
    [CustomEditor(typeof(StrandActionSet))]
    sealed class StrandActionSetEditor : UnityEditor.Editor
    {
        readonly AdvancedDropdownState picker = new AdvancedDropdownState();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("description"));
            EditorGUILayout.Space(4);
            ActionListGUI.Draw(serializedObject.FindProperty("actions"), picker);
            EditorGUILayout.Space(4);
            StrandInspector.Section(serializedObject.FindProperty("idle"));
            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed && Application.isPlaying)
                foreach (var c in StrandCharacter.Active)
                    if (c != null && c.Actions.sets.Contains((StrandActionSet)target)) c.RefreshActions();
        }
    }
}
