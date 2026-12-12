#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Strand.Unity;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>
    /// The Strand Main Camera Inspector: the scene's Shot Cameras (the shots it can show, which live on their own
    /// objects), Transition, Clipping and Shake sections, and while playing the shot it shows.
    /// </summary>
    [CustomEditor(typeof(StrandMainCamera))]
    sealed class StrandMainCameraEditor : UnityEditor.Editor
    {
        readonly List<StrandShotCamera> shots = new List<StrandShotCamera>();
        readonly AdvancedDropdownState addState = new AdvancedDropdownState();
        GUIStyle? kind;

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            Shots();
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
            var lockCursor = serializedObject.FindProperty("lockCursor");
            if (StrandInspector.SectionHeader("Cursor", StrandIcons.Get("mouse-pointer-click"), lockCursor, null))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(lockCursor, new GUIContent("Lock Cursor", "While playing, hide the cursor and keep it inside the game, so the mouse turns the camera without a button (shots with Mouse: Always)."));
                if (lockCursor.boolValue)
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("releaseKey"), new GUIContent("Release Key", "The key that frees the cursor."));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("lockButton"), new GUIContent("Lock Again With", "The button that takes the cursor back after it was freed."));
                }
                EditorGUI.indentLevel--;
            }
            serializedObject.ApplyModifiedProperties();

            if (!Application.isPlaying) return;
            var host = Strand.Unity.StrandRunner.Host;
            if (host == null) return;
            var service = CameraService.Of(host);
            string current = service.Current != null ? host.NameOf(service.Current.Object) : "none";
            string history = service.History.Count == 0 ? "empty" : string.Join(", ", System.Linq.Enumerable.Select(service.History, h => host.NameOf(h.Object)));
            EditorGUILayout.HelpBox($"Shot: {current}{(service.IsBlending ? " (blending)" : "")}\nRevert goes back to: {history}\nTrauma {service.Trauma:0.00}", MessageType.None);
        }

        /// <summary>
        /// The scene's Shot Cameras, in Hierarchy order: click one to select it. The Add button makes a new one of the
        /// type you pick, like GameObject > Strand > Camera.
        /// </summary>
        void Shots()
        {
            if (Event.current.type == EventType.Layout) FindShots();
            var head = EditorGUILayout.GetControlRect(false, 22);
            StrandInspector.Icon(new Rect(head.x + 2, head.y + 3, 16, 16), StrandIcons.Get("video"), StrandInspector.IconColor);
            GUI.Label(new Rect(head.x + 24, head.y, head.width - 24, head.height), new GUIContent("Shots",
                "The Strand Shot Cameras in the scene. Each one is a place and a way to film; the camera shows one at a time, the main one first."),
                EditorStyles.boldLabel);
            if (shots.Count == 0)
                EditorGUILayout.LabelField("No Strand Shot Camera in the scene yet. Add one so the camera knows where to film from.", StrandInspector.Muted);
            kind ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = StrandEditorStyles.Muted } };
            foreach (var shot in shots)
            {
                var r = EditorGUILayout.GetControlRect(false, 20);
                if (shot == null) continue; // destroyed since the list was made: keep the row so the layout matches
                bool hover = r.Contains(Event.current.mousePosition);
                bool selected = Selection.activeGameObject == shot.gameObject;
                if (Event.current.type == EventType.Repaint && (hover || selected)) EditorGUI.DrawRect(r, StrandEditorStyles.BarHover);
                var info = StrandTypeAttribute.Of(shot.Type.GetType());
                StrandInspector.Icon(new Rect(r.x + 4, r.y + 2, 16, 16), StrandIcons.Get(info.Icon), StrandInspector.IconColor);
                GUI.Label(new Rect(r.x + 26, r.y, r.width * 0.6f - 26, r.height), shot.name);
                GUI.Label(new Rect(r.x + r.width * 0.6f, r.y, r.width * 0.4f - 6, r.height), shot.IsMain ? info.Title + "  ·  Main" : info.Title, kind);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && hover)
                {
                    Selection.activeGameObject = shot.gameObject;
                    EditorGUIUtility.PingObject(shot.gameObject);
                    Event.current.Use();
                }
            }
            var add = EditorGUILayout.GetControlRect(false, 22);
            if (EditorGUI.DropdownButton(add, new GUIContent("  Add Shot Camera", StrandIcons.Get("plus")), FocusType.Keyboard))
                new StrandTypeDropdown(addState, "Shot Camera", typeof(ShotType), t => CameraMenus.CreateShot(t, null)).Show(add);
            EditorGUILayout.Space(6);
        }

        void FindShots()
        {
            shots.Clear();
#if UNITY_6000_7_OR_NEWER
            shots.AddRange(Object.FindObjectsByType<StrandShotCamera>());
#elif UNITY_2022_2_OR_NEWER
            shots.AddRange(Object.FindObjectsByType<StrandShotCamera>(FindObjectsSortMode.None));
#else
            shots.AddRange(Object.FindObjectsOfType<StrandShotCamera>());
#endif
            shots.Sort((a, b) => string.CompareOrdinal(HierarchyKey(a.transform), HierarchyKey(b.transform)));
        }

        /// <summary>Sorts like the Hierarchy: the sibling index of each parent, root first.</summary>
        static string HierarchyKey(Transform t)
        {
            string key = "";
            for (; t != null; t = t.parent) key = t.GetSiblingIndex().ToString("D5") + "/" + key;
            return key;
        }
    }
}
