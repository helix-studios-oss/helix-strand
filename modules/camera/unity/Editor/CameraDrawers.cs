#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>
    /// A Strand Number in one line: a small button picks where the number comes from (a constant, a global
    /// variable or a local variable), then the value or the variable's name.
    /// </summary>
    [CustomPropertyDrawer(typeof(StrandNumber))]
    sealed class StrandNumberDrawer : PropertyDrawer
    {
        const float Button = 22f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            var source = property.FindPropertyRelative("source");
            var value = property.FindPropertyRelative("value");
            var variable = property.FindPropertyRelative("variable");
            var owner = property.FindPropertyRelative("owner");
            var field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            var kind = (StrandNumber.Source)source.enumValueIndex;
            var button = new Rect(field.x, field.y, Button, field.height);
            var tip = kind switch
            {
                StrandNumber.Source.GlobalVariable => "A global variable",
                StrandNumber.Source.LocalVariable => "A local variable",
                _ => "A number",
            };
            if (GUI.Button(button, new GUIContent("", tip), EditorStyles.miniButton)) Menu(property);
            var icon = kind switch
            {
                StrandNumber.Source.GlobalVariable => StrandIcons.Get("globe"),
                StrandNumber.Source.LocalVariable => StrandIcons.Get("variable"),
                _ => StrandIcons.Get("hash"),
            };
            CameraEditorGUI.Icon(new Rect(button.x + 4, button.y + 2, button.width - 8, button.height - 4), icon,
                kind == StrandNumber.Source.Constant ? StrandEditorStyles.Muted : CameraEditorGUI.IconColor);

            var rest = new Rect(field.x + Button + 2, field.y, field.width - Button - 2, field.height);
            if (kind == StrandNumber.Source.Constant)
            {
                EditorGUI.PropertyField(rest, value, GUIContent.none);
            }
            else
            {
                float second = kind == StrandNumber.Source.LocalVariable ? Mathf.Min(110f, rest.width * 0.45f) : Mathf.Min(54f, rest.width * 0.3f);
                var name = new Rect(rest.x, rest.y, rest.width - second - 2, rest.height);
                var other = new Rect(name.xMax + 2, rest.y, second, rest.height);
                EditorGUI.PropertyField(name, variable, GUIContent.none);
                if (string.IsNullOrEmpty(variable.stringValue) && !variable.hasMultipleDifferentValues)
                    GUI.Label(new Rect(name.x + 4, name.y, name.width - 4, name.height), "variable name", CameraEditorGUI.Muted);
                if (kind == StrandNumber.Source.LocalVariable)
                {
                    EditorGUI.PropertyField(other, owner, GUIContent.none);
                    if (owner.objectReferenceValue == null && !owner.hasMultipleDifferentValues && Event.current.type == EventType.Repaint)
                        GUI.Label(new Rect(other.x + 4, other.y, other.width - 22, other.height), "of this object", CameraEditorGUI.Muted);
                }
                else
                {
                    EditorGUI.PropertyField(other, value, new GUIContent("", "Used when the variable is missing or not a number."));
                }
            }
            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        static void Menu(SerializedProperty property)
        {
            var so = property.serializedObject;
            string path = property.propertyPath;
            int now = property.FindPropertyRelative("source").enumValueIndex;
            var menu = new GenericMenu();
            void Add(string text, StrandNumber.Source s) => menu.AddItem(new GUIContent(text), now == (int)s, () =>
            {
                so.Update();
                so.FindProperty(path + ".source").enumValueIndex = (int)s;
                so.ApplyModifiedProperties();
            });
            Add("Number", StrandNumber.Source.Constant);
            Add("Global variable", StrandNumber.Source.GlobalVariable);
            Add("Local variable", StrandNumber.Source.LocalVariable);
            menu.ShowAsContext();
        }
    }

    /// <summary>A shot target in one line: Player, Self, an object, or None.</summary>
    [CustomPropertyDrawer(typeof(ShotTarget))]
    sealed class ShotTargetDrawer : PropertyDrawer
    {
        static readonly GUIContent[] Modes =
        {
            new GUIContent("None", "Nothing."),
            new GUIContent("Player", "The character the player controls (else the object tagged Player)."),
            new GUIContent("Self", "This shot's own object."),
            new GUIContent("Object", "The object you pick."),
        };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            var mode = property.FindPropertyRelative("mode");
            var target = property.FindPropertyRelative("target");
            var field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            bool isObject = mode.enumValueIndex == (int)ShotTarget.Mode.Object;
            var popup = isObject ? new Rect(field.x, field.y, Mathf.Min(78f, field.width * 0.4f), field.height) : field;
            EditorGUI.BeginChangeCheck();
            EditorGUI.showMixedValue = mode.hasMultipleDifferentValues;
            int picked = EditorGUI.Popup(popup, mode.enumValueIndex, Modes);
            EditorGUI.showMixedValue = false;
            if (EditorGUI.EndChangeCheck()) mode.enumValueIndex = picked;
            if (isObject) EditorGUI.PropertyField(new Rect(popup.xMax + 2, field.y, field.width - popup.width - 2, field.height), target, GUIContent.none);
            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
}
