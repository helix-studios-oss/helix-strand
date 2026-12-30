#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Drawing shared by the Inspectors of Strand components (the Shot Camera, the Character…): foldout
    /// sections with icons, and pickers that choose a [StrandType] class for a [SerializeReference] field.
    /// </summary>
    public static class StrandInspector
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Texture2D?> tinted = new Dictionary<string, Texture2D?>();

        public static Color IconColor => EditorGUIUtility.isProSkin ? StrandEditorStyles.BrandLight : StrandEditorStyles.Brand;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static GUIStyle? header;
        static GUIStyle Header => header ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static GUIStyle? muted;

        /// <summary>Small grey wrapped text, for descriptions and hints.</summary>
        public static GUIStyle Muted => muted ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { normal = { textColor = StrandEditorStyles.Muted } };

        /// <summary>An icon tinted for lists that draw textures as they are (dropdowns).</summary>
        public static Texture2D? Tinted(string name)
        {
            string key = name + (EditorGUIUtility.isProSkin ? "/d" : "/l");
            if (tinted.TryGetValue(key, out var cached) && cached != null) return cached;
            var src = StrandIcons.Get(name);
            Texture2D? result = null;
            if (src != null)
            {
                var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(src, rt);
                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                result = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                result.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                var c = (Color32)IconColor;
                var px = result.GetPixels32();
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(c.r, c.g, c.b, px[i].a);
                result.SetPixels32(px);
                result.Apply();
            }
            tinted[key] = result;
            return result;
        }

        public static void Icon(Rect r, Texture2D? tex, Color tint)
        {
            if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true, 0, tint, 0, 0);
        }

        // ---- sections

        /// <summary>
        /// A section header: a bar with an arrow, an icon and a title, and a toggle on the right when the section
        /// can be turned off. <paramref name="expanded"/> keeps the open state. Returns true when it is open.
        /// </summary>
        public static bool SectionHeader(string title, Texture2D? icon, SerializedProperty expanded, SerializedProperty? enabled = null)
        {
            EditorGUILayout.Space(2);
            var r = GUILayoutUtility.GetRect(1, 22, GUILayout.ExpandWidth(true));
            r = EditorGUI.IndentedRect(r);
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUI.DrawRect(r, hover ? StrandEditorStyles.BarHover : StrandEditorStyles.Bar);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 2, r.height), IconColor);
            Icon(new Rect(r.x + 6, r.y + 5, 12, 12), StrandIcons.Get(expanded.isExpanded ? "chevron-down" : "chevron-right"), StrandEditorStyles.Muted);
            Icon(new Rect(r.x + 22, r.y + 3, 16, 16), icon, IconColor);
            GUI.Label(new Rect(r.x + 42, r.y, r.width - 70, r.height), title, Header);
            if (enabled != null)
            {
                var toggle = new Rect(r.xMax - 22, r.y + 3, 16, 16);
                EditorGUI.BeginChangeCheck();
                EditorGUI.showMixedValue = enabled.hasMultipleDifferentValues;
                bool on = EditorGUI.Toggle(toggle, enabled.boolValue);
                EditorGUI.showMixedValue = false;
                if (EditorGUI.EndChangeCheck()) enabled.boolValue = on;
            }
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition) &&
                (enabled == null || Event.current.mousePosition.x < r.xMax - 26))
            {
                expanded.isExpanded = !expanded.isExpanded;
                Event.current.Use();
            }
            return expanded.isExpanded;
        }

        /// <summary>Draws a section's fields (every child but "enabled"), dimmed when the section is off.</summary>
        public static void SectionBody(SerializedProperty section, SerializedProperty? enabled = null)
        {
            using (new EditorGUI.DisabledScope(enabled != null && !enabled.boolValue && !enabled.hasMultipleDifferentValues))
            {
                EditorGUI.indentLevel++;
                var it = section.Copy();
                var end = it.GetEndProperty();
                bool enter = true;
                while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
                {
                    enter = false;
                    if (it.name == "enabled") continue;
                    EditorGUILayout.PropertyField(it, true);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.Space(2);
        }

        /// <summary>A whole section: header plus body. Title and icon default to the field's [StrandSection].</summary>
        public static void Section(SerializedProperty section, string? title = null, string? icon = null)
        {
            var enabled = section.FindPropertyRelative("enabled");
            if (enabled != null && enabled.propertyType != SerializedPropertyType.Boolean) enabled = null;
            var info = SectionInfo(section);
            string text = title ?? (info != null && info.Title.Length > 0 ? info.Title : section.displayName);
            if (SectionHeader(text, StrandIcons.Get(icon ?? info?.Icon ?? "circle-dot"), section, enabled)) SectionBody(section, enabled);
        }

        /// <summary>
        /// Draws the fields of an object (a [SerializeReference] value or a plain class): class fields become
        /// sections, the rest plain fields.
        /// </summary>
        public static void Fields(SerializedProperty owner)
        {
            var it = owner.Copy();
            var end = it.GetEndProperty();
            bool enter = true;
            while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = false;
                if (IsSection(it)) Section(it.Copy());
                else EditorGUILayout.PropertyField(it, true);
            }
        }

        /// <summary>True for a field whose class (or the field itself) has [StrandSection].</summary>
        public static bool IsSection(SerializedProperty property) =>
            property.propertyType == SerializedPropertyType.Generic && !property.isArray && SectionInfo(property) != null;

        /// <summary>The [StrandSection] of a field: on the field itself, else on its class.</summary>
        public static StrandSectionAttribute? SectionInfo(SerializedProperty property)
        {
            var field = FieldOf(property);
            if (field == null) return null;
            return (StrandSectionAttribute?)Attribute.GetCustomAttribute(field, typeof(StrandSectionAttribute))
                ?? (StrandSectionAttribute?)Attribute.GetCustomAttribute(field.FieldType, typeof(StrandSectionAttribute));
        }

        /// <summary>The C# field behind a property (not inside arrays), found through [SerializeReference] values too.</summary>
        public static FieldInfo? FieldOf(SerializedProperty property)
        {
            string path = property.propertyPath;
            if (path.Contains(".Array.")) return null;
            int dot = path.LastIndexOf('.');
            Type? owner;
            if (dot < 0) owner = property.serializedObject.targetObject != null ? property.serializedObject.targetObject.GetType() : null;
            else
            {
                var parent = property.serializedObject.FindProperty(path.Substring(0, dot));
                owner = parent == null ? null
                    : parent.propertyType == SerializedPropertyType.ManagedReference ? ManagedType(parent)
                    : FieldOf(parent)?.FieldType;
            }
            string name = dot < 0 ? path : path.Substring(dot + 1);
            for (var t = owner; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        // ---- type pickers

        /// <summary>The type of a [SerializeReference] value (null when empty or mixed).</summary>
        public static Type? ManagedType(SerializedProperty property)
        {
            if (property.hasMultipleDifferentValues) return null;
            string full = property.managedReferenceFullTypename;
            if (string.IsNullOrEmpty(full)) return null;
            int space = full.IndexOf(' ');
            if (space < 0) return null;
            return Type.GetType(full.Substring(space + 1).Replace('/', '+') + ", " + full.Substring(0, space));
        }

        /// <summary>The classes the picker offers for a base type: concrete, with a parameterless constructor, in order.</summary>
        public static List<Type> TypesOf(Type baseType) => TypeCache.GetTypesDerivedFrom(baseType)
            .Where(t => !t.IsAbstract && !t.IsGenericType && t.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(t => StrandTypeAttribute.Of(t).Order).ThenBy(t => StrandTypeAttribute.Of(t).Title, StringComparer.Ordinal)
            .ToList();

        /// <summary>
        /// A row that shows the picked type's icon and name and opens a searchable list of the types that derive
        /// from <paramref name="baseType"/>. Picking one replaces the [SerializeReference] value on every selected
        /// object (with Undo) and calls <paramref name="picked"/>.
        /// </summary>
        public static void TypePicker(GUIContent label, SerializedProperty property, Type baseType, AdvancedDropdownState state, Action<Type>? picked = null)
        {
            var row = EditorGUILayout.GetControlRect(true, 24);
            var field = EditorGUI.PrefixLabel(row, label);
            var type = ManagedType(property);
            if (EditorGUI.DropdownButton(field, GUIContent.none, FocusType.Keyboard))
            {
                var so = property.serializedObject;
                string path = property.propertyPath;
                new StrandTypeDropdown(state, label.text, baseType, t =>
                {
                    SetType(so, path, t);
                    picked?.Invoke(t);
                }).Show(field);
            }
            if (Event.current.type != EventType.Repaint) return;
            var info = type != null ? StrandTypeAttribute.Of(type) : null;
            Icon(new Rect(field.x + 6, field.y + 4, 16, 16), StrandIcons.Get(info?.Icon ?? "circle-dot"), IconColor);
            string text = info?.Title ?? (property.hasMultipleDifferentValues ? "—" : "None");
            GUI.Label(new Rect(field.x + 28, field.y, field.width - 44, field.height), text, EditorStyles.boldLabel);
        }

        /// <summary>Puts a new instance of <paramref name="type"/> in a [SerializeReference] field of every target that has another type.</summary>
        public static void SetType(SerializedObject so, string path, Type type)
        {
            foreach (var target in so.targetObjects)
            {
                var one = new SerializedObject(target);
                var p = one.FindProperty(path);
                if (p == null || ManagedType(p) == type) continue;
                Undo.RecordObject(target, "Change " + p.displayName);
                p.managedReferenceValue = Activator.CreateInstance(type);
                one.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
            so.Update();
        }

        /// <summary>
        /// A list of [SerializeReference] values: one foldout per value with its type's icon, name and
        /// <paramref name="nameField"/>, its settings, and an Add button with a searchable list of the types that derive
        /// from <paramref name="baseType"/>. <paramref name="noun"/>: what one of them is called ("Action").
        /// </summary>
        public static void TypeList(SerializedProperty list, Type baseType, string noun, string nameField, AdvancedDropdownState state)
        {
            int remove = -1, up = -1;
            for (int i = 0; i < list.arraySize; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                var type = ManagedType(element);
                var info = type != null ? StrandTypeAttribute.Of(type) : null;
                string id = element.FindPropertyRelative(nameField)?.stringValue ?? "";
                string title = (info?.Title ?? "Empty") + (id.Length > 0 ? "  ·  " + id : "");
                if (!SectionHeader(title, StrandIcons.Get(info?.Icon ?? "circle-dot"), element)) continue;
                EditorGUI.indentLevel++;
                Description(element);
                if (type != null) Fields(element);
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

            if (list.arraySize == 0) EditorGUILayout.LabelField("Nothing here yet.", Muted);
            var row = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false, 24));
            if (GUI.Button(row, new GUIContent("  Add " + noun, Tinted("plus"))))
            {
                var so = list.serializedObject;
                string path = list.propertyPath;
                new StrandTypeDropdown(state, noun, baseType, t =>
                {
                    so.Update();
                    var p = so.FindProperty(path);
                    Undo.RecordObjects(so.targetObjects, "Add " + noun);
                    p.arraySize++;
                    var added = p.GetArrayElementAtIndex(p.arraySize - 1);
                    added.managedReferenceValue = Activator.CreateInstance(t);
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

        /// <summary>The picked type's description, in small grey text.</summary>
        public static void Description(SerializedProperty property)
        {
            var type = ManagedType(property);
            if (type == null) return;
            var info = StrandTypeAttribute.Of(type);
            if (info.Description.Length > 0) EditorGUILayout.LabelField(info.Description, Muted);
        }
    }

    /// <summary>A searchable list of [StrandType] classes with their icons, like the Add Component list.</summary>
    public sealed class StrandTypeDropdown : AdvancedDropdown
    {
        sealed class Item : AdvancedDropdownItem
        {
            public Item(Type type, StrandTypeAttribute info) : base(info.Title) => Type = type;
            public Type Type { get; }
        }

        readonly string title;
        readonly Type baseType;
        readonly Action<Type> picked;

        public StrandTypeDropdown(AdvancedDropdownState state, string title, Type baseType, Action<Type> picked) : base(state)
        {
            this.title = title;
            this.baseType = baseType;
            this.picked = picked;
            minimumSize = new Vector2(260, 300);
        }

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem(title);
            foreach (var t in StrandInspector.TypesOf(baseType))
            {
                var info = StrandTypeAttribute.Of(t);
                root.AddChild(new Item(t, info) { icon = StrandInspector.Tinted(info.Icon) });
            }
            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            if (item is Item i) picked(i.Type);
        }
    }
}
