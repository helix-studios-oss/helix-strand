#nullable enable
using System.IO;
using Strand.Catalog;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strand.Unity.Editing
{
    /// <summary>Strand menu items: demo scene, tutorial, catalog export and "GameObject > Strand > Strand Event".</summary>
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

        [MenuItem("Tools/Strand/Open Tutorial (Español)", false, 20)]
        static void OpenTutorialEs() => OpenDoc("tutorial.es.md");

        [MenuItem("Tools/Strand/Open Tutorial (English)", false, 21)]
        static void OpenTutorialEn() => OpenDoc("tutorial.md");

        static void OpenDoc(string file)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StrandMenus).Assembly);
            string path = info != null ? Path.Combine(info.resolvedPath, "Documentation~", file) : "";
            if (File.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
            else Debug.LogWarning("[Strand] Tutorial not found at " + path);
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

            AddEvent(game, StrandDemoDocuments.Welcome);
            AddEvent(key, StrandDemoDocuments.Spin);
            AddEvent(key, StrandDemoDocuments.PickUp, lamp);
            AddEvent(door, StrandDemoDocuments.OpenDoor, lamp);

            EditorSceneManager.SaveScene(scene, DemoScene);
            Selection.activeGameObject = door;
            EditorGUIUtility.PingObject(door);
            Debug.Log("[Strand] Demo scene created at " + DemoScene + ". Press Play, then K to pick up the key and Space to open the door. Select Door, Key or Game to see their Events.");
        }

        static void AddEvent(GameObject go, string document, params Object[] references)
        {
            var ev = go.AddComponent<StrandEvent>();
            var so = new SerializedObject(ev);
            so.FindProperty("document").stringValue = document;
            var refs = so.FindProperty("references");
            refs.arraySize = references.Length;
            for (int i = 0; i < references.Length; i++) refs.GetArrayElementAtIndex(i).objectReferenceValue = references[i];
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
                Object.DestroyImmediate(probe);
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }

    /// <summary>The Event documents of the demo scene. Also used by the tests to check they stay valid.</summary>
    public static class StrandDemoDocuments
    {
        static string J(string singleQuoted) => singleQuoted.Replace('\'', '"');

        public static readonly string Welcome = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-welcome',
  'name': 'Welcome',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    { 'type': 'core.variables.set@1', 'params': { 'name': 'hasKey', 'value': false } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Welcome to Strand! Press K to pick up the key, then Space to open the door.', 'seconds': 6 } },
    { 'type': 'core.debug.log@1', 'params': { 'text': 'Strand demo started' } }
  ]
}
");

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
          { 'type': 'unity.transform.rotate-by@1', 'params': { 'angles': [0, 360, 0], 'duration': 2, 'ease': 'linear', 'space': 'world' } }
        ]
      }
    }
  ]
}
");

        public static readonly string PickUp = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-pick-up',
  'name': 'Pick up the key',
  'triggers': [ { 'type': 'unity.input.on-key-down@1', 'params': { 'key': 'k' } } ],
  'instructions': [
    { 'type': 'core.variables.set@1', 'params': { 'name': 'hasKey', 'value': true } },
    { 'type': 'unity.renderer.set-color@1', 'params': { 'target': { 'object': '#0' }, 'color': '#3BD16F' } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'You picked up the key! Now press Space.', 'seconds': 3 } },
    { 'type': 'core.debug.log@1', 'params': { 'text': 'Key picked up' } },
    { 'type': 'unity.gameobject.set-active@1', 'params': { 'active': false } }
  ]
}
");

        public static readonly string OpenDoor = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-open-door',
  'name': 'Open the door',
  'reentry': { 'policy': 'ignore' },
  'triggers': [ { 'type': 'unity.input.on-key-down@1', 'params': { 'key': 'space' } } ],
  'instructions': [
    {
      'type': 'core.control.if@1',
      'params': {
        'conditions': [
          { 'type': 'core.logic.is-true@1', 'params': { 'value': { 'signal': 'core.variables.get@1', 'params': { 'name': 'hasKey' } } } }
        ],
        'then': [
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'The door opens!', 'seconds': 2 } },
          { 'type': 'unity.transform.move-by@1', 'params': { 'offset': [0, 2.6, 0], 'duration': 1.2 } },
          { 'type': 'core.control.wait-seconds@1', 'params': { 'seconds': 2 } },
          { 'type': 'unity.transform.move-by@1', 'params': { 'offset': [0, -2.6, 0], 'duration': 1.2 } }
        ]
      }
    },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Locked. Press K to pick up the key first.', 'seconds': 2.5 } },
          { 'type': 'unity.renderer.set-color@1', 'params': { 'target': { 'object': '#0' }, 'color': '#FF3B30' } },
          { 'type': 'unity.transform.move-by@1', 'params': { 'offset': [0.12, 0, 0], 'duration': 0.05, 'ease': 'linear' } },
          { 'type': 'unity.transform.move-by@1', 'params': { 'offset': [-0.24, 0, 0], 'duration': 0.1, 'ease': 'linear' } },
          { 'type': 'unity.transform.move-by@1', 'params': { 'offset': [0.12, 0, 0], 'duration': 0.05, 'ease': 'linear' } }
        ]
      }
    }
  ]
}
");
    }
}
