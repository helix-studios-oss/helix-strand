#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Catalog;
using Strand.Documents;
using Strand.Json;
using Strand.Values;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// The Strand Event Inspector: a Triggers list and an Instructions list of cards, each with its
    /// settings, nested lists for If/While/Repeat and "Add…" buttons that open a searchable picker.
    /// Edits the component's JSON document; every change is undoable.
    /// </summary>
    [CustomEditor(typeof(StrandEvent))]
    internal sealed class StrandEventEditor : UnityEditor.Editor
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<string> Collapsed = new HashSet<string>();
        static readonly string[] Policies = { "ignore", "restart", "queue", "parallel" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<string> PolicyLabels = new List<string>
            { "Ignore new requests", "Restart from the top", "Queue requests", "Run in parallel" };

        SerializedProperty documentProp = null!;
        VisualElement root = null!;
        VisualElement content = null!;
        Label? status;
        Label? running;
        TextField? jsonView;
        JObject? doc;
        string lastJson = "";
        readonly Dictionary<string, VisualElement> cards = new Dictionary<string, VisualElement>();
        readonly List<Action> refreshers = new List<Action>();
        readonly HashSet<string> highlighted = new HashSet<string>();
        readonly List<string> activePaths = new List<string>();

        StrandEvent Component => (StrandEvent)target;

        public override VisualElement CreateInspectorGUI()
        {
            documentProp = serializedObject.FindProperty("document");
            root = new VisualElement();
            if (targets.Length > 1)
            {
                root.Add(new HelpBox("Editing several Strand Events at once is not supported yet.", HelpBoxMessageType.Info));
                return root;
            }
            content = new VisualElement();
            root.Add(content);
            Rebuild();
            root.schedule.Execute(Poll).Every(200);
            return root;
        }

        // ------------------------------------------------------------------ document sync

        void Poll()
        {
            if (target == null || doc == null && content == null) return;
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
            refreshers.Clear();
            highlighted.Clear();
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
            content.Add(Section("Triggers", doc, "triggers", NodeKind.Trigger, "triggers",
                "Triggers start the Event when something happens."));
            content.Add(Section("Instructions", doc, "instructions", NodeKind.Instruction, "instructions",
                "Instructions run from top to bottom. Some wait; some contain more Instructions."));
            content.Add(Advanced());
            Validate();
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
            var row = Row();
            row.Add(new Button(() => { Set(raw.value); }) { text = "Apply text" });
            row.Add(new Button(() => { Set(StrandEvent.EmptyDocument); }) { text = "Reset to an empty Event" });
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

        // ------------------------------------------------------------------ header and sections

        VisualElement Header()
        {
            var box = new VisualElement();
            box.style.backgroundColor = StrandEditorStyles.Card;
            box.style.borderLeftWidth = 4;
            box.style.borderLeftColor = StrandEditorStyles.Brand;
            StrandEditorStyles.Radius(box.style, 3);
            StrandEditorStyles.Padding(box.style, 8, 6);
            box.style.marginTop = 4;

            var top = Row();
            var badge = new Label("STRAND EVENT");
            badge.style.color = StrandEditorStyles.Brand;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.fontSize = 10;
            badge.style.marginRight = 8;
            top.Add(badge);
            var nameField = new TextField { value = doc!.Str("name") ?? "", isDelayed = true, tooltip = "A name for this Event (optional)." };
            nameField.style.flexGrow = 1;
            nameField.RegisterValueChangedCallback(e => { doc.Set("name", e.newValue); Commit(false); });
            top.Add(nameField);
            box.Add(top);

            var reentry = doc.Get("reentry") as JObject;
            string policy = reentry?.Str("policy") ?? "ignore";
            int policyIndex = Math.Max(0, Array.IndexOf(Policies, policy));
            var policyRow = Row();
            policyRow.style.marginTop = 4;
            policyRow.Add(FieldLabel("If already running", "What happens when a Trigger fires while this Event is still running."));
            var policyField = new DropdownField(PolicyLabels, policyIndex);
            policyField.style.flexGrow = 1;
            policyRow.Add(policyField);
            var limitField = new IntegerField { isDelayed = true, tooltip = "Queue: how many requests can wait. Parallel: how many runs at once." };
            limitField.style.width = 50;
            limitField.value = reentry?.Get("limit") is double l ? (int)l : (policy == "parallel" ? 4 : 1);
            limitField.style.display = policy == "queue" || policy == "parallel" ? DisplayStyle.Flex : DisplayStyle.None;
            policyRow.Add(limitField);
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
                var r = doc.Get("reentry") as JObject;
                if (r == null) return;
                r.Set("limit", (double)Math.Max(1, e.newValue));
                Commit(false);
            });
            box.Add(policyRow);

            status = new Label();
            status.style.marginTop = 4;
            status.style.whiteSpace = WhiteSpace.Normal;
            box.Add(status);
            running = new Label();
            running.style.color = StrandEditorStyles.Running;
            running.style.display = DisplayStyle.None;
            box.Add(running);
            return box;
        }

        VisualElement Section(string title, JObject owner, string key, NodeKind kind, string path, string help)
        {
            var section = new VisualElement();
            section.style.marginTop = 10;
            var header = Row();
            var label = new Label(title.ToUpperInvariant()) { tooltip = help };
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = StrandEditorStyles.Accent(kind);
            header.Add(label);
            int count = (owner.Get(key) as List<object?>)?.Count ?? 0;
            var countLabel = new Label(count.ToString(CultureInfo.InvariantCulture));
            countLabel.style.color = StrandEditorStyles.Muted;
            countLabel.style.marginLeft = 6;
            header.Add(countLabel);
            section.Add(header);
            section.Add(NodeList(owner, () => owner, key, kind, path));
            return section;
        }

        VisualElement Advanced()
        {
            var foldout = new Foldout { text = "Document (JSON)", value = false };
            foldout.style.marginTop = 10;
            jsonView = new TextField { multiline = true, value = lastJson, isReadOnly = true };
            jsonView.style.whiteSpace = WhiteSpace.Normal;
            foldout.Add(jsonView);
            var row = Row();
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
            foldout.Add(new Label($"Object references: {Component.References.Count}") { style = { color = StrandEditorStyles.Muted, marginTop = 2 } });
            return foldout;
        }

        // ------------------------------------------------------------------ node lists and cards

        /// <param name="owner">The object holding the list, if it exists yet.</param>
        /// <param name="ensureOwner">Creates the holder when the first node is added.</param>
        VisualElement NodeList(JObject? owner, Func<JObject> ensureOwner, string key, NodeKind kind, string path)
        {
            var container = new VisualElement();
            container.style.marginTop = 3;
            var list = owner?.Get(key) as List<object?>;
            if (list != null)
                for (int i = 0; i < list.Count; i++) container.Add(Card(list, i, kind, path + "/" + i));

            var buttons = Row();
            buttons.style.marginTop = 2;
            var add = new Button { text = "Add " + StrandEditorStyles.KindName(kind) + "…" };
            add.style.flexGrow = 1;
            add.style.marginLeft = 0;
            add.style.height = 22;
            add.clicked += () => NodePicker.Show(add, kind, null, d =>
            {
                ensureOwner().Arr(key).Add(NewNode(d));
                Commit(true);
            });
            buttons.Add(add);
            var paste = new Button { text = "Paste", tooltip = "Paste a copied " + StrandEditorStyles.KindName(kind) + " at the end of this list." };
            paste.style.marginRight = 0;
            paste.style.height = 22;
            paste.clicked += () =>
            {
                var node = ClipboardNode(kind);
                if (node == null)
                {
                    Debug.LogWarning($"[Strand] The clipboard does not hold a {StrandEditorStyles.KindName(kind)}. Use Copy in a card's ⋮ menu first.");
                    return;
                }
                ensureOwner().Arr(key).Add(node);
                Commit(true);
            };
            buttons.Add(paste);
            container.Add(buttons);
            return container;
        }

        VisualElement Card(List<object?> list, int index, NodeKind kind, string path)
        {
            var card = new VisualElement();
            card.style.backgroundColor = StrandEditorStyles.Card;
            card.style.borderLeftWidth = 3;
            card.style.borderLeftColor = StrandEditorStyles.Accent(kind);
            StrandEditorStyles.Radius(card.style, 3);
            card.style.marginBottom = 3;
            cards[path] = card;

            var node = list[index] as JObject;
            string type = node?.Str("type") ?? "";
            bool known = StrandCatalog.Current.TryGet(type, kind, out var descriptor);
            string stateKey = target.GetHashCode() + ":" + path; // per-object key for this Editor session
            bool expanded = !Collapsed.Contains(stateKey);

            var header = Row();
            header.style.backgroundColor = StrandEditorStyles.CardHeader;
            StrandEditorStyles.Padding(header.style, 4, 2);
            StrandEditorStyles.Radius(header.style, 3);
            var arrow = new Label(expanded ? "▾" : "▸");
            arrow.style.width = 14;
            header.Add(arrow);

            bool enabled = !(node?.Get("enabled") is bool b) || b;
            var enabledToggle = new Toggle { value = enabled, tooltip = "Enabled. Disabled nodes are skipped." };
            enabledToggle.style.marginRight = 4;
            header.Add(enabledToggle);

            var title = new Label(known ? descriptor.Title : (type.Length > 0 ? type : "(no type)"));
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginRight = 6;
            if (!known) title.style.color = StrandEditorStyles.Problem;
            header.Add(title);
            var summary = new Label();
            summary.style.color = StrandEditorStyles.Muted;
            summary.style.flexGrow = 1;
            summary.style.flexShrink = 1;
            summary.style.overflow = Overflow.Hidden;
            summary.style.whiteSpace = WhiteSpace.NoWrap;
            header.Add(summary);

            if (kind == NodeKind.Condition && node != null)
            {
                bool negate = node.Get("negate") is bool n && n;
                var not = new Button { text = "NOT", tooltip = "Invert this Condition." };
                not.style.unityFontStyleAndWeight = negate ? FontStyle.Bold : FontStyle.Normal;
                not.style.opacity = negate ? 1f : 0.45f;
                not.clicked += () =>
                {
                    if (node.Get("negate") is bool v && v) node.Remove("negate"); else node.Set("negate", true);
                    Commit(true);
                };
                header.Add(not);
            }

            var menu = new Button { text = "⋮", tooltip = "Move, duplicate, copy or delete." };
            menu.style.width = 20;
            menu.clicked += () => ShowCardMenu(menu, list, index, kind);
            header.Add(menu);
            card.Add(header);

            var body = new VisualElement();
            StrandEditorStyles.Padding(body.style, 6, 4);
            body.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
            card.Add(body);

            if (node != null && known)
            {
                if (descriptor.Params.Count == 0)
                    body.Add(new Label("No settings.") { style = { color = StrandEditorStyles.Muted } });
                foreach (var p in descriptor.Params) body.Add(ParamField(node, p, path));
                if (!string.IsNullOrEmpty(descriptor.Description)) title.tooltip = descriptor.Description;
                Action refresh = () => summary.text = Summary(node, descriptor);
                refreshers.Add(refresh);
                refresh();
            }
            else
            {
                body.Add(new HelpBox(node == null ? "This entry is not a node." : $"Unknown {StrandEditorStyles.KindName(kind)} '{type}'. Is the package that defines it installed?", HelpBoxMessageType.Warning));
            }

            card.style.opacity = enabled ? 1f : 0.55f;
            enabledToggle.RegisterValueChangedCallback(e =>
            {
                if (node == null) return;
                if (e.newValue) node.Remove("enabled"); else node.Set("enabled", false);
                card.style.opacity = e.newValue ? 1f : 0.55f;
                Commit(false);
            });

            void Toggle()
            {
                bool show = body.style.display == DisplayStyle.None;
                body.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                arrow.text = show ? "▾" : "▸";
                if (show) Collapsed.Remove(stateKey); else Collapsed.Add(stateKey);
            }
            arrow.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Toggle(); });
            title.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Toggle(); });
            summary.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Toggle(); });
            return card;
        }

        void ShowCardMenu(VisualElement anchor, List<object?> list, int index, NodeKind kind)
        {
            var menu = new GenericMenu();
            AddItem("Move up", index > 0, () => { (list[index - 1], list[index]) = (list[index], list[index - 1]); });
            AddItem("Move down", index < list.Count - 1, () => { (list[index + 1], list[index]) = (list[index], list[index + 1]); });
            AddItem("Duplicate", true, () => list.Insert(index + 1, JsonModel.Clone(list[index])));
            menu.AddSeparator("");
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

        VisualElement ParamField(JObject node, ParamDescriptor p, string nodePath)
        {
            string name = p.Name;
            var parameters = node.Get("params") as JObject;
            object? current = parameters != null && parameters.Has(name) ? parameters.Get(name) : DefaultOf(p);

            if (p.Type == ParamType.Instructions || p.Type == ParamType.Conditions)
            {
                var block = new VisualElement();
                block.style.marginTop = 3;
                block.style.marginBottom = 2;
                // An Else has a single list; "Then" reads oddly under it, so it is shown as "Do".
                bool elseList = name == "then" && (node.Str("type") ?? "").StartsWith("core.control.else@", StringComparison.Ordinal);
                var caption = new Label(elseList ? "Do" : StrandEditorStyles.Nicify(name));
                caption.style.color = StrandEditorStyles.Muted;
                caption.style.fontSize = 11;
                block.Add(caption);
                var nested = new VisualElement();
                nested.style.backgroundColor = StrandEditorStyles.Nested;
                StrandEditorStyles.Radius(nested.style, 3);
                StrandEditorStyles.Padding(nested.style, 4, 3);
                nested.style.borderLeftWidth = 2;
                nested.style.borderLeftColor = StrandEditorStyles.Accent(p.Type == ParamType.Conditions ? NodeKind.Condition : NodeKind.Instruction);
                nested.Add(NodeList(parameters, () => node.Obj("params"),
                    name, p.Type == ParamType.Conditions ? NodeKind.Condition : NodeKind.Instruction, nodePath + "/" + name));
                block.Add(nested);
                return block;
            }

            var row = Row();
            row.style.marginTop = 1;
            row.style.alignItems = Align.FlexStart;
            row.Add(FieldLabel(StrandEditorStyles.Nicify(name), p.Description));
            var editor = ValueEditor(current, p.Type, p, v => { node.Obj("params").Set(name, v); }, nodePath);
            editor.style.flexGrow = 1;
            row.Add(editor);
            return row;
        }

        /// <summary>An editor for one value: a Signal box or a literal field, plus the Signal button.</summary>
        VisualElement ValueEditor(object? current, ParamType type, ParamDescriptor? p, Action<object?> set, string path)
        {
            var holder = Row();
            holder.style.alignItems = Align.FlexStart;
            VisualElement field;
            if (current is JObject sig && sig.Str("signal") is string signalId)
                field = SignalEditor(sig, signalId, () => { set(p != null ? DefaultOf(p) : ""); Commit(true); }, path);
            else
                field = LiteralEditor(current, type, p, v => { set(v); Commit(false); });
            field.style.flexGrow = 1;
            holder.Add(field);

            if (type != ParamType.Values)
            {
                var source = new Button { text = "ƒ", tooltip = "Use a Signal: a value computed while running (a variable, math, time, an object's position…)." };
                source.style.width = 20;
                source.clicked += () => NodePicker.Show(source, NodeKind.Signal, d => Compatible(d.Returns, type), d =>
                {
                    var s = new JObject();
                    s.Set("signal", d.Id);
                    var ps = new JObject();
                    foreach (var sp in d.Params) if (sp.Required) ps.Set(sp.Name, sp.Type == ParamType.String ? "" : null);
                    s.Set("params", ps);
                    set(s);
                    Commit(true);
                });
                holder.Add(source);
            }
            return holder;
        }

        VisualElement SignalEditor(JObject sig, string signalId, Action clear, string path)
        {
            var box = new VisualElement();
            box.style.backgroundColor = StrandEditorStyles.Nested;
            box.style.borderLeftWidth = 2;
            box.style.borderLeftColor = StrandEditorStyles.Accent(NodeKind.Signal);
            StrandEditorStyles.Radius(box.style, 3);
            StrandEditorStyles.Padding(box.style, 4, 2);
            var header = Row();
            bool known = StrandCatalog.Current.TryGet(signalId, NodeKind.Signal, out var d);
            var title = new Label("ƒ " + (known ? d.Title : signalId)) { tooltip = known ? d.Description : "Unknown Signal" };
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexGrow = 1;
            if (!known) title.style.color = StrandEditorStyles.Problem;
            header.Add(title);
            var remove = new Button(clear) { text = "×", tooltip = "Use a fixed value instead." };
            remove.style.width = 20;
            header.Add(remove);
            box.Add(header);
            if (known)
                foreach (var sp in d.Params) box.Add(ParamField(sig, sp, path + "/" + sp.Name));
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
                    var choices = new List<string>(p?.EnumValues ?? new string[0]);
                    var f = new DropdownField(choices, Math.Max(0, choices.IndexOf(current as string ?? "")));
                    f.RegisterValueChangedCallback(e => set(e.newValue));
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
                    return ObjectEditor(current, type, set);
                case ParamType.Values:
                    return ValuesEditor(current as List<object?>, set);
                default:
                    return AnyEditor(current, set);
            }
        }

        VisualElement ObjectEditor(object? current, ParamType type, Action<object?> set)
        {
            string key = type == ParamType.Asset ? "asset" : "object";
            string? path = (current as JObject)?.Str(key);
            var box = Row();
            var modes = type == ParamType.Asset
                ? new List<string> { "None", "Asset…" }
                : new List<string> { "Self", "Target (from the Trigger)", "Object…" };
            int mode = type == ParamType.Asset ? (path == null ? 0 : 1)
                : path == null || path == Targets.Self ? 0 : path == Targets.Target ? 1 : 2;
            var dropdown = new DropdownField(modes, mode);
            dropdown.style.width = 120;
            box.Add(dropdown);
            var objectField = new ObjectField
            {
                objectType = type == ParamType.Asset ? typeof(UnityEngine.Object) : typeof(GameObject),
                allowSceneObjects = type == ParamType.Object,
            };
            objectField.style.flexGrow = 1;
            if (path != null && path.StartsWith("#") && int.TryParse(path.Substring(1), out int index))
                objectField.value = Component.GetReference(index);
            bool picking = type == ParamType.Asset ? mode == 1 : mode == 2;
            objectField.style.display = picking ? DisplayStyle.Flex : DisplayStyle.None;
            box.Add(objectField);

            dropdown.RegisterValueChangedCallback(e =>
            {
                int m = modes.IndexOf(e.newValue);
                bool pick = type == ParamType.Asset ? m == 1 : m == 2;
                objectField.style.display = pick ? DisplayStyle.Flex : DisplayStyle.None;
                if (pick) return; // set when an object is chosen
                set(m == 1 && type == ParamType.Object ? Reference(key, Targets.Target) : null);
            });
            objectField.RegisterValueChangedCallback(e =>
            {
                if (e.newValue == null) { set(null); return; }
                Undo.RecordObject(Component, "Assign Strand object");
                int i = Component.AddReference(e.newValue);
                EditorUtility.SetDirty(Component);
                set(Reference(key, "#" + i.ToString(CultureInfo.InvariantCulture)));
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
                var row = Row();
                var editor = ValueEditor(list[i], ParamType.Any, null, v => { list[index] = v; set(list); }, "");
                editor.style.flexGrow = 1;
                row.Add(editor);
                var remove = new Button(() => { list.RemoveAt(index); set(list); Commit(true); }) { text = "−", tooltip = "Remove" };
                remove.style.width = 20;
                row.Add(remove);
                box.Add(row);
            }
            box.Add(new Button(() => { list.Add(""); set(list); Commit(true); }) { text = "+ Add part" });
            return box;
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<string> AnyKinds = new List<string> { "Text", "Number", "Yes/No", "Vector3", "Nothing" };

        VisualElement AnyEditor(object? current, Action<object?> set)
        {
            var box = Row();
            int kind = current switch
            {
                string _ => 0,
                double _ => 1,
                bool _ => 2,
                List<object?> _ => 3,
                null => 4,
                _ => 0,
            };
            var kindField = new DropdownField(AnyKinds, kind);
            kindField.style.width = 80;
            box.Add(kindField);
            var valueHolder = new VisualElement();
            valueHolder.style.flexGrow = 1;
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

        static object? DefaultOf(ParamDescriptor p) => p.Default != null ? JsonModel.From(p.Default) : (p.Type == ParamType.String ? "" : null);

        static float Num(List<object?>? v, int i) => v != null && i < v.Count && v[i] is double d ? (float)d : 0f;

        /// <summary>Float → double without float noise (0.1f → 0.1).</summary>
        static double ToDouble(float f) => double.Parse(f.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ summaries

        string Summary(JObject node, NodeDescriptor d)
        {
            var parameters = node.Get("params") as JObject;
            var parts = new List<string>();
            foreach (var p in d.Params)
            {
                object? v = parameters != null && parameters.Has(p.Name) ? parameters.Get(p.Name) : DefaultOf(p);
                if (p.Type == ParamType.Instructions || p.Type == ParamType.Conditions)
                {
                    int count = (v as List<object?>)?.Count ?? 0;
                    if (count > 0) parts.Add($"{count} {(p.Type == ParamType.Conditions ? "condition" : "instruction")}{(count == 1 ? "" : "s")}");
                    continue;
                }
                if (parts.Count >= 3) continue;
                parts.Add(Display(v, p.Type));
            }
            string text = string.Join("  ·  ", parts);
            return text.Length > 80 ? text.Substring(0, 79) + "…" : text;
        }

        string Display(object? v, ParamType type)
        {
            switch (v)
            {
                case null: return type == ParamType.Object ? "Self" : "nothing";
                case string s: return type == ParamType.Enum || type == ParamType.Color ? s : "\"" + (s.Length > 24 ? s.Substring(0, 23) + "…" : s) + "\"";
                case double d: return NumberText.Format(d);
                case bool b: return b ? "yes" : "no";
                case List<object?> list:
                    if (type == ParamType.Values) return string.Join(" + ", list.ConvertAll(x => Display(x, ParamType.Any)));
                    return "(" + string.Join(", ", list.ConvertAll(x => x is double n ? NumberText.Format(n) : "?")) + ")";
                case JObject o:
                {
                    if (o.Str("signal") is string id)
                    {
                        string title = StrandCatalog.Current.TryGet(id, out var sd) ? sd.Title : id;
                        string? name = (o.Get("params") as JObject)?.Str("name");
                        return "ƒ " + title + (name != null ? " " + name : "");
                    }
                    string? path = o.Str("object") ?? o.Str("asset");
                    if (path == Targets.Target) return "Target";
                    if (path == Targets.Self) return "Self";
                    if (path != null && path.StartsWith("#") && int.TryParse(path.Substring(1), out int i))
                    {
                        var obj = Component.GetReference(i);
                        return obj != null ? obj.name : "(missing)";
                    }
                    return path ?? "?";
                }
                default: return "?";
            }
        }

        // ------------------------------------------------------------------ validation and play mode

        void Validate()
        {
            if (status == null) return;
            IReadOnlyList<Problem> problems;
            try { problems = Validator.Validate(EventDocument.Parse(lastJson), StrandCatalog.Current); }
            catch (FormatException e) { problems = new[] { new Problem("", "invalid-json", e.Message) }; }

            foreach (var card in cards.Values) card.style.borderRightWidth = 0;
            if (problems.Count == 0)
            {
                status.text = "✓ Ready to run";
                status.style.color = StrandEditorStyles.Running;
                status.tooltip = "";
                return;
            }
            status.text = $"⚠ {problems.Count} problem{(problems.Count == 1 ? "" : "s")}: " + Describe(problems[0]) + (problems.Count > 1 ? " …" : "");
            status.style.color = StrandEditorStyles.Problem;
            status.tooltip = string.Join("\n", Array.ConvertAll(ToArray(problems), Describe));
            foreach (var problem in problems)
            {
                var card = CardFor(problem.Path);
                if (card == null) continue;
                card.style.borderRightWidth = 3;
                card.style.borderRightColor = StrandEditorStyles.Problem;
                card.tooltip = Describe(problem);
            }
        }

        static Problem[] ToArray(IReadOnlyList<Problem> list)
        {
            var array = new Problem[list.Count];
            for (int i = 0; i < array.Length; i++) array[i] = list[i];
            return array;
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

        void UpdateRunning()
        {
            if (running == null) return;
            var instance = Application.isPlaying ? Component.Instance : null;
            activePaths.Clear();
            if (instance != null) foreach (var run in instance.ActiveRuns) run.GetActivePaths(activePaths);

            if (Application.isPlaying)
            {
                running.style.display = DisplayStyle.Flex;
                running.text = instance == null
                    ? "Not running (see the Console for problems)."
                    : instance.ActiveRuns.Count == 0 ? (instance.IsEnabled ? "● Waiting for a Trigger" : "○ Disabled")
                    : $"▶ Running ({instance.ActiveRuns.Count} run{(instance.ActiveRuns.Count == 1 ? "" : "s")})";
            }
            else running.style.display = DisplayStyle.None;

            foreach (var path in new List<string>(highlighted))
            {
                if (activePaths.Contains(path)) continue;
                if (cards.TryGetValue(path, out var card)) card.style.backgroundColor = StrandEditorStyles.Card;
                highlighted.Remove(path);
            }
            foreach (var path in activePaths)
            {
                if (!cards.TryGetValue(path, out var card) || highlighted.Contains(path)) continue;
                card.style.backgroundColor = new Color(0.22f, 0.42f, 0.28f);
                highlighted.Add(path);
            }
        }

        // ------------------------------------------------------------------ helpers

        static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        static Label FieldLabel(string text, string? tooltip)
        {
            var label = new Label(text) { tooltip = tooltip ?? "" };
            label.style.width = 120;
            label.style.minWidth = 80;
            label.style.flexShrink = 1;
            label.style.paddingTop = 2;
            return label;
        }
    }
}
