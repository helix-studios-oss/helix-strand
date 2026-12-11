#if TOOLS
#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;
using T = Strand.GodotEngine.Editing.StrandEditorTheme;

namespace Strand.GodotEngine.Editing
{
    /// <summary>
    /// A searchable list of the catalog's nodes of one kind, grouped by module and category.
    /// Deprecated nodes are hidden. Double-click or OK picks one.
    /// </summary>
    [Tool]
    public partial class StrandNodePicker : ConfirmationDialog
    {
        NodeKind kind;
        Func<NodeDescriptor, bool> filter = _ => true;
        Action<NodeDescriptor>? chosen;
        LineEdit search = null!;
        Tree tree = null!;
        Label description = null!;

        /// <summary>Opens the picker over the editor and calls <paramref name="onChosen"/> with the picked node.</summary>
        internal static StrandNodePicker Show(NodeKind kind, Func<NodeDescriptor, bool>? filter, Action<NodeDescriptor> onChosen)
        {
            var picker = new StrandNodePicker();
            picker.Setup(kind, filter, onChosen);
            EditorInterface.Singleton.GetBaseControl().AddChild(picker);
            float s = T.Scale;
            picker.PopupCentered(new Vector2I(Mathf.RoundToInt(440 * s), Mathf.RoundToInt(520 * s)));
            picker.search.GrabFocus();
            return picker;
        }

        void Setup(NodeKind nodeKind, Func<NodeDescriptor, bool>? nodeFilter, Action<NodeDescriptor> onChosen)
        {
            kind = nodeKind;
            filter = nodeFilter ?? (_ => true);
            chosen = onChosen;
            Title = "Add " + T.KindName(kind);
            OkButtonText = "Add";

            var box = new VBoxContainer();
            search = new LineEdit { PlaceholderText = "Search " + T.KindName(kind).ToLowerInvariant() + "s…", ClearButtonEnabled = true };
            search.TextChanged += _ => Fill();
            search.TextSubmitted += _ => Pick();
            search.GuiInput += e =>
            {
                if (e is InputEventKey key && key.Pressed && (key.Keycode == Key.Down || key.Keycode == Key.Up))
                {
                    MoveSelection(key.Keycode == Key.Down ? 1 : -1);
                    search.AcceptEvent();
                }
            };
            box.AddChild(search);
            tree = new Tree { HideRoot = true, SizeFlagsVertical = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 340 * T.Scale) };
            tree.ItemActivated += Pick;
            tree.ItemSelected += ShowDescription;
            box.AddChild(tree);
            description = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400 * T.Scale, 52 * T.Scale) };
            description.AddThemeColorOverride("font_color", T.Muted);
            box.AddChild(description);
            AddChild(box);

            Confirmed += () => { Pick(); QueueFree(); };
            Canceled += () => QueueFree();
            Fill();
        }

        void Fill()
        {
            tree.Clear();
            var root = tree.CreateItem();
            string query = search.Text.Trim().ToLowerInvariant();
            var modules = new Dictionary<string, TreeItem>();
            var categories = new Dictionary<string, TreeItem>();
            TreeItem? first = null;
            var nodes = new List<NodeDescriptor>();
            foreach (var d in StrandCatalog.Current.All)
                if (d.Kind == kind && d.Deprecated == null && filter(d) && Matches(d, query)) nodes.Add(d);
            nodes.Sort((a, b) => ModuleOrder(a.Module) != ModuleOrder(b.Module) ? ModuleOrder(a.Module).CompareTo(ModuleOrder(b.Module))
                : string.CompareOrdinal(a.Id, b.Id));
            foreach (var d in nodes)
            {
                TreeItem parent = root;
                if (query.Length == 0)
                {
                    if (!modules.TryGetValue(d.Module, out var module))
                    {
                        module = tree.CreateItem(root);
                        module.SetText(0, T.Nicify(d.Module));
                        module.SetSelectable(0, false);
                        module.SetCustomColor(0, T.Muted);
                        modules[d.Module] = module;
                    }
                    string categoryKey = d.Module + "." + d.Category;
                    if (!categories.TryGetValue(categoryKey, out var category))
                    {
                        category = tree.CreateItem(module);
                        category.SetText(0, T.Nicify(d.Category));
                        category.SetSelectable(0, false);
                        category.SetCustomColor(0, T.Muted);
                        categories[categoryKey] = category;
                    }
                    parent = category;
                }
                var item = tree.CreateItem(parent);
                item.SetText(0, query.Length == 0 ? d.Title : d.Title + "   (" + d.Module + ")");
                var icon = T.Icon(d.Icon, T.NodeColor(d)) ?? T.Icon("braces", T.NodeColor(d));
                if (icon != null) item.SetIcon(0, icon);
                item.SetTooltipText(0, d.Id + (d.Description != null ? "\n" + d.Description : ""));
                item.SetMetadata(0, d.Id);
                first ??= item;
            }
            first?.Select(0);
            ShowDescription();
        }

        static int ModuleOrder(string module) => module == "core" ? 0 : module == "godot" ? 1 : 2;

        static bool Matches(NodeDescriptor d, string query)
        {
            if (query.Length == 0) return true;
            return d.Title.ToLowerInvariant().Contains(query) || d.Id.ToLowerInvariant().Contains(query)
                || (d.Summary?.ToLowerInvariant().Contains(query) ?? false)
                || (d.Description?.ToLowerInvariant().Contains(query) ?? false);
        }

        void MoveSelection(int delta)
        {
            var items = new List<TreeItem>();
            Collect(tree.GetRoot(), items);
            if (items.Count == 0) return;
            int index = Math.Max(0, items.IndexOf(tree.GetSelected()));
            var next = items[Math.Clamp(index + delta, 0, items.Count - 1)];
            next.Select(0);
            tree.ScrollToItem(next);
        }

        static void Collect(TreeItem? item, List<TreeItem> into)
        {
            if (item == null) return;
            for (var child = item.GetFirstChild(); child != null; child = child.GetNext())
            {
                if (child.IsSelectable(0)) into.Add(child);
                Collect(child, into);
            }
        }

        void ShowDescription()
        {
            var item = tree.GetSelected();
            if (item == null || item.GetMetadata(0).VariantType != Variant.Type.String) { description.Text = ""; return; }
            StrandCatalog.Current.TryGet(item.GetMetadata(0).AsString(), out var d);
            description.Text = d?.Description ?? "";
        }

        void Pick()
        {
            var item = tree.GetSelected();
            if (item != null && item.GetMetadata(0).VariantType == Variant.Type.String
                && StrandCatalog.Current.TryGet(item.GetMetadata(0).AsString(), out var d))
            {
                var callback = chosen;
                chosen = null;
                Hide();
                QueueFree();
                callback?.Invoke(d);
            }
        }
    }
}
#endif
