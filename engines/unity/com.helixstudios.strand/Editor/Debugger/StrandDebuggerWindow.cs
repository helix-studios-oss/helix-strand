#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Strand.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Tools > Strand > Debugger: every run of every Event while playing, the result of each step
    /// and Condition, logs and errors with where they happened, live variables, and breakpoints
    /// with Continue, Step and Stop.
    /// </summary>
    internal sealed class StrandDebuggerWindow : EditorWindow
    {
        const string PrefRecord = "Strand.Debugger.Record";
        const string PrefSteps = "Strand.Debugger.EveryStep";
        const string PrefSelection = "Strand.Debugger.SelectionOnly";

        readonly List<StrandTraceEntry> all = new List<StrandTraceEntry>();
        readonly List<StrandTraceEntry> shown = new List<StrandTraceEntry>();
        readonly List<StrandEventRecord?> eventItems = new List<StrandEventRecord?>();
        ListView? timeline;
        ListView? eventsList;
        Label? countLabel;
        Label? details;
        VisualElement? detailButtons;
        VisualElement? pausedBar;
        Label? pausedText;
        Label? variables;
        ToolbarSearchField? search;
        IVisualElementScheduledItem? poll;
        StrandEventRecord? eventFilter;
        StrandEvent? pendingFocus;
        StrandTraceEntry? selected;
        int seenVersion = -1;
        string seenSearch = "";
        bool follow = true;
        bool wasPlaying;

        [MenuItem("Tools/Strand/Debugger", false, 2)]
        public static void Open() => Open(null);

        /// <summary>Opens the Debugger, showing only the Events of this component if given.</summary>
        public static void Open(StrandEvent? focus)
        {
            bool existed = HasOpenInstances<StrandDebuggerWindow>();
            var window = GetWindow<StrandDebuggerWindow>();
            window.titleContent = new GUIContent("Strand Debugger", StrandIcons.Get("bug"));
            window.minSize = new Vector2(640, 320);
            if (!existed) window.position = new Rect(window.position.x, window.position.y, 1000, 560);
            window.pendingFocus = focus;
            window.eventFilter = null;
            window.seenVersion = -1;
            window.Focus();
        }

        void OnEnable()
        {
            StrandDebugger.RecordAll = EditorPrefs.GetBool(PrefRecord, true);
            poll?.Resume();
        }

        void OnDisable()
        {
            // Without the window only the Events shown in an Inspector are traced.
            StrandDebugger.RecordAll = false;
            poll?.Pause();
        }

        // ------------------------------------------------------------------ layout

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();

            var toolbar = new Toolbar();
            toolbar.style.flexShrink = 0;
            toolbar.Add(Toggle("Record", "Record every Event while playing. Off: only the Events shown in an Inspector are recorded.",
                StrandDebugger.RecordAll, on => { StrandDebugger.RecordAll = on; EditorPrefs.SetBool(PrefRecord, on); }));
            toolbar.Add(Toggle("Every step", "Also list each step as it starts, not only its result.",
                EditorPrefs.GetBool(PrefSteps, false), on => { EditorPrefs.SetBool(PrefSteps, on); seenVersion = -1; }));
            toolbar.Add(Toggle("Selection only", "Only the Events of the selected objects.",
                EditorPrefs.GetBool(PrefSelection, false), on => { EditorPrefs.SetBool(PrefSelection, on); seenVersion = -1; }));
            toolbar.Add(Toggle("Pause on error", "Pause the game when a run stops with an error.",
                StrandDebugger.PauseOnError, on => { StrandDebugger.PauseOnError = on; EditorPrefs.SetBool(DebuggerSession.PrefPauseOnError, on); }));
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            toolbar.Add(spacer);
            search = new ToolbarSearchField { tooltip = "Filter by object, Event, step or message." };
            search.style.width = 200;
            search.RegisterValueChangedCallback(_ => seenVersion = -1);
            toolbar.Add(search);
            toolbar.Add(ToolButton("trash-2", "Clear the recording.", () => { StrandDebugger.Clear(); selected = null; }));
            toolbar.Add(ToolButton("save", "Save the recording as JSON (strand.trace/0), for example to share it or give it to an agent.", Save));
            toolbar.Add(ToolButton("circle-help", "How to debug Events: open the Guide.", () => StrandGuide.OpenPage("topic:debugging")));
            root.Add(toolbar);

            pausedBar = S.Row();
            pausedBar.style.flexShrink = 0;
            pausedBar.style.backgroundColor = S.PausedCard;
            S.Padding(pausedBar.style, 8, 5);
            pausedBar.Add(StrandIcons.Image("pause", S.Problem, 16));
            pausedText = new Label();
            pausedText.style.flexGrow = 1;
            pausedText.style.flexShrink = 1;
            pausedText.style.marginLeft = 6;
            pausedText.style.whiteSpace = WhiteSpace.Normal;
            pausedBar.Add(pausedText);
            pausedBar.Add(TextButton("play", "Continue", "Let every paused run go on.", () => { StrandDebugger.Continue(); EditorApplication.isPaused = false; }));
            pausedBar.Add(TextButton("skip-forward", "Step", "Run this step and pause before the next one of the same run.", () => { StrandDebugger.Step(); EditorApplication.isPaused = false; }));
            pausedBar.Add(TextButton("circle-stop", "Stop run", "Cancel the paused run.", () => { StrandDebugger.StopHeld(); EditorApplication.isPaused = false; }));
            pausedBar.Add(TextButton("eye", "Show", "Select the object in the Hierarchy and the Inspector.", () =>
            {
                if (StrandDebugger.Held.Count > 0) Reveal(StrandDebugger.Held[0].Event);
            }));
            pausedBar.style.display = DisplayStyle.None;
            root.Add(pausedBar);

            var split = new TwoPaneSplitView(0, 260, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            root.Add(split);

            // Left: the Events and the variables.
            var left = new VisualElement();
            left.style.flexGrow = 1;
            left.Add(SectionTitle("Events"));
            eventsList = new ListView { fixedItemHeight = 22, selectionType = SelectionType.None, itemsSource = eventItems, makeItem = MakeEventRow, bindItem = BindEventRow };
            eventsList.style.flexGrow = 1;
            left.Add(eventsList);
            left.Add(SectionTitle("Variables"));
            var variablesScroll = new ScrollView();
            variablesScroll.style.height = 150;
            variables = new Label { tooltip = "Global variables, and the local variables of the Event's object." };
            variables.style.whiteSpace = WhiteSpace.Normal;
            S.Padding(variables.style, 8, 4);
            variablesScroll.Add(variables);
            left.Add(variablesScroll);
            split.Add(left);

            // Right: the timeline and the details of the selected entry.
            var right = new TwoPaneSplitView(1, 130, TwoPaneSplitViewOrientation.Vertical);
            var top = new VisualElement();
            top.style.flexGrow = 1;
            var timelineHeader = S.Row();
            timelineHeader.Add(SectionTitle("Timeline"));
            countLabel = new Label();
            countLabel.style.color = S.Muted;
            countLabel.style.fontSize = 10;
            countLabel.style.marginLeft = 6;
            timelineHeader.Add(countLabel);
            top.Add(timelineHeader);
            timeline = new ListView { fixedItemHeight = 20, selectionType = SelectionType.None, itemsSource = shown, makeItem = MakeEntryRow, bindItem = BindEntryRow };
            timeline.style.flexGrow = 1;
            top.Add(timeline);
            right.Add(top);

            var bottom = new ScrollView();
            S.Padding(bottom.style, 8, 6);
            details = new Label();
            details.style.whiteSpace = WhiteSpace.Normal;
            bottom.Add(details);
            detailButtons = S.Row();
            detailButtons.style.marginTop = 6;
            bottom.Add(detailButtons);
            right.Add(bottom);
            split.Add(right);

            poll = root.schedule.Execute(Refresh).Every(250);
            seenVersion = -1;
            Refresh();
        }

        static Label SectionTitle(string text)
        {
            var label = new Label(text);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.fontSize = 11;
            label.style.color = S.Muted;
            S.Padding(label.style, 8, 4);
            return label;
        }

        static ToolbarToggle Toggle(string text, string tooltip, bool value, Action<bool> changed)
        {
            var toggle = new ToolbarToggle { text = text, tooltip = tooltip, value = value };
            toggle.RegisterValueChangedCallback(e => changed(e.newValue));
            return toggle;
        }

        static ToolbarButton ToolButton(string icon, string tooltip, Action onClick)
        {
            var button = new ToolbarButton(onClick) { tooltip = tooltip };
            button.style.paddingLeft = button.style.paddingRight = 5;
            button.style.justifyContent = Justify.Center;
            button.Add(StrandIcons.Image(icon, S.Text, 14));
            return button;
        }

        static Button TextButton(string icon, string text, string tooltip, Action onClick)
        {
            var button = new Button(onClick) { tooltip = tooltip };
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.Add(StrandIcons.Image(icon, S.Text, 13));
            var label = new Label(text);
            label.style.marginLeft = 4;
            button.Add(label);
            return button;
        }

        // ------------------------------------------------------------------ rows

        VisualElement MakeEventRow()
        {
            var row = S.Row();
            S.Padding(row.style, 8, 0);
            var name = new Label { name = "name" };
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(name);
            var stats = new Label { name = "stats" };
            stats.style.color = S.Muted;
            stats.style.fontSize = 10;
            row.Add(stats);
            row.RegisterCallback<MouseDownEvent>(e =>
            {
                if (row.userData is int index && index < eventItems.Count)
                {
                    var record = eventItems[index];
                    eventFilter = record == null || record == eventFilter ? null : record;
                    if (e.clickCount == 2 && record != null) Reveal(record);
                    seenVersion = -1;
                }
            });
            return row;
        }

        void BindEventRow(VisualElement row, int index)
        {
            row.userData = index;
            var record = eventItems[index];
            var name = row.Q<Label>("name");
            var stats = row.Q<Label>("stats");
            bool chosen = record == eventFilter;
            row.style.backgroundColor = chosen ? S.Hover : Color.clear;
            if (record == null)
            {
                name.text = "<b>All Events</b>";
                stats.text = StrandDebugger.Events.Count > 0 ? StrandDebugger.Events.Count + " loaded" : "";
                return;
            }
            bool running = record.Instance.ActiveRuns.Count > 0 && !record.Instance.IsDestroyed;
            string dot = record.Instance.IsDestroyed ? S.Colored("○", S.MutedHex) : running ? S.Colored("●", S.ToHex(S.Running)) : S.Colored("●", S.MutedHex);
            name.text = dot + " " + S.Escape(record.ObjectName) + S.Colored(" › " + S.Escape(record.EventName), S.MutedHex);
            name.tooltip = record.Title + (record.LastError != null ? "\nLast error: " + record.LastError : "") + "\nClick to show only this Event; double-click to select its object.";
            stats.text = record.Started + (record.Started == 1 ? " run" : " runs") + (record.Errors > 0 ? S.Colored($" · {record.Errors} error{(record.Errors == 1 ? "" : "s")}", S.MissingHex) : "");
        }

        VisualElement MakeEntryRow()
        {
            var row = S.Row();
            S.Padding(row.style, 6, 0);
            var time = new Label { name = "time" };
            time.style.width = 58;
            time.style.color = S.Muted;
            time.style.fontSize = 10;
            time.style.unityTextAlign = TextAnchor.MiddleRight;
            time.style.marginRight = 8;
            row.Add(time);
            var who = new Label { name = "who" };
            who.style.width = 190;
            who.style.overflow = Overflow.Hidden;
            who.style.textOverflow = TextOverflow.Ellipsis;
            who.style.color = S.Muted;
            row.Add(who);
            var text = new Label { name = "text" };
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.overflow = Overflow.Hidden;
            text.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(text);
            row.RegisterCallback<MouseDownEvent>(e =>
            {
                if (!(row.userData is int index) || index >= shown.Count) return;
                selected = shown[index];
                follow = index == shown.Count - 1;
                if (e.clickCount == 2) Reveal(selected.Event);
                ShowDetails();
                timeline?.RefreshItems();
            });
            return row;
        }

        void BindEntryRow(VisualElement row, int index)
        {
            row.userData = index;
            var entry = shown[index];
            row.style.backgroundColor = entry == selected ? S.Hover : Color.clear;
            row.Q<Label>("time").text = entry.Time.ToString("0.00") + " s";
            row.Q<Label>("who").text = S.Escape(entry.Event.ObjectName) + " › " + S.Escape(entry.Event.EventName);
            var text = row.Q<Label>("text");
            text.text = DebuggerText.Line(entry);
            text.tooltip = DebuggerText.Plain(entry);
        }

        // ------------------------------------------------------------------ refresh

        void Refresh()
        {
            if (timeline == null) return;
            if (Application.isPlaying != wasPlaying)
            {
                wasPlaying = Application.isPlaying;
                if (wasPlaying) { selected = null; eventFilter = null; follow = true; }
                seenVersion = -1;
            }
            if (pendingFocus != null && pendingFocus.Instance != null && StrandDebugger.RecordOf(pendingFocus.Instance) is StrandEventRecord focus)
            {
                eventFilter = focus;
                pendingFocus = null;
                seenVersion = -1;
            }
            UpdatePaused();
            UpdateVariables();
            string text = search?.value ?? "";
            if (StrandDebugger.Version == seenVersion && text == seenSearch) return;
            seenVersion = StrandDebugger.Version;
            seenSearch = text;

            eventItems.Clear();
            eventItems.Add(null);
            foreach (var r in StrandDebugger.Events) eventItems.Add(r);
            eventsList?.RefreshItems();

            all.Clear();
            StrandDebugger.CopyEntries(all);
            shown.Clear();
            bool everyStep = EditorPrefs.GetBool(PrefSteps, false);
            bool selectionOnly = EditorPrefs.GetBool(PrefSelection, false);
            var selection = selectionOnly ? new HashSet<GameObject>(Selection.gameObjects) : null;
            foreach (var e in all)
            {
                if (!everyStep && e.Kind == StrandTraceKind.Enter) continue;
                if (eventFilter != null && e.Event != eventFilter) continue;
                if (selection != null && (e.Event.Component == null || !selection.Contains(e.Event.Component.gameObject))) continue;
                if (text.Length > 0 && DebuggerText.Plain(e).IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0
                    && e.Event.Title.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown.Add(e);
            }
            timeline.RefreshItems();
            if (follow && shown.Count > 0) timeline.ScrollToItem(shown.Count - 1);
            if (countLabel != null)
            {
                countLabel.text = shown.Count == all.Count ? $"{all.Count} entries" : $"{shown.Count} of {all.Count} entries";
                if (StrandDebugger.Total > StrandDebugger.Capacity) countLabel.text += $" (the oldest {StrandDebugger.Total - StrandDebugger.Capacity} were dropped)";
            }
            ShowDetails();
        }

        void UpdatePaused()
        {
            if (pausedBar == null || pausedText == null) return;
            var held = StrandDebugger.Held;
            pausedBar.style.display = held.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (held.Count == 0) return;
            var h = held[0];
            pausedText.text = $"<b>Paused before</b> {DebuggerText.Sentence(h.Event, h.Path)}  " +
                S.Colored($"{S.Escape(h.Event.Title)} · run {h.Run.Id}" + (held.Count > 1 ? $" · {held.Count - 1} more paused" : ""), S.MutedHex);
        }

        void UpdateVariables()
        {
            if (variables == null) return;
            var host = StrandRunner.Host;
            if (!Application.isPlaying || host == null)
            {
                variables.text = S.Colored("Variables show here while playing.", S.MutedHex);
                return;
            }
            var lines = new List<string> { "<b>Global</b>" };
            AddValues(lines, host.Variables.Snapshot(VariableScope.Global));
            var record = eventFilter ?? selected?.Event;
            if (record?.Component != null)
            {
                lines.Add($"<b>Local: {S.Escape(record.Component.name)}</b>");
                AddValues(lines, host.Variables.Snapshot(VariableScope.Local, record.Component.gameObject));
            }
            variables.text = string.Join("\n", lines);
        }

        static void AddValues(List<string> lines, Dictionary<string, Values.Value> values)
        {
            if (values.Count == 0) { lines.Add(S.Colored("  (none)", S.MutedHex)); return; }
            var names = new List<string>(values.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (var name in names)
                lines.Add("  " + S.Escape(name) + " = " + S.Colored(S.Escape(values[name].ToText()), S.ValueHex));
        }

        void ShowDetails()
        {
            if (details == null || detailButtons == null) return;
            detailButtons.Clear();
            if (selected == null)
            {
                details.text = Application.isPlaying || all.Count > 0
                    ? S.Colored("Click an entry to see its details. Double-click selects its object.", S.MutedHex)
                    : S.Colored("Press Play: every run of every Event, the result of each step and Condition, logs and errors show here.\n" +
                                "To pause before a step, open its ⋮ menu in the Inspector and choose Add breakpoint.", S.MutedHex);
                return;
            }
            var e = selected;
            var lines = new List<string>
            {
                $"<b>{S.Escape(e.Event.Title)}</b>" + (e.Run > 0 ? S.Colored($"  run {e.Run}", S.MutedHex) : ""),
                DebuggerText.Line(e),
                S.Colored($"{e.Time:0.000} s · frame {e.Frame}" + (e.Path != null ? $" · {e.Path}" : "") + (e.Type != null ? $" · {e.Type}" : ""), S.MutedHex),
            };
            if (e.Kind == StrandTraceKind.RunEnd && e.Status == "error" && e.Text != null) lines.Add(S.Colored(S.Escape(e.Text), S.MissingHex));
            if (e.Jump != null && e.Jump != "next") lines.Add(S.Colored("Then: " + e.Jump, S.MutedHex));
            details.text = string.Join("\n", lines);
            if (e.Event.Component != null)
            {
                var record = e.Event;
                detailButtons.Add(TextButton("mouse-pointer-click", "Select object", "Select the object in the Hierarchy and the Inspector.", () => Reveal(record)));
                detailButtons.Add(TextButton("search", "Only this Event", "Show only this Event's entries.", () => { eventFilter = record; seenVersion = -1; }));
            }
        }

        static void Reveal(StrandEventRecord record)
        {
            if (record.Component == null) return;
            Selection.activeGameObject = record.Component.gameObject;
            EditorGUIUtility.PingObject(record.Component.gameObject);
        }

        void Save()
        {
            string path = EditorUtility.SaveFilePanel("Save the Strand trace", "", "strand-trace.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, StrandDebugger.ToJson());
            Debug.Log("[Strand] Trace saved to " + path);
        }
    }
}
