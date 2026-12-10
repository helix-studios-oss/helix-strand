#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Catalog;
using Strand.Documents;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// The Strand Event Inspector. Each node is a one-line card whose title reads as a sentence
    /// ("Move Door by (0, 3, 0) in 1.5 s"); click it to edit its settings. Instructions that hold
    /// lists (If, While, Repeat) show them nested below. Edits the component's JSON document; every
    /// change is undoable.
    /// </summary>
    [CustomEditor(typeof(StrandEvent))]
    internal sealed class StrandEventEditor : UnityEditor.Editor
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<string> Expanded = new HashSet<string>();
        static readonly string[] Policies = { "ignore", "restart", "queue", "parallel" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<string> PolicyLabels = new List<string>
            { "Ignore the new trigger", "Restart from the top", "Queue it for later", "Run in parallel" };

        SerializedProperty documentProp = null!;
        VisualElement root = null!;
        VisualElement content = null!;
        Label? statusChip;
        JObject? doc;
        string lastJson = "";
        TextField? jsonView;
        IVisualElementScheduledItem? poll;
        bool disabled;
        readonly Dictionary<string, VisualElement> cardHeaders = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, VisualElement> cards = new Dictionary<string, VisualElement>();
        readonly List<Action> refreshers = new List<Action>();
        readonly HashSet<string> highlighted = new HashSet<string>();
        readonly List<string> activePaths = new List<string>();
        readonly Dictionary<string, Label> markChips = new Dictionary<string, Label>();
        readonly Dictionary<string, VisualElement> breakpointDots = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, JObject> nodesByPath = new Dictionary<string, JObject>();
        Strand.Runtime.EventInstance? watched;
        int shownVersion = -1;

        StrandEvent Component => (StrandEvent)target;
        string Key(string path) => target.GetHashCode().ToString(CultureInfo.InvariantCulture) + ":" + path;

        public override VisualElement CreateInspectorGUI()
        {
            documentProp = serializedObject.FindProperty("document");
            root = new VisualElement();
            root.style.marginTop = 2;
            if (targets.Length > 1)
            {
                root.Add(new HelpBox("Editing several Strand Events at once is not supported yet.", HelpBoxMessageType.Info));
                return root;
            }
            content = new VisualElement();
            root.Add(content);
            Rebuild();
            poll = root.schedule.Execute(Poll).Every(200);
            return root;
        }

        void OnEnable()
        {
            disabled = false;
            poll?.Resume();
        }

        void OnDisable()
        {
            // The Inspector can tear an editor down before it detaches the editor's UI, so stop polling
            // here: a destroyed editor's serializedObject throws.
            disabled = true;
            poll?.Pause();
            if (watched != null) StrandDebugger.Watch(watched, false);
            watched = null;
        }

        // ------------------------------------------------------------------ document sync

        void Poll()
        {
            if (disabled || this == null || target == null || content == null) return;
            serializedObject.Update();
            if (documentProp.stringValue != lastJson)
            {
                Rebuild(); // undo, redo, or an external change
                return;
            }
            UpdateRunning();
        }

        void Rebuild()
        {
            serializedObject.Update();
            lastJson = documentProp.stringValue;
            cards.Clear();
            cardHeaders.Clear();
            refreshers.Clear();
            highlighted.Clear();
            markChips.Clear();
            breakpointDots.Clear();
            nodesByPath.Clear();
            shownVersion = -1;
            content.Clear();
            try
            {
                doc = JsonModel.Parse(lastJson) as JObject;
            }
            catch (FormatException e)
            {
                doc = null;
                content.Add(InvalidJson(e.Message));
                return;
            }
            if (doc == null)
            {
                content.Add(InvalidJson("The document must be a JSON object."));
                return;
            }
            content.Add(Header());
            content.Add(Section("Triggers", "triggers", NodeKind.Trigger,
                "Triggers start the Event when something happens: the game starts, a key is pressed, an object enters a trigger…"));
            content.Add(Section("Instructions", "instructions", NodeKind.Instruction,
                "Instructions run from top to bottom each time a Trigger fires. Some wait (Wait, tweens); some hold more Instructions (If, While, Repeat)."));
            content.Add(Footer());
            Validate();
            UpdateRunning();
        }

        void Commit(bool rebuild)
        {
            if (doc == null) return;
            if (string.IsNullOrEmpty(doc.Str("id"))) doc.Set("id", Guid.NewGuid().ToString());
            string json = JsonModel.Write(doc);
            serializedObject.Update();
            documentProp.stringValue = json;
            serializedObject.ApplyModifiedProperties();
            lastJson = json;
            if (rebuild) Rebuild();
            else
            {
                foreach (var refresh in refreshers) refresh();
                if (jsonView != null) jsonView.value = json;
                Validate();
            }
        }

        VisualElement InvalidJson(string message)
        {
            var box = new VisualElement();
            box.Add(new HelpBox("This Strand Event's document is not valid JSON: " + message, HelpBoxMessageType.Error));
            var raw = new TextField { multiline = true, value = documentProp.stringValue };
            raw.style.minHeight = 120;
            box.Add(raw);
            var row = S.Row();
            row.Add(new Button(() => Set(raw.value)) { text = "Apply text" });
            row.Add(new Button(() => Set(StrandEvent.EmptyDocument)) { text = "Reset to an empty Event" });
            box.Add(row);
            return box;

            void Set(string text)
            {
                serializedObject.Update();
                documentProp.stringValue = text;
                serializedObject.ApplyModifiedProperties();
                Rebuild();
            }
        }

        // ------------------------------------------------------------------ header, sections, footer

        VisualElement Header()
        {
            var box = new VisualElement();
            box.style.backgroundColor = S.Card;
            S.Radius(box.style, 6);
            S.Padding(box.style, 8, 6);
            box.style.marginBottom = 8;

            var top = S.Row();
            var mark = StrandIcons.Image("strand-mark", Color.white, 20);
            mark.style.marginRight = 6;
            top.Add(mark);
            var nameField = new TextField { value = doc!.Str("name") ?? "", isDelayed = true, tooltip = "A name for this Event, to tell it apart from the others on this object." };
            nameField.style.flexGrow = 1;
            nameField.style.marginLeft = 0;
            nameField.style.fontSize = 13;
            nameField.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameField.RegisterValueChangedCallback(e => { doc.Set("name", e.newValue); Commit(false); });
            top.Add(nameField);
            statusChip = S.Chip("", S.Running);
            statusChip.style.marginLeft = 6;
            top.Add(statusChip);
            top.Add(S.IconButton("bug", "Debugger: what ran, in order, with the result of every step; breakpoints and stepping (Tools > Strand > Debugger).", () => StrandDebuggerWindow.Open(Component), 18));
            top.Add(S.IconButton("graduation-cap", "Strand Guide: what each piece does, with examples (Tools > Strand > Guide).", () => StrandGuide.OpenPage("topic:events"), 18));
            box.Add(top);

            var reentry = doc.Get("reentry") as JObject;
            string policy = reentry?.Str("policy") ?? "ignore";
            int policyIndex = Math.Max(0, Array.IndexOf(Policies, policy));
            var policyRow = S.Row();
            policyRow.style.marginTop = 4;
            var caption = new Label("If it fires while running")
            {
                tooltip = "What happens when a Trigger fires while this Event is still running (for example, during a Wait).\n" +
                          "Ignore: the new trigger is dropped. Restart: the running copy stops and a new one starts.\n" +
                          "Queue: it runs after the current one. Parallel: several copies run at once.",
            };
            caption.style.color = S.Muted;
            caption.style.fontSize = 11;
            caption.style.width = 140;
            policyRow.Add(caption);
            var policyField = new DropdownField(PolicyLabels, policyIndex);
            policyField.style.flexGrow = 1;
            policyRow.Add(policyField);
            var limitField = new IntegerField { isDelayed = true, tooltip = "Queue: how many triggers can wait. Parallel: how many copies run at once." };
            limitField.style.width = 44;
            limitField.value = reentry?.Get("limit") is double l ? (int)l : (policy == "parallel" ? 4 : 1);
            limitField.style.display = policy == "queue" || policy == "parallel" ? DisplayStyle.Flex : DisplayStyle.None;
            policyRow.Add(limitField);
            policyRow.Add(StrandGuide.HelpButton("topic:reentry", "When to use each option: open the Guide.", 16));
            policyField.RegisterValueChangedCallback(e =>
            {
                string p = Policies[Math.Max(0, PolicyLabels.IndexOf(e.newValue))];
                if (p == "ignore") doc.Remove("reentry");
                else
                {
                    var r = new JObject();
                    r.Set("policy", p);
                    doc.Set("reentry", r);
                }
                Commit(true);
            });
            limitField.RegisterValueChangedCallback(e =>
            {
                if (!(doc.Get("reentry") is JObject r)) return;
                r.Set("limit", (double)Math.Max(1, e.newValue));
                Commit(false);
            });
            box.Add(policyRow);
            return box;
        }

        VisualElement Section(string title, string key, NodeKind kind, string help)
        {
            var section = new VisualElement();
            section.style.marginBottom = 10;
            var header = S.Row();
            header.style.marginBottom = 4;
            header.style.paddingLeft = 2;
            header.Add(StrandIcons.Image(S.KindIcon(kind), S.Accent(kind), 14));
            var label = new Label(title.ToUpperInvariant()) { tooltip = help };
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.fontSize = 11;
            label.style.marginLeft = 5;
            label.style.color = S.Text;
            header.Add(label);
            int count = (doc!.Get(key) as List<object?>)?.Count ?? 0;
            if (count > 0) header.Add(S.Chip(count.ToString(CultureInfo.InvariantCulture), S.Muted));
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            header.Add(spacer);
            header.Add(StrandGuide.HelpButton("topic:" + key, help + "\n\nClick to open the Guide.", 16));
            section.Add(header);
            section.Add(NodeList(doc, () => doc!, key, kind, key, 0));
            return section;
        }

        VisualElement Footer()
        {
            var foldout = new Foldout { text = "Document (JSON)", value = false };
            foldout.style.marginTop = 2;
            foldout.style.opacity = 0.8f;
            jsonView = new TextField { multiline = true, value = lastJson, isReadOnly = true };
            jsonView.style.whiteSpace = WhiteSpace.Normal;
            foldout.Add(jsonView);
            var row = S.Row();
            row.Add(new Button(() => EditorGUIUtility.systemCopyBuffer = lastJson) { text = "Copy JSON" });
            row.Add(new Button(() =>
            {
                string text = EditorGUIUtility.systemCopyBuffer;
                try
                {
                    if (!(JsonModel.Parse(text) is JObject)) throw new FormatException("not an object");
                    serializedObject.Update();
                    documentProp.stringValue = text;
                    serializedObject.ApplyModifiedProperties();
                    Rebuild();
                }
                catch (Exception e) { Debug.LogWarning("[Strand] The clipboard does not hold an Event document: " + e.Message); }
            }) { text = "Paste JSON" });
            foldout.Add(row);
            foldout.Add(new Label($"Object references: {Component.References.Count}") { style = { color = S.Muted, marginTop = 2 } });
            return foldout;
        }

        // ------------------------------------------------------------------ node lists and cards

        /// <param name="owner">The object holding the list, if it exists yet.</param>
        /// <param name="ensureOwner">Creates the holder when the first node is added.</param>
        VisualElement NodeList(JObject? owner, Func<JObject> ensureOwner, string key, NodeKind kind, string path, int depth)
        {
            var container = new VisualElement();
            var list = owner?.Get(key) as List<object?>;
            if (list != null)
                for (int i = 0; i < list.Count; i++) container.Add(Card(list, i, kind, path + "/" + i, depth));
            container.Add(AddBar(ensureOwner, key, kind, path, depth));
            return container;
        }

        VisualElement AddBar(Func<JObject> ensureOwner, string key, NodeKind kind, string path, int depth)
        {
            var bar = S.Row();
            bar.style.height = depth == 0 ? 26 : 22;
            S.Radius(bar.style, 5);
            S.Border4(bar.style, 1, S.Border);
            bar.style.paddingLeft = 8;
            bar.style.paddingRight = 2;
            bar.style.marginTop = 1;
            S.Hoverable(bar, S.Bar, S.BarHover);
            bar.tooltip = $"Add a {S.KindName(kind)} at the end of this list.";
            bar.Add(StrandIcons.Image("plus", S.Accent(kind), 14));
            var label = new Label("Add " + S.KindName(kind) + "…");
            label.style.marginLeft = 6;
            label.style.color = S.Muted;
            label.style.flexGrow = 1;
            label.pickingMode = PickingMode.Ignore;
            bar.Add(label);
            Button? more = null;
            more = S.IconButton("ellipsis-vertical", "List options", () =>
            {
                var menu = new GenericMenu();
                var pasted = ClipboardNode(kind);
                if (pasted != null)
                    menu.AddItem(new GUIContent("Paste " + S.KindName(kind)), false, () =>
                    {
                        ensureOwner().Arr(key).Add(pasted);
                        Commit(true);
                    });
                else menu.AddDisabledItem(new GUIContent("Paste " + S.KindName(kind)));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Expand all"), false, () => { SetExpanded(path, true); Rebuild(); });
                menu.AddItem(new GUIContent("Collapse all"), false, () => { SetExpanded(path, false); Rebuild(); });
                menu.DropDown(more!.worldBound);
            });
            bar.Add(more);
            bar.RegisterCallback<MouseDownEvent>(e =>
            {
                if (e.button != 0 || more.worldBound.Contains(e.mousePosition)) return;
                NodePicker.Show(bar, kind, null, d =>
                {
                    var items = ensureOwner().Arr(key);
                    items.Add(NewNode(d));
                    if (HasSettings(d)) Expanded.Add(Key(path + "/" + (items.Count - 1)));
                    Commit(true);
                });
                e.StopPropagation();
            });
            return bar;
        }

        void SetExpanded(string prefix, bool expanded)
        {
            foreach (var path in cards.Keys)
            {
                if (!path.StartsWith(prefix + "/", StringComparison.Ordinal)) continue;
                if (expanded) Expanded.Add(Key(path)); else Expanded.Remove(Key(path));
            }
        }

        static bool HasSettings(NodeDescriptor d)
        {
            foreach (var p in d.Params) if (p.Type != ParamType.Instructions) return true;
            return false;
        }

        VisualElement Card(List<object?> list, int index, NodeKind kind, string path, int depth)
        {
            var node = list[index] as JObject;
            string type = node?.Str("type") ?? "";
            bool known = StrandCatalog.Current.TryGet(type, kind, out var descriptor);
            bool enabled = !(node?.Get("enabled") is bool b) || b;
            bool hasSettings = known && HasSettings(descriptor);
            bool expanded = hasSettings && Expanded.Contains(Key(path));

            var card = new VisualElement();
            card.style.marginBottom = 3;
            S.Radius(card.style, 5);
            card.style.backgroundColor = S.Card;
            card.style.overflow = Overflow.Hidden;
            cards[path] = card;
            if (node != null) nodesByPath[path] = node;

            // Header: chevron, breakpoint, icon, sentence, chips, menu, remove.
            var header = S.Row();
            header.style.minHeight = 26;
            header.style.paddingLeft = 4;
            header.style.paddingRight = 2;
            S.Hoverable(header, Color.clear, S.CardHover);
            cardHeaders[path] = header;
            var chevron = StrandIcons.Image(expanded ? "chevron-down" : "chevron-right", S.Muted, 12);
            chevron.style.marginRight = 3;
            chevron.style.opacity = hasSettings ? 1f : 0f;
            header.Add(chevron);
            if (kind == NodeKind.Instruction)
            {
                var dot = new VisualElement { tooltip = "Breakpoint: the Event pauses here, before this step starts. Remove it from the ⋮ menu." };
                dot.style.width = 9;
                dot.style.height = 9;
                S.Radius(dot.style, 4.5f);
                dot.style.backgroundColor = S.Danger;
                dot.style.marginRight = 4;
                dot.style.display = DisplayStyle.None;
                breakpointDots[path] = dot;
                header.Add(dot);
            }
            var icon = StrandIcons.Image(known ? descriptor.Icon : "triangle-alert", known ? S.NodeColor(descriptor) : S.Problem, 16);
            icon.style.marginRight = 7;
            header.Add(icon);
            if (kind == NodeKind.Condition && node?.Get("negate") is bool neg && neg)
            {
                var not = S.Chip("NOT", S.Danger, filled: true);
                not.style.marginLeft = 0;
                not.style.marginRight = 5;
                not.tooltip = "This Condition is inverted.";
                header.Add(not);
            }
            var sentence = new Label();
            sentence.style.flexGrow = 1;
            sentence.style.flexShrink = 1;
            sentence.style.whiteSpace = WhiteSpace.Normal;
            sentence.style.color = S.Text;
            sentence.style.paddingTop = 4;
            sentence.style.paddingBottom = 4;
            sentence.pickingMode = PickingMode.Ignore;
            header.Add(sentence);
            if (!enabled) header.Add(S.Chip("OFF", S.Muted));
            var markChip = S.Chip("", S.Running);
            markChip.style.display = DisplayStyle.None;
            markChips[path] = markChip;
            header.Add(markChip);
            var help = S.IconButton("circle-help", "What is it for? Open its page in the Guide.", () => StrandGuide.OpenNode(type));
            help.style.display = known ? DisplayStyle.Flex : DisplayStyle.None;
            header.Add(help);
            Button? menuButton = null;
            menuButton = S.IconButton("ellipsis-vertical", "Move, duplicate, copy, disable…", () => ShowCardMenu(menuButton!, list, index, kind, path));
            header.Add(menuButton);
            var remove = S.IconButton("minus", "Remove", () => { list.RemoveAt(index); Commit(true); });
            header.Add(remove);
            card.Add(header);

            if (node == null || !known)
            {
                sentence.text = S.Colored(S.Escape(type.Length > 0 ? type : "(no type)"), S.MissingHex, bold: true);
                var warning = new HelpBox(node == null ? "This entry is not a node." : $"Unknown {S.KindName(kind)} '{type}'. Is the module that defines it installed? (Tools > Strand > Modules)", HelpBoxMessageType.Warning);
                card.Add(warning);
                return card;
            }

            header.tooltip = descriptor.Title + (string.IsNullOrEmpty(descriptor.Description) ? "" : "\n" + descriptor.Description)
                + (descriptor.Deprecated != null ? "\nDeprecated: " + descriptor.Deprecated : "");
            if (descriptor.Deprecated != null) header.Add(S.Chip("OLD", S.Problem));
            Action refresh = () => sentence.text = StrandSentences.Node(node, descriptor, Component.GetReference);
            refreshers.Add(refresh);
            refresh();
            card.style.opacity = enabled ? 1f : 0.55f;

            // Body: simple settings (collapsible), then nested Instruction lists (always shown).
            var body = new VisualElement();
            body.style.backgroundColor = S.CardBody;
            body.style.paddingLeft = 10;
            body.style.paddingRight = 6;
            body.style.paddingTop = 5;
            body.style.paddingBottom = 6;
            body.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
            card.Add(body);
            foreach (var p in descriptor.Params)
                if (p.Type != ParamType.Instructions) body.Add(ParamField(node, descriptor, p, path, depth));

            foreach (var p in descriptor.Params)
                if (p.Type == ParamType.Instructions) card.Add(NestedInstructions(node, descriptor, p, path, depth));

            header.RegisterCallback<MouseDownEvent>(e =>
            {
                if (e.button != 0 || !hasSettings) return;
                if (menuButton.worldBound.Contains(e.mousePosition) || remove.worldBound.Contains(e.mousePosition) || help.worldBound.Contains(e.mousePosition)) return;
                bool show = body.style.display == DisplayStyle.None;
                body.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                chevron.image = StrandIcons.Get(show ? "chevron-down" : "chevron-right");
                if (show) Expanded.Add(Key(path)); else Expanded.Remove(Key(path));
            });
            return card;
        }

        VisualElement NestedInstructions(JObject node, NodeDescriptor d, ParamDescriptor p, string path, int depth)
        {
            var block = new VisualElement();
            block.style.paddingLeft = 12;
            block.style.paddingRight = 4;
            block.style.paddingBottom = 4;
            block.style.paddingTop = 2;
            block.style.backgroundColor = S.CardBody;
            int lists = 0;
            foreach (var q in d.Params) if (q.Type == ParamType.Instructions) lists++;
            // An Else has a single list; its caption reads "Do". Single-list nodes need no caption.
            if (lists > 1)
            {
                var caption = new Label(S.Nicify(p.Label ?? p.Name));
                caption.style.color = S.Muted;
                caption.style.fontSize = 10;
                caption.style.marginBottom = 2;
                block.Add(caption);
            }
            var guide = new VisualElement();
            guide.style.borderLeftWidth = 2;
            guide.style.borderLeftColor = new Color(S.Accent(NodeKind.Instruction).r, S.Accent(NodeKind.Instruction).g, S.Accent(NodeKind.Instruction).b, 0.45f);
            guide.style.paddingLeft = 6;
            var parameters = node.Get("params") as JObject;
            guide.Add(NodeList(parameters, () => node.Obj("params"), p.Name, NodeKind.Instruction, path + "/" + p.Name, depth + 1));
            block.Add(guide);
            return block;
        }

        void ShowCardMenu(VisualElement anchor, List<object?> list, int index, NodeKind kind, string? path = null)
        {
            var menu = new GenericMenu();
            var node = list[index] as JObject;
            AddItem("Move up", index > 0, () => { (list[index - 1], list[index]) = (list[index], list[index - 1]); });
            AddItem("Move down", index < list.Count - 1, () => { (list[index + 1], list[index]) = (list[index], list[index + 1]); });
            AddItem("Duplicate", true, () => list.Insert(index + 1, JsonModel.Clone(list[index])));
            menu.AddSeparator("");
            if (node != null)
            {
                bool enabled = !(node.Get("enabled") is bool b) || b;
                AddItem(enabled ? "Disable" : "Enable", true, () => { if (enabled) node.Set("enabled", false); else node.Remove("enabled"); });
                if (kind == NodeKind.Condition)
                {
                    bool negate = node.Get("negate") is bool n && n;
                    AddItem(negate ? "Remove NOT" : "Invert (NOT)", true, () => { if (negate) node.Remove("negate"); else node.Set("negate", true); });
                }
                if (kind == NodeKind.Instruction && path != null)
                {
                    bool on = HasBreakpoint(path, node);
                    menu.AddItem(new GUIContent(on ? "Remove breakpoint" : "Add breakpoint"), false, () => ToggleBreakpoint(path, node, !on));
                }
                menu.AddSeparator("");
            }
            menu.AddItem(new GUIContent("Copy"), false, () => EditorGUIUtility.systemCopyBuffer = JsonModel.Write(list[index]));
            var pasted = ClipboardNode(kind);
            AddItem("Paste below", pasted != null, () => list.Insert(index + 1, pasted));
            menu.AddSeparator("");
            AddItem("Delete", true, () => list.RemoveAt(index));
            menu.DropDown(anchor.worldBound);

            void AddItem(string label, bool on, Action action)
            {
                if (!on) { menu.AddDisabledItem(new GUIContent(label)); return; }
                menu.AddItem(new GUIContent(label), false, () => { action(); Commit(true); });
            }
        }

        static JObject? ClipboardNode(NodeKind kind)
        {
            try
            {
                return JsonModel.Parse(EditorGUIUtility.systemCopyBuffer) is JObject o && o.Str("type") is string t
                    && StrandCatalog.Current.TryGet(t, kind, out _) ? o : null;
            }
            catch (FormatException) { return null; }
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

        VisualElement ParamField(JObject node, NodeDescriptor d, ParamDescriptor p, string nodePath, int depth)
        {
            string name = p.Name;
            var parameters = node.Get("params") as JObject;
            object? current = parameters != null && parameters.Has(name) ? parameters.Get(name) : StrandSentences.DefaultOf(p);

            if (p.Type == ParamType.Conditions)
            {
                var block = new VisualElement();
                block.style.marginTop = 2;
                block.style.marginBottom = 3;
                var caption = new Label(name == "conditions" ? "Conditions (all must pass)" : S.Nicify(p.Label ?? name));
                caption.style.color = S.Muted;
                caption.style.fontSize = 10;
                caption.style.marginBottom = 2;
                block.Add(caption);
                var guide = new VisualElement();
                guide.style.borderLeftWidth = 2;
                var green = S.Accent(NodeKind.Condition);
                guide.style.borderLeftColor = new Color(green.r, green.g, green.b, 0.45f);
                guide.style.paddingLeft = 6;
                guide.Add(NodeList(parameters, () => node.Obj("params"), name, NodeKind.Condition, nodePath + "/" + name, depth + 1));
                block.Add(guide);
                return block;
            }

            var row = S.Row();
            row.style.marginTop = 1;
            row.style.marginBottom = 1;
            row.style.alignItems = Align.FlexStart;
            row.Add(FieldLabel(S.Nicify(p.Label ?? name), p.Description));
            var editor = ValueEditor(current, p.Type, p, v => node.Obj("params").Set(name, v), nodePath + "/" + name,
                sibling => parameters != null && parameters.Has(sibling) ? parameters.Get(sibling) : (d.Param(sibling) is ParamDescriptor sp ? StrandSentences.DefaultOf(sp) : null));
            editor.style.flexGrow = 1;
            editor.style.flexShrink = 1;
            row.Add(editor);
            return row;
        }

        /// <summary>An editor for one value: a Signal box or a literal field, plus the Signal button.</summary>
        VisualElement ValueEditor(object? current, ParamType type, ParamDescriptor? p, Action<object?> set, string path, Func<string, object?>? sibling = null)
        {
            var holder = S.Row();
            holder.style.alignItems = Align.FlexStart;
            VisualElement field;
            if (current is JObject sig && sig.Str("signal") is string signalId)
                field = SignalEditor(sig, signalId, () => { set(p != null ? StrandSentences.DefaultOf(p) : ""); Commit(true); }, path);
            else if (p != null && StrandFieldDrawers.DrawerFor(p.Hint) is Func<StrandFieldContext, VisualElement> drawer)
                field = drawer(new StrandFieldContext(p, current, Component, sibling ?? (_ => null), (v, redraw) => { set(v); Commit(redraw); }));
            else
                field = LiteralEditor(current, type, p, v => { set(v); Commit(false); });
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            holder.Add(field);

            if (type != ParamType.Values && !(current is JObject s2 && s2.Has("signal")))
            {
                Button? source = null;
                source = S.IconButton("square-function", "Use a Signal: a value computed while running (a variable, math, time, an object's position…).", () =>
                    NodePicker.Show(source!, NodeKind.Signal, d => Compatible(d.Returns, type), d =>
                    {
                        var s = new JObject();
                        s.Set("signal", d.Id);
                        var ps = new JObject();
                        foreach (var sp in d.Params) if (sp.Required) ps.Set(sp.Name, sp.Type == ParamType.String ? "" : null);
                        s.Set("params", ps);
                        set(s);
                        Commit(true);
                    }));
                holder.Add(source);
            }
            return holder;
        }

        VisualElement SignalEditor(JObject sig, string signalId, Action clear, string path)
        {
            var box = new VisualElement();
            box.style.backgroundColor = S.Nested;
            box.style.borderLeftWidth = 2;
            box.style.borderLeftColor = S.Accent(NodeKind.Signal);
            S.Radius(box.style, 4);
            S.Padding(box.style, 5, 3);
            var header = S.Row();
            bool known = StrandCatalog.Current.TryGet(signalId, NodeKind.Signal, out var d);
            header.Add(StrandIcons.Image(known ? d.Icon : "triangle-alert", known ? S.NodeColor(d) : S.Problem, 14));
            var title = new Label { tooltip = known ? d.Title + "\n" + d.Description : "Unknown Signal" };
            title.style.marginLeft = 5;
            title.style.flexGrow = 1;
            title.style.flexShrink = 1;
            title.style.whiteSpace = WhiteSpace.Normal;
            title.text = known ? StrandSentences.Node(sig, d, Component.GetReference, 1) : S.Colored(S.Escape(signalId), S.MissingHex);
            if (known) refreshers.Add(() => title.text = StrandSentences.Node(sig, d, Component.GetReference, 1));
            header.Add(title);
            header.Add(S.IconButton("x", "Use a fixed value instead", clear));
            box.Add(header);
            if (known)
                foreach (var sp in d.Params) box.Add(ParamField(sig, d, sp, path, 2));
            return box;
        }

        VisualElement LiteralEditor(object? current, ParamType type, ParamDescriptor? p, Action<object?> set)
        {
            switch (type)
            {
                case ParamType.Number:
                {
                    var f = new DoubleField { value = current is double d ? d : 0, isDelayed = true };
                    f.RegisterValueChangedCallback(e => set(e.newValue));
                    return f;
                }
                case ParamType.Integer:
                {
                    var f = new IntegerField { value = current is double d ? (int)d : 0, isDelayed = true };
                    f.RegisterValueChangedCallback(e => set((double)e.newValue));
                    return f;
                }
                case ParamType.String:
                {
                    var f = new TextField { value = current as string ?? "", isDelayed = true };
                    f.RegisterValueChangedCallback(e => set(e.newValue));
                    return f;
                }
                case ParamType.Bool:
                {
                    var f = new Toggle { value = current is bool b && b };
                    f.RegisterValueChangedCallback(e => set(e.newValue));
                    return f;
                }
                case ParamType.Enum:
                {
                    var values = new List<string>(p?.EnumValues ?? new string[0]);
                    var labels = values.ConvertAll(v => p != null && p.OptionLabel(v) != v ? p.OptionLabel(v) : S.Nicify(v));
                    var f = new DropdownField(labels, Math.Max(0, values.IndexOf(current as string ?? "")));
                    f.RegisterValueChangedCallback(e => set(values[Math.Max(0, labels.IndexOf(e.newValue))]));
                    return f;
                }
                case ParamType.Vector2:
                {
                    var v = current as List<object?>;
                    var f = new Vector2Field { value = new Vector2(Num(v, 0), Num(v, 1)) };
                    f.RegisterValueChangedCallback(e => set(new List<object?> { ToDouble(e.newValue.x), ToDouble(e.newValue.y) }));
                    return f;
                }
                case ParamType.Vector3:
                {
                    var v = current as List<object?>;
                    var f = new Vector3Field { value = new Vector3(Num(v, 0), Num(v, 1), Num(v, 2)) };
                    f.RegisterValueChangedCallback(e => set(new List<object?> { ToDouble(e.newValue.x), ToDouble(e.newValue.y), ToDouble(e.newValue.z) }));
                    return f;
                }
                case ParamType.Color:
                {
                    ColorText.TryParse(current as string ?? "#FFFFFF", out var r, out var g, out var b, out var a);
                    var f = new ColorField { value = new Color((float)r, (float)g, (float)b, (float)a), showAlpha = true };
                    f.RegisterValueChangedCallback(e => set("#" + (e.newValue.a >= 0.999f ? ColorUtility.ToHtmlStringRGB(e.newValue) : ColorUtility.ToHtmlStringRGBA(e.newValue))));
                    return f;
                }
                case ParamType.Object:
                case ParamType.Asset:
                    return ObjectEditor(current, type, p, set);
                case ParamType.Values:
                    return ValuesEditor(current as List<object?>, set);
                default:
                    return AnyEditor(current, set);
            }
        }

        VisualElement ObjectEditor(object? current, ParamType type, ParamDescriptor? p, Action<object?> set)
        {
            string key = type == ParamType.Asset ? "asset" : "object";
            string? path = (current as JObject)?.Str(key);
            var box = S.Row();
            var objectField = new ObjectField
            {
                objectType = type == ParamType.Asset ? StrandFieldDrawers.AssetTypeFor(p?.Hint) ?? typeof(UnityEngine.Object) : typeof(GameObject),
                allowSceneObjects = type == ParamType.Object,
            };
            objectField.style.flexGrow = 1;
            objectField.style.flexShrink = 1;
            if (path != null && path.StartsWith("#") && int.TryParse(path.Substring(1), out int index))
                objectField.value = Component.GetReference(index);
            objectField.RegisterValueChangedCallback(e =>
            {
                if (e.newValue == null) { set(null); Commit(true); return; }
                Undo.RecordObject(Component, "Assign Strand object");
                int i = Component.AddReference(e.newValue);
                EditorUtility.SetDirty(Component);
                set(Reference(key, "#" + i.ToString(CultureInfo.InvariantCulture)));
                Commit(true);
            });

            if (type == ParamType.Asset)
            {
                box.Add(objectField);
                return box;
            }
            var modes = new List<string> { "Self", "Target", "Object…", "By name" };
            bool byReference = path != null && path.StartsWith("#", StringComparison.Ordinal);
            int mode = path == null || path == Targets.Self ? 0 : path == Targets.Target ? 1 : byReference ? 2 : 3;
            var dropdown = new DropdownField(modes, mode)
            {
                tooltip = "Self: this Event's object. Target: the other object of the Trigger (what entered the trigger, what was hit…). " +
                          "Object…: pick one in the scene. By name: the active object with this name or path when it runs (\"HUD/Score\"), handy in prefabs.",
            };
            dropdown.style.width = 82;
            dropdown.style.flexShrink = 0;
            box.Add(dropdown);
            objectField.style.display = mode == 2 ? DisplayStyle.Flex : DisplayStyle.None;
            box.Add(objectField);
            var nameField = new TextField { isDelayed = true, value = mode == 3 ? path : "", tooltip = "The name or path of an active object, found when the Instruction runs." };
            nameField.style.flexGrow = 1;
            nameField.style.flexShrink = 1;
            nameField.style.display = mode == 3 ? DisplayStyle.Flex : DisplayStyle.None;
            nameField.RegisterValueChangedCallback(e =>
            {
                string text = e.newValue.Trim();
                set(text.Length == 0 ? null : Reference(key, text));
                Commit(false);
            });
            box.Add(nameField);
            dropdown.RegisterValueChangedCallback(e =>
            {
                int m = modes.IndexOf(e.newValue);
                objectField.style.display = m == 2 ? DisplayStyle.Flex : DisplayStyle.None;
                nameField.style.display = m == 3 ? DisplayStyle.Flex : DisplayStyle.None;
                if (m >= 2) return; // set when an object is chosen or a name typed
                set(m == 1 ? Reference(key, Targets.Target) : null);
                Commit(false);
            });
            return box;
        }

        static JObject Reference(string key, string path)
        {
            var o = new JObject();
            o.Set(key, path);
            return o;
        }

        VisualElement ValuesEditor(List<object?>? items, Action<object?> set)
        {
            var box = new VisualElement();
            var list = items ?? new List<object?>();
            for (int i = 0; i < list.Count; i++)
            {
                int index = i;
                var row = S.Row();
                var editor = ValueEditor(list[i], ParamType.Any, null, v => { list[index] = v; set(list); }, "");
                editor.style.flexGrow = 1;
                row.Add(editor);
                row.Add(S.IconButton("minus", "Remove this part", () => { list.RemoveAt(index); set(list); Commit(true); }));
                box.Add(row);
            }
            var add = new Button(() => { list.Add(""); set(list); Commit(true); }) { text = "+ Add part" };
            add.style.alignSelf = Align.FlexStart;
            box.Add(add);
            return box;
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<string> AnyKinds = new List<string> { "Text", "Number", "Yes/No", "Vector3", "Nothing" };

        VisualElement AnyEditor(object? current, Action<object?> set)
        {
            var box = S.Row();
            int kind = current switch
            {
                string _ => 0,
                double _ => 1,
                bool _ => 2,
                List<object?> _ => 3,
                null => 4,
                _ => 0,
            };
            var kindField = new DropdownField(AnyKinds, kind) { tooltip = "The type of this value." };
            kindField.style.width = 74;
            kindField.style.flexShrink = 0;
            box.Add(kindField);
            var valueHolder = new VisualElement();
            valueHolder.style.flexGrow = 1;
            valueHolder.style.flexShrink = 1;
            box.Add(valueHolder);
            Fill(kind, current);
            kindField.RegisterValueChangedCallback(e =>
            {
                int k = AnyKinds.IndexOf(e.newValue);
                object? v = k switch
                {
                    0 => "",
                    1 => 0.0,
                    2 => false,
                    3 => new List<object?> { 0.0, 0.0, 0.0 },
                    _ => null,
                };
                set(v);
                Fill(k, v);
            });
            return box;

            void Fill(int k, object? v)
            {
                valueHolder.Clear();
                var type = k switch
                {
                    0 => ParamType.String,
                    1 => ParamType.Number,
                    2 => ParamType.Bool,
                    3 => ParamType.Vector3,
                    _ => (ParamType?)null,
                };
                if (type != null) valueHolder.Add(LiteralEditor(v, type.Value, null, set));
            }
        }

        static bool Compatible(ParamType returns, ParamType type)
        {
            if (returns == ParamType.Any || type == ParamType.Any) return true;
            if (type == ParamType.Number || type == ParamType.Integer) return returns == ParamType.Number;
            if (type == ParamType.Enum) return returns == ParamType.String;
            return returns == type;
        }

        static float Num(List<object?>? v, int i) => v != null && i < v.Count && v[i] is double d ? (float)d : 0f;

        /// <summary>Float → double without float noise (0.1f → 0.1).</summary>
        static double ToDouble(float f) => double.Parse(f.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ validation and play mode

        void Validate()
        {
            if (statusChip == null) return;
            IReadOnlyList<Problem> problems;
            try { problems = Validator.Validate(EventDocument.Parse(lastJson), StrandCatalog.Current); }
            catch (FormatException e) { problems = new[] { new Problem("", "invalid-json", e.Message) }; }

            foreach (var card in cards.Values)
            {
                card.style.borderRightWidth = 0;
                card.tooltip = "";
            }
            if (problems.Count == 0)
            {
                if (!Application.isPlaying) SetStatus("✓ Ready", S.Running, "No problems found.");
                return;
            }
            var lines = new List<string>();
            foreach (var problem in problems) lines.Add(Describe(problem));
            SetStatus($"⚠ {problems.Count} problem{(problems.Count == 1 ? "" : "s")}", S.Problem, string.Join("\n", lines));
            foreach (var problem in problems)
            {
                var card = CardFor(problem.Path);
                if (card == null) continue;
                card.style.borderRightWidth = 3;
                card.style.borderRightColor = S.Problem;
                card.tooltip = Describe(problem);
            }
        }

        void SetStatus(string text, Color color, string tooltip)
        {
            if (statusChip == null) return;
            statusChip.text = text;
            statusChip.tooltip = tooltip;
            statusChip.style.color = color;
            statusChip.style.backgroundColor = new Color(color.r, color.g, color.b, 0.16f);
        }

        static string Describe(Problem p) => (p.Path.Length > 0 ? p.Path + ": " : "") + p.Message;

        VisualElement? CardFor(string path)
        {
            string p = path;
            while (p.Length > 0)
            {
                if (cards.TryGetValue(p, out var card)) return card;
                int slash = p.LastIndexOf('/');
                if (slash < 0) break;
                p = p.Substring(0, slash);
            }
            return null;
        }

        // ------------------------------------------------------------------ play mode: running cards, results, breakpoints

        bool HasBreakpoint(string path, JObject node)
        {
            var instance = Application.isPlaying ? Component.Instance : null;
            if (instance != null) return StrandDebugger.HasBreakpoint(instance, path, null) || (node.Get("breakpoint") is bool b && b && !Muted(instance, path));
            return node.Get("breakpoint") is bool on && on;
        }

        static bool Muted(Strand.Runtime.EventInstance instance, string path) =>
            !StrandDebugger.HasBreakpoint(instance, path, null) && StrandDebugger.IsMuted(instance, path);

        void ToggleBreakpoint(string path, JObject node, bool on)
        {
            // The document keeps it (while playing, until Play mode ends, like every change made then);
            // the running Event gets it now.
            if (on) node.Set("breakpoint", true); else node.Remove("breakpoint");
            Commit(false);
            var instance = Application.isPlaying ? Component.Instance : null;
            if (instance != null)
            {
                StrandDebugger.SetLiveBreakpoint(instance, path, on);
                StrandDebugger.MuteDocumentBreakpoint(instance, path, !on);
            }
            UpdateBreakpointDots();
        }

        void UpdateBreakpointDots()
        {
            foreach (var pair in breakpointDots)
            {
                bool on = nodesByPath.TryGetValue(pair.Key, out var node) && HasBreakpoint(pair.Key, node);
                pair.Value.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        void UpdateRunning()
        {
            var instance = Application.isPlaying ? Component.Instance : null;
            if (!ReferenceEquals(instance, watched))
            {
                if (watched != null) StrandDebugger.Watch(watched, false);
                watched = instance;
                if (watched != null) StrandDebugger.Watch(watched, true);
                shownVersion = -1;
            }
            activePaths.Clear();
            if (instance != null) foreach (var run in instance.ActiveRuns) run.GetActivePaths(activePaths);
            string? heldAt = null;
            if (instance != null) foreach (var h in StrandDebugger.Held) if (ReferenceEquals(h.Run.Event, instance)) { heldAt = h.Path; break; }
            var record = StrandDebugger.RecordOf(instance);

            if (Application.isPlaying)
            {
                if (instance == null) SetStatus("Not running", S.Problem, "The Event did not load. See the Console for problems.");
                else if (heldAt != null) SetStatus("⏸ Paused", S.Problem, $"Paused before {heldAt}. Continue or step in the Debugger (bug button).");
                else if (instance.ActiveRuns.Count > 0) SetStatus($"▶ Running{(instance.ActiveRuns.Count > 1 ? " ×" + instance.ActiveRuns.Count : "")}", S.Running, "Highlighted cards are running now.");
                else if (record != null && record.LastError != null && record.Marks.TryGetValue(record.LastErrorAt ?? "", out var m) && m.Run == record.LastRun)
                    SetStatus("⚠ Last run failed", S.Danger, $"Run {record.LastRun} stopped at {record.LastErrorAt}: {record.LastError}");
                else SetStatus(instance.IsEnabled ? "● Waiting" : "○ Disabled", instance.IsEnabled ? S.Running : S.Muted,
                    instance.IsEnabled ? "Waiting for a Trigger." + (record != null && record.Started > 0 ? $" Runs so far: {record.Started}." : "") : "The component is disabled.");
            }

            foreach (var path in new List<string>(highlighted))
            {
                if (activePaths.Contains(path) || path == heldAt) continue;
                if (cardHeaders.TryGetValue(path, out var header)) header.style.backgroundColor = Color.clear;
                highlighted.Remove(path);
            }
            foreach (var path in activePaths)
            {
                if (!cardHeaders.TryGetValue(path, out var header)) continue;
                header.style.backgroundColor = S.RunningCard; // every poll, since hovering resets it
                highlighted.Add(path);
            }
            if (heldAt != null && cardHeaders.TryGetValue(heldAt, out var heldHeader))
            {
                heldHeader.style.backgroundColor = S.PausedCard;
                highlighted.Add(heldAt);
            }

            if (StrandDebugger.Version == shownVersion) return;
            shownVersion = StrandDebugger.Version;
            UpdateBreakpointDots();
            UpdateMarks(record);
        }

        /// <summary>Shows on each card what it did the last time: ✓, false, skipped, canceled or the error.</summary>
        void UpdateMarks(StrandEventRecord? record)
        {
            foreach (var pair in markChips)
            {
                var chip = pair.Value;
                if (record == null || !Application.isPlaying || !record.Marks.TryGetValue(pair.Key, out var mark))
                {
                    chip.style.display = DisplayStyle.None;
                    continue;
                }
                bool latest = mark.Run == record.LastRun;
                (string text, Color color, string tip) = mark.Kind switch
                {
                    StrandMarkKind.Ok => ("✓", S.Running, "Finished"),
                    StrandMarkKind.False => ("✗", S.Problem, "Finished with a false result (an If whose Conditions failed, a check that did not pass…)"),
                    StrandMarkKind.Skipped => ("skipped", S.Muted, "Skipped: it is disabled"),
                    StrandMarkKind.Canceled => ("canceled", S.Muted, "Canceled while it ran (the Event stopped, restarted or was disabled)"),
                    StrandMarkKind.Error => ("error", S.Danger, "The run stopped here: " + (record.LastError ?? "error")),
                    StrandMarkKind.CheckTrue => ("true", S.Running, "This Condition was true"),
                    _ => ("false", S.Problem, "This Condition was false"),
                };
                chip.text = text;
                chip.style.color = color;
                chip.style.backgroundColor = new Color(color.r, color.g, color.b, 0.16f);
                chip.style.opacity = latest ? 1f : 0.45f;
                chip.tooltip = $"{tip}.\nRun {mark.Run} at {mark.Time:0.00} s{(latest ? " (the last run)" : $" (an earlier run; the last is {record.LastRun})")}.";
                chip.style.display = DisplayStyle.Flex;
            }
        }

        // ------------------------------------------------------------------ helpers

        static Label FieldLabel(string text, string? tooltip)
        {
            var label = new Label(text) { tooltip = tooltip ?? "" };
            label.style.width = 96;
            label.style.minWidth = 70;
            label.style.flexShrink = 0;
            label.style.paddingTop = 3;
            label.style.color = S.Muted;
            label.style.fontSize = 11;
            return label;
        }
    }
}
