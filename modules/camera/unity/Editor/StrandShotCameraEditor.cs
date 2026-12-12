#nullable enable
using System;
using System.Linq;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Strand.Unity;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>
    /// The Strand Shot Camera Inspector: a searchable shot type picker, the type's sections, then Viewport,
    /// Transition and Clipping. While playing it shows whether the camera shows this shot.
    /// </summary>
    [CustomEditor(typeof(StrandShotCamera))]
    [CanEditMultipleObjects]
    sealed class StrandShotCameraEditor : UnityEditor.Editor
    {
        AdvancedDropdownState pickerState = new AdvancedDropdownState();

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        static bool Exists<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return UnityEngine.Object.FindAnyObjectByType<T>() != null;
#else
            return UnityEngine.Object.FindObjectOfType<T>() != null;
#endif
        }

        Type? SharedType() => StrandInspector.ManagedType(serializedObject.FindProperty("type"));

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("isMain"), new GUIContent("Main Shot"));
            var typeProp = serializedObject.FindProperty("type");
            StrandInspector.TypePicker(new GUIContent("Shot Type", "How this shot places the camera."), typeProp, typeof(ShotType), pickerState);
            var type = SharedType();
            if (type != null)
            {
                StrandInspector.Description(typeProp);
                StrandInspector.Fields(typeProp);
            }
            else EditorGUILayout.HelpBox("The selected shots have different types.", MessageType.None);

            Viewport();
            Transition();
            Clipping(type);
            serializedObject.ApplyModifiedProperties();

            Hints(type);
            Status();
        }

        void Viewport()
        {
            var fov = serializedObject.FindProperty("fieldOfView");
            if (!StrandInspector.SectionHeader("Viewport", StrandIcons.Get("aperture"), fov)) return;
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(fov, new GUIContent("Field Of View"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("dutch"));
            EditorGUI.indentLevel--;
        }

        void Transition()
        {
            var own = serializedObject.FindProperty("ownBlend");
            if (!StrandInspector.SectionHeader("Transition", StrandIcons.Get("blend"), own)) return;
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(own, new GUIContent("Own Blend In", "Use its own blend when the camera changes to it (unless the Event gives one). Off: the Main Camera's default."));
            using (new EditorGUI.DisabledScope(!own.boolValue && !own.hasMultipleDifferentValues))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("blendCurve"), new GUIContent("Curve"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("blendDuration"), new GUIContent("Duration"));
            }
            EditorGUI.indentLevel--;
        }

        void Clipping(Type? type)
        {
            var walls = serializedObject.FindProperty("avoidWalls");
            if (!StrandInspector.SectionHeader("Clipping", StrandIcons.Get("brick-wall"), walls)) return;
            EditorGUI.indentLevel++;
            bool avoids = type != null && ((ShotType)Activator.CreateInstance(type)).AvoidsWalls;
            if (avoids)
            {
                EditorGUILayout.PropertyField(walls);
                using (new EditorGUI.DisabledScope(!walls.boolValue && !walls.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("wallRadius"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("wallRelease"));
                }
            }
            var bounds = serializedObject.FindProperty("useBounds");
            EditorGUILayout.PropertyField(bounds, new GUIContent("Keep Inside A Box"));
            if (bounds.boolValue) EditorGUILayout.PropertyField(serializedObject.FindProperty("bounds"), new GUIContent("Box"));
            EditorGUI.indentLevel--;
        }

        void Hints(Type? type)
        {
            if (targets.Length == 1 && type != null)
            {
                var shot = (StrandShotCamera)target;
                if ((type == typeof(ShotTypeTrack) || type == typeof(ShotTypeAnimation)) && !shot.Type.PathPoints(shot.transform).Any())
                    EditorGUILayout.HelpBox("Add child objects (or fill the path list) for the points of the path.", MessageType.Info);
            }
            if (!Exists<StrandMainCamera>())
            {
                EditorGUILayout.HelpBox("No Strand Main Camera in the scene: shots need one on the camera to move it.", MessageType.Warning);
                if (GUILayout.Button("Add a Strand Main Camera to the Main Camera")) CameraMenus.AddMainCamera();
            }
        }

        void Status()
        {
            if (!Application.isPlaying || targets.Length != 1) return;
            var host = Strand.Unity.StrandRunner.Host;
            var shot = (StrandShotCamera)target;
            if (host == null || !CameraService.Of(host).TryGetShot(shot.gameObject, out var state))
            {
                EditorGUILayout.HelpBox("Not seen by the camera yet.", MessageType.None);
                return;
            }
            var service = CameraService.Of(host);
            int back = -1;
            for (int i = 0; i < service.History.Count; i++)
                if (service.History[i] == state) { back = i + 1; break; }
            string where = service.Current == state ? (service.IsBlending ? "Shown (blending to it)" : "Shown")
                : back > 0 ? $"In the history: Revert reaches it after {back} step{(back == 1 ? "" : "s")}" : "Not shown";
            string more = $"\nField of view {state.Fov:0.#}°";
            var kind = state.Settings.Kind;
            if (kind == ShotKind.ThirdPerson || kind == ShotKind.FirstPerson || kind == ShotKind.Anchor) more += $", yaw {state.Yaw:0.#}°, pitch {state.Pitch:0.#}°";
            if (kind == ShotKind.ThirdPerson || kind == ShotKind.LockOn) more += $", zoom {state.ZoomNow:0.00}";
            if (kind == ShotKind.Animation) more += state.AnimationDone ? ", animation ended" : $", animation {state.AnimationTime:0.0} s";
            EditorGUILayout.HelpBox(where + more, MessageType.None);
        }
    }
}
