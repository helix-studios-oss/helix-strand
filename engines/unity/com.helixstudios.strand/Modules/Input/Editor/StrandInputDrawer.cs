#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Input.Editing
{
    /// <summary>A [StrandInput] string: the binding text, a readable name next to it, and a ▾ menu of common bindings.</summary>
    [CustomPropertyDrawer(typeof(StrandInputAttribute))]
    sealed class StrandInputDrawer : PropertyDrawer
    {
        const float Button = 20f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }
            label = EditorGUI.BeginProperty(position, label, property);
            if (string.IsNullOrEmpty(label.tooltip))
                label.tooltip = "A key, button or action: <Keyboard>/space, <Mouse>/leftButton, <Gamepad>/buttonSouth, wasd or action:Player/Jump. Separate alternatives with |. ▾ lists common ones.";
            var field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            var text = new Rect(field.x, field.y, field.width - Button - 2, field.height);
            EditorGUI.BeginChangeCheck();
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            string value = EditorGUI.DelayedTextField(text, property.stringValue);
            EditorGUI.showMixedValue = false;
            if (EditorGUI.EndChangeCheck()) property.stringValue = value;
            if (string.IsNullOrEmpty(property.stringValue) && !property.hasMultipleDifferentValues && Event.current.type == EventType.Repaint)
                GUI.Label(new Rect(text.x + 4, text.y, text.width - 4, text.height), "none", EditorStyles.centeredGreyMiniLabel);
            var button = new Rect(text.xMax + 2, field.y, Button, field.height);
            if (GUI.Button(button, new GUIContent("▾", "Pick a key, button or action"), EditorStyles.miniButton)) Menu(property, ((StrandInputAttribute)attribute).Direction);
            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        static void Menu(SerializedProperty property, bool direction)
        {
            var so = property.serializedObject;
            string path = property.propertyPath;
            string now = property.stringValue;
            var menu = new GenericMenu();
            void Set(string binding)
            {
                so.Update();
                so.FindProperty(path).stringValue = binding;
                so.ApplyModifiedProperties();
            }
            void Add(string text, string binding) => menu.AddItem(new GUIContent(text), now == binding, () => Set(binding));
            void Append(string text, string binding) => menu.AddItem(new GUIContent("Add as alternative/" + text), false,
                () => Set(string.IsNullOrEmpty(now) ? binding : now + "|" + binding));
            if (direction)
            {
                Add("WASD", "wasd");
                Add("Arrow keys", "arrows");
                Add("WASD, arrows or left stick", "wasd|arrows|<Gamepad>/leftStick");
                Add("Left stick", "<Gamepad>/leftStick");
                Add("Right stick", "<Gamepad>/rightStick");
                Add("Mouse movement", "<Mouse>/delta");
                menu.AddSeparator("");
            }
            foreach (var pair in InputBinding.Suggestions())
            {
                Add(pair.Key, pair.Value);
                Append(pair.Key, pair.Value);
            }
#if STRAND_INPUT_SYSTEM && STRAND_INPUT_ACTIONS
            var actions = UnityEngine.InputSystem.InputSystem.actions;
            if (actions != null)
                foreach (var map in actions.actionMaps)
                    foreach (var action in map.actions)
                        Add("Input Actions/" + map.name + "/" + action.name, InputBinding.ActionPrefix + map.name + "/" + action.name);
#endif
            menu.AddSeparator("");
            Add("None", "");
            menu.ShowAsContext();
        }
    }
}
