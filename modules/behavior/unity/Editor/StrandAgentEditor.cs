#nullable enable
using System.Collections.Generic;
using Strand.Documents;
using Strand.Json;
using Strand.Runtime;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Behavior.Editing
{
    /// <summary>The Strand Agent Inspector: its settings, and while playing what the agent is doing.</summary>
    [CustomEditor(typeof(StrandAgent))]
    sealed class StrandAgentEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var start = serializedObject.FindProperty("startState");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(start);
            if (GUILayout.Button("▾", EditorStyles.miniButton, GUILayout.Width(22)))
            {
                var menu = new GenericMenu();
                var states = StateField.StatesOf(((StrandAgent)target).gameObject);
                foreach (var s in states)
                {
                    string pick = s;
                    menu.AddItem(new GUIContent(pick), start.stringValue == pick, () =>
                    {
                        serializedObject.Update();
                        serializedObject.FindProperty("startState").stringValue = pick;
                        serializedObject.ApplyModifiedProperties();
                    });
                }
                if (states.Count == 0) menu.AddDisabledItem(new GUIContent("No states in this object's Events yet"));
                menu.ShowAsContext();
            }
            EditorGUILayout.EndHorizontal();

            var property = serializedObject.FindProperty("startState");
            property.NextVisible(false);
            do EditorGUILayout.PropertyField(property, true);
            while (property.NextVisible(false));
            serializedObject.ApplyModifiedProperties();

            if (!Application.isPlaying) return;
            var agent = ((StrandAgent)target).Agent;
            EditorGUILayout.Space();
            if (agent == null)
            {
                EditorGUILayout.HelpBox("No Behavior node has used this agent yet.", MessageType.None);
                return;
            }
            var host = Strand.Unity.StrandRunner.Host;
            var service = host != null ? BehaviorService.Of(host) : null;
            string state = agent.State.Length > 0 ? agent.State : "(none)";
            string text = $"State: {state}";
            if (agent.State.Length > 0 && service != null) text += $"   ({service.SecondsInState(agent.Object):0.0} s, before: {(agent.Previous.Length > 0 ? agent.Previous : "none")})";
            if (service != null && service.IsMoving(agent.Object)) text += "\nMoving";
            if (agent.LastDecision.Length > 0) text += $"\nLast decision: {agent.LastDecision}";
            if (agent.LastHeard is { } heard) text += $"\nLast heard: {agent.LastHeardKind} at {heard}";
            foreach (var seen in agent.Seen)
                if (seen.Key is Object o && o != null) text += $"\nLast saw {o.name} at {seen.Value.Position}";
            if (agent.Goal.Length > 0)
            {
                text += $"\nGoal: {agent.Goal}\nPlan:";
                for (int i = 0; i < agent.Plan.Count; i++) text += (i == agent.PlanStep ? "  ▶ " : "  ") + agent.Plan[i];
            }
            EditorGUILayout.HelpBox(text, MessageType.Info);
            if (host == null || service == null) return;

            // Running: for each of the agent's runs, the chain of nodes it is in, outermost first.
            var lines = new System.Text.StringBuilder();
            var paths = new List<string>();
            foreach (var ev in host.Events)
            {
                if (ev.ActiveRuns.Count == 0 || !Equals(service.AgentOf(ev), agent.Object)) continue;
                var doc = ev.Compiled.Document;
                string name = string.IsNullOrEmpty(doc.Name) ? doc.Id : doc.Name!;
                if (ev.Owner is Component c && c != null && c.gameObject != ((StrandAgent)target).gameObject) name += " (on " + c.gameObject.name + ")";
                foreach (var run in ev.ActiveRuns)
                {
                    paths.Clear();
                    run.GetActivePaths(paths);
                    if (paths.Count == 0) continue;
                    lines.Append(run.Parent != null ? "   ⑂ " : "• " + name + "\n   ");
                    for (int i = 0; i < paths.Count; i++) lines.Append(i > 0 ? " › " : "").Append(TitleAt(host, doc, paths[i]));
                    lines.Append('\n');
                }
            }
            if (lines.Length > 0) EditorGUILayout.HelpBox("Running\n" + lines.ToString().TrimEnd(), MessageType.None);

            // Blackboard: the agent's local variables (beliefs included).
            var vars = host.Variables.Snapshot(VariableScope.Local, agent.Object);
            if (vars.Count == 0) return;
            EditorGUILayout.LabelField("Blackboard", EditorStyles.boldLabel);
            var keys = new List<string>(vars.Keys);
            keys.Sort(System.StringComparer.Ordinal);
            foreach (var key in keys) EditorGUILayout.LabelField(key, vars[key].ToString());
        }

        /// <summary>The title of the node at a document path ("instructions/2/then/0"), with its name if it has one.</summary>
        static string TitleAt(Host host, EventDocument doc, string path)
        {
            var parts = path.Split('/');
            if (parts.Length < 2 || parts[0] != "instructions" || !int.TryParse(parts[1], out int i) || i >= doc.Instructions.Count) return path;
            var node = doc.Instructions[i];
            for (int k = 2; k + 1 < parts.Length; k += 2)
            {
                if (!node.TryGetParam(parts[k], out var list) || !int.TryParse(parts[k + 1], out int j) || j >= list.Items.Count) return path;
                node = NodeData.FromJson(list.Items[j]);
            }
            string title = host.Catalog.TryGet(node.Type, out var d) ? d.Title : node.Type;
            if (node.TryGetParam("name", out var name) && name.Kind == JsonKind.String && name.AsString.Length > 0) title += " " + name.AsString;
            return title;
        }
    }
}
