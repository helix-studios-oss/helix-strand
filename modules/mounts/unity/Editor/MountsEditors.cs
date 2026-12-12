#nullable enable
using System.IO;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Mounts.Editing
{
    /// <summary>The Strand Mount Inspector: its sections and, while playing, what it is doing and buttons to try it.</summary>
    [CustomEditor(typeof(StrandMount))]
    [CanEditMultipleObjects]
    sealed class StrandMountEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Ridden by Strand Riders: it walks, trots, canters and gallops by speed, jumps, and comes when called.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            foreach (var name in new[] { "gaits", "turning", "jump", "ground", "seat", "boarding", "called", "animations", "sounds" })
                StrandInspector.Section(serializedObject.FindProperty(name));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var m = (StrandMount)target;
            if (m.Seat.seat == null)
                EditorGUILayout.HelpBox("No Seat: riders sit 1.5 m above its root. Add a Seat transform under the bone of its back.", MessageType.Info);
            if (m.FindAnimator() == null)
                EditorGUILayout.HelpBox("No Animator found: it moves, but nothing animates.", MessageType.Info);
            if (Application.isPlaying) Try(m);
        }

        static void Try(StrandMount m)
        {
            var host = StrandRunner.Host;
            var state = m.State;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (host == null || state == null)
            {
                EditorGUILayout.LabelField("Not driven yet.", StrandInspector.Muted);
                return;
            }
            var model = state.Model;
            string rider = state.Rider is Object o && o != null ? o.name : "nobody";
            EditorGUILayout.LabelField($"{MountsService.GaitName(model.Gait)}  ·  {model.Speed:0.0} m/s  ·  breath {model.StaminaShare * 100:0}%{(model.Exhausted ? " (out)" : "")}  ·  {state.Poses.Pose}");
            EditorGUILayout.LabelField($"{MountsService.PhaseName(state.Phase)}  ·  rider {rider}{(state.Calm ? "  ·  at a walk" : "")}{(state.IsCalled ? "  ·  called" : "")}", StrandInspector.Muted);
            var service = MountsService.Of(host);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Neigh")) service.Gesture(m.gameObject, MountPose.Neigh);
                if (GUILayout.Button("Shake")) service.Gesture(m.gameObject, MountPose.Shake);
                if (GUILayout.Button("Jump")) service.Jump(m.gameObject);
                if (GUILayout.Button("Rest")) service.Rest(m.gameObject);
                using (new EditorGUI.DisabledScope(state.Rider == null))
                    if (GUILayout.Button("Throw off") && state.Rider != null) service.ThrowOff(state.Rider);
            }
        }
    }

    /// <summary>The Strand Rider Inspector: its sections, measuring its tracks from its clips and, while playing, buttons to ride.</summary>
    [CustomEditor(typeof(StrandRider))]
    [CanEditMultipleObjects]
    sealed class StrandRiderEditor : UnityEditor.Editor
    {
        string report = "";

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Rides Strand Mounts: gets on along its animation, feet in the stirrups and hands on the reins; the stick drives the mount.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            foreach (var name in new[] { "tracks", "player", "animations", "limbs" })
                StrandInspector.Section(serializedObject.FindProperty(name));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var r = (StrandRider)target;
            if (!Application.isPlaying) Measure(r);
            else Try(r);
        }

        void Measure(StrandRider r)
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Tracks from the clips of " + r.Animation.prefix + "Mount_… and " + r.Animation.prefix + "Dismount_…", StrandInspector.Muted);
                if (GUILayout.Button(r.Tracks.tracks != null ? "Measure" : "Create & Measure", GUILayout.Width(130)))
                {
                    var tracks = r.Tracks.tracks;
                    if (tracks == null)
                    {
                        string folder = Path.GetDirectoryName(r.gameObject.scene.path) is string d && d.Length > 0 ? d : "Assets";
                        tracks = ScriptableObject.CreateInstance<StrandRiderTracks>();
                        AssetDatabase.CreateAsset(tracks, AssetDatabase.GenerateUniqueAssetPath(folder.Replace('\\', '/') + "/" + r.name + " Rider Tracks.asset"));
                        Undo.RecordObject(r, "Create Rider Tracks");
                        r.Tracks.tracks = tracks;
                        EditorUtility.SetDirty(r);
                    }
                    report = RiderTrackMeasure.Measure(r, tracks);
                    AssetDatabase.SaveAssets();
                }
            }
            if (report.Length > 0) EditorGUILayout.HelpBox(report, MessageType.Info);
        }

        static void Try(StrandRider r)
        {
            var host = StrandRunner.Host;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (host == null) return;
            var service = MountsService.Of(host);
            string on = r.Mount != null ? r.Mount.name : "no mount";
            EditorGUILayout.LabelField($"{MountsService.PhaseName(r.Phase)}  ·  {on}");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Get on")) service.GetOn(r.gameObject);
                if (GUILayout.Button("Get off")) service.GetOff(r.gameObject);
                if (GUILayout.Button("Whistle")) service.Call(r.gameObject);
            }
        }
    }
}
