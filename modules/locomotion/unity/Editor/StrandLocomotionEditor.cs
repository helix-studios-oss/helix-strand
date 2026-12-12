#nullable enable
using System.Linq;
using Strand.Modules.Character;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Locomotion.Editing
{
    /// <summary>
    /// The Strand Locomotion Inspector: Gaits, Rotation, Aiming, Overlays and Animator Parameters sections.
    /// While playing it shows the gait, the rotation mode and the overlay, and applies edits at once.
    /// </summary>
    [CustomEditor(typeof(StrandLocomotion))]
    [CanEditMultipleObjects]
    sealed class StrandLocomotionEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Shapes the Strand Character's movement: speeds by gait and direction, where it faces, aiming, overlays.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("gaits"));
            StrandInspector.Section(serializedObject.FindProperty("rotation"));
            StrandInspector.Section(serializedObject.FindProperty("aiming"));
            StrandInspector.Section(serializedObject.FindProperty("overlays"));
            StrandInspector.Section(serializedObject.FindProperty("animatorParameters"));
            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed && Application.isPlaying)
                foreach (var l in targets.OfType<StrandLocomotion>()) l.Refresh();
            Hints();
            Status();
        }

        void Hints()
        {
            if (targets.Length != 1) return;
            var l = (StrandLocomotion)target;
            var animator = l.Overlays.animator != null ? l.Overlays.animator : l.Character.Animation.FindAnimator(l.Character);
            if (l.Overlays.list.Any(o => o != null) && (animator == null || !animator.isHuman))
                EditorGUILayout.HelpBox("Overlays pose a humanoid: an Animator with a Humanoid avatar under the character.", MessageType.Warning);
            if (l.Character.Rotation is not RotationMovement && l.Rotation.mode == LocomotionRotation.Mode.WhereItGoes)
                EditorGUILayout.HelpBox("Where it faces is decided here while it moves: the Strand Character's Rotation slot only counts for scripted turns.", MessageType.Info);
        }

        void Status()
        {
            if (!Application.isPlaying || targets.Length != 1) return;
            var l = (StrandLocomotion)target;
            var state = l.State;
            if (state == null)
            {
                EditorGUILayout.HelpBox("Not moving yet.", MessageType.None);
                return;
            }
            var shown = l.OverlayAt(state.Blend.Shown);
            string text = $"Gait {LocomotionService.GaitName(state.Model.Gait)} (allowed {LocomotionService.GaitName(state.Model.MaxAllowedGait)}), top speed {state.Model.MaxSpeed:0.0} m/s" +
                          $"\nFaces {LocomotionService.RotationName(state.Model.RotationMode)}, view {state.Model.ViewYawOffset:0}° from the body" +
                          $"\nOverlay {(state.OverlayName.Length > 0 ? state.OverlayName : "none")}" +
                          (shown != null ? $" ({state.Blend.Amount * 100:0}% {shown.DisplayName})" : "") + (state.Blend.Away ? ", let go" : "");
            EditorGUILayout.HelpBox(text, MessageType.None);
        }
    }
}
