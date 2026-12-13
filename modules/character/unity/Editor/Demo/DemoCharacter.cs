#nullable enable
using System.Collections.Generic;
using System.Linq;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Character.Demo
{
    /// <summary>
    /// The Character module on its own: a character on a round studio platform (a plinth on a plain background, lit by a
    /// key, a fill and a rim light) who walks, jumps, crouches and tries every action of an Action Set (dodge, roll,
    /// slide, wave, prone, walk toggle, an idle gesture). Events: Editor/Demo/Data/character.json.
    /// The character is a capsule, unless the project has a character prefab with the asset label
    /// <c>StrandDemoCharacter</c>: a Strand Character with its own model, settings and Animator (with the states
    /// Dodge, Roll, Slide, Wave and Stretch). Then it is that prefab. No model ships with the package. The demo is silent.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCharacter
    {
        const string Id = "character";
        const string Folder = DemoLayout.Root + "/Modules/Character";
        const string Scene = DemoLayout.Root + "/Modules/Character.unity";
        const string Data = "Packages/com.helixstudios.strand.character/Editor/Demo/Data/character.json";
        const string PrefabLabel = "StrandDemoCharacter";
        const float Radius = 4f;
        static readonly Color Background = new Color(0.2f, 0.22f, 0.25f);

        static DemoCharacter() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Character", false, 20)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "person-standing",
                TitleEn = "Module: Character",
                TitleEs = "Módulo: Character",
                SummaryEn = "The Character module alone, on a round platform: walk, run, jump, crouch and every action of an Action Set (dodge, roll, slide, wave, prone, walk toggle, an idle gesture).",
                SummaryEs = "El módulo Character solo, sobre una plataforma redonda: caminar, correr, saltar, agacharse y cada acción de un Action Set (esquivar, rodar, deslizarse, saludar, cuerpo a tierra, caminar lento, un gesto en reposo).",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps · **C** crouches (while running: slide) · **Alt** dodges · **V** rolls · **Z** prone · **G** waves · **Caps Lock** strolls · **right mouse** turns the camera · **R** restarts",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta · **C** agacha (corriendo: se desliza) · **Alt** esquiva · **V** rueda · **Z** cuerpo a tierra · **G** saluda · **Bloq Mayús** camina lento · **botón derecho** gira la cámara · **R** reinicia",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "character.event.on-action-start@1", "character.event.on-action-moment@1",
                "character.state.action@1", "character.state.is-prone@1", "character.state.is-crouching@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();

            // ---- a studio: a key, a fill and a rim light, trilight ambient, a plain background
            var key = GameObject.Find("Directional Light");
            if (key != null) Object.DestroyImmediate(key);
            var stage = new GameObject("Stage").transform;
            Light(stage, "Key", new Vector3(45f, 150f, 0f), 1.6f, new Color(1f, 0.96f, 0.9f), true);
            Light(stage, "Fill", new Vector3(20f, 235f, 0f), 0.45f, new Color(0.8f, 0.87f, 1f), false);
            Light(stage, "Rim", new Vector3(30f, 0f, 0f), 0.9f, Color.white, false);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.37f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.18f);

            // ---- the round stepped platform, with an invisible wall around its top
            var platform = new GameObject("Platform");
            platform.transform.SetParent(stage, false);
            var mesh = PlatformMesh();
            platform.AddComponent<MeshFilter>().sharedMesh = mesh;
            platform.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                b.Material("Platform Top", new Color(0.56f, 0.58f, 0.62f)),
                b.Material("Platform Stone", new Color(0.5f, 0.52f, 0.56f)),
                b.Material("Platform Base", new Color(0.16f, 0.18f, 0.22f)),
            };
            platform.AddComponent<MeshCollider>().sharedMesh = mesh;
            var edge = new GameObject("Edge").transform;
            edge.SetParent(platform.transform, false);
            const int Walls = 32;
            for (int i = 0; i < Walls; i++)
            {
                float a = i * 360f / Walls;
                var wall = new GameObject("Wall " + (i + 1));
                wall.transform.SetParent(edge, false);
                wall.transform.localRotation = Quaternion.Euler(0, a, 0);
                wall.transform.localPosition = wall.transform.localRotation * new Vector3(0, 1.5f, Radius + 0.1f);
                wall.AddComponent<BoxCollider>().size = new Vector3(2f * Mathf.PI * (Radius + 0.1f) / Walls + 0.1f, 3f, 0.2f);
            }

            // ---- the character
            var prefab = AssetDatabase.FindAssets("l:" + PrefabLabel + " t:GameObject").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null && g.TryGetComponent<StrandCharacter>(out _));
            var player = Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Actions.sets.Add(ActionSet());
            Keep(character);

            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = Background;
                mainCamera.fieldOfView = 35;
                mainCamera.nearClipPlane = 0.05f;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                // In front of the character, a little to its side, like a studio shot.
                follow.Distance = 9;
                follow.Pitch = 16;
                follow.Yaw = 200;
                // The edge's invisible wall must not pull the camera in.
                var settings = new SerializedObject(follow);
                settings.FindProperty("avoidWalls").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(16, 200, 0);
                mainCamera.transform.SetPositionAndRotation(Vector3.up * 1.4f + rotation * Vector3.back * 9, rotation);
            }

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            // A model crouches with its own animations: the capsule squash is only for capsules.
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder, name => prefab == null || name != "Player Body");

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Character demo created at " + Scene + ". Press Play and try every action.");
        }

        static void Light(Transform parent, string name, Vector3 euler, float intensity, Color colour, bool shadows)
        {
            var go = new GameObject(name + " Light");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>
        /// A round stepped platform like a studio plinth: its top flush with the ground (y 0), two steps down. Three
        /// submeshes: the top, the stone steps, the dark base. Saved next to the scene.
        /// </summary>
        static Mesh PlatformMesh()
        {
            string path = Folder + "/Platform.asset";
            AssetDatabase.DeleteAsset(path);
            const int N = 96;
            const float R0 = Radius, R1 = R0 + 0.035f, R2 = R0 + 0.09f;
            const float Y1 = -0.07f, Y2 = Y1 - 0.045f, Y3 = Y2 - 0.2f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var top = new List<int>();
            var stone = new List<int>();
            var dark = new List<int>();

            vertices.Add(Vector3.zero);
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                var p = new Vector3(Mathf.Cos(a) * R0, 0f, Mathf.Sin(a) * R0);
                vertices.Add(p);
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(p.x / (2f * R0) + 0.5f, p.z / (2f * R0) + 0.5f));
            }
            for (int i = 0; i < N; i++) top.AddRange(new[] { 0, 2 + i, 1 + i });

            void Side(float radius, float high, float low, List<int> into)
            {
                int start = vertices.Count;
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices.Add(outward * radius + Vector3.up * high);
                    vertices.Add(outward * radius + Vector3.up * low);
                    normals.Add(outward);
                    normals.Add(outward);
                    uvs.Add(new Vector2(i / (float)N * 8f, high));
                    uvs.Add(new Vector2(i / (float)N * 8f, low));
                }
                for (int i = 0; i < N; i++)
                {
                    int t0 = start + i * 2, b0 = t0 + 1, t1 = t0 + 2, b1 = t0 + 3;
                    into.AddRange(new[] { t0, t1, b0, t1, b1, b0 });
                }
            }

            void Ring(float inner, float outer, float height, List<int> into)
            {
                int start = vertices.Count;
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices.Add(d * inner + Vector3.up * height);
                    vertices.Add(d * outer + Vector3.up * height);
                    normals.Add(Vector3.up);
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(i / (float)N * 8f, 0f));
                    uvs.Add(new Vector2(i / (float)N * 8f, 1f));
                }
                for (int i = 0; i < N; i++)
                {
                    int i0 = start + i * 2, o0 = i0 + 1, i1 = i0 + 2, o1 = i0 + 3;
                    into.AddRange(new[] { i0, i1, o0, i1, o1, o0 });
                }
            }

            Side(R0, 0f, Y1, stone);
            Ring(R0, R1, Y1, stone);
            Side(R1, Y1, Y2, stone);
            Ring(R1, R2, Y2, dark);
            Side(R2, Y2, Y3, dark);

            var mesh = new Mesh { name = "Platform" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(stone, 1);
            mesh.SetTriangles(dark, 2);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>The character's Action Set, saved as an asset to open in the Inspector.</summary>
        static StrandActionSet ActionSet()
        {
            string path = Folder + "/Character Actions.asset";
            AssetDatabase.DeleteAsset(path);
            var set = ScriptableObject.CreateInstance<StrandActionSet>();
            set.description = "Dodge, roll, slide, wave, prone, walk toggle and an idle stretch.";
            // The states a model's controller plays; a capsule has no Animator and skips them.
            T Add<T>(T action, string state) where T : CharacterActionType
            {
                action.animation.state = state;
                set.actions.Add(action);
                return action;
            }
            Add(new ActionDodge(), "Dodge");
            Add(new ActionRoll { input = "<Keyboard>/v|<Gamepad>/buttonNorth" }, "Roll");
            Add(new ActionSlide { minSpeed = 3.5f }, "Slide");   // a 4 m/s run slides too
            var wave = Add(new ActionGesture { input = "<Keyboard>/g", duration = 2.5f }, "Wave");
            wave.moments.Add(new ActionMoment(0.5, "hello"));
            set.actions.Add(new ActionStance());
            set.actions.Add(new ActionWalkToggle());
            Add(new ActionGesture { id = "stretch", duration = 3f, interruptible = true }, "Stretch");
            set.idle.enabled = true;
            set.idle.after = 6;
            set.idle.gestures.Add("stretch");
            AssetDatabase.CreateAsset(set, path);
            return set;
        }

        /// <summary>
        /// The project's character prefab, or a capsule whose Body pivots at the feet, so Events can squash it when it
        /// crouches or lies prone.
        /// </summary>
        static GameObject Character(DemoBuilder b, string name, Vector3 at, Color color, GameObject? prefab)
        {
            if (prefab != null)
            {
                var made = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                made.name = name;
                made.transform.position = at;
                made.GetComponent<StrandCharacter>().Actions.sets.Clear();
                return made;
            }
            var go = new GameObject(name);
            go.transform.position = at;
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.stepOffset = 0.3f;
            go.AddComponent<StrandCharacter>().Use<AnimationNone>();
            var body = new GameObject(name + " Body").transform;
            body.SetParent(go.transform, false);
            b.Primitive(PrimitiveType.Capsule, name + " Capsule", new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), b.Material(name, color), body, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Visor", new Vector3(0, 1.4f, 0.3f), new Vector3(0.5f, 0.16f, 0.16f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), body, keepCollider: false);
            return go;
        }

        /// <summary>Script changes to a prefab instance are lost on save unless recorded as overrides.</summary>
        static void Keep(StrandCharacter character)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(character)) PrefabUtility.RecordPrefabInstancePropertyModifications(character);
        }
    }
}
