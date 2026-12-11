#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>The Strand Character Inspector: its settings, and while playing what it is doing.</summary>
    [CustomEditor(typeof(StrandCharacter))]
    sealed class StrandCharacterEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var character = (StrandCharacter)target;
            var controller = character.GetComponent<CharacterController>();
            if (controller != null && Mathf.Abs(controller.center.y - controller.height / 2f) > 0.05f)
            {
                EditorGUILayout.HelpBox("The Character Controller's center should be half its height above the feet, so the object's position is at its feet.", MessageType.Warning);
                if (GUILayout.Button("Fix the Character Controller"))
                {
                    Undo.RecordObject(controller, "Fix Character Controller");
                    controller.height = (float)character.Movement.Height;
                    controller.center = new Vector3(0, controller.height / 2f, 0);
                }
            }

            if (!Application.isPlaying) return;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null || !CharacterService.Of(host).TryGetCharacter(character.gameObject, out var state))
            {
                EditorGUILayout.HelpBox("Not moving yet.", MessageType.None);
                return;
            }
            string text = (state.Grounded ? "On the ground" : state.IsFalling ? "Falling" : "In the air") +
                          $"   speed {state.HorizontalSpeed:0.0} m/s" +
                          (state.Crouching ? ", crouching" : state.Sprinting ? ", running" : "") +
                          (state.Player ? "\nThe player controls it" : "\nInstructions control it") +
                          (state.Walk != null ? ", walking somewhere" : "") +
                          (state.Controller != null ? $"\nMoved by {state.Controller.GetType().Name}" : "");
            EditorGUILayout.HelpBox(text, MessageType.Info);
        }
    }
}
