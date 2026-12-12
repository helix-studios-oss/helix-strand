#nullable enable
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Strand.Unity.Editing;

namespace Strand.Modules.Interaction.Editing
{
    /// <summary>The Strand Interactive Inspector: its type (searchable list), the type's fields, Use, Timing and Hand Targets.</summary>
    [CustomEditor(typeof(StrandInteractive))]
    [CanEditMultipleObjects]
    sealed class StrandInteractiveEditor : UnityEditor.Editor
    {
        readonly AdvancedDropdownState pickerState = new AdvancedDropdownState();

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var typeProp = serializedObject.FindProperty("type");
            StrandInspector.TypePicker(new GUIContent("Type", "What it is to the body: a button, a switch, something to pick up…"), typeProp, typeof(InteractiveType), pickerState);
            var type = StrandInspector.ManagedType(typeProp);
            if (type != null)
            {
                StrandInspector.Description(typeProp);
                StrandInspector.Fields(typeProp);
            }
            else if (targets.Length > 1) EditorGUILayout.HelpBox("The selected interactives have different types.", MessageType.None);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("usage"));
            StrandInspector.Section(serializedObject.FindProperty("timing"));
            StrandInspector.Section(serializedObject.FindProperty("hands"));
            serializedObject.ApplyModifiedProperties();
            Hints();
            Status();
        }

        void Hints()
        {
            if (targets.Length != 1) return;
            var i = (StrandInteractive)target;
            if (i.Type is InteractivePush && !i.TryGetComponent<Collider>(out _))
                EditorGUILayout.HelpBox("A pushable needs a Collider (and a Rigidbody to stop at walls).", MessageType.Warning);
            if (i.Type is InteractiveSwitch s && s.handle == null)
                EditorGUILayout.HelpBox("Set a Handle to see the switch flip.", MessageType.Info);
            if (i.Type is InteractiveWheel w && w.wheel == null)
                EditorGUILayout.HelpBox("Set the Wheel to see it spin.", MessageType.Info);
            if (FindObjectsOfType().Length == 0)
                EditorGUILayout.HelpBox("No character can use it yet: add a Strand Interactor next to a Strand Character.", MessageType.Info);
        }

        static StrandInteractor[] FindObjectsOfType()
        {
#if UNITY_2022_2_OR_NEWER
            return UnityEngine.Object.FindObjectsByType<StrandInteractor>(FindObjectsSortMode.None);
#else
            return UnityEngine.Object.FindObjectsOfType<StrandInteractor>();
#endif
        }

        void Status()
        {
            if (!Application.isPlaying || targets.Length != 1) return;
            var i = (StrandInteractive)target;
            var item = i.Item;
            if (item == null) return;
            string text = $"{(item.Enabled ? "Enabled" : "Disabled")}, verb \"{item.VerbOrDefault}\"" +
                          (item.Kind == InteractionKind.Switch ? $", {(item.On ? "on" : "off")}" : "") +
                          (i.Carrier != null ? $"\nCarried by {i.Carrier.name}" : "");
            EditorGUILayout.HelpBox(text, MessageType.None);
        }
    }
}
