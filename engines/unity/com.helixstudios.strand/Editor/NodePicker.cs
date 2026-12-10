#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Catalog;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Unity.Editing
{
    /// <summary>A searchable dropdown listing the catalog's nodes of one kind, grouped by category.</summary>
    internal sealed class NodePicker : EditorWindow
    {
        NodeKind kind;
        Func<NodeDescriptor, bool>? filter;
        Action<NodeDescriptor>? onPick;
        ToolbarSearchField? search;
        ScrollView? list;
        readonly List<NodeDescriptor> visible = new List<NodeDescriptor>();

        public static void Show(VisualElement anchor, NodeKind kind, Func<NodeDescriptor, bool>? filter, Action<NodeDescriptor> onPick)
        {
            var picker = CreateInstance<NodePicker>();
            picker.kind = kind;
            picker.filter = filter;
            picker.onPick = onPick;
            picker.titleContent = new GUIContent("Add " + StrandEditorStyles.KindName(kind));
            picker.ShowAsDropDown(StrandEditorStyles.ToScreen(anchor), new Vector2(Mathf.Max(340, anchor.worldBound.width), 420));
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = root.style.paddingBottom = 4;
            root.style.borderLeftWidth = root.style.borderRightWidth = root.style.borderTopWidth = root.style.borderBottomWidth = 1;
            var border = StrandEditorStyles.Border;
            root.style.borderLeftColor = root.style.borderRightColor = root.style.borderTopColor = root.style.borderBottomColor = border;

            var title = new Label("Add " + StrandEditorStyles.KindName(kind));
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 4;
            root.Add(title);

            search = new ToolbarSearchField();
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(_ => Refresh());
            search.RegisterCallback<KeyDownEvent>(e =>
            {
                if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && visible.Count > 0) Pick(visible[0]);
                else if (e.keyCode == KeyCode.Escape) Close();
            }, TrickleDown.TrickleDown);
            root.Add(search);

            list = new ScrollView();
            list.style.flexGrow = 1;
            list.style.marginTop = 4;
            root.Add(list);
            Refresh();
            search.Focus();
        }

        void Refresh()
        {
            if (list == null) return;
            list.Clear();
            visible.Clear();
            string query = search?.value?.Trim().ToLowerInvariant() ?? "";
            var nodes = new List<NodeDescriptor>();
            foreach (var d in StrandCatalog.Current.All)
            {
                if (d.Kind != kind || (filter != null && !filter(d))) continue;
                if (query.Length > 0 && !Matches(d, query)) continue;
                nodes.Add(d);
            }
            nodes.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(StrandEditorStyles.Category(a), StrandEditorStyles.Category(b));
                return c != 0 ? c : string.CompareOrdinal(a.Title, b.Title);
            });

            string? category = null;
            foreach (var d in nodes)
            {
                string cat = StrandEditorStyles.Category(d);
                if (cat != category)
                {
                    category = cat;
                    var header = new Label(cat.ToUpperInvariant());
                    header.style.fontSize = 10;
                    header.style.color = StrandEditorStyles.Muted;
                    header.style.marginTop = 6;
                    header.style.marginBottom = 2;
                    header.style.paddingLeft = 4;
                    list.Add(header);
                }
                visible.Add(d);
                list.Add(Entry(d));
            }
            if (nodes.Count == 0) list.Add(new Label("No nodes match.") { style = { color = StrandEditorStyles.Muted, paddingLeft = 4 } });
        }

        VisualElement Entry(NodeDescriptor d)
        {
            var entry = new VisualElement();
            entry.style.paddingLeft = 6;
            entry.style.paddingRight = 6;
            entry.style.paddingTop = 3;
            entry.style.paddingBottom = 3;
            entry.style.borderLeftWidth = 3;
            entry.style.borderLeftColor = StrandEditorStyles.Accent(d.Kind);
            entry.style.marginBottom = 2;
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
            var title = new Label(d.Title) { style = { unityFontStyleAndWeight = FontStyle.Bold } };
            var id = new Label(d.Id) { style = { color = StrandEditorStyles.Muted, fontSize = 10 } };
            row.Add(title);
            row.Add(id);
            entry.Add(row);
            if (!string.IsNullOrEmpty(d.Description))
            {
                var description = new Label(d.Description) { style = { whiteSpace = WhiteSpace.Normal, color = StrandEditorStyles.Muted, fontSize = 11 } };
                entry.Add(description);
            }
            entry.RegisterCallback<MouseEnterEvent>(_ => entry.style.backgroundColor = StrandEditorStyles.Hover);
            entry.RegisterCallback<MouseLeaveEvent>(_ => entry.style.backgroundColor = StyleKeyword.Null);
            entry.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Pick(d); });
            return entry;
        }

        static bool Matches(NodeDescriptor d, string query)
        {
            string haystack = (d.Title + " " + d.Id + " " + d.Description + " " + StrandEditorStyles.Category(d)).ToLowerInvariant();
            foreach (var token in query.Split(' '))
                if (token.Length > 0 && haystack.IndexOf(token, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        void Pick(NodeDescriptor d)
        {
            var callback = onPick;
            onPick = null;
            Close();
            callback?.Invoke(d);
        }
    }

    internal static class StrandEditorStyles
    {
        public static bool Dark => EditorGUIUtility.isProSkin;
        public static Color Card => Dark ? new Color(0.24f, 0.24f, 0.26f) : new Color(0.86f, 0.86f, 0.88f);
        public static Color CardHeader => Dark ? new Color(0.28f, 0.28f, 0.31f) : new Color(0.80f, 0.80f, 0.83f);
        public static Color Nested => Dark ? new Color(0.20f, 0.20f, 0.22f) : new Color(0.90f, 0.90f, 0.92f);
        public static Color Border => Dark ? new Color(0.12f, 0.12f, 0.13f) : new Color(0.6f, 0.6f, 0.62f);
        public static Color Hover => Dark ? new Color(0.33f, 0.30f, 0.42f) : new Color(0.78f, 0.74f, 0.90f);
        public static Color Muted => Dark ? new Color(0.62f, 0.62f, 0.66f) : new Color(0.38f, 0.38f, 0.42f);
        public static Color Brand => new Color(0.42f, 0.30f, 0.80f);
        public static Color Running => new Color(0.30f, 0.80f, 0.45f);
        public static Color Problem => new Color(0.95f, 0.45f, 0.30f);

        public static Color Accent(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => new Color(0.95f, 0.62f, 0.25f),
            NodeKind.Instruction => new Color(0.36f, 0.58f, 0.95f),
            NodeKind.Condition => new Color(0.35f, 0.78f, 0.50f),
            _ => new Color(0.65f, 0.55f, 0.98f),
        };

        public static string KindName(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => "Trigger",
            NodeKind.Instruction => "Instruction",
            NodeKind.Condition => "Condition",
            _ => "Signal",
        };

        /// <summary>"core.control.if@1" → "Control".</summary>
        public static string Category(NodeDescriptor d)
        {
            var parts = d.Id.Split('.');
            string cat = parts.Length >= 3 ? parts[1] : parts[0];
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(cat.Replace('-', ' '));
        }

        /// <summary>"left-shift" or "seconds" → "Left shift", "Seconds".</summary>
        public static string Nicify(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            string s = name.Replace('-', ' ');
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>Converts an element's bounds to screen coordinates, for dropdown windows.</summary>
        public static Rect ToScreen(VisualElement element)
        {
            var bounds = element.worldBound;
            var window = EditorWindow.mouseOverWindow ?? EditorWindow.focusedWindow;
            var origin = window != null ? window.position.position : Vector2.zero;
            return new Rect(origin + bounds.position, bounds.size);
        }

        public static void Border4(IStyle style, float width, Color color)
        {
            style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = width;
            style.borderLeftColor = style.borderRightColor = style.borderTopColor = style.borderBottomColor = color;
        }

        public static void Radius(IStyle style, float r)
        {
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = r;
        }

        public static void Padding(IStyle style, float h, float v)
        {
            style.paddingLeft = style.paddingRight = h;
            style.paddingTop = style.paddingBottom = v;
        }
    }
}
