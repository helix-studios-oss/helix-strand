#if TOOLS
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Strand.Catalog;
using Strand.Documents;
using Strand.Values;
using T = Strand.GodotEngine.Editing.StrandEditorTheme;

namespace Strand.GodotEngine.Editing
{
    /// <summary>
    /// The Inspector of a Strand Event: Triggers and Instructions as sentence cards that unfold into
    /// parameter fields, a node picker, Signals (ƒ) for computed values, and a JSON view. Every change
    /// writes the Document property through the editor's undo history.
    /// </summary>
    [Tool]
    public partial class StrandEventEditor : VBoxContainer
    {
        static readonly Dictionary<ulong, HashSet<string>> ExpandedByEvent = new Dictionary<ulong, HashSet<string>>();

        /// <summary>Opens every card when set (used for screenshots).</summary>
        internal static bool ExpandAll;

        Node? target;
        string lastText = "";
        JObject doc = new JObject();
        HashSet<string> expanded = new HashSet<string>();
        readonly List<Action> refreshers = new List<Action>();
        VBoxContainer content = null!;
        VBoxContainer problems = null!;
        CodeEdit json = null!;
        Label jsonError = null!;
        VBoxContainer jsonView = null!;
        Button sentencesTab = null!;
        Button jsonTab = null!;
        bool showJson;
        bool rebuildQueued;

        public StrandEventEditor() { }

