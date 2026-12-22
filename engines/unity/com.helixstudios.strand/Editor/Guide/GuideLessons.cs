#nullable enable
using System;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// The live checks and one-click actions of lesson steps. A check is polled while the lesson is
    /// open; once it passes, the step stays done for the rest of the Editor session.
    /// </summary>
    /// <remarks>
    /// Checks: <c>selection:gameobject</c>, <c>selection:component:StrandEvent</c>,
    /// <c>selection:node:&lt;id&gt;</c>, <c>scene:node:&lt;id&gt;</c>, <c>asset:globals</c>,
    /// <c>globals:var:&lt;name&gt;</c>, <c>playing</c>, <c>window:modules</c>, <c>window:guide</c>, <c>demo:&lt;id&gt;</c> (that demo's
    /// scene is open), <c>manual</c>. Lessons with order 10 or more are demo tours, listed apart from the first lessons.
    /// Actions: <c>create-object</c>, <c>add-strand-event</c>, <c>create-globals</c>, <c>open-modules</c>,
    /// <c>play</c>, <c>stop</c>, <c>open-demo:&lt;id&gt;</c>, <c>select:&lt;object&gt;</c>, <c>open:&lt;page&gt;</c>.
    /// </remarks>
    internal static class GuideLessons
    {
        static string Key(GuideLesson lesson, int step) => "Strand.Guide.Done." + lesson.Id + "." + step;

        public static bool IsTour(GuideLesson lesson) => lesson.Order >= 10;

        /// <summary>The lesson that walks through a demo: the one with a step that opens it.</summary>
        public static GuideLesson? TourOf(GuideBook book, string demoId)
        {
            foreach (var lesson in book.Lessons.Values)
                foreach (var step in lesson.Steps)
                    if (step.Action == "open-demo:" + demoId) return lesson;
            return null;
        }

        /// <summary>Steps happen in order: a step counts once it is done and every step before it is done too.</summary>
        public static bool IsDone(GuideLesson lesson, int step) => step < Progress(lesson);

        /// <summary>Marked done, or its check passes now (then it stays done for this Editor session).</summary>
        static bool StepDone(GuideLesson lesson, int step)
        {
            if (SessionState.GetBool(Key(lesson, step), false)) return true;
            var s = lesson.Steps[step];
            if (s.Check.Length == 0 || s.Check == "manual" || !Check(s.Check)) return false;
            SessionState.SetBool(Key(lesson, step), true);
            return true;
        }

        public static void MarkDone(GuideLesson lesson, int step, bool done) => SessionState.SetBool(Key(lesson, step), done);

        public static void Reset(GuideLesson lesson)
        {
            for (int i = 0; i < lesson.Steps.Count; i++) SessionState.EraseBool(Key(lesson, i));
        }

        /// <summary>How many steps are done, counted from the first one.</summary>
        public static int Progress(GuideLesson lesson)
        {
            int done = 0;
            while (done < lesson.Steps.Count && StepDone(lesson, done)) done++;
            return done;
        }

        public static bool Check(string check)
        {
            if (check == "selection:gameobject") return Selection.activeGameObject != null;
            if (check == "playing") return EditorApplication.isPlaying;
            if (check == "window:modules") return EditorWindow.HasOpenInstances<ModulesWindow>();
            if (check == "asset:globals") return AssetDatabase.FindAssets("t:" + nameof(StrandGlobalVariables)).Length > 0;
            if (check.StartsWith("demo:", StringComparison.Ordinal))
            {
                var demo = StrandDemos.Find(check.Substring("demo:".Length));
                return demo != null && UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == demo.ScenePath;
            }
            if (check.StartsWith("selection:component:", StringComparison.Ordinal))
            {
                var go = Selection.activeGameObject;
                string type = check.Substring("selection:component:".Length);
                if (go == null) return false;
                foreach (var c in go.GetComponents<Component>())
                    if (c != null && c.GetType().Name == type) return true;
                return false;
            }
            if (check.StartsWith("selection:node:", StringComparison.Ordinal))
            {
                var go = Selection.activeGameObject;
                if (go == null) return false;
                string id = Quote(check.Substring("selection:node:".Length));
                foreach (var e in go.GetComponents<StrandEvent>())
                    if (e.Document.IndexOf(id, StringComparison.Ordinal) >= 0) return true;
                return false;
            }
            if (check.StartsWith("scene:node:", StringComparison.Ordinal))
            {
                string id = Quote(check.Substring("scene:node:".Length));
                foreach (var e in Resources.FindObjectsOfTypeAll<StrandEvent>())
                {
                    if (EditorUtility.IsPersistent(e) || !e.gameObject.scene.IsValid()) continue;
                    if (e.Document.IndexOf(id, StringComparison.Ordinal) >= 0) return true;
                }
                return false;
            }
            if (check.StartsWith("globals:var:", StringComparison.Ordinal))
            {
                string name = check.Substring("globals:var:".Length);
                foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(StrandGlobalVariables)))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<StrandGlobalVariables>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset == null) continue;
                    foreach (var v in asset.Variables) if (v.name == name) return true;
                }
                return false;
            }
            return false;
        }

        static string Quote(string id) => "\"" + id + "\"";

        public static string DefaultLabel(string action)
        {
            bool es = GuideLibrary.Language == "es";
            switch (action)
            {
                case "create-object": return es ? "Crear un cubo" : "Create a cube";
                case "add-strand-event": return es ? "Agregar Strand Event" : "Add Strand Event";
                case "create-globals": return es ? "Crear Global Variables" : "Create Global Variables";
                case "open-modules": return es ? "Abrir Modules" : "Open Modules";
                case "play": return es ? "Play" : "Play";
                case "stop": return es ? "Stop" : "Stop";
            }
            if (action.StartsWith("open-demo:", StringComparison.Ordinal)) return es ? "Abrir la demo" : "Open the demo";
            if (action.StartsWith("select:", StringComparison.Ordinal)) return (es ? "Seleccionar " : "Select ") + action.Substring("select:".Length);
            return es ? "Hacerlo" : "Do it";
        }

        public static void Run(string action, Action<string> open)
        {
            switch (action)
            {
                case "create-object":
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "Lesson Cube";
                    Undo.RegisterCreatedObjectUndo(go, "Create Lesson Cube");
                    Selection.activeGameObject = go;
                    return;
                }
                case "add-strand-event":
                {
                    var go = Selection.activeGameObject;
                    if (go == null)
                    {
                        go = new GameObject("Strand Event");
                        Undo.RegisterCreatedObjectUndo(go, "Create Strand Event");
                    }
                    Undo.AddComponent<StrandEvent>(go);
                    Selection.activeGameObject = go;
                    return;
                }
                case "create-globals":
                    StrandMenus.CreateGlobals();
                    return;
                case "open-modules":
                    ModulesWindow.Open();
                    return;
                case "play":
                    EditorApplication.isPlaying = true;
                    return;
                case "stop":
                    EditorApplication.isPlaying = false;
                    return;
            }
            if (action.StartsWith("open-demo:", StringComparison.Ordinal))
            {
                var demo = StrandDemos.Find(action.Substring("open-demo:".Length));
                if (demo != null) StrandDemos.Open(demo);
            }
            else if (action.StartsWith("open:", StringComparison.Ordinal)) open(action.Substring("open:".Length));
            else if (action.StartsWith("select:", StringComparison.Ordinal))
            {
                // By name, or by path for a child: "Coins/Coin 1".
                var go = GameObject.Find(action.Substring("select:".Length));
                if (go == null) return;
                Selection.activeGameObject = go;
                EditorGUIUtility.PingObject(go);
            }
        }
    }
}
