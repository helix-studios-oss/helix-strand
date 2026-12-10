#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Modules.Save.Editing
{
    [CustomEditor(typeof(StrandSaveState))]
    internal sealed class SaveStateEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var header = S.Row();
            header.style.backgroundColor = S.Card;
            S.Radius(header.style, 6);
            S.Padding(header.style, 8, 6);
            header.style.marginTop = 2;
            header.style.marginBottom = 6;
            header.style.alignItems = Align.FlexStart;
            header.Add(StrandIcons.Badge("save", S.Hex("#16A34A"), 28));
            var texts = new VisualElement();
            texts.style.marginLeft = 8;
            texts.style.flexShrink = 1;
            texts.Add(new Label("Save State") { style = { unityFontStyleAndWeight = FontStyle.Bold } });
            texts.Add(new Label("This object goes into save files. Choose what to keep; Save game and Load game do the rest.")
                { style = { color = S.Muted, fontSize = 11, whiteSpace = WhiteSpace.Normal } });
            texts.style.flexGrow = 1;
            header.Add(texts);
            header.Add(StrandGuide.HelpButton("topic:save-games", "How saving works, with examples: open the Guide.", 18));
            root.Add(header);

            var idRow = S.Row();
            var id = new TextField("Id") { tooltip = "Links this object to its entry in save files. Keep it unique and don't change it after shipping." };
            id.BindProperty(serializedObject.FindProperty("id"));
            id.style.flexGrow = 1;
            idRow.Add(id);
            idRow.Add(new Button(() =>
            {
                Undo.RecordObject(target, "New Save State id");
                ((StrandSaveState)target).RegenerateId();
                EditorUtility.SetDirty(target);
            }) { text = "New id", tooltip = "Use after duplicating an object, so both copies save separately." });
            root.Add(idRow);

            var warning = new HelpBox("", HelpBoxMessageType.Warning);
            warning.style.display = DisplayStyle.None;
            root.Add(warning);
            root.schedule.Execute(() =>
            {
                var me = (StrandSaveState)target;
                if (me == null) return;
                int same = 0;
                foreach (var other in StrandSaveSystem.AllStates())
                    if (other != me && other.Id == me.Id) same++;
                bool show = string.IsNullOrEmpty(me.Id) || same > 0;
                warning.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                warning.text = string.IsNullOrEmpty(me.Id) ? "The id is empty, so this object is not saved." : $"{same} other object(s) use this id. Press New id on the copy.";
            }).Every(500);

            root.Add(Toggle("localVariables", "Local Variables", "Save the values of this object's Local Variables."));
            root.Add(Toggle("transformState", "Transform", "Save the position, rotation and scale."));
            root.Add(Toggle("activeState", "Active state", "Save whether the object is active, for example a collected coin that was hidden."));
            return root;
        }

        Toggle Toggle(string property, string label, string tooltip)
        {
            var toggle = new Toggle(label) { tooltip = tooltip };
            toggle.BindProperty(serializedObject.FindProperty(property));
            return toggle;
        }
    }
}
