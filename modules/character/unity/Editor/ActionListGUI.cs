#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>
    /// Draws a list of character actions ([SerializeReference] CharacterActionType) like Game Creator's lists:
    /// one foldout per action with its type's icon, name and id, its settings, and an Add Action button with a
    /// searchable list of the action types.
    /// </summary>
    static class ActionListGUI
    {
        public static void Draw(SerializedProperty list, AdvancedDropdownState state)
        {
            int remove = -1, up = -1;
            for (int i = 0; i < list.arraySize; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                var type = StrandInspector.ManagedType(element);
                var info = type != null ? StrandTypeAttribute.Of(type) : null;
                string id = element.FindPropertyRelative("id")?.stringValue ?? "";
                string title = (info?.Title ?? "Empty") + (id.Length > 0 ? "  ·  " + id : "");
                if (!StrandInspector.SectionHeader(title, StrandIcons.Get(info?.Icon ?? "circle-dot"), element)) continue;
                EditorGUI.indentLevel++;
                StrandInspector.Description(element);
                if (type != null) StrandInspector.Fields(element);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button(new GUIContent("Move Up"), EditorStyles.miniButtonLeft, GUILayout.Width(70))) up = i;
                    if (GUILayout.Button(new GUIContent("Remove"), EditorStyles.miniButtonRight, GUILayout.Width(70))) remove = i;
                }
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }

            if (list.arraySize == 0) EditorGUILayout.LabelField("No actions yet.", StrandInspector.Muted);
            var row = EditorGUILayout.GetControlRect(false, 24);
            row = EditorGUI.IndentedRect(row);
            if (GUI.Button(row, new GUIContent("  Add Action", StrandInspector.Tinted("plus"))))
            {
                var so = list.serializedObject;
                string path = list.propertyPath;
                new StrandTypeDropdown(state, "Action", typeof(CharacterActionType), t =>
                {
                    so.Update();
                    var p = so.FindProperty(path);
                    Undo.RecordObjects(so.targetObjects, "Add Action");
                    p.arraySize++;
                    var added = p.GetArrayElementAtIndex(p.arraySize - 1);
                    added.managedReferenceValue = System.Activator.CreateInstance(t);
                    added.isExpanded = true;
                    so.ApplyModifiedProperties();
                }).Show(row);
            }

            if (remove >= 0)
            {
                list.GetArrayElementAtIndex(remove).managedReferenceValue = null;
                list.DeleteArrayElementAtIndex(remove);
            }
            else if (up > 0) list.MoveArrayElement(up, up - 1);
        }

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
