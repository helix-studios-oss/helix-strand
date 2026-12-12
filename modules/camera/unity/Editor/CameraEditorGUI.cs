#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>Shared drawing for the camera Inspectors: section headers, icons and the shot type picker.</summary>
    static class CameraEditorGUI
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Texture2D?> tinted = new Dictionary<string, Texture2D?>();

        public static Color IconColor => EditorGUIUtility.isProSkin ? StrandEditorStyles.BrandLight : StrandEditorStyles.Brand;

        /// <summary>The shot types the picker offers, in order.</summary>
        public static List<Type> ShotTypes() => TypeCache.GetTypesDerivedFrom<ShotType>()
            .Where(t => !t.IsAbstract && !t.IsGenericType && t.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(t => ShotType.Info(t).Order).ThenBy(t => ShotType.Info(t).Title, StringComparer.Ordinal)
            .ToList();

        /// <summary>An icon tinted for lists that draw textures as they are (the dropdown).</summary>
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

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static GUIStyle? header;
        static GUIStyle Header => header ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };


#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static GUIStyle? muted;
        public static GUIStyle Muted => muted ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { normal = { textColor = StrandEditorStyles.Muted } };

        /// <summary>
        /// A section header: a bar with an arrow, an icon and a title, and a toggle on the right when the section
        /// can be turned off. Returns true when the section is open.
        /// </summary>
        public static bool SectionHeader(string title, Texture2D? icon, SerializedProperty expanded, SerializedProperty? enabled)
        {
            EditorGUILayout.Space(2);
            var r = GUILayoutUtility.GetRect(1, 22, GUILayout.ExpandWidth(true));
            r = EditorGUI.IndentedRect(r);
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUI.DrawRect(r, hover ? StrandEditorStyles.BarHover : StrandEditorStyles.Bar);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 2, r.height), IconColor);
            var arrow = new Rect(r.x + 6, r.y + 5, 12, 12);
            Icon(arrow, StrandIcons.Get(expanded.isExpanded ? "chevron-down" : "chevron-right"), StrandEditorStyles.Muted);
            Icon(new Rect(r.x + 22, r.y + 3, 16, 16), icon, IconColor);
            var label = new Rect(r.x + 42, r.y, r.width - 70, r.height);
            GUI.Label(label, title, Header);
            if (enabled != null)
            {
                var toggle = new Rect(r.xMax - 22, r.y + 3, 16, 16);
                EditorGUI.BeginChangeCheck();
                bool on = EditorGUI.Toggle(toggle, enabled.boolValue);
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
        public static void SectionBody(SerializedProperty section, SerializedProperty? enabled)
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

        /// <summary>A whole system section: header plus body.</summary>
        public static void Section(SerializedProperty section, string? title = null)
        {
            var enabled = section.FindPropertyRelative("enabled");
            if (enabled != null && enabled.propertyType != SerializedPropertyType.Boolean) enabled = null;
            if (SectionHeader(title ?? section.displayName, SectionIcon(section), section, enabled)) SectionBody(section, enabled);
        }

        /// <summary>The icon of a type's section: the [ShotSection] of its field's type.</summary>
        public static Texture2D? SectionIcon(SerializedProperty section)
        {
            var owner = section.serializedObject.targetObject as StrandShotCamera;
            var field = owner != null ? owner.Type.GetType().GetField(section.name, global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.Instance) : null;
            var info = field != null ? (ShotSectionAttribute?)Attribute.GetCustomAttribute(field.FieldType, typeof(ShotSectionAttribute)) : null;
            return StrandIcons.Get(info?.Icon ?? "circle-dot");
        }
    }

    /// <summary>A searchable list of shot types with their icons, like a component picker.</summary>
    sealed class ShotTypeDropdown : AdvancedDropdown
    {
        sealed class Item : AdvancedDropdownItem
        {
            public Item(Type type, ShotTypeAttribute info) : base(info.Title) => Type = type;
            public Type Type { get; }
        }

        readonly Action<Type> picked;

        public ShotTypeDropdown(AdvancedDropdownState state, Action<Type> picked) : base(state)
        {
            this.picked = picked;
            minimumSize = new Vector2(260, 300);
        }

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem("Shot Type");
            foreach (var t in CameraEditorGUI.ShotTypes())
            {
                var info = ShotType.Info(t);
                root.AddChild(new Item(t, info) { icon = CameraEditorGUI.Tinted(info.Icon) });
            }
            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            if (item is Item i) picked(i.Type);
        }
    }
}
