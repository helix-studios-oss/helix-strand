#nullable enable
using Strand.Modules.Stats;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Strand.Modules.Vfx.Editing
{
    /// <summary>
    /// The Strand Death Effect Inspector: a searchable effect picker with the effect's sections, then When and Body.
    /// Out of Play mode, Preview plays the effect in the Scene and Game views (it runs by itself to its end, whatever
    /// is selected meanwhile); while playing, buttons kill, play and restore.
    /// </summary>
    [CustomEditor(typeof(StrandDeathEffect))]
    [CanEditMultipleObjects]
    sealed class StrandDeathEffectEditor : UnityEditor.Editor
    {
        AdvancedDropdownState pickerState = new AdvancedDropdownState();

        public override bool RequiresConstantRepaint() => Application.isPlaying || Previewing();

        bool Previewing()
        {
            foreach (var t in targets)
                if (t is StrandDeathEffect d && d != null && d.IsPlaying) return true;
            return false;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Plays when the character dies: by itself when its Strand Stats health runs out, or from Events with Play death effect.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            var effect = serializedObject.FindProperty("effect");
            StrandInspector.TypePicker(new GUIContent("Effect", "What the body turns into."), effect, typeof(DeathEffectType), pickerState);
            if (StrandInspector.ManagedType(effect) != null)
            {
                StrandInspector.Description(effect);
                StrandInspector.Fields(effect);
            }
            else if (effect.hasMultipleDifferentValues) EditorGUILayout.HelpBox("The selected objects have different effects.", MessageType.None);
            else EditorGUILayout.HelpBox("Pick an effect.", MessageType.Info);
            StrandInspector.Section(serializedObject.FindProperty("when"));
            StrandInspector.Section(serializedObject.FindProperty("body"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var d = (StrandDeathEffect)target;
            Hints(d);
            if (Application.isPlaying) Try(d);
            else Preview(d);
        }

        static void Hints(StrandDeathEffect d)
        {
            if (d.When.playOn == DeathEffectWhen.Start.HealthRunsOut && d.FindStats() == null)
                EditorGUILayout.HelpBox("It starts when health runs out, but there is no Strand Stats on this object or its parents. Add one, or start it from Events with Play death effect (When: Only From Events).", MessageType.Warning);
            bool listed = d.Body.renderers != null && d.Body.renderers.Length > 0;
            if (!listed && d.GetComponentInChildren<Renderer>(true) == null)
                EditorGUILayout.HelpBox("Nothing to make the effect from: there is no renderer under this object.", MessageType.Warning);
        }

        /// <summary>Out of Play mode: play it over the body as it stands in the scene.</summary>
        static void Preview(StrandDeathEffect d)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(d.IsPlaying || !d.gameObject.activeInHierarchy))
                    if (GUILayout.Button("Preview")) d.Preview();
                using (new EditorGUI.DisabledScope(!d.IsPlaying))
                    if (GUILayout.Button("Stop")) d.Restore();
            }
            EditorGUILayout.LabelField(d.IsPlaying ? d.Status : "Plays in the Scene and Game views without entering Play mode. Nothing is saved.", StrandInspector.Muted);
        }

        /// <summary>While playing: its state, and buttons to kill it, play the effect and bring the body back.</summary>
        static void Try(StrandDeathEffect d)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(d.IsPlaying ? "Playing: " + d.Status : d.IsHidden ? "The body is hidden." : "The body is whole.");
            var host = StrandRunner.Host;
            var stats = d.FindStats();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(host == null || stats == null))
                    if (GUILayout.Button(new GUIContent("Kill", "Empties its Strand Stats health, as a killing blow does.")) && host != null && stats != null)
                        StatsService.Of(host).Set(stats.gameObject, stats.Health, 0);
                using (new EditorGUI.DisabledScope(d.IsPlaying || d.IsHidden))
                    if (GUILayout.Button(new GUIContent("Play", "Plays the effect now, whatever its health."))) d.Play();
                using (new EditorGUI.DisabledScope(!d.IsPlaying && !d.IsHidden))
                    if (GUILayout.Button(new GUIContent("Restore", "Brings the body back."))) d.Restore();
            }
        }
    }
}
