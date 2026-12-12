#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HelixStudios.Strand.DevTools
{
    /// <summary>
    /// Maintainer helper to drive the Strand demos from the menu bar: open demos, select objects, expand
    /// cards, open windows, press keys (through the Input module's simulated controls), click UI buttons
    /// and open Guide pages.
    /// </summary>
    static class DemoDriver
    {
        const string Menu = "Tools/Strand Dev/";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // ---------------------------------------------------------------- demos

        [MenuItem(Menu + "Demos/Open Basics", priority = 25)] static void OpenBasics() => OpenDemo("basics", false);
        [MenuItem(Menu + "Demos/Open Trivia", priority = 26)] static void OpenQuiz() => OpenDemo("quiz", false);
        [MenuItem(Menu + "Demos/Open Shooter", priority = 27)] static void OpenShooter() => OpenDemo("shooter", false);
        [MenuItem(Menu + "Demos/Rebuild Basics", priority = 40)] static void RebuildBasics() => OpenDemo("basics", true);
        [MenuItem(Menu + "Demos/Rebuild Trivia", priority = 41)] static void RebuildQuiz() => OpenDemo("quiz", true);
        [MenuItem(Menu + "Demos/Rebuild Shooter", priority = 42)] static void RebuildShooter() => OpenDemo("shooter", true);
        [MenuItem(Menu + "Demos/Rebuild Mushroom Gate", priority = 43)] static void RebuildVillage() => OpenDemo("mushroom-gate", true);
        [MenuItem(Menu + "Demos/Rebuild Night Watch", priority = 44)] static void RebuildNightWatch() => OpenDemo("night-watch", true);
        [MenuItem(Menu + "Demos/Rebuild Cloud Climb", priority = 45)] static void RebuildCloudClimb() => OpenDemo("cloud-climb", true);
        [MenuItem(Menu + "Demos/Rebuild Arena Trial", priority = 46)] static void RebuildArena() => OpenDemo("arena-trial", true);
        [MenuItem(Menu + "Demos/Rebuild Camera Tour", priority = 47)] static void RebuildCameraTour() => OpenDemo("camera-tour", true);

        static void OpenDemo(string id, bool rebuild)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Stop Play mode first."); return; }
            // Save a modified demo scene without asking; never touch other scenes.
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.isDirty)
            {
                if (scene.path.StartsWith("Assets/Strand Demo", StringComparison.Ordinal)) EditorSceneManager.SaveScene(scene);
                else { Debug.LogWarning("[Strand Dev] The open scene has unsaved changes and is not a demo: save it first."); return; }
            }
            var demos = WindowCapture.FindType("Strand.Unity.Editing.StrandDemos");
            var demo = demos?.GetMethod("Find", Any)?.Invoke(null, new object[] { id });
            if (demo == null) { Debug.LogWarning("[Strand Dev] Demo not found: " + id); return; }
            if (rebuild) demos!.GetMethod("Create", Any)!.Invoke(null, new[] { demo });
            else demos!.GetMethod("Open", Any)!.Invoke(null, new[] { demo, null });
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            Debug.Log($"[Strand Dev] {(rebuild ? "Rebuilt" : "Opened")} demo {id}: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().path}");
        }

        // ---------------------------------------------------------------- selection

        [MenuItem(Menu + "Select/Player", priority = 29)] static void SelectPlayer() => Select("Player");
        [MenuItem(Menu + "Select/Door", priority = 30)] static void SelectDoor() => Select("Door");
        [MenuItem(Menu + "Select/Key", priority = 31)] static void SelectKey() => Select("Key");
        [MenuItem(Menu + "Select/Lamp", priority = 32)] static void SelectLamp() => Select("Lamp");
        [MenuItem(Menu + "Select/Game", priority = 33)] static void SelectGame() => Select("Game");
        [MenuItem(Menu + "Select/Timer", priority = 45)] static void SelectTimer() => Select("Timer");
        [MenuItem(Menu + "Select/Answer 1", priority = 46)] static void SelectAnswer() => Select("Answer 1");
        [MenuItem(Menu + "Select/Question 1", priority = 47)] static void SelectQuestion() => Select("Question 1");
        [MenuItem(Menu + "Select/Ship", priority = 60)] static void SelectShip() => Select("Ship");
        [MenuItem(Menu + "Select/Spawner", priority = 61)] static void SelectSpawner() => Select("Spawner");
        [MenuItem(Menu + "Select/Score Label", priority = 62)] static void SelectScore() => Select("Score Label");
        [MenuItem(Menu + "Select/Prefab Enemy Drone", priority = 63)] static void SelectDrone() => SelectAsset("Assets/Strand Demos/3 Advanced/Prefabs/Enemy Drone.prefab");
        [MenuItem(Menu + "Select/Prefab Power Up", priority = 64)] static void SelectPowerUp() => SelectAsset("Assets/Strand Demos/3 Advanced/Prefabs/Power Up.prefab");
        [MenuItem(Menu + "Select/Basics Globals", priority = 80)] static void SelectBasicsGlobals() => SelectAsset("Assets/Strand Demos/1 Basics/Resources/Basics Globals.asset");
        [MenuItem(Menu + "Select/Trivia Globals", priority = 81)] static void SelectTriviaGlobals() => SelectAsset("Assets/Strand Demos/2 Intermediate/Resources/Trivia Rush Globals.asset");
        [MenuItem(Menu + "Select/Shooter Globals", priority = 82)] static void SelectShooterGlobals() => SelectAsset("Assets/Strand Demos/3 Advanced/Resources/Nebula Run Globals.asset");

        static void SelectAsset(string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            Selection.activeObject = asset;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            RepaintInspectors();
            Debug.Log("[Strand Dev] Selected " + (asset != null ? asset.name : "nothing (" + path + " not found)"));
        }

        static GameObject? Find(string name) => Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(g => g.name == name && !EditorUtility.IsPersistent(g) && g.scene.IsValid());

        static void Select(string name)
        {
            var go = Find(name);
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

        [MenuItem(Menu + "Fold Other Components", priority = 99)]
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

        [MenuItem(Menu + "Expand All Cards", priority = 100)]
        static void ExpandAll() => SetAllCards(true);

        [MenuItem(Menu + "Collapse All Cards", priority = 101)]
        static void CollapseAll() => SetAllCards(false);

        static void SetAllCards(bool expanded)
        {
            var editorType = WindowCapture.FindType("Strand.Unity.Editing.StrandEventEditor");
            if (editorType == null) { Debug.LogWarning("[Strand Dev] StrandEventEditor not found"); return; }
            var set = (HashSet<string>?)editorType.GetField("Expanded", Any)?.GetValue(null);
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

        // ---------------------------------------------------------------- windows

        [MenuItem(Menu + "Open Modules: Installed", priority = 110)]
        static void OpenModules() => WindowCapture.FindType("Strand.Unity.Editing.ModulesWindow")?.GetMethod("Open", Any)?.Invoke(null, null);

        [MenuItem(Menu + "Open Modules: Registry", priority = 111)]
        static void OpenRegistry() => WindowCapture.FindType("Strand.Unity.Editing.ModulesWindow")?.GetMethod("OpenRegistry", Any)?.Invoke(null, null);

        [MenuItem(Menu + "Open Node Picker (Instructions)", priority = 112)]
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

        [MenuItem(Menu + "Close Strand Windows", priority = 113)]
        static void CloseWindows()
        {
            foreach (var name in new[] { "Strand.Unity.Editing.ModulesWindow", "Strand.Unity.Editing.NodePicker", "Strand.Unity.Editing.StrandGuideWindow" })
            {
                var type = WindowCapture.FindType(name);
                if (type == null) continue;
                foreach (var w in Resources.FindObjectsOfTypeAll(type))
                    if (w is EditorWindow window) window.Close();
            }
        }

        // ---------------------------------------------------------------- guide

        [MenuItem(Menu + "Guide/Home", priority = 1)] static void GuideHome() => Guide("home");
        [MenuItem(Menu + "Guide/Glossary", priority = 2)] static void GuideGlossary() => Guide("glossary");
        [MenuItem(Menu + "Guide/Term: Target", priority = 3)] static void GuideTerm() => Guide("term:target");
        [MenuItem(Menu + "Guide/Node: On press", priority = 4)] static void GuideOnPress() => Guide("node:input.button.on-press@1");
        [MenuItem(Menu + "Guide/Node: Spawn", priority = 5)] static void GuideSpawn() => Guide("node:unity.gameobject.spawn@1");
        [MenuItem(Menu + "Guide/Node: Wait until", priority = 6)] static void GuideWaitUntil() => Guide("node:core.control.wait-until@1");
        [MenuItem(Menu + "Guide/Topic: Events", priority = 7)] static void GuideEvents() => Guide("topic:events");
        [MenuItem(Menu + "Guide/Topic: Reentry", priority = 8)] static void GuideReentry() => Guide("topic:reentry");
        [MenuItem(Menu + "Guide/Recipe: Door and key", priority = 9)] static void GuideRecipe() => Guide("topic:recipe-door-key");
        [MenuItem(Menu + "Guide/Lesson: First Event", priority = 10)] static void GuideLesson() => Guide("lesson:first-event");
        [MenuItem(Menu + "Guide/Demos", priority = 11)] static void GuideDemos() => Guide("demos");
        [MenuItem(Menu + "Guide/Instructions", priority = 12)] static void GuideInstructions() => Guide("nodes:instruction");
        [MenuItem(Menu + "Guide/Module: Tween", priority = 13)] static void GuideTween() => Guide("module:tween");
        [MenuItem(Menu + "Guide/Search: color", priority = 14)] static void GuideSearch() => Guide("search:color");
        [MenuItem(Menu + "Guide/Language: Español", priority = 30)] static void GuideEs() => GuideLanguage("es");
        [MenuItem(Menu + "Guide/Language: English", priority = 31)] static void GuideEn() => GuideLanguage("en");
        [MenuItem(Menu + "Guide/Scroll Down", priority = 40)] static void GuideScrollDown() => GuideScroll(500);
        [MenuItem(Menu + "Guide/Scroll Top", priority = 41)] static void GuideScrollTop() => GuideScroll(-100000);

        static void Guide(string page)
        {
            var guide = WindowCapture.FindType("Strand.Unity.Editing.StrandGuide");
            var open = guide?.GetMethod("OpenPage", Any);
            if (open == null) { Debug.LogWarning("[Strand Dev] StrandGuide not found"); return; }
            open.Invoke(null, new object[] { page });
            Debug.Log("[Strand Dev] Guide page " + page);
        }

        static void GuideLanguage(string language)
        {
            EditorPrefs.SetString("Strand.Guide.Language", language);
            WindowCapture.FindType("Strand.Unity.Editing.StrandGuideWindow")?.GetMethod("RefreshOpen", Any)?.Invoke(null, null);
            Debug.Log("[Strand Dev] Guide language " + language);
        }

        static void GuideScroll(float delta)
        {
            var type = WindowCapture.FindType("Strand.Unity.Editing.StrandGuideWindow");
            if (type == null) return;
            foreach (var w in Resources.FindObjectsOfTypeAll(type))
            {
                if (!(w is EditorWindow window)) continue;
                var views = new List<UnityEngine.UIElements.ScrollView>();
                UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.ScrollView>(window.rootVisualElement).ForEach(views.Add);
                // The page is the tallest scroll view (the left navigation is the other one).
                var page = views.OrderByDescending(v => v.contentContainer.layout.height).FirstOrDefault();
                if (page == null) continue;
                var offset = page.scrollOffset;
                offset.y = Mathf.Max(0, offset.y + delta);
                page.scrollOffset = offset;
                window.Repaint();
            }
        }

        // ---------------------------------------------------------------- play

        /// <summary>
        /// Enters Play mode and keeps the game running while the Editor is in the background (only for
        /// this Play session: the project's Run In Background setting is checked and left as it was).
        /// </summary>
        [MenuItem(Menu + "Play", priority = 120)]
        static void Play()
        {
            SessionState.SetBool("StrandDev.KeepRunning", true);
            SessionState.SetBool("StrandDev.ProjectRunInBackground", PlayerSettings.runInBackground);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(Menu + "Stop", priority = 121)]
        static void Stop()
        {
            ReleaseAll();
            EditorApplication.ExitPlaymode();
        }

        [InitializeOnLoadMethod]
        static void WatchPlayMode() => EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingPlayMode) ReleaseAll();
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

        /// <summary>Logs the demo globals, a few objects and how many spawned copies exist.</summary>
        [MenuItem(Menu + "Log Demo State", priority = 122)]
        static void LogState()
        {
            var sb = new System.Text.StringBuilder($"[Strand Dev] State: frame={Time.frameCount} t={Time.unscaledTime:0.0} playing={Application.isPlaying}");
            var door = Find("Door");
            if (door != null) sb.Append($" doorY={door.transform.position.y:0.00}");
            var key = Find("Key");
            if (key != null) sb.Append(" key=").Append(key.activeSelf ? "visible" : "hidden");
            var ship = Find("Ship");
            if (ship != null) sb.Append($" ship=({ship.transform.position.x:0.0},{ship.transform.position.y:0.0})");
            var results = Find("Results");
            if (results != null) sb.Append(" results=").Append(results.activeSelf ? "shown" : "hidden");
            var over = Find("Game Over");
            if (over != null) sb.Append(" gameOverPanel=").Append(over.activeSelf ? "shown" : "hidden");
            var player = Find("Player");
            if (player != null)
            {
                var pos = player.transform.position;
                sb.Append(FormattableString.Invariant($" player=({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0})"));
                float hp = Health(player);
                if (hp != 1) sb.Append($" playerHealth={hp:0}");
            }
            foreach (var name in Enemies)
            {
                var enemy = Find(name);
                if (enemy != null) sb.Append($" {name.Replace(" ", "")}={(enemy.activeInHierarchy ? Health(enemy).ToString("0") : "off")}");
            }
            var clones = Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g.scene.IsValid() && g.name.EndsWith("(Clone)", StringComparison.Ordinal))
                .GroupBy(g => g.name.Replace("(Clone)", "")).Select(g => g.Key + "×" + g.Count()).ToList();
            if (clones.Count > 0) sb.Append(" spawned=[").Append(string.Join(", ", clones)).Append(']');
            var globals = WindowCapture.FindType("Strand.Unity.StrandGlobalVariables");
            var tryGet = globals?.GetMethod("TryGet", BindingFlags.Public | BindingFlags.Static);
            if (tryGet != null && Application.isPlaying)
            {
                foreach (var name in new[] { "hasKey", "round", "score", "best", "timeLeft", "pick", "choice", "correct", "answered", "category", "lives", "level", "power", "hiScore", "gameOver", "wave", "enemies", "won", "over", "coins", "checkpoint", "gateOpen", "arrived" })
                {
                    var a = new object?[] { name, null };
                    try { if ((bool)tryGet.Invoke(null, a)!) sb.Append(' ').Append(name).Append('=').Append(a[1]); }
                    catch (Exception e) { sb.Append(' ').Append(name).Append("=error:").Append(e.InnerException?.Message ?? e.Message); }
                }
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>Writes every Console entry, with its stack trace, to Library/StrandInstall/console.txt.</summary>
        [MenuItem(Menu + "Dump Console to File", priority = 123)]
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

        /// <summary>Logs every Strand Runner and Strand Event object (loaded scenes, DontDestroyOnLoad and leaked ones).</summary>
        [MenuItem(Menu + "Log Strand Objects", priority = 125)]
        static void LogStrandObjects()
        {
            var sb = new System.Text.StringBuilder($"[Strand Dev] Strand objects at t={Time.unscaledTime:0.0} playing={Application.isPlaying}");
            foreach (var typeName in new[] { "Strand.Unity.StrandRunner", "Strand.Unity.StrandEvent" })
            {
                var type = WindowCapture.FindType(typeName);
                if (type == null) { sb.Append("\n").Append(typeName).Append(" not found"); continue; }
                var all = Resources.FindObjectsOfTypeAll(type).OfType<Component>().Where(c => !EditorUtility.IsPersistent(c)).ToList();
                sb.Append("\n").Append(type.Name).Append(" x").Append(all.Count);
                foreach (var c in all.Take(60))
                {
                    sb.Append("\n  ").Append(c.gameObject.name).Append(" scene=").Append(c.gameObject.scene.name)
                      .Append(" flags=").Append(c.gameObject.hideFlags).Append(" active=").Append(c.gameObject.activeInHierarchy);
                    if (type.Name == "StrandEvent")
                    {
                        var doc = type.GetProperty("Document")?.GetValue(c) as string ?? "";
                        int at = doc.IndexOf("\"name\"", StringComparison.Ordinal);
                        sb.Append(" ").Append(at >= 0 ? doc.Substring(at, Math.Min(40, doc.Length - at)) : "");
                    }
                    else
                    {
                        if (type.GetField("messages", Any)?.GetValue(c) is IList list)
                            foreach (var m in list)
                                sb.Append(" msg=\"").Append(m.GetType().GetField("Text")?.GetValue(m)).Append("\" until=").Append(m.GetType().GetField("Until")?.GetValue(m));
                    }
                }
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem(Menu + "Clear Console", priority = 124)]
        static void ClearConsole() => WindowCapture.FindType("UnityEditor.LogEntries")?.GetMethod("Clear", Any)?.Invoke(null, null);

        // ---------------------------------------------------------------- input

        [MenuItem(Menu + "Press/K", priority = 60)] static void PressK() => Press("<Keyboard>/k");
        [MenuItem(Menu + "Press/Space", priority = 61)] static void PressSpace() => Press("<Keyboard>/space");
        [MenuItem(Menu + "Press/F5", priority = 62)] static void PressF5() => Press("<Keyboard>/f5");
        [MenuItem(Menu + "Press/F9", priority = 63)] static void PressF9() => Press("<Keyboard>/f9");
        [MenuItem(Menu + "Press/1", priority = 70)] static void Press1() => Press("<Keyboard>/1");
        [MenuItem(Menu + "Press/2", priority = 71)] static void Press2() => Press("<Keyboard>/2");
        [MenuItem(Menu + "Press/3", priority = 72)] static void Press3() => Press("<Keyboard>/3");
        [MenuItem(Menu + "Press/4", priority = 73)] static void Press4() => Press("<Keyboard>/4");
        [MenuItem(Menu + "Press/Enter", priority = 74)] static void PressEnter() => Press("<Keyboard>/enter");
        [MenuItem(Menu + "Hold/Space 6 s", priority = 80)] static void HoldSpace() => Hold("<Keyboard>/space", 6);
        [MenuItem(Menu + "Hold/Left 0.6 s", priority = 81)] static void HoldLeft() => Hold("<Keyboard>/leftArrow", 0.6f);
        [MenuItem(Menu + "Hold/Right 0.6 s", priority = 82)] static void HoldRight() => Hold("<Keyboard>/rightArrow", 0.6f);
        [MenuItem(Menu + "Hold/Up 0.6 s", priority = 83)] static void HoldUp() => Hold("<Keyboard>/upArrow", 0.6f);
        [MenuItem(Menu + "Press/E", priority = 75)] static void PressE() => Press("<Keyboard>/e");
        [MenuItem(Menu + "Press/F", priority = 76)] static void PressF() => Press("<Keyboard>/f");
        [MenuItem(Menu + "Press/I", priority = 77)] static void PressI() => Press("<Keyboard>/i");
        [MenuItem(Menu + "Press/J", priority = 78)] static void PressJ() => Press("<Keyboard>/j");
        [MenuItem(Menu + "Press/Q", priority = 79)] static void PressQ() => Press("<Keyboard>/q");
        [MenuItem(Menu + "Press/R", priority = 80)] static void PressR() => Press("<Keyboard>/r");
        [MenuItem(Menu + "Press/V", priority = 81)] static void PressV() => Press("<Keyboard>/v");
        [MenuItem(Menu + "Press/X", priority = 82)] static void PressX() => Press("<Keyboard>/x");
        [MenuItem(Menu + "Press/Left Alt", priority = 83)] static void PressAlt() => Press("<Keyboard>/leftAlt");
        [MenuItem(Menu + "Teleport/Start", priority = 1)] static void TpStart() => Teleport(new Vector3(0, 0, -9), 0);
        [MenuItem(Menu + "Teleport/Boom Pad", priority = 2)] static void TpPad() => Teleport(new Vector3(5, 0, -4), 0);
        [MenuItem(Menu + "Teleport/Tower Zone", priority = 3)] static void TpTower() => Teleport(new Vector3(-12, 0, 4), -90);
        [MenuItem(Menu + "Teleport/Gallery Zone", priority = 4)] static void TpGallery() => Teleport(new Vector3(14, 0, 14), 0);
        [MenuItem(Menu + "Teleport/Totem Zone", priority = 5)] static void TpTotems() => Teleport(new Vector3(-13, 0, 21), 0);
        [MenuItem(Menu + "Teleport/Lever", priority = 6)] static void TpLever() => Teleport(new Vector3(0, 0, 29), 0);
        [MenuItem(Menu + "Teleport/Beacon", priority = 7)] static void TpBeacon() => Teleport(new Vector3(0, 0, 49), 0);
        [MenuItem(Menu + "Teleport/Main Path", priority = 8)] static void TpPath() => Teleport(new Vector3(0, 0, 12), 0);
        [MenuItem(Menu + "Teleport/Lookout", priority = 9)] static void TpLookout() => Teleport(new Vector3(-18, 0.2f, -8), 0);

        /// <summary>Camera Tour helper: moves the Player (CharacterController off while moving) and faces it by yaw.</summary>
        static void Teleport(Vector3 at, float yaw)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            var player = Find("Player");
            if (player == null) { Debug.LogWarning("[Strand Dev] No Player"); return; }
            var controller = player.GetComponent<CharacterController>();
            bool was = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            player.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            if (controller != null) controller.enabled = was;
            Physics.SyncTransforms();
            Debug.Log(FormattableString.Invariant($"[Strand Dev] Teleported the Player to ({at.x:0.#}, {at.y:0.#}, {at.z:0.#})"));
        }

        /// <summary>Camera module: the current shot, blending, and where the main camera is.</summary>
        [MenuItem(Menu + "Log Camera State", priority = 126)]
        static void LogCamera()
        {
            var sb = new System.Text.StringBuilder("[Strand Dev] Camera:");
            var cam = Camera.main;
            if (cam != null)
            {
                var p = cam.transform.position;
                var e = cam.transform.eulerAngles;
                sb.Append(FormattableString.Invariant($" pos=({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) euler=({e.x:0.0}, {e.y:0.0}, {e.z:0.0}) fov={cam.fieldOfView:0.0}"));
            }
            try
            {
                var host = WindowCapture.FindType("Strand.Unity.StrandRunner")?.GetProperty("Host", Any)?.GetValue(null);
                var serviceType = WindowCapture.FindType("Strand.Modules.Camera.CameraService");
                if (host != null && serviceType != null)
                {
                    var service = serviceType.GetMethod("Of", Any)!.Invoke(null, new[] { host })!;
                    var current = serviceType.GetProperty("Current", Any)!.GetValue(service);
                    var obj = current?.GetType().GetProperty("Object", Any)!.GetValue(current);
                    sb.Append(" current=").Append(obj is UnityEngine.Object o ? o.name : obj?.ToString() ?? "none");
                    sb.Append(" blending=").Append(serviceType.GetProperty("IsBlending", Any)?.GetValue(service));
                    sb.Append(" trauma=").Append(serviceType.GetProperty("Trauma", Any)?.GetValue(service));
                    if (serviceType.GetProperty("History", Any)?.GetValue(service) is IEnumerable history)
                    {
                        var back = new List<string>();
                        foreach (var s in history)
                        {
                            var so = s.GetType().GetProperty("Object", Any)!.GetValue(s);
                            back.Add(so is UnityEngine.Object u ? u.name : so?.ToString() ?? "?");
                        }
                        sb.Append(" history=[").Append(string.Join(", ", back)).Append(']');
                    }
                }
                else sb.Append(" (no Strand host or Camera module)");
            }
            catch (Exception ex) { sb.Append(" error=").Append(ex.InnerException?.Message ?? ex.Message); }
            Debug.Log(sb.ToString());
        }
        [MenuItem(Menu + "Press/Left Mouse", priority = 90)] static void PressLmb() => Press("<Mouse>/leftButton");
        [MenuItem(Menu + "Press/Right Mouse", priority = 91)] static void PressRmb() => Press("<Mouse>/rightButton");
        [MenuItem(Menu + "Press/Middle Mouse", priority = 92)] static void PressMmb() => Press("<Mouse>/middleButton");
        [MenuItem(Menu + "Hold/W 1 s", priority = 84)] static void HoldW() => Hold("<Keyboard>/w", 1);
        [MenuItem(Menu + "Hold/A 1 s", priority = 85)] static void HoldA() => Hold("<Keyboard>/a", 1);
        [MenuItem(Menu + "Hold/S 1 s", priority = 86)] static void HoldS() => Hold("<Keyboard>/s", 1);
        [MenuItem(Menu + "Hold/D 1 s", priority = 87)] static void HoldD() => Hold("<Keyboard>/d", 1);
        [MenuItem(Menu + "Hold/W 3 s", priority = 88)] static void HoldW3() => Hold("<Keyboard>/w", 3);
        [MenuItem(Menu + "Hold/Right Mouse 2 s", priority = 89)] static void HoldRmb() => Hold("<Mouse>/rightButton", 2);
        [MenuItem(Menu + "Hold/Autopilot 20 s (fire and weave)", priority = 90)] static void Autopilot() => StartAutopilot(20);
        [MenuItem(Menu + "Hold/Fight 40 s (walk to the nearest enemy and attack)", priority = 91)] static void Fight() => StartFight(40);
        [MenuItem(Menu + "Hold/Release All", priority = 99)] static void Release() => ReleaseAll();

        /// <summary>The Input module's simulated controls (InputBinding.Simulated), or null without the module.</summary>
        static HashSet<string>? Simulated =>
            WindowCapture.FindType("Strand.Modules.Input.InputBinding")?.GetField("Simulated", Any)?.GetValue(null) as HashSet<string>;

        /// <summary>A control's release time, in unscaled game time.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, float> Holds = new Dictionary<string, float>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static float autopilotEnd;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static float nextTurn;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static bool goingRight;

        static void Press(string control) => Hold(control, 0.12f);

        static void Hold(string control, float seconds)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            var simulated = Simulated;
            if (simulated == null) { FireOnPress(control); return; }
            simulated.Add(control);
            Holds[control] = Time.unscaledTime + seconds;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log($"[Strand Dev] Holding {control} for {seconds:0.##} s");
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static float fightEnd;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static float nextSwing;

        static readonly string[] Enemies = { "Goblin 1", "Goblin 2", "Goblin 3", "Brute", "Tower" };
        static readonly string[] Wasd = { "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d" };

        /// <summary>Arena Trial helper: walks the Player to the nearest living enemy (camera-relative WASD) and attacks.</summary>
        static void StartFight(float seconds)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            fightEnd = Time.unscaledTime + seconds;
            nextSwing = 0;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log($"[Strand Dev] Fighting for {seconds:0} s");
        }

        static void FightTick(HashSet<string> simulated, float now)
        {
            foreach (var key in Wasd) simulated.Remove(key);
            var player = Find("Player");
            var cam = Camera.main;
            if (player == null || cam == null) return;
            GameObject? target = null;
            float best = float.MaxValue;
            foreach (var name in Enemies)
            {
                var enemy = Find(name);
                if (enemy == null || !enemy.activeInHierarchy || Health(enemy) <= 0) continue;
                float d = (enemy.transform.position - player.transform.position).sqrMagnitude;
                if (d < best) { best = d; target = enemy; }
            }
            if (target == null) return;
            var to = target.transform.position - player.transform.position;
            to.y = 0;
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            var dir = to.normalized;
            float x = Vector3.Dot(dir, right), y = Vector3.Dot(dir, forward);
            bool close = to.magnitude < 1.6f;
            if (!close || Vector3.Dot(player.transform.forward, dir) < 0.8f)
            {
                if (x > 0.38f) simulated.Add("<Keyboard>/d");
                if (x < -0.38f) simulated.Add("<Keyboard>/a");
                if (y > 0.38f) simulated.Add("<Keyboard>/w");
                if (y < -0.38f) simulated.Add("<Keyboard>/s");
            }
            if (to.magnitude < 2.2f && now >= nextSwing)
            {
                simulated.Add("<Mouse>/leftButton");
                Holds["<Mouse>/leftButton"] = now + 0.1f;
                nextSwing = now + 0.45f;
                Debug.Log(FormattableString.Invariant(
                    $"[Strand Dev] Swing at {target.name}: dist={to.magnitude:0.00} facing={Vector3.Dot(player.transform.forward, dir):0.00} keys={string.Join("+", simulated)} {MeleeState(player, target)}"));
            }
        }

        /// <summary>Melee module: a fighter's phase and swings, and whether its next attack reaches a target.</summary>
        static string MeleeState(GameObject fighter, GameObject? target)
        {
            try
            {
                var host = WindowCapture.FindType("Strand.Unity.StrandRunner")?.GetProperty("Host", Any)?.GetValue(null);
                var type = WindowCapture.FindType("Strand.Modules.Melee.MeleeService");
                if (host == null || type == null) return "(no melee)";
                var service = type.GetMethod("Of", Any)!.Invoke(null, new[] { host })!;
                var state = type.GetMethod("Fighter", Any)!.Invoke(service, new object[] { fighter })!;
                var st = state.GetType();
                string text = $"phase={st.GetProperty("Phase")!.GetValue(state)} swings={st.GetProperty("Swings")!.GetValue(state)}";
                if (target != null) text += " inReach=" + type.GetMethod("InReach", Any)!.Invoke(service, new object[] { fighter, target });
                return text;
            }
            catch (Exception ex) { return "melee error=" + (ex.InnerException?.Message ?? ex.Message); }
        }

        // ---------------------------------------------------------------- freeflow

        static float watchEnd, nextWatch;

        [MenuItem(Menu + "Log Freeflow State", priority = 128)]
        static void LogFreeflow() => Debug.Log("[Strand Dev] Freeflow: " + FreeflowLine());

        /// <summary>Logs the fighters, enemies and fights every 0.25 s for 10 s (a timeline of a fight).</summary>
        [MenuItem(Menu + "Watch Freeflow 10 s", priority = 129)]
        static void WatchFreeflow()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            watchEnd = Time.realtimeSinceStartup + 10f;
            nextWatch = 0f;
            EditorApplication.update -= Watch;
            EditorApplication.update += Watch;
        }

        static void Watch()
        {
            float now = Time.realtimeSinceStartup;
            if (!EditorApplication.isPlaying || now > watchEnd) { EditorApplication.update -= Watch; return; }
            if (now < nextWatch) return;
            nextWatch = now + 0.25f;
            Debug.Log(FormattableString.Invariant($"[Strand Dev] FF t={Time.time:0.00} ") + FreeflowLine());
        }

        static object? Prop(object? o, string name) => o?.GetType().GetProperty(name, Any)?.GetValue(o);

        static string NameOf(object? o) => o is GameObject g ? g.name : Prop(o, "Object") is GameObject h ? h.name : "-";

        static IEnumerable<Component> ActiveOf(string typeName)
        {
            var type = WindowCapture.FindType(typeName);
            if (type?.GetProperty("Active", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is IEnumerable list)
                foreach (var c in list)
                    if (c is Component comp && comp != null) yield return comp;
        }

        static string FreeflowLine()
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                foreach (var f in ActiveOf("Strand.Modules.Freeflow.StrandFreeflowFighter"))
                {
                    var st = Prop(f, "State");
                    var p = f.transform.position;
                    sb.Append(FormattableString.Invariant($"{f.name} ({p.x:0.0},{p.z:0.0}) hp={Health(f.gameObject):0}"));
                    if (st != null)
                        sb.Append($" {Prop(st, "Phase")} combo={Prop(st, "Combo")} target={NameOf(Prop(st, "Target"))} takedown={Prop(st, "TakedownReady")} fight={Prop(Prop(st, "Fight"), "Phase") ?? "-"}");
                    var fight = Prop(st, "Fight");
                    if (fight != null) sb.Append(FormattableString.Invariant($" enemyScale={Convert.ToDouble(Prop(fight, "EnemyScale")):0.00}"));
                }
                foreach (var e in ActiveOf("Strand.Modules.Freeflow.StrandFreeflowEnemy"))
                {
                    var st = Prop(e, "State");
                    var p = e.transform.position;
                    sb.Append(FormattableString.Invariant($" | {e.name} ({p.x:0.0},{p.z:0.0}) hp={Health(e.gameObject):0}"));
                    if (st == null) { sb.Append(" (not in a fight)"); continue; }
                    sb.Append($" {Prop(st, "Phase")}");
                    if (Prop(st, "Attack") is object attack) sb.Append(" attack=" + Prop(attack, "State"));
                    if (Prop(st, "IsTelegraphing") is bool warn && warn) sb.Append(" WARNING");
                    if (Prop(st, "IsDazed") is bool dazed && dazed) sb.Append(" dazed");
                }
                return sb.Length > 0 ? sb.ToString() : "no fighters or enemies";
            }
            catch (Exception ex) { return "freeflow error=" + (ex.InnerException?.Message ?? ex.Message); }
        }

        [MenuItem(Menu + "Log Melee State", priority = 127)]
        static void LogMelee()
        {
            var player = Find("Player");
            if (player == null) { Debug.LogWarning("[Strand Dev] No Player"); return; }
            var sb = new System.Text.StringBuilder("[Strand Dev] Melee:");
            var f = player.transform.forward;
            sb.Append(FormattableString.Invariant($" player fwd=({f.x:0.00}, {f.z:0.00}) {MeleeState(player, null)}"));
            foreach (var name in Enemies)
            {
                var enemy = Find(name);
                if (enemy == null || !enemy.activeInHierarchy) continue;
                var to = enemy.transform.position - player.transform.position;
                sb.Append(FormattableString.Invariant($" | {name}: dist={to.magnitude:0.00} hp={Health(enemy):0} {MeleeState(enemy, null)} playerReaches={MeleeState(player, enemy)}"));
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>The "health" attribute of a StrandStats component, or 1 without one.</summary>
        static float Health(GameObject go)
        {
            var type = WindowCapture.FindType("Strand.Modules.Stats.StrandStats");
            var stats = type == null ? null : go.GetComponent(type);
            if (stats == null) return 1;
            try { return (float)type!.GetMethod("Current")!.Invoke(stats, new object[] { "health" })!; }
            catch (Exception) { return 1; }
        }

        static void StartAutopilot(float seconds)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            autopilotEnd = Time.unscaledTime + seconds;
            nextTurn = 0;
            Hold("<Keyboard>/space", seconds);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { ReleaseAll(); return; }
            var simulated = Simulated;
            if (simulated == null) return;
            float now = Time.unscaledTime;
            if (now < autopilotEnd && now >= nextTurn)
            {
                // Weave left and right under the enemies.
                goingRight = !goingRight;
                simulated.Remove(goingRight ? "<Keyboard>/leftArrow" : "<Keyboard>/rightArrow");
                string dir = goingRight ? "<Keyboard>/rightArrow" : "<Keyboard>/leftArrow";
                simulated.Add(dir);
                Holds[dir] = now + 0.7f;
                nextTurn = now + 0.9f;
            }
            if (now < fightEnd) FightTick(simulated, now);
            else if (fightEnd > 0)
            {
                foreach (var key in Wasd) simulated.Remove(key);
                fightEnd = 0;
                Debug.Log("[Strand Dev] Fight over");
            }
            foreach (var pair in Holds.ToList())
                if (now >= pair.Value)
                {
                    simulated.Remove(pair.Key);
                    Holds.Remove(pair.Key);
                }
            if (Holds.Count == 0 && now >= autopilotEnd && now >= fightEnd) EditorApplication.update -= Tick;
        }

        static void ReleaseAll()
        {
            Simulated?.Clear();
            Holds.Clear();
            autopilotEnd = 0;
            fightEnd = 0;
            EditorApplication.update -= Tick;
        }

        /// <summary>Without the Input module: fires every loaded "On press" Trigger whose binding includes this control.</summary>
        static void FireOnPress(string control)
        {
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
                if (!text.Split('|').Any(part => string.Equals(part.Trim(), control, StringComparison.OrdinalIgnoreCase))) continue;
                slot.GetType().GetMethod("Fire")?.Invoke(slot, new[] { empty });
                fired++;
            }
            Debug.Log($"[Strand Dev] Pressed {control}: fired {fired} Trigger(s)");
        }

        // ---------------------------------------------------------------- UI buttons

        [MenuItem(Menu + "Click/Answer 1", priority = 1)] static void ClickAnswer1() => Click("Answer 1");
        [MenuItem(Menu + "Click/Answer 2", priority = 2)] static void ClickAnswer2() => Click("Answer 2");
        [MenuItem(Menu + "Click/Answer 3", priority = 3)] static void ClickAnswer3() => Click("Answer 3");
        [MenuItem(Menu + "Click/Answer 4", priority = 4)] static void ClickAnswer4() => Click("Answer 4");
        [MenuItem(Menu + "Click/Play Again", priority = 5)] static void ClickPlayAgain() => Click("Play Again");

        /// <summary>Clicks a UI Button by object name, as if the player clicked it (Play mode only).</summary>
        static void Click(string name)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Strand Dev] Enter Play mode first."); return; }
            var go = Find(name);
            var buttonType = WindowCapture.FindType("UnityEngine.UI.Button");
            var button = go != null && buttonType != null ? go.GetComponent(buttonType) : null;
            if (button == null) { Debug.LogWarning("[Strand Dev] No Button named " + name); return; }
            var onClick = buttonType!.GetProperty("onClick")?.GetValue(button);
            onClick?.GetType().GetMethod("Invoke", Type.EmptyTypes)?.Invoke(onClick, null);
            Debug.Log("[Strand Dev] Clicked " + name);
        }
    }
}
