#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Interaction.Editing
{
    /// <summary>
    /// The Strand Interactor Inspector: Input, Hands and Focus sections; the interactives of the scene (click to
    /// select) and, while playing, what it has in focus, does and carries.
    /// </summary>
    [CustomEditor(typeof(StrandInteractor))]
    [CanEditMultipleObjects]
    sealed class StrandInteractorEditor : UnityEditor.Editor
    {
        bool listOpen = true;

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Uses Strand Interactives: buttons, switches, wheels, things to pick up and carry, crates, seats, cover.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("input"));
            StrandInspector.Section(serializedObject.FindProperty("hands"));
            StrandInspector.Section(serializedObject.FindProperty("focus"));
            serializedObject.ApplyModifiedProperties();
            Hints();
            Interactives();
            Status();
        }

        void Hints()
        {
            if (targets.Length != 1) return;
            var i = (StrandInteractor)target;
            var animator = i.Hands.animator != null ? i.Hands.animator : i.Character.Animation.FindAnimator(i.Character);
            if (i.Hands.enabled && (animator == null || !animator.isHuman))
                EditorGUILayout.HelpBox("The hands reach with IK on a humanoid: an Animator with a Humanoid avatar under the character. Without one it still uses things, without hands.", MessageType.Info);
        }

        void Interactives()
        {
            if (targets.Length != 1) return;
#if UNITY_2022_2_OR_NEWER
            var all = Object.FindObjectsByType<StrandInteractive>(FindObjectsSortMode.None);
#else
            var all = Object.FindObjectsOfType<StrandInteractive>();
#endif
            listOpen = EditorGUILayout.Foldout(listOpen, $"Interactives in the scene ({all.Length})", true);
            if (!listOpen) return;
            EditorGUI.indentLevel++;
            foreach (var item in all)
            {
                string kind = item.Type != null ? Interactive.DefaultVerb(item.Type.Kind) : "?";
                if (GUILayout.Button($"{item.name}  ·  {kind}", EditorStyles.linkLabel)) Selection.activeGameObject = item.gameObject;
            }
            if (all.Length == 0) EditorGUILayout.LabelField("None yet: GameObject > Strand > Interaction.", StrandInspector.Muted);
            EditorGUI.indentLevel--;
        }

        void Status()
        {
            if (!Application.isPlaying || targets.Length != 1) return;
            var who = ((StrandInteractor)target).State;
            if (who == null)
            {
                EditorGUILayout.HelpBox("Not seen by the module yet.", MessageType.None);
                return;
            }
            string text = "Focus: " + (who.Focus != null ? $"{Name(who.Focus.Object)} ({who.Focus.VerbOrDefault})" : "none");
            if (who.Current != null) text += $"\nDoing: {Interactive.DefaultVerb(who.Current.Item.Kind)} {Name(who.Current.Item.Object)}, {who.Current.Phase}, hand {who.Current.Hand}";
            if (who.Carrying != null) text += $"\nCarrying: {Name(who.Carrying.Object)}";
            if (who.Hidden) text += "\nHidden in cover";
            EditorGUILayout.HelpBox(text, MessageType.None);
        }

        static string Name(object obj) => obj is Object o && o != null ? o.name : obj.ToString();
    }
}
