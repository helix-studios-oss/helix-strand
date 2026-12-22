#nullable enable
using System.Collections.Generic;
using System.Globalization;
using Strand.Runtime;
using Strand.Values;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// An in-game console for testing builds: shows the log and runs commands. <c>help</c>, <c>clear</c>,
    /// <c>vars</c> and <c>set name value</c> are built in; any other line is sent as a command to every
    /// Strand Event, so On command Triggers run it, with Run parameters <c>args</c> (the rest of the line)
    /// and <c>arg1</c>, <c>arg2</c>… (numbers when they look like numbers).
    /// </summary>
    [AddComponentMenu("Strand/Console")]
    public sealed class StrandConsole : MonoBehaviour
    {
        [Tooltip("The key that opens and closes the console.")]
        [SerializeField] KeyCode toggleKey = KeyCode.BackQuote;
        [Tooltip("Show the console from the start.")]
        [SerializeField] bool openAtStart;
        [Tooltip("Also show warnings, errors and logs from Unity, not only from Strand.")]
        [SerializeField] bool allLogs;
        [SerializeField, Range(20, 1000)] int maxLines = 200;

        readonly List<(string Text, LogType Type)> lines = new List<(string, LogType)>();
        readonly List<string> history = new List<string>();
        int historyAt;
        string input = "";
        bool open, focus;
        Vector2 scroll;
        GUIStyle? lineStyle;

        public bool IsOpen => open;

        void Awake() => open = openAtStart;

        void OnEnable() => Application.logMessageReceived += OnLog;

        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string text, string stack, LogType type)
        {
            if (!allLogs && !text.StartsWith("[Strand]")) return;
            Print(text, type);
        }

        /// <summary>Adds a line to the console.</summary>
        public void Print(string text, LogType type = LogType.Log)
        {
            lines.Add((text, type));
            if (lines.Count > maxLines) lines.RemoveRange(0, lines.Count - maxLines);
            scroll.y = float.MaxValue;
        }

        /// <summary>Runs one console line, as if typed.</summary>
        public void Execute(string line)
        {
            line = line.Trim();
            if (line.Length == 0) return;
            history.Add(line);
            historyAt = history.Count;
            Print("> " + line, LogType.Assert);
            var words = line.Split((char[]?)null, System.StringSplitOptions.RemoveEmptyEntries);
            string command = words[0];
            string rest = line.Substring(command.Length).Trim();
            var host = StrandRunner.Host;
            switch (command.ToLowerInvariant())
            {
                case "help":
                    Print("help: this list | clear: empty the console | vars: global variables | set <name> <value>: change a global variable");
                    Print("Anything else is sent to every Strand Event as a command: an On command Trigger with that name runs it (Run parameters args, arg1, arg2…).");
                    return;
                case "clear":
                    lines.Clear();
                    return;
                case "vars":
                    if (host == null) { Print("Nothing is running.", LogType.Warning); return; }
                    var vars = host.Variables.Snapshot(VariableScope.Global);
                    if (vars.Count == 0) Print("No global variables.");
                    var names = new List<string>(vars.Keys);
                    names.Sort(System.StringComparer.OrdinalIgnoreCase);
                    foreach (var name in names) Print(name + " = " + StrandVariable.Describe(vars[name]));
                    return;
                case "set":
                    if (host == null) { Print("Nothing is running.", LogType.Warning); return; }
                    if (words.Length < 3) { Print("Write: set <name> <value>", LogType.Warning); return; }
                    var value = Parse(rest.Substring(words[1].Length).Trim());
                    try
                    {
                        host.Variables.Set(VariableScope.Global, words[1], value);
                        Print(words[1] + " = " + StrandVariable.Describe(value));
                    }
                    catch (StrandException e) { Print(e.Message, LogType.Error); }
                    return;
            }
            if (host == null) { Print("Nothing is running.", LogType.Warning); return; }
            var args = new Dictionary<string, Value> { ["args"] = Value.FromText(rest) };
            for (int i = 1; i < words.Length; i++) args["arg" + i] = Parse(words[i]);
            int ran = 0;
            // A copy: a command can spawn objects whose Events load while this loop runs.
            foreach (var ev in new List<EventInstance>(StrandRunner.LoadedEvents.Values)) ran += ev.SendCommand(command, null, args);
            if (ran == 0) Print($"No On command Trigger is called '{command}'. Type help.", LogType.Warning);
        }

        static Value Parse(string text)
        {
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return Value.FromNumber(n);
            if (text == "true" || text == "false") return Value.FromBool(text == "true");
            return Value.FromText(text);
        }

        void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == toggleKey && toggleKey != KeyCode.None)
            {
                open = !open;
                focus = open;
                e.Use();
                return;
            }
            if (!open) return;

            lineStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false, fontSize = 13 };
            float height = Mathf.Round(Screen.height * 0.45f);
            var area = new Rect(0, 0, Screen.width, height);
            GUI.color = new Color(0, 0, 0, 0.82f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(8, 6, Screen.width - 16, height - 12));
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var (text, type) in lines)
            {
                lineStyle.normal.textColor = type switch
                {
                    LogType.Error or LogType.Exception => new Color(1f, 0.45f, 0.45f),
                    LogType.Warning => new Color(1f, 0.85f, 0.4f),
                    LogType.Assert => new Color(0.55f, 0.8f, 1f),
                    _ => new Color(0.9f, 0.9f, 0.9f),
                };
                GUILayout.Label(text, lineStyle);
            }
            GUILayout.EndScrollView();

            if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "strand-console")
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    Execute(input);
                    input = "";
                    e.Use();
                }
                else if (e.keyCode == KeyCode.UpArrow && history.Count > 0)
                {
                    historyAt = Mathf.Max(0, historyAt - 1);
                    input = history[historyAt];
                    e.Use();
                }
                else if (e.keyCode == KeyCode.DownArrow && history.Count > 0)
                {
                    historyAt = Mathf.Min(history.Count, historyAt + 1);
                    input = historyAt < history.Count ? history[historyAt] : "";
                    e.Use();
                }
            }
            GUI.SetNextControlName("strand-console");
            input = GUILayout.TextField(input, GUILayout.Height(24));
            if (toggleKey == KeyCode.BackQuote) input = input.Replace("`", ""); // the toggle key's character
            if (focus)
            {
                GUI.FocusControl("strand-console");
                focus = false;
            }
            GUILayout.EndArea();
        }
    }
}
