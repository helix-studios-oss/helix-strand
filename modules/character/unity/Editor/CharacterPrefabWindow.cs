#nullable enable
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strand.Modules.Character.Editing
{
    /// <summary>
    /// Tools > Strand > Character > Create Character Prefab: turns a humanoid model into a reusable Strand Character
    /// prefab: a Character Controller sized to the model, the Animator driven by Strand, feet IK, footsteps and a ragdoll.
    /// </summary>
    sealed class CharacterPrefabWindow : EditorWindow
    {
        GameObject? model;
        RuntimeAnimatorController? controller;
        StrandCharacter? settingsFrom;
        bool player = true;
        bool ragdoll = true;

        [MenuItem("Tools/Strand/Character/Create Character Prefab", false, 40)]
        static void Open() => Show(Selection.activeGameObject);

        [MenuItem("Assets/Create/Strand/Character Prefab From Model", false, 120)]
        static void FromSelection() => Show(Selection.activeGameObject);

        static void Show(GameObject? selected)
        {
            var w = GetWindow<CharacterPrefabWindow>(true, "Create Character Prefab");
            if (selected != null && EditorUtility.IsPersistent(selected)) w.model = selected;
            w.minSize = new Vector2(380, 230);
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("A humanoid model becomes a reusable Strand Character prefab.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(4);
            model = (GameObject?)EditorGUILayout.ObjectField(new GUIContent("Model", "A humanoid model or prefab (Rig: Humanoid)."), model, typeof(GameObject), false);
            controller = (RuntimeAnimatorController?)EditorGUILayout.ObjectField(new GUIContent("Animator Controller", "Empty: the model's own."), controller, typeof(RuntimeAnimatorController), false);
            settingsFrom = (StrandCharacter?)EditorGUILayout.ObjectField(new GUIContent("Copy Settings From", "Optional: a Strand Character prefab whose movement, actions and sections the new one starts with."), settingsFrom, typeof(StrandCharacter), false);
            player = EditorGUILayout.Toggle(new GUIContent("Player", "Off: a non-player character."), player);
            ragdoll = EditorGUILayout.Toggle(new GUIContent("Build Ragdoll", "Colliders, rigidbodies and joints on the humanoid bones."), ragdoll);

            var animator = model != null ? model.GetComponentInChildren<Animator>(true) : null;
            string? problem = model == null ? "Pick a model."
                : animator == null || animator.avatar == null || !animator.avatar.isHuman ? "The model needs a Humanoid avatar (model import settings > Rig > Humanoid)."
                : null;
            EditorGUILayout.Space(6);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Info);
            using (new EditorGUI.DisabledScope(problem != null))
                if (GUILayout.Button("Create Prefab", GUILayout.Height(26)))
                {
                    string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(model))!.Replace('\\', '/');
                    string path = EditorUtility.SaveFilePanelInProject("Save Character Prefab", model!.name + " (Strand)", "prefab", "Where to save the character prefab.", folder);
                    if (path.Length == 0) return;
                    var made = Create(model, controller, settingsFrom, player, ragdoll, path);
                    Selection.activeObject = made;
                    EditorGUIUtility.PingObject(made);
                }
        }

        /// <summary>Builds the prefab at <paramref name="path"/> (overwriting it) and returns it.</summary>
        public static GameObject Create(GameObject model, RuntimeAnimatorController? controller, StrandCharacter? settingsFrom, bool player, bool ragdoll, string path)
        {
            // Built in a preview scene so the open scene isn't touched.
            var stage = EditorSceneManager.NewPreviewScene();
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            SceneManager.MoveGameObjectToScene(root, stage);
            try
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                var animator = body.GetComponentInChildren<Animator>(true);
                if (controller != null) animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;

                float height = 1.8f;
                var bounds = new Bounds();
                bool any = false;
                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                {
                    if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                    any = true;
                }
                if (any && bounds.size.y > 0.3f) height = bounds.max.y;
                float radius = Mathf.Clamp(height * 0.11f, 0.15f, 0.5f);

                var cc = root.AddComponent<CharacterController>();
                cc.height = height;
                cc.radius = radius;
                cc.center = new Vector3(0, height / 2f, 0);
                cc.stepOffset = Mathf.Min(0.3f, height * 0.3f);

                var c = root.AddComponent<StrandCharacter>();
                if (settingsFrom != null)
                {
                    EditorUtility.CopySerialized(settingsFrom, c);
                    // References into the other prefab (its Animator, a look target) don't carry over.
                    if (c.Animation is AnimationAnimator copied) copied.animator = null;
                }
                c.PlayerControlled = player;
                if (c.Animation is not AnimationAnimator) c.Use<AnimationAnimator>();
                if (c.Motion is MotionController motion)
                {
                    motion.body.height = new Strand.Unity.StrandNumber(height);
                    motion.body.radius = new Strand.Unity.StrandNumber(radius);
                }
                if (settingsFrom == null)
                {
                    c.FeetIK.enabled = true;
                    c.Footsteps.enabled = true;
                }
                c.Ragdoll.enabled = ragdoll;
                if (ragdoll && animator.isHuman) RagdollBuilder.Build(c, animator);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
            }
        }
    }
}
