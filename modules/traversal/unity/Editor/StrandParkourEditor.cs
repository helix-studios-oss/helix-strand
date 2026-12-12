#nullable enable
using System.Linq;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Traversal.Editing
{
    /// <summary>
    /// The Strand Parkour Inspector: Moves, Sizes, Timing, Animation and Probes sections. While playing it shows
    /// the move and what the probes see in front, and applies edits at once.
    /// </summary>
    [CustomEditor(typeof(StrandParkour))]
    [CanEditMultipleObjects]
    sealed class StrandParkourEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Jump vaults, climbs onto blocks and jumps up to Strand Ledges. Crouch slides under bars, drops to hang from a ledge or jumps down. Sprinting vaults and slides by itself.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("moves"));
            StrandInspector.Section(serializedObject.FindProperty("sizes"));
            StrandInspector.Section(serializedObject.FindProperty("timing"));
            StrandInspector.Section(serializedObject.FindProperty("animationStates"));
            StrandInspector.Section(serializedObject.FindProperty("probes"));
            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed && Application.isPlaying)
                foreach (var p in targets.OfType<StrandParkour>()) p.Refresh();
            Status();
        }

        void Status()
        {
            if (!Application.isPlaying || targets.Length != 1) return;
            var p = (StrandParkour)target;
            var run = p.Current;
            var s = p.Look();
            string text = run != null ? $"Doing: {run.Name} ({run.Progress * 100:0}%)" : "Doing: nothing";
            if (s.Found)
                text += s.HighOnly
                    ? $"\nAhead: a bar {s.Distance:0.00} m away, {s.Clearance:0.00} m free under it"
                    : $"\nAhead: an obstacle {s.Distance:0.00} m away, {(s.TopHeight >= 0 ? s.TopHeight.ToString("0.00") + " m high" : "taller than a ledge")}" +
                      (s.Depth < double.MaxValue ? $", {s.Depth:0.00} m deep" : "") + (s.Ledge != null ? ", a ledge on top" : "");
            if (s.EdgeAhead) text += s.DropHeight < double.MaxValue ? $"\nEdge: a {s.DropHeight:0.0} m drop" : "\nEdge: a drop out of reach";
            if (s.DropLedge != null) text += ", a ledge to hang from";
            EditorGUILayout.HelpBox(text, MessageType.None);
        }
    }
}
