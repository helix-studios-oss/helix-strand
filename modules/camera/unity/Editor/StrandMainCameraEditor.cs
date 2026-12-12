#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using Strand.Unity;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>The Strand Main Camera Inspector: Transition, Clipping and Shake sections, and while playing the shot it shows.</summary>
    [CustomEditor(typeof(StrandMainCamera))]
    sealed class StrandMainCameraEditor : UnityEditor.Editor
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
            serializedObject.Update();
            var curve = serializedObject.FindProperty("defaultCurve");
            if (StrandInspector.SectionHeader("Transition", StrandIcons.Get("blend"), curve, null))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(curve, new GUIContent("Default Curve", "How the camera blends to another shot when neither the Event nor the shot says."));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("defaultDuration"), new GUIContent("Default Duration"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("overrides"), new GUIContent("Overrides", "Blends for a change from one shot to another. The first match wins."), true);
                EditorGUI.indentLevel--;
            }
            var walls = serializedObject.FindProperty("wallLayers");
            if (StrandInspector.SectionHeader("Clipping", StrandIcons.Get("brick-wall"), walls, null))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(walls, new GUIContent("Wall Layers", "What shots move in front of."));
                var hide = serializedObject.FindProperty("hideObstacles");
                EditorGUILayout.PropertyField(hide);
                if (hide.boolValue) EditorGUILayout.PropertyField(serializedObject.FindProperty("obstacleLayers"));
                EditorGUI.indentLevel--;
            }
            var seed = serializedObject.FindProperty("seed");
            if (StrandInspector.SectionHeader("Shake", StrandIcons.Get("vibrate"), seed, null))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(seed, new GUIContent("Seed", "The same seed shakes the same way."));
                EditorGUI.indentLevel--;
            }
            serializedObject.ApplyModifiedProperties();

            if (!Exists<StrandShotCamera>())
            {
                EditorGUILayout.HelpBox("No Strand Shot Camera in the scene yet.", MessageType.Info);
                if (GUILayout.Button("Add a Third Person shot that follows the Player")) CameraMenus.CreateShot<ShotTypeThirdPerson>(null);
            }
            if (!Application.isPlaying) return;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null) return;
            var service = CameraService.Of(host);
            string current = service.Current != null ? host.NameOf(service.Current.Object) : "none";
            string history = service.History.Count == 0 ? "empty" : string.Join(", ", System.Linq.Enumerable.Select(service.History, h => host.NameOf(h.Object)));
            EditorGUILayout.HelpBox($"Shot: {current}{(service.IsBlending ? " (blending)" : "")}\nRevert goes back to: {history}\nTrauma {service.Trauma:0.00}", MessageType.None);
        }
    }
}
