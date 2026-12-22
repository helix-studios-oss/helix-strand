#nullable enable
using System;
using System.Collections.Generic;
using Strand.Runtime;
using Strand.Values;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>Shared UI of the Local Variables and Global Variables Inspectors: typed rows plus live values in Play mode.</summary>
    internal static class VariablesUI
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] TypeIcons = { "hash", "type", "toggle-right", "move", "move-3d", "box", "list-ordered" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] TypeColors = { "#38BDF8", "#FCD34D", "#4ADE80", "#F472B6", "#C084FC", "#FB923C", "#2DD4BF" };

        public static VisualElement Header(string badgeIcon, string badgeColor, string title, string text, string? guidePage = null)
        {
            var box = S.Row();
            box.style.backgroundColor = S.Card;
            S.Radius(box.style, 6);
            S.Padding(box.style, 8, 6);
            box.style.marginTop = 2;
            box.style.marginBottom = 6;
            box.style.alignItems = Align.FlexStart;
            box.Add(StrandIcons.Badge(badgeIcon, S.Hex(badgeColor), 28));
            var texts = new VisualElement();
            texts.style.marginLeft = 8;
            texts.style.flexShrink = 1;
            var t = new Label(title);
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            texts.Add(t);
            var d = new Label(text);
            d.style.color = S.Muted;
            d.style.fontSize = 11;
            d.style.whiteSpace = WhiteSpace.Normal;
            texts.Add(d);
            texts.style.flexGrow = 1;
            box.Add(texts);
            if (guidePage != null) box.Add(StrandGuide.HelpButton(guidePage, "How variables work, with examples: open the Guide.", 18));
            return box;
        }

        /// <param name="live">Reads a variable's current value while playing; null when it has none.</param>
        public static VisualElement List(SerializedObject so, Func<string, Value?> live)
        {
            var root = new VisualElement();
            var listProp = so.FindProperty("variables");
            var rows = new VisualElement();
            root.Add(rows);
            var liveLabels = new List<KeyValuePair<string, Label>>();

            void Rebuild()
            {
                so.Update();
                rows.Clear();
                liveLabels.Clear();
                var names = new HashSet<string>();
                for (int i = 0; i < listProp.arraySize; i++)
                {
                    var item = listProp.GetArrayElementAtIndex(i);
                    string name = item.FindPropertyRelative("name").stringValue;
                    rows.Add(Row(so, listProp, i, Rebuild, liveLabels, duplicate: !string.IsNullOrEmpty(name) && !names.Add(name)));
                }
                if (listProp.arraySize == 0)
                {
                    var empty = new Label("No variables yet. Add one below; Events read it with a Variable Signal and change it with Set variable.");
                    empty.style.color = S.Muted;
                    empty.style.whiteSpace = WhiteSpace.Normal;
                    empty.style.fontSize = 11;
                    empty.style.marginBottom = 4;
                    rows.Add(empty);
                }
            }

            Rebuild();
            root.Add(AddBar(so, listProp, Rebuild));
            root.schedule.Execute(() =>
            {
                foreach (var pair in liveLabels)
                {
                    var value = Application.isPlaying ? live(pair.Key) : null;
                    pair.Value.style.display = value.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
                    if (value.HasValue) pair.Value.text = "● " + StrandVariable.Describe(value.Value);
                }
            }).Every(250);
            return root;
        }

        static VisualElement Row(SerializedObject so, SerializedProperty listProp, int index, Action rebuild, List<KeyValuePair<string, Label>> liveLabels, bool duplicate)
        {
            var item = listProp.GetArrayElementAtIndex(index);
            var nameProp = item.FindPropertyRelative("name");
            var typeProp = item.FindPropertyRelative("type");
            int type = Mathf.Clamp(typeProp.enumValueIndex, 0, TypeIcons.Length - 1);

            var card = new VisualElement();
            card.style.backgroundColor = S.Card;
            S.Radius(card.style, 5);
            S.Padding(card.style, 6, 4);
            card.style.marginBottom = 3;
            if (duplicate)
            {
                card.style.borderRightWidth = 3;
                card.style.borderRightColor = S.Problem;
                card.tooltip = "Two variables have this name; only the last one counts.";
            }

            var top = S.Row();
            var icon = StrandIcons.Image(TypeIcons[type], S.ForTheme(S.Hex(TypeColors[type])), 15);
            icon.style.marginRight = 6;
            top.Add(icon);
            var name = new TextField { isDelayed = true, tooltip = "The variable's name, as Events write it." };
            name.BindProperty(nameProp);
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            string boundName = nameProp.stringValue;
            name.RegisterValueChangedCallback(e =>
            {
                // Binding also sends a change when it first fills the field: only a real rename rebuilds.
                if (e.newValue == boundName) return;
                boundName = e.newValue;
                // Rebuild later (not inside the field's own event), and not at all once the Inspector has
                // moved on to something else: its SerializedObject is gone by then.
                EditorApplication.delayCall += () => { if (name.panel != null) rebuild(); };
            });
            top.Add(name);
            var typeNames = new List<string> { "Number", "Text", "Bool", "Vector2", "Vector3", "Object", "List" };
            var typeField = new DropdownField(typeNames, type) { tooltip = "The variable's type. Events can't assign a value of another type." };
            typeField.style.width = 82;
            typeField.style.flexShrink = 0;
            typeField.RegisterValueChangedCallback(e =>
            {
                so.Update();
                typeProp.enumValueIndex = typeNames.IndexOf(e.newValue);
                so.ApplyModifiedProperties();
                rebuild();
            });
            top.Add(typeField);
            top.Add(S.IconButton("minus", "Remove this variable", () =>
            {
                so.Update();
                listProp.DeleteArrayElementAtIndex(index);
                so.ApplyModifiedProperties();
                rebuild();
            }));
            card.Add(top);

            var bottom = S.Row();
            bottom.style.marginTop = 3;
            bottom.style.paddingLeft = 21;
            var valueLabel = new Label("First value");
            valueLabel.style.color = S.Muted;
            valueLabel.style.fontSize = 11;
            valueLabel.style.width = 70;
            bottom.Add(valueLabel);
            VisualElement field = type switch
            {
                0 => Bound(new DoubleField { isDelayed = true }, item.FindPropertyRelative("number")),
                1 => Bound(new TextField { isDelayed = true }, item.FindPropertyRelative("text")),
                2 => Bound(new Toggle(), item.FindPropertyRelative("flag")),
                3 => Vector2Bound(so, item.FindPropertyRelative("vector")),
                4 => Bound(new Vector3Field(), item.FindPropertyRelative("vector")),
                5 => Bound(new ObjectField { objectType = typeof(UnityEngine.Object), allowSceneObjects = !EditorUtility.IsPersistent(so.targetObject) },
                    item.FindPropertyRelative("reference")),
                _ => ItemsField(item.FindPropertyRelative("items")),
            };
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            bottom.Add(field);
            var liveChip = S.Chip("", S.Running);
            liveChip.tooltip = "Current value while playing.";
            liveChip.style.display = DisplayStyle.None;
            bottom.Add(liveChip);
            liveLabels.Add(new KeyValuePair<string, Label>(nameProp.stringValue, liveChip));
            card.Add(bottom);
            return card;
        }

        static VisualElement Bound<T>(BaseField<T> field, SerializedProperty prop)
        {
            field.BindProperty(prop);
            return field;
        }

        static VisualElement ItemsField(SerializedProperty items)
        {
            var field = new PropertyField(items, "Objects") { tooltip = "The list's first items. Events add, remove and sort items while playing." };
            field.BindProperty(items);
            return field;
        }

        static VisualElement Vector2Bound(SerializedObject so, SerializedProperty vector)
        {
            var field = new Vector2Field { value = vector.vector3Value };
            field.RegisterValueChangedCallback(e =>
            {
                so.Update();
                vector.vector3Value = new Vector3(e.newValue.x, e.newValue.y, 0);
                so.ApplyModifiedProperties();
            });
            return field;
        }

        static VisualElement AddBar(SerializedObject so, SerializedProperty listProp, Action rebuild)
        {
            var bar = S.Row();
            bar.style.height = 26;
            S.Radius(bar.style, 5);
            S.Border4(bar.style, 1, S.Border);
            bar.style.paddingLeft = 8;
            bar.style.marginTop = 1;
            S.Hoverable(bar, S.Bar, S.BarHover);
            bar.Add(StrandIcons.Image("plus", S.Hex("#60A5FA"), 14));
            var label = new Label("Add Variable…") { pickingMode = PickingMode.Ignore };
            label.style.marginLeft = 6;
            label.style.color = S.Muted;
            bar.Add(label);
            bar.RegisterCallback<MouseDownEvent>(e =>
            {
                if (e.button != 0) return;
                var menu = new GenericMenu();
                string[] names = { "Number", "Text", "Bool", "Vector2", "Vector3", "Object", "List" };
                for (int t = 0; t < names.Length; t++)
                {
                    int type = t;
                    menu.AddItem(new GUIContent(names[t]), false, () =>
                    {
                        so.Update();
                        int i = listProp.arraySize;
                        listProp.InsertArrayElementAtIndex(i);
                        var item = listProp.GetArrayElementAtIndex(i);
                        item.FindPropertyRelative("name").stringValue = UniqueName(listProp, names[type] == "Bool" ? "flag" : names[type] == "Text" ? "text" : names[type] == "Object" ? "target" : names[type] == "List" ? "list" : "value");
                        item.FindPropertyRelative("type").enumValueIndex = type;
                        item.FindPropertyRelative("number").doubleValue = 0;
                        item.FindPropertyRelative("text").stringValue = "";
                        item.FindPropertyRelative("flag").boolValue = false;
                        item.FindPropertyRelative("vector").vector3Value = Vector3.zero;
                        item.FindPropertyRelative("reference").objectReferenceValue = null;
                        item.FindPropertyRelative("items").arraySize = 0;
                        so.ApplyModifiedProperties();
                        rebuild();
                    });
                }
                menu.DropDown(bar.worldBound);
            });
            return bar;
        }

        static string UniqueName(SerializedProperty listProp, string stem)
        {
            var used = new HashSet<string>();
            for (int i = 0; i < listProp.arraySize; i++) used.Add(listProp.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue);
            if (!used.Contains(stem)) return stem;
            for (int n = 2; ; n++) if (!used.Contains(stem + n)) return stem + n;
        }
    }

    [CustomEditor(typeof(StrandLocalVariables))]
    internal sealed class LocalVariablesEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(VariablesUI.Header("variable", "#3B82F6", "Local Variables",
                "Values that belong to this object. Every Strand Event on it reads and writes them with scope Local; each copy of the object has its own.", "topic:variables"));
            var component = (StrandLocalVariables)target;
            root.Add(VariablesUI.List(serializedObject, name => component.TryGet(name, out var v) ? v : (Value?)null));
            return root;
        }
    }

    [CustomEditor(typeof(StrandGlobalVariables))]
    internal sealed class GlobalVariablesEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(VariablesUI.Header("globe", "#6366F1", "Global Variables",
                "Values shared by every Strand Event in the game: score, coins, settings. Strand loads this asset when Play mode starts.", "topic:variables"));
            string path = AssetDatabase.GetAssetPath(target);
            if (!path.Contains("/Resources/"))
            {
                var help = new HelpBox("Strand only finds Global Variables assets inside a Resources folder.", HelpBoxMessageType.Warning);
                root.Add(help);
                root.Add(new Button(() =>
                {
                    if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                    string error = AssetDatabase.MoveAsset(path, "Assets/Resources/" + System.IO.Path.GetFileName(path));
                    if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[Strand] " + error);
                }) { text = "Move into Assets/Resources" });
            }
            root.Add(VariablesUI.List(serializedObject, name => StrandGlobalVariables.TryGet(name, out var v) ? v : (Value?)null));
            return root;
        }
    }
}
