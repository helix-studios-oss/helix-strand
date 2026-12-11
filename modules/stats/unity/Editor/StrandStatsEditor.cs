#nullable enable
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Stats.Editing
{
    /// <summary>The Strand Stats Inspector: its stats and attributes, and while playing their live values.</summary>
    [CustomEditor(typeof(StrandStats))]
    sealed class StrandStatsEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Application.isPlaying) return;
            var stats = (StrandStats)target;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null || !StatsService.Of(host).TryGetBlock(stats.gameObject, out var block))
            {
                EditorGUILayout.HelpBox("Not used yet.", MessageType.None);
                return;
            }
            var text = new StringBuilder();
            foreach (var a in block.Attributes) text.Append($"{a.Id}: {a.Current:0.#} / {block.MaxOf(a):0.#}\n");
            foreach (var s in block.Stats)
            {
                text.Append($"{s.Id}: {s.Value:0.##}");
                if (s.Modifiers.Count > 0) text.Append($"  (base {s.Base:0.##}, {s.Modifiers.Count} modifier{(s.Modifiers.Count == 1 ? "" : "s")})");
                text.Append('\n');
            }
            foreach (var e in block.Effects)
                text.Append(double.IsPositiveInfinity(e.Until) ? $"effect {e.Id}\n" : $"effect {e.Id}: {e.Until - host.Time:0.0} s left\n");
            EditorGUILayout.HelpBox(text.ToString().TrimEnd(), MessageType.Info);
        }
    }
}
