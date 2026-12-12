#nullable enable
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>The Strand Shot Inspector: only the settings its kind uses, and while playing whether it is live or shown.</summary>
    [CustomEditor(typeof(StrandShot))]
    [CanEditMultipleObjects]
    sealed class StrandShotEditor : UnityEditor.Editor
    {
        static readonly Dictionary<StrandShot.Kind, string[]> Fields = new Dictionary<StrandShot.Kind, string[]>
        {
            [StrandShot.Kind.Fixed] = new[] { "lookAt", "lookHeight" },
            [StrandShot.Kind.Follow] = new[] { "follow", "distance", "height", "side", "lookHeight", "damping", "avoidWalls", "wallRadius", "wallRelease" },
            [StrandShot.Kind.Orbit] = new[] { "follow", "distance", "side", "lookHeight", "damping", "yaw", "pitch", "minPitch", "maxPitch", "useLookInput", "lookSpeed", "avoidWalls", "wallRadius", "wallRelease" },
            [StrandShot.Kind.FirstPerson] = new[] { "follow", "eyeHeight", "yaw", "pitch", "minPitch", "maxPitch", "useLookInput", "lookSpeed" },
            [StrandShot.Kind.LockOn] = new[] { "follow", "lookAt", "distance", "height", "side", "lookHeight", "damping", "avoidWalls", "wallRadius", "wallRelease" },
            [StrandShot.Kind.Track] = new[] { "follow", "lookAt", "lookHeight", "aimDamping" },
            [StrandShot.Kind.Rail] = new[] { "follow", "lookAt", "path", "lookHeight", "damping", "aimDamping" },
            [StrandShot.Kind.Group] = new[] { "follow", "targets", "distance", "margin", "lookHeight", "damping" },
        };

        static readonly string[] Common = { "kind", "priority", "startLive" };
        static readonly string[] Look = { "fieldOfView", "dutch" };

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
            foreach (var name in Common) EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
            var kindProp = serializedObject.FindProperty("kind");
            var kind = (StrandShot.Kind)kindProp.enumValueIndex;
            EditorGUILayout.Space();
            if (!kindProp.hasMultipleDifferentValues && Fields.TryGetValue(kind, out var fields))
                foreach (var name in fields) EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
            EditorGUILayout.Space();
            foreach (var name in Look) EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
            var bounds = serializedObject.FindProperty("useBounds");
            EditorGUILayout.PropertyField(bounds);
            if (bounds.boolValue) EditorGUILayout.PropertyField(serializedObject.FindProperty("bounds"));
            var blend = serializedObject.FindProperty("ownBlend");
            EditorGUILayout.PropertyField(blend, new GUIContent("Own Blend In"));
            if (blend.boolValue)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("blendCurve"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("blendDuration"));
            }
            serializedObject.ApplyModifiedProperties();

            if (kind == StrandShot.Kind.Rail && targets.Length == 1 && ((StrandShot)target).transform.childCount == 0 && ((StrandShot)target).Path.Count == 0)
                EditorGUILayout.HelpBox("Add child objects (or fill Path) for the points of the rail.", MessageType.Info);
            if (!Exists<StrandCameraBrain>())
                EditorGUILayout.HelpBox("No Strand Camera Brain in the scene: add one to the Camera so shots move it.", MessageType.Warning);

            if (!Application.isPlaying || targets.Length != 1) return;
            var host = Strand.Unity.StrandRunner.Host;
            var shot = (StrandShot)target;
            if (host == null || !CameraService.Of(host).TryGetShot(shot.gameObject, out var state))
            {
                EditorGUILayout.HelpBox("Not seen by the camera yet.", MessageType.None);
                return;
            }
            var service = CameraService.Of(host);
            bool shown = service.Current == state;
            EditorGUILayout.HelpBox((shown ? (service.IsBlending ? "Shown (blending to it)" : "Shown") : state.Live ? "Live, waiting for a higher priority shot" : "Not live") +
                                    $"\nPriority {state.Settings.Priority}, field of view {state.Fov:0.#}°", MessageType.None);
        }
    }
}