        internal StrandEventEditor Setup(Node eventNode)
        {
            target = eventNode;
            ulong id = eventNode.GetInstanceId();
            if (!ExpandedByEvent.TryGetValue(id, out var set)) ExpandedByEvent[id] = set = new HashSet<string>();
            expanded = set;
            float s = T.Scale;
            AddThemeConstantOverride("separation", Mathf.RoundToInt(6 * s));
            SizeFlagsHorizontal = SizeFlags.ExpandFill;

            var tabs = new HBoxContainer();
            var group = new ButtonGroup();
            sentencesTab = new Button { Text = "Sentences", ToggleMode = true, ButtonGroup = group, ButtonPressed = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            jsonTab = new Button { Text = "JSON", ToggleMode = true, ButtonGroup = group, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            sentencesTab.Pressed += () => ShowJson(false);
            jsonTab.Pressed += () => ShowJson(true);
            tabs.AddChild(sentencesTab);
            tabs.AddChild(jsonTab);
            AddChild(tabs);

            content = new VBoxContainer();
            content.AddThemeConstantOverride("separation", Mathf.RoundToInt(6 * s));
            AddChild(content);

            jsonView = new VBoxContainer { Visible = false };
            json = new CodeEdit
            {
                CustomMinimumSize = new Vector2(0, 360 * s),
                GuttersDrawLineNumbers = true,
                IndentUseSpaces = true,
                IndentSize = 2,
                AutoBraceCompletionEnabled = true,
                WrapMode = TextEdit.LineWrappingMode.Boundary,
            };
            jsonView.AddChild(json);
            var jsonRow = new HBoxContainer();
            var apply = new Button { Text = "Apply JSON" };
            apply.Pressed += ApplyJson;
            jsonRow.AddChild(apply);
            jsonError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            jsonError.AddThemeColorOverride("font_color", T.Danger);
            jsonRow.AddChild(jsonError);
            jsonView.AddChild(jsonRow);
            AddChild(jsonView);

            problems = new VBoxContainer();
            AddChild(problems);

            lastText = ReadDocument();
            Rebuild();
            return this;
        }

        string ReadDocument() => target != null && IsInstanceValid(target) ? target.Get("Document").AsString() : "";

        public override void _Process(double delta)
        {
            if (target == null || !IsInstanceValid(target)) return;
            string now = ReadDocument();
            if (now != lastText)
            {
                lastText = now;
                QueueRebuild();
            }
        }

        void ShowJson(bool on)
        {
            showJson = on;
            content.Visible = !on;
            jsonView.Visible = on;
            jsonTab.SetPressedNoSignal(on);
            sentencesTab.SetPressedNoSignal(!on);
            if (on)
            {
                json.Text = lastText;
                jsonError.Text = "";
            }
        }

        void ApplyJson()
        {
            try
            {
                if (!(JsonModel.Parse(json.Text) is JObject parsed)) { jsonError.Text = "The document must be a JSON object."; return; }
                doc = parsed;
                jsonError.Text = "";
                Commit("Edit Strand Event JSON", rebuild: true);
            }
            catch (FormatException e) { jsonError.Text = e.Message; }
        }

        // ------------------------------------------------------------------ build

        void QueueRebuild()
        {
            if (rebuildQueued) return;
            rebuildQueued = true;
            Callable.From(Rebuild).CallDeferred();
        }

        void Rebuild()
        {
            rebuildQueued = false;
            if (content == null) return;
            foreach (var child in content.GetChildren()) { content.RemoveChild(child); child.QueueFree(); }
            refreshers.Clear();
            if (showJson) json.Text = lastText;

            try
            {
                doc = JsonModel.Parse(lastText.Trim().Length == 0 ? StrandEventDefaults.Empty : lastText) as JObject
                    ?? throw new FormatException("The document must be a JSON object.");
            }
            catch (FormatException e)
            {
                var error = new Label { Text = "The document is not valid JSON: " + e.Message + "\nFix it in the JSON view.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
                error.AddThemeColorOverride("font_color", T.Danger);
                content.AddChild(error);
                ShowJson(true);
                Validate();
                return;
            }

            content.AddChild(Header());
            content.AddChild(Section("Triggers", "When any of these happens, the Instructions run.", NodeKind.Trigger, doc.Get("triggers") as List<object?>, () => doc.Arr("triggers"), "triggers"));
            content.AddChild(Section("Instructions", "Run in order, top to bottom.", NodeKind.Instruction, doc.Get("instructions") as List<object?>, () => doc.Arr("instructions"), "instructions"));
            Validate();
        }

        Control Header()
        {
            var row = new HBoxContainer();
            var icon = new TextureRect { Texture = GD.Load<Texture2D>("res://addons/strand/icons/strand-event.svg"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(20, 20) * T.Scale };
            row.AddChild(icon);
            var name = new LineEdit { Text = doc.Str("name") ?? "", PlaceholderText = "Event name", SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = "A name for this Event, shown in logs and the debugger." };
            void SetName()
            {
                string text = name.Text.Trim();
                if (text == (doc.Str("name") ?? "")) return;
                if (text.Length == 0) doc.Remove("name"); else doc.Set("name", text);
                Commit("Rename Strand Event", rebuild: false);
            }
            name.TextSubmitted += _ => SetName();
            name.FocusExited += SetName;
            row.AddChild(name);
            var enabled = new CheckBox { Text = "Enabled", ButtonPressed = !(doc.Get("enabled") is bool b && !b), TooltipText = "A disabled Event loads but none of its Triggers fire until it is enabled." };
            enabled.Toggled += on =>
            {
                if (on) doc.Remove("enabled"); else doc.Set("enabled", false);
                Commit(on ? "Enable Strand Event" : "Disable Strand Event", rebuild: false);
            };
            row.AddChild(enabled);
            return row;
        }

        Control Section(string title, string tooltip, NodeKind kind, List<object?>? list, Func<List<object?>> ensure, string path)
        {
            var box = new VBoxContainer();
            var caption = new Label { Text = title.ToUpperInvariant(), TooltipText = tooltip, MouseFilter = MouseFilterEnum.Pass };
            caption.AddThemeColorOverride("font_color", T.Accent(kind));
            caption.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(12 * T.Scale));
            box.AddChild(caption);
            box.AddChild(NodeList(list, ensure, kind, path, 0));
            return box;
        }

        Control NodeList(List<object?>? list, Func<List<object?>> ensure, NodeKind kind, string path, int depth)
        {
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", Mathf.RoundToInt(4 * T.Scale));
            var items = list ?? new List<object?>();
            for (int i = 0; i < items.Count; i++)
            {
                string itemPath = path + "/" + i;
                box.AddChild(items[i] is JObject node ? Card(node, kind, ensure, i, itemPath, depth) : BrokenCard(ensure, i, itemPath));
            }
            string kindName = T.KindName(kind);
            var add = new Button { Text = "Add " + kindName, Flat = depth > 0, Alignment = HorizontalAlignment.Left, TooltipText = "Pick a " + kindName.ToLowerInvariant() + " from the catalog." };
            var plus = T.Icon("plus", T.Accent(kind), 14);
            if (plus != null) add.Icon = plus; else add.Text = "+ " + add.Text;
            add.SizeFlagsHorizontal = depth > 0 ? SizeFlags.ShrinkBegin : SizeFlags.Fill;
            add.Pressed += () => StrandNodePicker.Show(kind, null, d =>
            {
                var target = ensure();
                target.Add(NewNode(d));
                expanded.Add(path + "/" + (target.Count - 1));
                Commit("Add " + d.Title, rebuild: true);
            });
            box.AddChild(add);
            return box;
        }

        Control BrokenCard(Func<List<object?>> ensure, int index, string path)
        {
            var panel = new PanelContainer();
            panel.AddThemeStyleboxOverride("panel", T.Box(T.Card, T.Danger));
            var row = new HBoxContainer();
            var label = new Label { Text = "This entry is not a node object. Fix it in the JSON view.", SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeColorOverride("font_color", T.Danger);
            row.AddChild(label);
            row.AddChild(T.IconButton("trash-2", "Delete", () => { ensure().RemoveAt(index); Commit("Delete Strand node", rebuild: true); }, "✕"));
            panel.AddChild(row);
            return panel;
        }

        Control Card(JObject node, NodeKind kind, Func<List<object?>> ensure, int index, string path, int depth)
        {
            float s = T.Scale;
            string type = node.Str("type") ?? "";
            bool known = StrandCatalog.Current.TryGet(type, kind, out var d);
            bool enabled = !(node.Get("enabled") is bool b && !b);
            bool open = ExpandAll || expanded.Contains(path);
            bool hasBody = known && d.Params.Count > 0;

            var panel = new PanelContainer();
            var accent = known ? T.Accent(kind) : T.Danger;
            if (!enabled) accent = new Color(accent, 0.35f);
            panel.AddThemeStyleboxOverride("panel", T.Box(depth % 2 == 0 ? T.Card : T.Nested, accent));
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", Mathf.RoundToInt(3 * s));
            panel.AddChild(column);

            var header = new HBoxContainer();
            column.AddChild(header);
            var arrow = new Button { Flat = true, Text = hasBody ? (open ? "▾" : "▸") : " ", Disabled = !hasBody, FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(18 * s, 0), TooltipText = hasBody ? "Show or hide the parameters" : "" };
            header.AddChild(arrow);
            var icon = new TextureRect
            {
                Texture = known ? T.Icon(d.Icon, enabled ? T.NodeColor(d) : T.Muted) ?? T.Icon("braces", enabled ? T.NodeColor(d) : T.Muted)
                    : T.Icon("triangle-alert", T.Danger),
                StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                CustomMinimumSize = new Vector2(18 * s, 18 * s),
                TooltipText = known ? d.Id : "Unknown " + T.KindName(kind).ToLowerInvariant(),
            };
            header.AddChild(icon);
            var sentence = new RichTextLabel
            {
                BbcodeEnabled = true,
                FitContent = true,
                ScrollActive = false,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                SelectionEnabled = false,
                TooltipText = known ? d.Title + (d.Description != null ? "\n" + d.Description : "") : type,
            };
            if (!enabled) sentence.Modulate = new Color(1, 1, 1, 0.5f);
            string Text()
            {
                if (!known) return T.Colored(T.Escape(type.Length == 0 ? "(no type)" : type), T.MissingHex) + T.Colored("  unknown " + T.KindName(kind).ToLowerInvariant(), T.MutedHex);
                string text = StrandSentences.Node(node, d, ReferenceName);
                if (node.Get("negate") is bool n && n) text = T.Colored("not", T.MissingHex, bold: true) + " " + text;
                return text;
            }
            sentence.Text = Text();
            refreshers.Add(() => { if (IsInstanceValid(sentence)) sentence.Text = Text(); });
            header.AddChild(sentence);

            var toggle = new CheckBox { ButtonPressed = enabled, FocusMode = FocusModeEnum.None, TooltipText = "Enabled: a disabled " + T.KindName(kind).ToLowerInvariant() + " is skipped." };
            toggle.Toggled += on =>
            {
                if (on) node.Remove("enabled"); else node.Set("enabled", false);
                Commit(on ? "Enable Strand node" : "Disable Strand node", rebuild: true);
            };
            header.AddChild(toggle);

            var menu = new MenuButton { Text = "⋮", Flat = true, TooltipText = "More" };
            var popup = menu.GetPopup();
            popup.AddItem("Move up", 0);
            popup.AddItem("Move down", 1);
            popup.AddItem("Duplicate", 2);
            if (kind == NodeKind.Condition) popup.AddCheckItem("Negate (not)", 3);
            popup.AddSeparator();
            popup.AddItem("Delete", 9);
            var list = ensure;
            popup.SetItemDisabled(popup.GetItemIndex(0), index == 0);
            if (kind == NodeKind.Condition) popup.SetItemChecked(popup.GetItemIndex(3), node.Get("negate") is bool neg && neg);
            popup.IdPressed += id =>
            {
                var items = list();
                switch (id)
                {
                    case 0 when index > 0:
                        (items[index - 1], items[index]) = (items[index], items[index - 1]);
                        SwapExpanded(path, Sibling(path, index - 1));
                        Commit("Move Strand node up", rebuild: true);
                        break;
                    case 1 when index < items.Count - 1:
                        (items[index + 1], items[index]) = (items[index], items[index + 1]);
                        SwapExpanded(path, Sibling(path, index + 1));
                        Commit("Move Strand node down", rebuild: true);
                        break;
                    case 2:
                        items.Insert(index + 1, JsonModel.Clone(node));
                        Commit("Duplicate Strand node", rebuild: true);
                        break;
                    case 3:
                        if (node.Get("negate") is bool was && was) node.Remove("negate"); else node.Set("negate", true);
                        Commit("Negate Strand condition", rebuild: true);
                        break;
                    case 9:
                        items.RemoveAt(index);
                        expanded.RemoveWhere(p => p == path || p.StartsWith(path + "/", StringComparison.Ordinal));
                        Commit("Delete Strand node", rebuild: true);
                        break;
                }
            };
            header.AddChild(menu);

            if (hasBody)
            {
                var body = new VBoxContainer { Visible = open };
                body.AddThemeConstantOverride("separation", Mathf.RoundToInt(3 * s));
                var margin = new MarginContainer();
                margin.AddThemeConstantOverride("margin_left", Mathf.RoundToInt(20 * s));
                margin.AddChild(body);
                column.AddChild(margin);
                foreach (var p in d.Params) body.AddChild(ParamRow(node, d, p, path, depth));
                void Toggle()
                {
                    bool nowOpen = !body.Visible;
                    body.Visible = nowOpen;
                    arrow.Text = nowOpen ? "▾" : "▸";
                    if (nowOpen) expanded.Add(path); else expanded.Remove(path);
                }
                arrow.Pressed += Toggle;
                sentence.GuiInput += e =>
                {
                    if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) Toggle();
                };
            }
            return panel;
        }

        static string Sibling(string path, int index) => path.Substring(0, path.LastIndexOf('/') + 1) + index.ToString(CultureInfo.InvariantCulture);

        void SwapExpanded(string a, string b)
        {
            var moved = new List<(string from, string to)>();
            foreach (var p in expanded)
            {
                if (p == a || p.StartsWith(a + "/", StringComparison.Ordinal)) moved.Add((p, b + p.Substring(a.Length)));
                else if (p == b || p.StartsWith(b + "/", StringComparison.Ordinal)) moved.Add((p, a + p.Substring(b.Length)));
            }
            foreach (var m in moved) expanded.Remove(m.from);
            foreach (var m in moved) expanded.Add(m.to);
        }

        static JObject NewNode(NodeDescriptor d)
        {
            var node = new JObject();
            node.Set("type", d.Id);
            var ps = new JObject();
            foreach (var p in d.Params)
                if (p.Required) ps.Set(p.Name, p.Type == ParamType.String ? "" : null);
            if (ps.Count > 0) node.Set("params", ps);
            return node;
        }

        // ------------------------------------------------------------------ parameters

        Control ParamRow(JObject node, NodeDescriptor d, ParamDescriptor p, string nodePath, int depth)
        {
            string name = p.Name;
            var parameters = node.Get("params") as JObject;
            object? current = parameters != null && parameters.Has(name) ? parameters.Get(name) : StrandSentences.DefaultOf(p);
            string label = T.Nicify(p.Label ?? name);

            if (p.Type == ParamType.Conditions || p.Type == ParamType.Instructions)
            {
                var block = new VBoxContainer();
                var caption = T.Caption(p.Type == ParamType.Conditions && name == "conditions" ? "Conditions (all must pass)" : label);
                caption.TooltipText = p.Description ?? "";
                caption.MouseFilter = MouseFilterEnum.Pass;
                block.AddChild(caption);
                var kind = p.Type == ParamType.Conditions ? NodeKind.Condition : NodeKind.Instruction;
                block.AddChild(NodeList(current as List<object?>, () => node.Obj("params").Arr(name), kind, nodePath + "/" + name, depth + 1));
                return block;
            }

            var row = new HBoxContainer();
            var caption2 = T.Caption(label);
            caption2.CustomMinimumSize = new Vector2(96 * T.Scale, 0);
            caption2.TooltipText = p.Description ?? "";
            caption2.MouseFilter = MouseFilterEnum.Pass;
            caption2.ClipText = true;
            row.AddChild(caption2);
            object? Sibling(string other) =>
                parameters != null && parameters.Has(other) ? parameters.Get(other) : (d.Param(other) is ParamDescriptor sp ? StrandSentences.DefaultOf(sp) : null);
            var editor = ValueEditor(current, p.Type, p, v => node.Obj("params").Set(name, v), nodePath + "/" + name, Sibling, depth);
            editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(editor);
            return row;
        }

        /// <summary>An editor for one value: a Signal box or a literal field, plus the ƒ (Signal) button.</summary>
        Control ValueEditor(object? current, ParamType type, ParamDescriptor? p, Action<object?> set, string path, Func<string, object?> sibling, int depth)
        {
            var holder = new HBoxContainer();
            Control field;
            bool isSignal = current is JObject sig && sig.Str("signal") is string;
            if (isSignal)
            {
                var signal = (JObject)current!;
                field = SignalEditor(signal, signal.Str("signal")!, () => { set(p != null ? StrandSentences.DefaultOf(p) : ""); Commit("Use a fixed value", rebuild: true); }, path, depth);
            }
            else field = LiteralEditor(current, type, p, set, sibling);
            field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            holder.AddChild(field);

            if (type != ParamType.Values && !isSignal)
            {
                holder.AddChild(T.IconButton("square-function", "Use a Signal: a value computed while running (a variable, math, time, a node's position…).", () =>
                    StrandNodePicker.Show(NodeKind.Signal, sd => Compatible(sd.Returns, type), sd =>
                    {
                        var s = new JObject();
                        s.Set("signal", sd.Id);
                        var ps = new JObject();
                        foreach (var spar in sd.Params) if (spar.Required) ps.Set(spar.Name, spar.Type == ParamType.String ? "" : null);
                        s.Set("params", ps);
                        set(s);
                        expanded.Add(path);
                        Commit("Use Signal " + sd.Title, rebuild: true);
                    }), "ƒ"));
            }
            return holder;
        }

        Control SignalEditor(JObject sig, string signalId, Action clear, string path, int depth)
        {
            var panel = new PanelContainer();
            panel.AddThemeStyleboxOverride("panel", T.Box(T.Nested, T.Accent(NodeKind.Signal), padding: 4));
            var column = new VBoxContainer();
            panel.AddChild(column);
            var header = new HBoxContainer();
            bool known = StrandCatalog.Current.TryGet(signalId, NodeKind.Signal, out var d);
            header.AddChild(new TextureRect
            {
                Texture = known ? T.Icon(d.Icon, T.NodeColor(d), 14) ?? T.Icon("braces", T.NodeColor(d), 14) : T.Icon("triangle-alert", T.Danger, 14),
                StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                CustomMinimumSize = new Vector2(16, 16) * T.Scale,
            });
            var title = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = known ? d.Title + "\n" + d.Description : "Unknown Signal" };
            string Text() => known ? StrandSentences.Node(sig, d, ReferenceName, 1) : T.Colored(T.Escape(signalId), T.MissingHex);
            title.Text = Text();
            refreshers.Add(() => { if (IsInstanceValid(title)) title.Text = Text(); });
            header.AddChild(title);
            header.AddChild(T.IconButton("x", "Use a fixed value instead", clear, "✕"));
            column.AddChild(header);
            if (known)
                foreach (var sp in d.Params) column.AddChild(ParamRow(sig, d, sp, path, depth + 1));
            return panel;
        }

        Control LiteralEditor(object? current, ParamType type, ParamDescriptor? p, Action<object?> set, Func<string, object?> sibling)
        {
            string action = "Set " + T.Nicify(p?.Label ?? p?.Name ?? "value");
            void Change(object? v, bool rebuild = false, bool merge = false) { set(v); Commit(action, rebuild, merge); }

            if (p?.Hint is string hint && HintedEditor(hint, current, type, p, v => Change(v, rebuild: true), sibling) is Control hinted)
                return hinted;

            switch (type)
            {
                case ParamType.Number:
                case ParamType.Integer:
                    return NumberField(current is double d ? d : 0, type == ParamType.Integer, v => Change(v, merge: true));
                case ParamType.String:
                    return TextField(current as string ?? "", v => Change(v));
                case ParamType.Bool:
                {
                    var box = new CheckBox { ButtonPressed = current is bool b && b, Text = current is bool on && on ? "On" : "Off" };
                    box.Toggled += v => { box.Text = v ? "On" : "Off"; Change(v); };
                    return box;
                }
                case ParamType.Enum:
                {
                    var values = new List<string>(p?.EnumValues ?? Array.Empty<string>());
                    var option = new OptionButton { FitToLongestItem = false, ClipText = true };
                    foreach (var v in values) option.AddItem(p != null && p.OptionLabel(v) != v ? p.OptionLabel(v) : T.Nicify(v));
                    option.Selected = Math.Max(0, values.IndexOf(current as string ?? ""));
                    option.ItemSelected += i => Change(values[(int)i]);
                    return option;
                }
                case ParamType.Vector2:
                case ParamType.Vector3:
                {
                    int count = type == ParamType.Vector2 ? 2 : 3;
                    var list = current as List<object?>;
                    var row = new HBoxContainer();
                    var parts = new double[count];
                    string[] axes = { "x", "y", "z" };
                    for (int i = 0; i < count; i++)
                    {
                        int axis = i;
                        parts[i] = list != null && i < list.Count && list[i] is double n ? n : 0;
                        var spin = NumberField(parts[i], false, v =>
                        {
                            parts[axis] = (double)v!;
                            var vector = new List<object?>();
                            foreach (var part in parts) vector.Add(part);
                            Change(vector, merge: true);
                        });
                        row.AddChild(T.Caption(axes[i]));
                        spin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                        spin.CustomMinimumSize = new Vector2(48 * T.Scale, 0);
                        row.AddChild(spin);
                    }
                    return row;
                }
                case ParamType.Color:
                {
                    ColorText.TryParse(current as string ?? "#FFFFFF", out var r, out var g, out var b, out var a);
                    var picker = new ColorPickerButton { Color = new Color((float)r, (float)g, (float)b, (float)a), EditAlpha = true,
                        CustomMinimumSize = new Vector2(0, 22 * T.Scale) };
                    picker.ColorChanged += c => Change("#" + c.ToHtml(c.A < 0.999f).ToUpperInvariant(), merge: true);
                    return picker;
                }
                case ParamType.Object:
                    return ObjectEditor(current, set, action);
                case ParamType.Asset:
                    return AssetEditor(current, p, v => Change(v, rebuild: true));
                case ParamType.Values:
                    return ValuesEditor(current as List<object?>, set, sibling);
                default:
                    return AnyEditor(current, set, sibling);
            }
        }

        static Control NumberField(double value, bool integer, Action<object?> changed)
        {
            var spin = new SpinBox
            {
                MinValue = -1e9, MaxValue = 1e9, AllowGreater = true, AllowLesser = true,
                Step = integer ? 1 : 0, Rounded = integer, CustomArrowStep = integer ? 1 : 0.1,
                Value = value, SelectAllOnFocus = true, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            spin.ValueChanged += v => changed(integer ? Math.Round(v) : Clean(v));
            return spin;
        }

        /// <summary>Drops float noise from a SpinBox value (0.30000000000000004 → 0.3).</summary>
        static double Clean(double v) => double.Parse(v.ToString("G15", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        static LineEdit TextField(string value, Action<string> changed)
        {
            var edit = new LineEdit { Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, SelectAllOnFocus = false };
            string committed = value;
            void Submit()
            {
                if (edit.Text == committed) return;
                committed = edit.Text;
                changed(edit.Text);
            }
            edit.TextSubmitted += _ => Submit();
            edit.FocusExited += Submit;
            return edit;
        }

        /// <summary>A text field with a ▾ menu of suggestions that are read when the menu opens.</summary>
        static Control TextWithMenu(string value, Action<object?> changed, Func<IEnumerable<string>> suggestions, string tooltip)
        {
            var row = new HBoxContainer();
            var edit = TextField(value, v => changed(v));
            edit.TooltipText = tooltip;
            row.AddChild(edit);
            var menu = new MenuButton { Text = "▾", Flat = true, TooltipText = "Choose" };
            var popup = menu.GetPopup();
            var shown = new List<string>();
            popup.AboutToPopup += () =>
            {
                popup.Clear();
                shown.Clear();
                foreach (var s in suggestions())
                    if (!shown.Contains(s) && shown.Count < 200) { shown.Add(s); popup.AddItem(s); }
                if (shown.Count == 0) { popup.AddItem("(nothing to suggest)"); popup.SetItemDisabled(0, true); }
            };
            popup.IndexPressed += i => { if (i < shown.Count) changed(shown[(int)i]); };
            row.AddChild(menu);
            return row;
        }

        Control? HintedEditor(string hint, object? current, ParamType type, ParamDescriptor p, Action<object?> changed, Func<string, object?> sibling)
        {
            if (type != ParamType.String || current is JObject) return null;
            string text = current as string ?? "";
            switch (hint)
            {
                case "multiline":
                {
                    var edit = new TextEdit { Text = text, CustomMinimumSize = new Vector2(0, 54 * T.Scale), WrapMode = TextEdit.LineWrappingMode.Boundary, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    edit.FocusExited += () => { if (edit.Text != text) { text = edit.Text; changed(text); } };
                    return edit;
                }
                case "variable-name":
                    return TextWithMenu(text, changed, VariableNames, "The name of a variable. ▾ lists the variables of Strand Variables nodes in this scene.");
                case "group":
                    return TextWithMenu(text, changed, Groups, "A node group. Leave empty for any node. ▾ lists the groups used in this scene.");
                case "input":
                    return TextWithMenu(text, changed, InputBindings, "<Keyboard>/space, <Mouse>/leftButton, <Gamepad>/buttonSouth, action:jump, wasd, arrows…");
                case "signal":
                    return TextWithMenu(text, changed, () => Members(sibling, "signal"), "A signal of the node. ▾ lists its signals.");
                case "method":
                    return TextWithMenu(text, changed, () => Members(sibling, "method"), "A method of the node. ▾ lists the methods of its script.");
                case "property":
                    return TextWithMenu(text, changed, () => Members(sibling, "property"), "A property path such as position, modulate:a or material:albedo_color.");
                case "scene-path":
                {
                    var row = new HBoxContainer();
                    var edit = TextField(text, v => changed(v));
                    edit.PlaceholderText = "res://levels/level_2.tscn";
                    row.AddChild(edit);
                    row.AddChild(T.IconButton("folder-open", "Pick a scene", () =>
                        EditorInterface.Singleton.PopupQuickOpen(Callable.From((string path) => { if (path.Length > 0) changed(path); }),
                            new Godot.Collections.Array<StringName> { "PackedScene" }), "…"));
                    return row;
                }
                default:
                    return null;
            }
        }

        Control ObjectEditor(object? current, Action<object?> set, string action)
        {
            string? path = (current as JObject)?.Str("object");
            var row = new HBoxContainer();
            var modes = new[] { "Self", "Target", "Node…", "By name" };
            bool byReference = path != null && path.StartsWith("#", StringComparison.Ordinal);
            int mode = path == null || path == Targets.Self ? 0 : path == Targets.Target ? 1 : byReference ? 2 : 3;
            var option = new OptionButton
            {
                TooltipText = "Self: this Event's node (its parent). Target: the other node of the Trigger (what entered the area, what was hit…). " +
                              "Node…: pick one in the scene. By name: the node with this name or path when it runs (\"HUD/Score\"), handy in instanced scenes.",
                CustomMinimumSize = new Vector2(84 * T.Scale, 0),
            };
            foreach (var m in modes) option.AddItem(m);
            option.Selected = mode;
            row.AddChild(option);

            var pick = new Button { Alignment = HorizontalAlignment.Left, Text = byReference ? ReferenceName(Index(path!)) ?? "(missing)" : "Pick…", Visible = mode == 2, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true, TooltipText = "Pick a node in the edited scene" };
            var nodeIcon = EditorInterface.Singleton.GetEditorTheme()?.GetIcon("Node", "EditorIcons");
            if (nodeIcon != null) pick.Icon = nodeIcon;
            row.AddChild(pick);
            var name = TextField(mode == 3 ? path! : "", v =>
            {
                string trimmed = v.Trim();
                set(trimmed.Length == 0 ? null : Reference("object", trimmed));
                Commit(action, rebuild: false);
            });
            name.Visible = mode == 3;
            name.PlaceholderText = "Name or path";
            row.AddChild(name);

            void PickNode()
            {
                EditorInterface.Singleton.PopupNodeSelector(Callable.From((NodePath picked) =>
                {
                    if (picked.IsEmpty || target == null) return;
                    var root = EditorInterface.Singleton.GetEditedSceneRoot();
                    var node = root?.GetNodeOrNull(picked);
                    if (node == null) return;
                    if (node == target.GetParent()) { set(null); Commit(action, rebuild: true); return; }
                    var refs = References();
                    var relative = target.GetPathTo(node);
                    int index = -1;
                    for (int i = 0; i < refs.Count; i++)
                        if (refs[i].VariantType == Variant.Type.NodePath && refs[i].AsNodePath().ToString() == relative.ToString()) index = i;
                    if (index < 0) { refs.Add(relative); index = refs.Count - 1; }
                    set(Reference("object", "#" + index.ToString(CultureInfo.InvariantCulture)));
                    Commit(action, rebuild: true, references: refs);
                }));
            }
            pick.Pressed += PickNode;
            option.ItemSelected += i =>
            {
                pick.Visible = i == 2;
                name.Visible = i == 3;
                if (i == 2) { PickNode(); return; }
                if (i == 3) { name.GrabFocus(); return; }
                set(i == 1 ? Reference("object", Targets.Target) : null);
                Commit(action, rebuild: true);
            };
            return row;
        }

        Control AssetEditor(object? current, ParamDescriptor? p, Action<object?> changed)
        {
            string? path = (current as JObject)?.Str("asset");
            var row = new HBoxContainer();
            string shown = path == null ? "(none)"
                : path.StartsWith("#", StringComparison.Ordinal) ? ReferenceName(Index(path)) ?? "(missing)"
                : path.Substring(path.LastIndexOf('/') + 1);
            var button = new Button { Text = shown, ClipText = true, Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = path ?? "Pick a resource" };
            var baseType = p?.Hint switch { "audio" => "AudioStream", "scene" => "PackedScene", _ => "Resource" };
            var typeIcon = EditorInterface.Singleton.GetEditorTheme()?.GetIcon(baseType, "EditorIcons");
            if (typeIcon != null) button.Icon = typeIcon;
            button.Pressed += () => EditorInterface.Singleton.PopupQuickOpen(Callable.From((string picked) =>
            {
                if (picked.Length > 0) changed(Reference("asset", picked));
            }), new Godot.Collections.Array<StringName> { baseType });
            row.AddChild(button);
            if (path != null) row.AddChild(T.IconButton("x", "Clear", () => changed(null), "✕"));
            return row;
        }

        Control ValuesEditor(List<object?>? items, Action<object?> set, Func<string, object?> sibling)
        {
            var box = new VBoxContainer();
            var list = items ?? new List<object?>();
            for (int i = 0; i < list.Count; i++)
            {
                int index = i;
                var row = new HBoxContainer();
                var editor = ValueEditor(list[i], ParamType.Any, null, v => { list[index] = v; set(list); }, "", sibling, 2);
                editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(editor);
                row.AddChild(T.IconButton("minus", "Remove this part", () => { list.RemoveAt(index); set(list); Commit("Remove part", rebuild: true); }, "−"));
                box.AddChild(row);
            }
            var add = new Button { Text = "+ Add part", Flat = true, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            add.Pressed += () => { list.Add(""); set(list); Commit("Add part", rebuild: true); };
            box.AddChild(add);
            return box;
        }

        Control AnyEditor(object? current, Action<object?> set, Func<string, object?> sibling)
        {
            var kinds = new[] { "Text", "Number", "Yes/No", "Vector3", "Nothing" };
            int kind = current switch { string _ => 0, double _ => 1, bool _ => 2, List<object?> _ => 3, null => 4, _ => 0 };
            var row = new HBoxContainer();
            var option = new OptionButton { CustomMinimumSize = new Vector2(70 * T.Scale, 0), TooltipText = "The kind of value" };
            foreach (var k in kinds) option.AddItem(k);
            option.Selected = kind;
            option.ItemSelected += i =>
            {
                set(i switch { 0 => "", 1 => 0.0, 2 => false, 3 => new List<object?> { 0.0, 0.0, 0.0 }, _ => null });
                Commit("Change value kind", rebuild: true);
            };
            row.AddChild(option);
            var type = kind switch { 0 => ParamType.String, 1 => ParamType.Number, 2 => ParamType.Bool, 3 => ParamType.Vector3, _ => ParamType.Any };
            if (type != ParamType.Any)
            {
                var editor = LiteralEditor(current, type, null, set, sibling);
                editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(editor);
            }
            return row;
        }

        static JObject Reference(string key, string path)
        {
            var o = new JObject();
            o.Set(key, path);
            return o;
        }

        static bool Compatible(ParamType returns, ParamType type)
        {
            if (returns == ParamType.Any || type == ParamType.Any) return true;
            if (type == ParamType.Number || type == ParamType.Integer) return returns == ParamType.Number;
            if (type == ParamType.Enum) return returns == ParamType.String;
            return returns == type;
        }

        // ------------------------------------------------------------------ scene lookups

        Godot.Collections.Array References()
        {
            var refs = target?.Get("References");
            return refs is Variant v && v.VariantType == Variant.Type.Array ? v.AsGodotArray().Duplicate() : new Godot.Collections.Array();
        }

        static int Index(string path) => int.TryParse(path.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : -1;

        /// <summary>The display name of a References entry: a node's name or a resource's file name.</summary>
        string? ReferenceName(int index)
        {
            var refs = References();
            if (target == null || index < 0 || index >= refs.Count) return null;
            var item = refs[index];
            switch (item.VariantType)
            {
                case Variant.Type.NodePath:
                    return target.GetNodeOrNull(item.AsNodePath())?.Name;
                case Variant.Type.String:
                    string text = item.AsString();
                    return text.Substring(text.LastIndexOf('/') + 1);
                case Variant.Type.Object:
                    return item.AsGodotObject() is Resource r ? (r.ResourcePath.Length > 0 ? r.ResourcePath.Substring(r.ResourcePath.LastIndexOf('/') + 1) : r.GetClass()) : null;
                default:
                    return null;
            }
        }

        Node? Resolve(object? value)
        {
            if (target == null) return null;
            string? path = (value as JObject)?.Str("object");
            if (path == null || path == Targets.Self) return target.GetParent();
            if (path == Targets.Target) return null;
            if (path.StartsWith("#", StringComparison.Ordinal))
            {
                var refs = References();
                int i = Index(path);
                return i >= 0 && i < refs.Count && refs[i].VariantType == Variant.Type.NodePath ? target.GetNodeOrNull(refs[i].AsNodePath()) : null;
            }
            return target.GetParent()?.GetNodeOrNull(path) ?? EditorInterface.Singleton.GetEditedSceneRoot()?.FindChild(path, true, false);
        }

        IEnumerable<string> Members(Func<string, object?> sibling, string what)
        {
            var node = Resolve(sibling("target"));
            var names = new List<string>();
            if (node == null) return names;
            if (what == "signal")
            {
                foreach (var s in node.GetSignalList()) names.Add(s["name"].AsString());
            }
            else if (what == "method")
            {
                if (node.GetScript().AsGodotObject() is Script script)
                    foreach (var m in script.GetScriptMethodList())
                    {
                        string n = m["name"].AsString();
                        if (!n.StartsWith("_", StringComparison.Ordinal)) names.Add(n);
                    }
                foreach (var m in node.GetMethodList())
                {
                    string n = m["name"].AsString();
                    if (!n.StartsWith("_", StringComparison.Ordinal) && (n.StartsWith("play", StringComparison.Ordinal) || n.StartsWith("stop", StringComparison.Ordinal)
                        || n.StartsWith("start", StringComparison.Ordinal) || n == "queue_free" || n == "show" || n == "hide")) names.Add(n);
                }
            }
            else
            {
                foreach (var prop in node.GetPropertyList())
                {
                    var usage = (PropertyUsageFlags)prop["usage"].AsInt64();
                    if ((usage & PropertyUsageFlags.Editor) != 0 && (Variant.Type)prop["type"].AsInt64() != Variant.Type.Nil)
                        names.Add(prop["name"].AsString());
                }
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        static IEnumerable<string> VariableNames()
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            var root = EditorInterface.Singleton.GetEditedSceneRoot();
            if (root != null) CollectVariables(root, names);
            return names;
        }

        static void CollectVariables(Node node, SortedSet<string> into)
        {
            if (T.HasScript(node, "StrandVariables") && node.Get("Variables").VariantType == Variant.Type.Dictionary)
                foreach (var key in node.Get("Variables").AsGodotDictionary().Keys) into.Add(key.AsString());
            foreach (var child in node.GetChildren()) CollectVariables(child, into);
        }

        static IEnumerable<string> Groups()
        {
            var groups = new SortedSet<string>(StringComparer.Ordinal);
            var root = EditorInterface.Singleton.GetEditedSceneRoot();
            if (root != null) CollectGroups(root, groups);
            return groups;
        }

        static void CollectGroups(Node node, SortedSet<string> into)
        {
            foreach (var g in node.GetGroups())
            {
                string name = g.ToString();
                if (!name.StartsWith("_", StringComparison.Ordinal) && name != "strand_save_state") into.Add(name);
            }
            foreach (var child in node.GetChildren()) CollectGroups(child, into);
        }

        static IEnumerable<string> InputBindings()
        {
            var list = new List<string>
            {
                "<Keyboard>/space", "<Keyboard>/enter", "<Keyboard>/e", "<Keyboard>/f", "<Keyboard>/q", "<Keyboard>/r", "<Keyboard>/escape",
                "<Mouse>/leftButton", "<Mouse>/rightButton", "<Gamepad>/buttonSouth", "<Gamepad>/buttonEast", "<Gamepad>/leftStick",
                "wasd", "arrows",
            };
            foreach (var prop in ProjectSettings.Singleton.GetPropertyList())
            {
                string name = prop["name"].AsString();
                if (name.StartsWith("input/", StringComparison.Ordinal)) list.Add("action:" + name.Substring("input/".Length));
            }
            return list;
        }

        // ------------------------------------------------------------------ writing

        /// <summary>Writes the working copy to the Event's Document through the undo history.</summary>
        void Commit(string action, bool rebuild, bool merge = false, Godot.Collections.Array? references = null)
        {
            if (target == null || !IsInstanceValid(target)) return;
            string text = JsonModel.Write(doc);
            if (text == lastText && references == null) { if (rebuild) QueueRebuild(); return; }
            string old = ReadDocument();
            lastText = text;
            var undo = StrandPlugin.Undo;
            if (undo != null)
            {
                undo.CreateAction("Strand: " + action, merge ? UndoRedo.MergeMode.Ends : UndoRedo.MergeMode.Disable, target);
                undo.AddDoProperty(target, "Document", text);
                undo.AddUndoProperty(target, "Document", old);
                if (references != null)
                {
                    undo.AddDoProperty(target, "References", references);
                    undo.AddUndoProperty(target, "References", target.Get("References"));
                }
                undo.CommitAction();
            }
            else
            {
                target.Set("Document", text);
                if (references != null) target.Set("References", references);
            }
            if (showJson) json.Text = text;
            if (rebuild) QueueRebuild();
            else
            {
                foreach (var refresh in refreshers) refresh();
                Validate();
            }
        }

        void Validate()
        {
            foreach (var child in problems.GetChildren()) { problems.RemoveChild(child); child.QueueFree(); }
            IReadOnlyList<Problem> found;
            try { found = Validator.Validate(EventDocument.Parse(lastText), StrandCatalog.Current); }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is InvalidOperationException)
            {
                found = new[] { new Problem("", "invalid-document", e.Message) };
            }
            int shown = 0;
            foreach (var problem in found)
            {
                if (shown++ >= 8) break;
                var label = new Label { Text = "⚠ " + (problem.Path.Length > 0 ? problem.Path + ": " : "") + problem.Message, AutowrapMode = TextServer.AutowrapMode.WordSmart };
                label.AddThemeColorOverride("font_color", T.Problem);
                problems.AddChild(label);
            }
            if (found.Count > shown)
                problems.AddChild(T.Caption($"…and {found.Count - shown} more problems"));
        }
    }

    /// <summary>The document a new Strand Event starts with.</summary>
    internal static class StrandEventDefaults
    {
        public static string Empty => StrandEvent.EmptyDocument;
    }
}
#endif
