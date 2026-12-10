#nullable enable
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strand.Unity.Editing
{
    /// <summary>A demo scene: what it shows, where it lives and how to build it.</summary>
    public sealed class StrandDemoInfo
    {
        public string Id = "";
        /// <summary>basics, intermediate, advanced, or modules (demos that installed modules add).</summary>
        public string Level = "";
        public string Icon = "gamepad-2";
        public string TitleEn = "", TitleEs = "";
        public string SummaryEn = "", SummaryEs = "";
        public string ControlsEn = "", ControlsEs = "";
        public string ScenePath = "";
        /// <summary>The object selected after the demo opens.</summary>
        public string Select = "";
        /// <summary>Guide pages worth reading with the demo: node ids, "topic:…".</summary>
        public readonly List<string> Highlights = new List<string>();
        /// <summary>The demo's Event documents and the object that holds each one (checked by the tests).</summary>
        public readonly List<(string Object, string Document)> Events = new List<(string Object, string Document)>();
        /// <summary>Builds the scene (and its assets) and saves it at <see cref="ScenePath"/>.</summary>
        public Action Build = () => { };

        static bool Es => GuideLibrary.Language == "es";
        public string Title => Es ? TitleEs : TitleEn;
        public string Summary => Es ? SummaryEs : SummaryEn;
        public string Controls => Es ? ControlsEs : ControlsEn;
    }

    /// <summary>The demo scenes, from Basics to a complete game. Tools > Strand > Demos.</summary>
    public static class StrandDemos
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static List<StrandDemoInfo>? all;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Dictionary<string, string>? eventNames;

        public static IReadOnlyList<StrandDemoInfo> All => List;

        static List<StrandDemoInfo> List => all ??= new List<StrandDemoInfo> { DemoBasics.Info(), DemoQuiz.Info(), DemoShooter.Info() };

        /// <summary>
        /// Adds a module's demo to the Demos page of the Guide (call it from an [InitializeOnLoad] class).
        /// A demo with the same id replaces the earlier one.
        /// </summary>
        public static void Register(StrandDemoInfo demo)
        {
            List.RemoveAll(d => d.Id == demo.Id);
            List.Add(demo);
        }

        public static StrandDemoInfo? Find(string id)
        {
            foreach (var demo in All) if (demo.Id == id) return demo;
            return null;
        }

        [MenuItem("Tools/Strand/Demos/Basics: Door and Key", false, 2)]
        static void OpenBasics() => Open(Find("basics")!);

        [MenuItem("Tools/Strand/Demos/Intermediate: Trivia Rush", false, 3)]
        static void OpenQuiz() => Open(Find("quiz")!);

        [MenuItem("Tools/Strand/Demos/Advanced: Nebula Run", false, 4)]
        static void OpenShooter() => Open(Find("shooter")!);

        [MenuItem("Tools/Strand/Demos/All Demos (Guide)", false, 20)]
        static void OpenPage() => StrandGuide.OpenPage("demos");

        /// <summary>Opens a demo scene, creating it first if needed, and selects an object.</summary>
        public static void Open(StrandDemoInfo demo, string? select = null)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Strand] Stop Play mode to open a demo.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            DemoLayout.MoveOldLayout();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(demo.ScenePath) == null) demo.Build();
            else if (SceneManager.GetActiveScene().path != demo.ScenePath) EditorSceneManager.OpenScene(demo.ScenePath, OpenSceneMode.Single);
            var go = GameObject.Find(select ?? demo.Select);
            if (go != null)
            {
                Selection.activeGameObject = go;
                EditorGUIUtility.PingObject(go);
            }
        }

        /// <summary>Builds the demo scene again, replacing the saved one.</summary>
        public static void Create(StrandDemoInfo demo)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            DemoLayout.MoveOldLayout();
            demo.Build();
        }

        /// <summary>The demo objects whose Events use a node.</summary>
        public static IEnumerable<(StrandDemoInfo Demo, string Object, string Event)> Uses(string nodeId)
        {
            string quoted = "\"" + nodeId + "\"";
            foreach (var demo in All)
                foreach (var (obj, doc) in demo.Events)
                    if (doc.IndexOf(quoted, StringComparison.Ordinal) >= 0) yield return (demo, obj, EventName(doc));
        }

        static string EventName(string document)
        {
            eventNames ??= new Dictionary<string, string>();
            if (eventNames.TryGetValue(document, out var name)) return name;
            try { name = (JsonModel.Parse(document) as JObject)?.Str("name") ?? "Event"; }
            catch (FormatException) { name = "Event"; }
            eventNames[document] = name;
            return name;
        }
    }
}
