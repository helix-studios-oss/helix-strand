#nullable enable
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Destruction.Editing
{
    /// <summary>The Strand Dismember Inspector: Limbs, Hits, Pieces and Gore sections; while playing, buttons to cut and mend limbs.</summary>
    [CustomEditor(typeof(StrandDismember))]
    [CanEditMultipleObjects]
    sealed class StrandDismemberEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Hits from guns, blasts and melee weapons cut off the limb they land on. The skinned mesh is split by its bone weights.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("limbs"));
            StrandInspector.Section(serializedObject.FindProperty("hits"));
            StrandInspector.Section(serializedObject.FindProperty("pieces"));
            StrandInspector.Section(serializedObject.FindProperty("gore"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var d = (StrandDismember)target;
            Hints(d);
            if (Application.isPlaying) Try(d);
        }

        static void Hints(StrandDismember d)
        {
            var animator = d.FindAnimator();
            if (animator == null || !animator.isHuman)
            {
                EditorGUILayout.HelpBox("Limbs are found on a humanoid: an Animator with a Humanoid avatar under the character.", MessageType.Warning);
                return;
            }
        }

        static void Try(StrandDismember d)
        {
            var host = StrandRunner.Host;
            if (host == null) return;
            var service = DestructionService.Of(host);
            var go = d.gameObject;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            var severed = service.Body(go)?.Severed ?? Limbs.None;
            EditorGUILayout.LabelField(severed == Limbs.None ? "Every limb on." : "Off: " + severed.ToString());
            var away = UnityDestructionWorld.P(-d.transform.forward + Vector3.up * 0.3f);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var limb in new[] { Limb.Head, Limb.LeftArm, Limb.RightForearm, Limb.LeftLeg })
                    using (new EditorGUI.DisabledScope(LimbInfo.Has(severed, limb)))
                        if (GUILayout.Button(ObjectNames.NicifyVariableName(limb.ToString()))) service.Sever(go, limb, away, 6, null);
            }
            if (GUILayout.Button("Mend")) service.Mend(go);
        }
    }

    /// <summary>The Strand Destructible Inspector: Health, Pieces and Explosion sections; while playing, its health and buttons to hit, break and rebuild it.</summary>
    [CustomEditor(typeof(StrandDestructible))]
    [CanEditMultipleObjects]
    sealed class StrandDestructibleEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Breaks into pieces cut from its own mesh when its health runs out, a hard impact hits it or the Break Instruction runs.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("health"));
            StrandInspector.Section(serializedObject.FindProperty("pieces"));
            StrandInspector.Section(serializedObject.FindProperty("explosion"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var d = (StrandDestructible)target;
            if (d.Pieces.prefab == null && d.GetComponentInChildren<MeshFilter>() == null)
                EditorGUILayout.HelpBox("Nothing to break: add a mesh under it, or a Broken Prefab in Pieces.", MessageType.Warning);
            else if (d.Pieces.prefab == null) ReadWrite(d);
            if (Application.isPlaying) Try(d);
        }

        /// <summary>Models without Read/Write can't be cut while playing: they only go in dust.</summary>
        static void ReadWrite(StrandDestructible d)
        {
            var locked = new System.Collections.Generic.List<ModelImporter>();
            foreach (var f in d.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null && !f.sharedMesh.isReadable && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(f.sharedMesh)) is ModelImporter importer && !locked.Contains(importer))
                    locked.Add(importer);
            if (locked.Count == 0) return;
            EditorGUILayout.HelpBox("Unity can only cut meshes with Read/Write on; these break in dust only: " +
                string.Join(", ", locked.ConvertAll(i => System.IO.Path.GetFileName(i.assetPath))), MessageType.Warning);
            if (!GUILayout.Button("Turn On Read/Write")) return;
            foreach (var importer in locked)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }

        static void Try(StrandDestructible d)
        {
            var host = StrandRunner.Host;
            if (host == null) return;
            var service = DestructionService.Of(host);
            var go = d.gameObject;
            var state = service.Destructible(go);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (state != null) EditorGUILayout.LabelField(state.Broken ? "Broken" : $"Health {state.Health:0.#}");
            var down = UnityDestructionWorld.P(Vector3.down);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Hit (10)")) service.Damage(go, 10, null, down, 2, null);
                if (GUILayout.Button("Break")) service.Break(go, null, down, 2, null);
                if (GUILayout.Button("Rebuild")) service.Rebuild(go);
            }
        }
    }
}
