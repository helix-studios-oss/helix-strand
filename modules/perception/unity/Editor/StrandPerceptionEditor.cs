#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Perception.Editing
{
    /// <summary>The Strand Perception Inspector: its settings, and while playing its awareness of each target.</summary>
    [CustomEditor(typeof(StrandPerception))]
    sealed class StrandPerceptionEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Application.isPlaying) return;
            var p = ((StrandPerception)target).Perceiver;
            EditorGUILayout.Space();
            if (p == null)
            {
                EditorGUILayout.HelpBox("Not sensing yet.", MessageType.None);
                return;
            }
            if (p.Targets.Count == 0) EditorGUILayout.HelpBox("It has not sensed any target yet.", MessageType.None);
            foreach (var a in p.Targets.Values)
            {
                string name = a.Target is Object o && o != null ? o.name : a.Target.ToString();
                var rect = EditorGUILayout.GetControlRect(false, 18);
                EditorGUI.ProgressBar(rect, (float)a.Value, $"{name}: {PerceptionService.Name(a.Stage)} {a.Value:0.00}{(a.Seen ? "  (sees it)" : "")}");
            }
            string text = "";
            if (p.LastHeard is { } heard) text += $"Last heard: {(p.LastHeardTag.Length > 0 ? p.LastHeardTag : "a noise")} at {heard}";
            if (p.Off.Count > 0) text += (text.Length > 0 ? "\n" : "") + "Off: " + string.Join(", ", p.Off);
            if (text.Length > 0) EditorGUILayout.HelpBox(text, MessageType.Info);
        }
    }
}
