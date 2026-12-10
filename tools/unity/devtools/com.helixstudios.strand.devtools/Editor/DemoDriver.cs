#nullable enable
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace HelixStudios.Strand.DevTools
{
    /// <summary>
    /// Temporary helper to drive the Strand demo from the menu bar (selection, expanding cards, opening
    /// windows, and firing "On press" Triggers as if the key had been pressed).
    /// </summary>
    static class DemoDriver
    {
        const string Menu = "Tools/Strand Dev/";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [MenuItem(Menu + "Select/Door", priority = 30)] static void SelectDoor() => Select("Door");
        [MenuItem(Menu + "Select/Key", priority = 31)] static void SelectKey() => Select("Key");
        [MenuItem(Menu + "Select/Lamp", priority = 32)] static void SelectLamp() => Select("Lamp");
        [MenuItem(Menu + "Select/Game", priority = 33)] static void SelectGame() => Select("Game");

        [MenuItem(Menu + "Select/Demo Globals", priority = 34)]
        static void SelectGlobals()
        {
            var asset = AssetDatabase.LoadMainAssetAtPath("Assets/Strand Demo/Resources/Strand Demo Globals.asset");
            Selection.activeObject = asset;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            RepaintInspectors();
            Debug.Log("[Strand Dev] Selected " + (asset != null ? asset.name : "nothing (asset not found)"));
        }

        static void Select(string name)
        {
            var go = Resources.FindObjectsOfTypeAll<GameObject>()
                .FirstOrDefault(g => g.name == name && !EditorUtility.IsPersistent(g) && g.scene.IsValid());
            Selection.activeGameObject = go;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            RepaintInspectors();
            Debug.Log("[Strand Dev] Selected " + (go != null ? go.name : "nothing (" + name + " not found)"));
        }

        static void RepaintInspectors()
        {
            var type = WindowCapture.FindType("UnityEditor.InspectorWindow");
            if (type == null) return;
            foreach (var w in Resources.FindObjectsOfTypeAll(type))
                if (w is EditorWindow window) window.Repaint();
        }

        [MenuItem(Menu + "Fold Other Components", priority = 39)]
        static void FoldOthers()
        {
            var go = Selection.activeGameObject;
            if (go == null) return;
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) continue;
                bool strand = c.GetType().Namespace?.StartsWith("Strand", StringComparison.Ordinal) == true;
                UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(c, strand);
            }
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            Debug.Log("[Strand Dev] Folded non-Strand components of " + go.name);
        }

        [MenuItem(Menu + "Expand All Cards", priority = 40)]
        static void ExpandAll() => SetAllCards(true);

        [MenuItem(Menu + "Collapse All Cards", priority = 41)]
        static void CollapseAll() => SetAllCards(false);

        static void SetAllCards(bool expanded)
        {
            var editorType = WindowCapture.FindType("Strand.Unity.Editing.StrandEventEditor");
            if (editorType == null) { Debug.LogWarning("[Strand Dev] StrandEventEditor not found"); return; }
            var set = (System.Collections.Generic.HashSet<string>?)editorType.GetField("Expanded", Any)?.GetValue(null);
            var setExpanded = editorType.GetMethod("SetExpanded", Any);
            var rebuild = editorType.GetMethod("Rebuild", Any);
            int count = 0;
            foreach (var editor in ActiveEditorTracker.sharedTracker.activeEditors)
            {
                if (editor == null || editor.GetType() != editorType) continue;
                foreach (var prefix in new[] { "triggers", "instructions" })
                    setExpanded?.Invoke(editor, new object[] { prefix, expanded });
                rebuild?.Invoke(editor, null);
                count++;
            }
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            Debug.Log($"[Strand Dev] {(expanded ? "Expanded" : "Collapsed")} cards in {count} Strand Event editors ({set?.Count ?? 0} open)");
        }

        [MenuItem(Menu + "Open Modules: Installed", priority = 50)]
        static void OpenModules() => WindowCapture.FindType("Strand.Unity.Editing.ModulesWindow")?.GetMethod("Open", Any)?.Invoke(null, null);

        [MenuItem(Menu + "Open Modules: Registry", priority = 51)]
        static void OpenRegistry() => WindowCapture.FindType("Strand.Unity.Editing.ModulesWindow")?.GetMethod("OpenRegistry", Any)?.Invoke(null, null);

        [MenuItem(Menu + "Close Strand Windows", priority = 53)]
        static void CloseWindows()
        {
            foreach (var name in new[] { "Strand.Unity.Editing.ModulesWindow", "Strand.Unity.Editing.NodePicker" })
            {
                var type = WindowCapture.FindType(name);
                if (type == null) continue;
                foreach (var w in Resources.FindObjectsOfTypeAll(type))
                    if (w is EditorWindow window) window.Close();
            }
        }

        [MenuItem(Menu + "Open Node Picker (Instructions)", priority = 52)]
        static void OpenPicker()
        {
            var type = WindowCapture.FindType("Strand.Unity.Editing.NodePicker");
            var kindType = WindowCapture.FindType("Strand.Catalog.NodeKind");
            if (type == null || kindType == null) { Debug.LogWarning("[Strand Dev] NodePicker not found"); return; }
            var picker = (EditorWindow)ScriptableObject.CreateInstance(type);
            type.GetField("kind", Any)?.SetValue(picker, Enum.Parse(kindType, "Instruction"));
            picker.titleContent = new GUIContent("Add Instruction");
            picker.position = new Rect(200, 150, 380, 480);
            picker.ShowUtility();
        }

        /// <summary>
        /// Enters Play mode and keeps the game running while the Editor is in the background (only for
        /// this Play session: the project's Run In Background setting is checked and left as it was).
        /// </summary>
        [MenuItem(Menu + "Play", priority = 56)]
        static void Play()
        {
            SessionState.SetBool("StrandDev.KeepRunning", true);
            SessionState.SetBool("StrandDev.ProjectRunInBackground", PlayerSettings.runInBackground);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(Menu + "Stop", priority = 57)] static void Stop() => EditorApplication.ExitPlaymode();

        [InitializeOnLoadMethod]
        static void WatchPlayMode() => EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool("StrandDev.KeepRunning", false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                Debug.Log("[Strand Dev] Keeping the game running in the background for this Play session.");
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool("StrandDev.KeepRunning", false);
                bool original = SessionState.GetBool("StrandDev.ProjectRunInBackground", false);
                if (PlayerSettings.runInBackground != original) PlayerSettings.runInBackground = original;
                Debug.Log($"[Strand Dev] Project Run In Background is {PlayerSettings.runInBackground} (was {original} before Play).");
            }
        };

        /// <summary>Logs what the demo looks like right now: door height, key, lamp color and hasKey.</summary>
        [MenuItem(Menu + "Log Demo State", priority = 58)]
        static void LogState()
        {
            GameObject? Find(string name) => Resources.FindObjectsOfTypeAll<GameObject>()
                .FirstOrDefault(g => g.name == name && !EditorUtility.IsPersistent(g) && g.scene.IsValid());
            var door = Find("Door");
            var key = Find("Key");
            var lamp = Find("Lamp");
            string lampColor = "?";
            if (lamp != null && lamp.TryGetComponent<Renderer>(out var r))
            {
                var m = Application.isPlaying ? r.material : r.sharedMaterial;
                if (m != null) lampColor = "#" + ColorUtility.ToHtmlStringRGB(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color);
            }
            string hasKey = "?";
            var globals = WindowCapture.FindType("Strand.Unity.StrandGlobalVariables");
            var tryGet = globals?.GetMethod("TryGet", BindingFlags.Public | BindingFlags.Static);
            if (tryGet != null && Application.isPlaying)
            {
                var a = new object?[] { "hasKey", null };
                try { hasKey = (bool)tryGet.Invoke(null, a) ? a[1]?.ToString() ?? "null" : "unset"; }
                catch (Exception e) { hasKey = "error: " + (e.InnerException?.Message ?? e.Message); }
            }
            Debug.Log($"[Strand Dev] State: frame={Time.frameCount} t={Time.unscaledTime:0.0} playing={Application.isPlaying} doorY={(door != null ? door.transform.position.y.ToString("0.00") : "?")} " +
                      $"key={(key != null ? (key.activeSelf ? "visible" : "hidden") : "?")} lamp={lampColor} hasKey={hasKey}");
        }

        /// <summary>Writes every Console entry, with its stack trace, to Library/StrandInstall/console.txt.</summary>
        [MenuItem(Menu + "Dump Console to File", priority = 59)]
        static void DumpConsole()
        {
            var entries = WindowCapture.FindType("UnityEditor.LogEntries");
            var entryType = WindowCapture.FindType("UnityEditor.LogEntry");
            if (entries == null || entryType == null) { Debug.LogWarning("[Strand Dev] LogEntries not found"); return; }
            var sb = new System.Text.StringBuilder();
            int count = (int)entries.GetMethod("StartGettingEntries", Any)!.Invoke(null, null)!;
            try
            {
                var entry = Activator.CreateInstance(entryType);
                var get = entries.GetMethod("GetEntryInternal", Any)!;
                var message = entryType.GetField("message", Any);
                var mode = entryType.GetField("mode", Any);
                for (int i = 0; i < count; i++)
                {
                    get.Invoke(null, new[] { (object)i, entry });
                    sb.Append("---- #").Append(i).Append(" mode=").Append(mode?.GetValue(entry)).AppendLine();
                    sb.AppendLine(message?.GetValue(entry)?.ToString());
                }
            }
            finally { entries.GetMethod("EndGettingEntries", Any)!.Invoke(null, null); }
            System.IO.Directory.CreateDirectory("Library/StrandInstall");
            System.IO.File.WriteAllText("Library/StrandInstall/console.txt", sb.ToString());
            Debug.Log($"[Strand Dev] Wrote {count} Console entries to Library/StrandInstall/console.txt");
        }

        [MenuItem(Menu + "Press/K", priority = 60)] static void PressK() => Press("<Keyboard>/k");
        [MenuItem(Menu + "Press/Space", priority = 61)] static void PressSpace() => Press("<Keyboard>/space");
        [MenuItem(Menu + "Press/F5", priority = 62)] static void PressF5() => Press("<Keyboard>/f5");
        [MenuItem(Menu + "Press/F9", priority = 63)] static void PressF9() => Press("<Keyboard>/f9");

        /// <summary>Fires every loaded "On press" Trigger whose binding is this one (Play mode only).</summary>
        static void Press(string binding)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            var runner = WindowCapture.FindType("Strand.Unity.StrandRunner");
            var slotsMethod = runner?.GetMethod("TriggersOfType", Any);
            if (slotsMethod == null) { Debug.LogWarning("[Strand Dev] StrandRunner not found"); return; }
            var slots = ((IEnumerable)slotsMethod.Invoke(null, new object[] { "input.button.on-press@1" })).Cast<object>().ToList();
            var argsType = WindowCapture.FindType("Strand.Runtime.RunArgs");
            var empty = argsType?.GetField("Empty", Any)?.GetValue(null);
            int fired = 0;
            foreach (var slot in slots)
            {
                var node = slot.GetType().GetProperty("Node")?.GetValue(slot);
                var tryGet = node?.GetType().GetMethod("TryGetLiteral");
                if (tryGet == null) continue;
                var argsArr = new object?[] { "binding", null };
                if (!(bool)tryGet.Invoke(node, argsArr)) continue;
                string text = argsArr[1]?.ToString() ?? "";
                if (!string.Equals(text, binding, StringComparison.OrdinalIgnoreCase)) continue;
                slot.GetType().GetMethod("Fire")?.Invoke(slot, new[] { empty });
                fired++;
            }
            Debug.Log($"[Strand Dev] Pressed {binding}: fired {fired} Trigger(s)");
        }
    }
}
