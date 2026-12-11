#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>The Strand Camera Brain Inspector: its settings, and while playing the shot it shows.</summary>
    [CustomEditor(typeof(StrandCameraBrain))]
    sealed class StrandCameraBrainEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        static bool Exists<T>() where T : Object
        {
#if UNITY_2022_2_OR_NEWER
            return Object.FindAnyObjectByType<T>() != null;
#else
            return Object.FindObjectOfType<T>() != null;
#endif
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Exists<StrandShot>())
            {
                EditorGUILayout.HelpBox("No Strand Shot in the scene yet.", MessageType.Info);
                if (GUILayout.Button("Add an Orbit shot that follows the Player"))
                {
                    var go = new GameObject("Orbit Shot");
                    Undo.RegisterCreatedObjectUndo(go, "Add Orbit Shot");
                    var shot = Undo.AddComponent<StrandShot>(go);
                    shot.ShotKind = StrandShot.Kind.Orbit;
                    shot.StartLive = true;
                    shot.Priority = 0;
                    Selection.activeGameObject = go;
                }
            }
            if (!Application.isPlaying) return;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null) return;
            var service = CameraService.Of(host);
            string current = service.Current != null ? host.NameOf(service.Current.Object) : "none";
            EditorGUILayout.HelpBox($"Shot: {current}{(service.IsBlending ? " (blending)" : "")}\nTrauma {service.Trauma:0.00}", MessageType.None);
        }
    }
}
