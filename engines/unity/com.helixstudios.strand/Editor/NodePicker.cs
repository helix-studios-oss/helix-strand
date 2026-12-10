#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// A searchable dropdown of the catalog's nodes of one kind, grouped by module and category, with
    /// icons and descriptions. Recently used nodes come first. Arrow keys move, Enter picks.
    /// </summary>
    internal sealed class NodePicker : EditorWindow
    {
        const int RecentCount = 5;

        NodeKind kind;
        Func<NodeDescriptor, bool>? filter;
        Action<NodeDescriptor>? onPick;
        ToolbarSearchField? search;
        ScrollView? list;
        readonly List<NodeDescriptor> visible = new List<NodeDescriptor>();
        readonly List<VisualElement> rows = new List<VisualElement>();
        int selected;

        public static void Show(VisualElement anchor, NodeKind kind, Func<NodeDescriptor, bool>? filter, Action<NodeDescriptor> onPick)
        {
            var picker = CreateInstance<NodePicker>();
            picker.kind = kind;
            picker.filter = filter;
            picker.onPick = onPick;
            picker.titleContent = new GUIContent("Add " + S.KindName(kind));
            picker.ShowAsDropDown(S.ToScreen(anchor), new Vector2(Mathf.Max(360, anchor.worldBound.width), 460));
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.backgroundColor = S.Dark ? S.Hex("#232327") : S.Hex("#F4F4F8");
            S.Border4(root.style, 1, S.Border);
            S.Padding(root.style, 6, 6);

            var title = S.Row();
            title.Add(StrandIcons.Image(S.KindIcon(kind), S.Accent(kind), 15));
            var label = new Label("Add " + S.KindName(kind));
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginLeft = 6;
            title.Add(label);
            title.style.marginBottom = 5;
            title.style.flexShrink = 0;
            root.Add(title);

            search = new ToolbarSearchField();
            search.style.width = StyleKeyword.Auto;
            search.style.marginLeft = 0;
            search.style.marginRight = 0;
            search.style.flexShrink = 0;
            search.RegisterValueChangedCallback(_ => Refresh());
            search.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            root.Add(search);

            list = new ScrollView();
            list.style.flexGrow = 1;
            list.style.flexBasis = 0;
            list.style.marginTop = 4;
            root.Add(list);
            Refresh();
            search.Focus();
        }

        void OnKey(KeyDownEvent e)
        {
            switch (e.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    if (selected >= 0 && selected < visible.Count) Pick(visible[selected]);
                    e.StopPropagation();
                    break;
                case KeyCode.Escape:
                    Close();
                    break;
                case KeyCode.DownArrow:
                    Select(Math.Min(visible.Count - 1, selected + 1));
                    e.StopPropagation();
                    break;
                case KeyCode.UpArrow:
                    Select(Math.Max(0, selected - 1));
                    e.StopPropagation();
                    break;
            }
        }

        void Select(int index)
        {
            if (index < 0 || index >= rows.Count) return;
            if (selected >= 0 && selected < rows.Count) rows[selected].style.backgroundColor = Color.clear;
            selected = index;
            rows[selected].style.backgroundColor = S.Hover;
            list?.ScrollTo(rows[selected]);
        }

        void Refresh()
        {
            if (list == null) return;
            list.Clear();
            visible.Clear();
            rows.Clear();
            selected = 0;
            string query = search?.value?.Trim().ToLowerInvariant() ?? "";
            var nodes = new List<NodeDescriptor>();
            foreach (var d in StrandCatalog.Current.All)
            {
                if (d.Kind != kind || d.Deprecated != null || (filter != null && !filter(d))) continue;
                if (query.Length > 0 && !Matches(d, query)) continue;
                nodes.Add(d);
            }

            if (query.Length == 0)
            {
                var recent = new List<NodeDescriptor>();
                foreach (var id in Recent())
                    if (StrandCatalog.Current.TryGet(id, kind, out var d) && d.Deprecated == null && (filter == null || filter(d))) recent.Add(d);
                if (recent.Count > 0)
                {
                    list.Add(GroupHeader("history", S.Muted, "Recent"));
                    foreach (var d in recent) AddRow(d);
                }
            }

            nodes.Sort((a, b) =>
            {
                int c = ModuleOrder(a.Module).CompareTo(ModuleOrder(b.Module));
                if (c == 0) c = string.CompareOrdinal(a.Module, b.Module);
                if (c == 0) c = string.CompareOrdinal(a.Category, b.Category);
                return c != 0 ? c : string.CompareOrdinal(a.Title, b.Title);
            });

            string? group = null;
            foreach (var d in nodes)
            {
                string key = d.Module + "." + d.Category;
                if (key != group)
                {
                    group = key;
                    var module = StrandModules.Find(d.Module);
                    string moduleName = module?.Name ?? S.Nicify(d.Module);
                    list.Add(GroupHeader(module?.Icon ?? "package", S.ForTheme(S.Hex(module?.Color ?? "#A78BFA")), moduleName + "  ·  " + S.Category(d)));
                }
                AddRow(d);
            }
            if (visible.Count == 0)
            {
                var empty = new Label(query.Length > 0 ? "No nodes match. Try another word, or install a module (Tools > Strand > Modules)." : "No nodes of this kind.");
                empty.style.color = S.Muted;
                empty.style.paddingLeft = 4;
                empty.style.whiteSpace = WhiteSpace.Normal;
                list.Add(empty);
            }
            if (rows.Count > 0) rows[0].style.backgroundColor = S.Hover;
        }

        static int ModuleOrder(string module) => module == "core" ? 0 : module == "unity" ? 2 : 1;

        static VisualElement GroupHeader(string icon, Color color, string text)
        {
            var header = S.Row();
            header.style.marginTop = 7;
            header.style.marginBottom = 2;
            header.style.paddingLeft = 4;
            header.Add(StrandIcons.Image(icon, color, 12));
            var label = new Label(text.ToUpperInvariant());
            label.style.fontSize = 10;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = S.Muted;
            label.style.marginLeft = 5;
            header.Add(label);
            return header;
        }

        void AddRow(NodeDescriptor d)
        {
            int index = visible.Count;
            visible.Add(d);
            var row = S.Row();
            row.style.alignItems = Align.FlexStart;
            S.Padding(row.style, 6, 4);
            S.Radius(row.style, 4);
            row.tooltip = d.Id;
            var icon = StrandIcons.Image(d.Icon, S.NodeColor(d), 16);
            icon.style.marginTop = 1;
            row.Add(icon);
            var text = new VisualElement();
            text.style.marginLeft = 8;
            text.style.flexShrink = 1;
            text.style.flexGrow = 1;
            text.pickingMode = PickingMode.Ignore;
            var title = new Label(d.Title) { pickingMode = PickingMode.Ignore };
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            text.Add(title);
            if (!string.IsNullOrEmpty(d.Description))
            {
                var description = new Label(d.Description) { pickingMode = PickingMode.Ignore };
                description.style.whiteSpace = WhiteSpace.Normal;
                description.style.color = S.Muted;
                description.style.fontSize = 11;
                text.Add(description);
            }
            row.Add(text);
            var help = StrandIcons.Image("circle-help", S.Muted, 15);
            help.pickingMode = PickingMode.Position;
            help.tooltip = "When to use it, with examples: open its page in the Guide.";
            help.style.marginLeft = 6;
            help.style.marginTop = 1;
            help.RegisterCallback<MouseDownEvent>(e =>
            {
                if (e.button != 0) return;
                e.StopPropagation();
                Close();
                StrandGuide.OpenNode(d.Id);
            });
            help.RegisterCallback<MouseEnterEvent>(_ => help.tintColor = S.BrandLight);
            help.RegisterCallback<MouseLeaveEvent>(_ => help.tintColor = S.Muted);
            row.Add(help);
            row.RegisterCallback<MouseEnterEvent>(_ => Select(index));
            row.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Pick(d); });
            rows.Add(row);
            list!.Add(row);
        }

        static bool Matches(NodeDescriptor d, string query)
        {
            var module = StrandModules.Find(d.Module);
            string haystack = (d.Title + " " + d.Id + " " + d.Description + " " + d.Summary + " " + d.Category + " " + module?.Name).ToLowerInvariant();
            foreach (var token in query.Split(' '))
                if (token.Length > 0 && haystack.IndexOf(token, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        string RecentKey => "Strand.RecentNodes." + kind;

        List<string> Recent()
        {
            var ids = new List<string>(EditorPrefs.GetString(RecentKey, "").Split('|'));
            ids.RemoveAll(string.IsNullOrEmpty);
            return ids;
        }

        void Remember(string id)
        {
            var ids = Recent();
            ids.Remove(id);
            ids.Insert(0, id);
            if (ids.Count > RecentCount) ids.RemoveRange(RecentCount, ids.Count - RecentCount);
            EditorPrefs.SetString(RecentKey, string.Join("|", ids));
        }

        void Pick(NodeDescriptor d)
        {
            var callback = onPick;
            onPick = null;
            Remember(d.Id);
            Close();
            callback?.Invoke(d);
        }
    }
}
