#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Melee.Editing
{
    /// <summary>The Strand Melee Inspector: its settings, and while playing what the fighter is doing.</summary>
    [CustomEditor(typeof(StrandMelee))]
    sealed class StrandMeleeEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var melee = (StrandMelee)target;
            if (melee.Settings.Attacks.Count == 0)
                EditorGUILayout.HelpBox("Add at least one attack.", MessageType.Warning);
            if (melee.GetComponentInParent<Strand.Modules.Stats.StrandStats>() == null)
                EditorGUILayout.HelpBox("No Strand Stats here: this fighter has no health, so hits do not hurt it.", MessageType.None);
            if (!Application.isPlaying) return;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null || !MeleeService.Of(host).TryGetFighter(melee.gameObject, out var state))
            {
                EditorGUILayout.HelpBox("Has not fought yet.", MessageType.None);
                return;
            }
            string what = state.Phase switch
            {
                MeleePhase.Windup => $"Winding up {state.Current?.Name}",
                MeleePhase.Active => $"Striking with {state.Current?.Name}",
                MeleePhase.Recovery => $"Recovering from {state.Current?.Name}",
                MeleePhase.Stagger => "Staggered",
                _ => "Ready",
            };
            string text = what + (state.Attacking ? $" (combo {state.Combo})" : "") + (state.Blocking ? ", blocking" : "") +
                          (state.Queued ? ", next attack queued" : "") + $"\n{state.Swings} attacks";
            EditorGUILayout.HelpBox(text, MessageType.Info);
        }
    }
}
