#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HelixStudios.Strand.DevTools
{
    /// <summary>
    /// Temporary helper: saves a PNG of an Editor window into &lt;project&gt;/StrandCaptures.
    /// The window is read from its own back buffer, so other apps on top of Unity are never captured.
    /// </summary>
    static class WindowCapture
    {
        const string Menu = "Tools/Strand Dev/";

        static string OutDir => Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "StrandCaptures");

        [MenuItem(Menu + "Capture Inspector", priority = 1)]
        static void CaptureInspector() => Capture("UnityEditor.InspectorWindow", "inspector");

        [MenuItem(Menu + "Capture Game View", priority = 2)]
        static void CaptureGame() => Capture("UnityEditor.GameView", "game");

        [MenuItem(Menu + "Capture Scene View", priority = 3)]
        static void CaptureScene() => Capture("UnityEditor.SceneView", "scene");

        [MenuItem(Menu + "Capture Console", priority = 4)]
        static void CaptureConsole() => Capture("UnityEditor.ConsoleWindow", "console");

        [MenuItem(Menu + "Capture Hierarchy", priority = 5)]
        static void CaptureHierarchy() => Capture("UnityEditor.SceneHierarchyWindow", "hierarchy");

        [MenuItem(Menu + "Capture Modules Window", priority = 6)]
        static void CaptureModules() => Capture("Strand.Unity.Editing.ModulesWindow", "modules");

        [MenuItem(Menu + "Capture Node Picker", priority = 7)]
        static void CapturePicker() => Capture("Strand.Unity.Editing.NodePicker", "picker");

        [MenuItem(Menu + "Capture Guide Window", priority = 8)]
        static void CaptureGuide() => Capture("Strand.Unity.Editing.StrandGuideWindow", "guide");

        [MenuItem(Menu + "Capture Debugger Window", priority = 9)]
        static void CaptureDebugger() => Capture("Strand.Unity.Editing.StrandDebuggerWindow", "debugger");

        [MenuItem(Menu + "Capture Focused Window in 3 s", priority = 10)]
        static void CaptureFocusedLater()
        {
            double at = EditorApplication.timeSinceStartup + 3;
            EditorApplication.CallbackFunction? tick = null;
            tick = () =>
            {
                if (EditorApplication.timeSinceStartup < at) return;
                EditorApplication.update -= tick;
                var focused = EditorWindow.focusedWindow;
                if (focused == null) { Debug.LogWarning("[Strand Dev] No focused window to capture."); return; }
                CaptureWindow(focused, "focused", false);
            };
            EditorApplication.update += tick;
            Debug.Log("[Strand Dev] Capturing the focused window in 3 seconds.");
        }

        [MenuItem(Menu + "Select Next Strand Event", priority = 20)]
        static void SelectNextEvent()
        {
            var events = Resources.FindObjectsOfTypeAll<MonoBehaviour>()
                .Where(b => b != null && b.GetType().Name == "StrandEvent" && !EditorUtility.IsPersistent(b) && b.gameObject.scene.IsValid())
                .Select(b => b.gameObject).Distinct()
                .OrderBy(g => g.name, StringComparer.Ordinal).ToList();
            if (events.Count == 0) { Debug.Log("[Strand Dev] No Strand Events in the open scenes."); return; }
            int index = events.IndexOf(Selection.activeGameObject);
            var next = events[(index + 1) % events.Count];
            Selection.activeGameObject = next;
            EditorGUIUtility.PingObject(next);
            Debug.Log("[Strand Dev] Selected " + next.name);
        }

        static void Capture(string typeName, string label)
        {
            var type = FindType(typeName);
            var window = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Where(w => w != null && w.GetType() == type && HostView(w) != null && w.position.width >= 1f)
                .OrderByDescending(w => w.hasFocus)
                .FirstOrDefault();
            if (window == null) { Debug.LogWarning("[Strand Dev] No open window of type " + typeName); return; }
            CaptureWindow(window, label, true);
        }

        static void CaptureWindow(EditorWindow window, string label, bool bringToFront)
        {
            try
            {
                if (bringToFront)
                {
                    window.ShowTab();
                    window.Focus();
                }
                Invoke(window, "RepaintImmediately");

                float scale = EditorGUIUtility.pixelsPerPoint;
                int w = Mathf.Max(1, Mathf.RoundToInt(window.position.width * scale));
                int h = Mathf.Max(1, Mathf.RoundToInt(window.position.height * scale));
                byte[] png = Grab(window, w, h);

                Directory.CreateDirectory(OutDir);
                string path = Path.Combine(OutDir, DateTime.Now.ToString("HHmmss") + "-" + label + ".png");
                File.WriteAllBytes(path, png);
                Debug.Log("[Strand Dev] Saved " + path + " (" + w + "x" + h + ")");
            }
            catch (Exception e)
            {
                Debug.LogError("[Strand Dev] Capture failed: " + e);
            }
        }

        internal static Type? FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = assembly.GetType(fullName);
                if (t != null) return t;
            }
            return null;
        }

        static object? HostView(EditorWindow window) =>
            typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(window);

        static void Invoke(object target, string method)
        {
            try { target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null)?.Invoke(target, null); }
            catch { /* best effort */ }
        }

        static byte[] Grab(EditorWindow window, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                bool ok = false;
                var host = HostView(window);
                var grab = host?.GetType().GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                var flip = EditorGUIUtility.Load("SceneView/BlitSceneViewCapture.mat") as Material;
                if (grab != null && flip != null)
                {
                    var raw = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                    try
                    {
                        grab.Invoke(host, new object[] { raw, new Rect(0, 0, w, h) });
                        Graphics.Blit(raw, rt, flip);
                        ok = true;
                    }
                    finally { RenderTexture.ReleaseTemporary(raw); }
                }
                if (!ok)
                {
                    var api = typeof(UnityEditorInternal.InternalEditorUtility).GetMethod("CaptureEditorWindow",
                        BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(EditorWindow), typeof(RenderTexture) }, null);
                    if (api == null || !(bool)api.Invoke(null, new object[] { window, rt }))
                        throw new InvalidOperationException("This Unity version offers no way to read the window.");
                }

                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                try
                {
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    return tex.EncodeToPNG();
                }
                finally { Object.DestroyImmediate(tex); }
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
