#nullable enable
using System;
using System.IO;
using Strand.Catalog;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strand.Unity.Editing
{
    /// <summary>Strand menu items: demo scene, modules, guides, catalog export and "GameObject > Strand".</summary>
    public static class StrandMenus
    {
        const string DemoFolder = "Assets/Strand Demo";
        const string DemoScene = DemoFolder + "/Strand Basic Demo.unity";

        [MenuItem("GameObject/Strand/Strand Event", false, 10)]
        static void CreateEventObject(MenuCommand command)
        {
            var go = new GameObject("Strand Event");
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            go.AddComponent<StrandEvent>();
            Undo.RegisterCreatedObjectUndo(go, "Create Strand Event");
            Selection.activeObject = go;
        }

        [MenuItem("Tools/Strand/Guide: When to Use What (Español)", false, 20)]
        static void OpenGuideEs() => OpenDoc("guide.es.md");

        [MenuItem("Tools/Strand/Guide: When to Use What (English)", false, 21)]
        static void OpenGuideEn() => OpenDoc("guide.md");

        [MenuItem("Tools/Strand/Quick Start (Español)", false, 22)]
        static void OpenTutorialEs() => OpenDoc("tutorial.es.md");

        [MenuItem("Tools/Strand/Quick Start (English)", false, 23)]
        static void OpenTutorialEn() => OpenDoc("tutorial.md");

        [MenuItem("Tools/Strand/Help/Module Registry (Español)", false, 40)]
        static void OpenRegistryDocEs() => OpenDoc("registry.es.md");

        [MenuItem("Tools/Strand/Help/Module Registry (English)", false, 41)]
        static void OpenRegistryDoc() => OpenDoc("registry.md");

        [MenuItem("Tools/Strand/Help/Writing Modules", false, 42)]
        static void OpenAuthoringDoc() => OpenDoc("module-authoring.md");

        internal static void OpenDoc(string file)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StrandMenus).Assembly);
            string path = info != null ? Path.Combine(info.resolvedPath, "Documentation~", file) : "";
            if (File.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
            else Debug.LogWarning("[Strand] Document not found at " + path);
        }

        [MenuItem("Tools/Strand/Create Global Variables", false, 30)]
        static void CreateGlobals()
        {
            EnsureFolder("Assets/Resources");
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Resources/Global Variables.asset");
            var asset = ScriptableObject.CreateInstance<StrandGlobalVariables>();
            AssetDatabase.CreateAsset(asset, path);
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        [MenuItem("Tools/Strand/Export Node Catalog (JSON)…", false, 40)]
        static void ExportCatalog()
        {
            string path = EditorUtility.SaveFilePanel("Export the Strand node catalog", "", "strand-catalog.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, CatalogJson.Export(StrandCatalog.Current).ToString());
            Debug.Log("[Strand] Catalog exported to " + path);
        }

        [MenuItem("Tools/Strand/Create Basic Demo Scene", false, 1)]
        public static void CreateDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EnsureFolder(DemoFolder);
            EnsureFolder(DemoFolder + "/Materials");
            EnsureFolder(DemoFolder + "/Audio");
            EnsureFolder(DemoFolder + "/Resources");

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0, 4.5f, -9f);
                camera.transform.rotation = Quaternion.Euler(18, 0, 0);
            }

            var ground = Primitive(PrimitiveType.Plane, "Ground", Vector3.zero, new Vector3(2, 1, 2), Material("Ground", new Color(0.55f, 0.57f, 0.6f)));
            var wallMaterial = Material("Wall", new Color(0.78f, 0.76f, 0.72f));
            Primitive(PrimitiveType.Cube, "Wall Left", new Vector3(-3.1f, 1.25f, 3), new Vector3(4, 2.5f, 0.3f), wallMaterial);
            Primitive(PrimitiveType.Cube, "Wall Right", new Vector3(3.1f, 1.25f, 3), new Vector3(4, 2.5f, 0.3f), wallMaterial);
            var door = Primitive(PrimitiveType.Cube, "Door", new Vector3(0, 1.25f, 3), new Vector3(2.2f, 2.5f, 0.25f), Material("Door", new Color(0.55f, 0.33f, 0.2f)));
            var lamp = Primitive(PrimitiveType.Sphere, "Lamp", new Vector3(0, 2.95f, 2.75f), Vector3.one * 0.4f, Material("Lamp", new Color(0.9f, 0.2f, 0.2f)));
            var key = Primitive(PrimitiveType.Cube, "Key", new Vector3(-3, 0.8f, 0), new Vector3(0.25f, 0.25f, 0.9f), Material("Key", new Color(1f, 0.8f, 0.15f)));
            var game = new GameObject("Game");
            ground.transform.SetAsFirstSibling();

            var globals = AssetDatabase.LoadAssetAtPath<StrandGlobalVariables>(DemoFolder + "/Resources/Strand Demo Globals.asset");
            if (globals == null)
            {
                globals = ScriptableObject.CreateInstance<StrandGlobalVariables>();
                globals.Variables.Add(new StrandVariable { name = "hasKey", type = StrandVariableType.Bool });
                AssetDatabase.CreateAsset(globals, DemoFolder + "/Resources/Strand Demo Globals.asset");
            }

            var pickup = DemoAudio.Create(DemoFolder + "/Audio/Pickup.wav", DemoAudio.Pickup());
            var open = DemoAudio.Create(DemoFolder + "/Audio/Door.wav", DemoAudio.Door());
            var locked = DemoAudio.Create(DemoFolder + "/Audio/Locked.wav", DemoAudio.Locked());
            var chime = DemoAudio.Create(DemoFolder + "/Audio/Saved.wav", DemoAudio.Chime());

            AddEvent(game, StrandDemoDocuments.Welcome);
            AddEvent(game, StrandDemoDocuments.Save, chime);
            AddEvent(game, StrandDemoDocuments.Load, chime);
            AddEvent(key, StrandDemoDocuments.Spin);
            AddEvent(key, StrandDemoDocuments.Float);
            AddEvent(key, StrandDemoDocuments.PickUp, pickup);
            AddEvent(lamp, StrandDemoDocuments.LampColor);
            AddEvent(door, StrandDemoDocuments.OpenDoor, open, locked, lamp);
            AddSaveState(key, "demo-key", active: true);

            EditorSceneManager.SaveScene(scene, DemoScene);
            Selection.activeGameObject = door;
            EditorGUIUtility.PingObject(door);
            Debug.Log("[Strand] Demo scene created at " + DemoScene + ". Press Play: K picks up the key, Space opens the door, F5 saves, F9 loads. Select Door, Key, Lamp or Game to see their Events.");
        }

        static void AddEvent(GameObject go, string document, params UnityEngine.Object?[] references)
        {
            var ev = go.AddComponent<StrandEvent>();
            var so = new SerializedObject(ev);
            so.FindProperty("document").stringValue = document;
            var refs = so.FindProperty("references");
            refs.arraySize = references.Length;
            for (int i = 0; i < references.Length; i++) refs.GetArrayElementAtIndex(i).objectReferenceValue = references[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddSaveState(GameObject go, string id, bool active)
        {
            // Save State lives in the Save module; add it by type name so this menu works without it.
            var type = Type.GetType("Strand.Modules.Save.StrandSaveState, HelixStudios.Strand.Save");
            if (type == null) return;
            var component = go.AddComponent(type);
            var so = new SerializedObject(component);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("activeState").boolValue = active;
            so.FindProperty("transformState").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        static Material Material(string name, Color color)
        {
            string path = $"{DemoFolder}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                // The default material of a primitive matches the active render pipeline (Built-in, URP or HDRP).
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                material = new Material(probe.GetComponent<Renderer>().sharedMaterial);
                UnityEngine.Object.DestroyImmediate(probe);
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }

    /// <summary>Small sounds for the demo, synthesized so the package ships no audio files.</summary>
    internal static class DemoAudio
    {
        const int Rate = 44100;

        public static AudioClip? Create(string path, float[] samples)
        {
            if (!File.Exists(path)) File.WriteAllBytes(path, Wav(samples));
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static float[] Buffer(float seconds) => new float[(int)(Rate * seconds)];

        static void Tone(float[] b, float start, float length, float from, float to, float volume, bool square = false)
        {
            int s0 = (int)(start * Rate), n = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)n;
                phase += 2 * Math.PI * Mathf.Lerp(from, to, t) / Rate;
                float env = Mathf.Min(1f, i / (Rate * 0.004f)) * Mathf.Pow(1f - t, 1.6f);
                float wave = (float)Math.Sin(phase) + 0.25f * (float)Math.Sin(phase * 2);
                if (square) wave = Mathf.Sign(wave) * 0.6f;
                b[s0 + i] += wave * env * volume;
            }
        }

        public static float[] Pickup()
        {
            var b = Buffer(0.32f);
            Tone(b, 0f, 0.12f, 880, 900, 0.35f);
            Tone(b, 0.09f, 0.22f, 1320, 1340, 0.3f);
            return b;
        }

        public static float[] Door()
        {
            var b = Buffer(0.75f);
            var random = new System.Random(7);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                b[i] = (float)(random.NextDouble() * 2 - 1) * 0.08f * (1 - t);
            }
            Tone(b, 0f, 0.7f, 140, 70, 0.35f);
            return b;
        }

        public static float[] Locked()
        {
            var b = Buffer(0.3f);
            Tone(b, 0f, 0.1f, 120, 110, 0.3f, square: true);
            Tone(b, 0.14f, 0.12f, 110, 95, 0.3f, square: true);
            return b;
        }

        public static float[] Chime()
        {
            var b = Buffer(0.5f);
            Tone(b, 0f, 0.45f, 660, 660, 0.25f);
            Tone(b, 0.06f, 0.42f, 990, 990, 0.18f);
            return b;
        }

        static byte[] Wav(float[] samples)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            int bytes = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(bytes);
            foreach (var s in samples) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32000));
            w.Flush();
            return stream.ToArray();
        }
    }

    /// <summary>The Event documents of the demo scene. Also used by the tests to check they stay valid.</summary>
    public static class StrandDemoDocuments
    {
        static string J(string singleQuoted) => singleQuoted.Replace('\'', '"');

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Welcome = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-welcome',
  'name': 'Welcome',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Welcome to Strand!  K: pick up the key   Space: open the door   F5: save   F9: load', 'seconds': 7 } },
    { 'type': 'core.debug.log@1', 'params': { 'text': 'Strand demo started' } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Save = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-save',
  'name': 'Save with F5',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/f5' } } ],
  'instructions': [
    { 'type': 'save.game.save@1' },
    { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' }, 'channel': 'ui' } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Game saved. Press F9 to load it.', 'seconds': 2 } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Load = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-load',
  'name': 'Load with F9',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/f9' } } ],
  'instructions': [
    { 'type': 'save.game.load@1' },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'No save yet. Press F5 first.', 'seconds': 2 } },
          { 'type': 'core.control.stop@1' }
        ]
      }
    },
    { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' }, 'channel': 'ui', 'pitch': 0.8 } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Game loaded.', 'seconds': 2 } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Spin = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-spin',
  'name': 'Spin',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    {
      'type': 'core.control.while@1',
      'note': 'No Conditions means always: spin forever.',
      'params': {
        'body': [
          { 'type': 'tween.transform.rotate-by@1', 'params': { 'angles': [0, 360, 0], 'duration': 2, 'ease': 'linear', 'space': 'world' } }
        ]
      }
    }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Float = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-float',
  'name': 'Float',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    {
      'type': 'core.control.while@1',
      'params': {
        'body': [
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, 0.25, 0], 'duration': 1, 'ease': 'in-out-sine' } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, -0.25, 0], 'duration': 1, 'ease': 'in-out-sine' } }
        ]
      }
    }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string PickUp = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-pick-up',
  'name': 'Pick up the key',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/k' } } ],
  'instructions': [
    { 'type': 'core.variables.set@1', 'params': { 'name': 'hasKey', 'value': true } },
    { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' } } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'You picked up the key! Now press Space.', 'seconds': 3 } },
    { 'type': 'tween.transform.scale-to@1', 'params': { 'scale': [0, 0, 0], 'duration': 0.35, 'ease': 'in-back' } },
    { 'type': 'unity.gameobject.set-active@1', 'params': { 'active': false } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string LampColor = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-lamp',
  'name': 'Lamp shows the key',
  'triggers': [
    { 'type': 'core.lifecycle.on-start@1' },
    { 'type': 'core.variables.on-change@1', 'params': { 'scope': 'global', 'name': 'hasKey' } }
  ],
  'instructions': [
    {
      'type': 'core.control.if@1',
      'params': {
        'conditions': [
          { 'type': 'core.logic.is-true@1', 'params': { 'value': { 'signal': 'core.variables.get@1', 'params': { 'name': 'hasKey' } } } }
        ],
        'then': [
          { 'type': 'tween.renderer.color-to@1', 'params': { 'color': '#3BD16F', 'duration': 0.4 } }
        ]
      }
    },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'tween.renderer.color-to@1', 'params': { 'color': '#E5383B', 'duration': 0.4 } }
        ]
      }
    }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string OpenDoor = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-open-door',
  'name': 'Open the door',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/space' } } ],
  'instructions': [
    {
      'type': 'core.control.if@1',
      'params': {
        'conditions': [
          { 'type': 'core.logic.is-true@1', 'params': { 'value': { 'signal': 'core.variables.get@1', 'params': { 'name': 'hasKey' } } } }
        ],
        'then': [
          { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' } } },
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'The door opens!', 'seconds': 2 } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, 2.6, 0], 'duration': 1.2, 'ease': 'out-cubic' } },
          { 'type': 'core.control.wait-seconds@1', 'params': { 'seconds': 2 } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, -2.6, 0], 'duration': 1, 'ease': 'out-bounce' } }
        ]
      }
    },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#1' } } },
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Locked. Press K to pick up the key first.', 'seconds': 2.5 } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0.12, 0, 0], 'duration': 0.05, 'ease': 'linear' } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [-0.24, 0, 0], 'duration': 0.1, 'ease': 'linear' } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0.12, 0, 0], 'duration': 0.05, 'ease': 'linear' } }
        ]
      }
    }
  ]
}
");
    }
}
