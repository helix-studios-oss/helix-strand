#nullable enable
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
            EditorGUILayout.HelpBox(text, MessageType.Info);
        }
    }
}
