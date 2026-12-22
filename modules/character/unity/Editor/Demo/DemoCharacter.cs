#nullable enable
using System.Collections.Generic;
using System.Linq;
using Strand.Modules.Input;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Modules.Character.Demo
{
    /// <summary>
    /// The Character module on its own: a character on a round studio platform (a plinth on a plain background, lit by a
    /// key, a fill and a rim light) who walks, jumps, crouches and tries every action of an Action Set (dodge, roll,
    /// slide, wave, prone, walk toggle, an idle gesture). Events: Editor/Demo/Data/character.json.
    /// The character is a capsule, unless the project has a character prefab with the asset label
    /// <c>StrandDemoCharacter</c>: a Strand Character with its own model, settings and Animator (with the states
    /// Dodge, Roll, Slide, Wave and Stretch). Then it is that prefab. No model ships with the package, nor sounds: footsteps play only if that prefab brings them. L looks at a ball, H knocks it into its ragdoll.
    /// </summary>
    [InitializeOnLoad]
    public static class DemoCharacter
    {
        const string Id = "character";
        const string Folder = DemoLayout.Root + "/Modules/Character";
        const string Scene = DemoLayout.Root + "/Modules/Character.unity";
        const string Data = "Packages/com.helixstudios.strand.character/Editor/Demo/Data/character.json";
        const string PrefabLabel = "StrandDemoCharacter";
        const float Radius = 1.6f;
        /// <summary>The studio's plain background, for the camera's clear colour.</summary>
        public static readonly Color Background = new Color(0.2f, 0.22f, 0.25f);
        // Every control has a gamepad button too, by position: South is A on Xbox, Cross on PlayStation, B on Switch.
        const string Crouch = "<Keyboard>/c|<Keyboard>/leftCtrl|<Gamepad>/buttonEast";
        const string Roll = "<Keyboard>/v|<Gamepad>/buttonNorth";
        const string Wave = "<Keyboard>/g|<Gamepad>/buttonWest";
        const string Stroll = "<Keyboard>/capsLock|<Gamepad>/dpad/up";
        // The same bindings as the L and H Events in Data/character.json.
        const string Look = "<Keyboard>/l|<Gamepad>/dpad/left";
        const string Hit = "<Keyboard>/h|<Gamepad>/dpad/right";
        const string Drag = "<Mouse>/leftButton";
        const string Orbit = "<Mouse>/rightButton|<Gamepad>/rightStick";

        static DemoCharacter() => StrandDemos.Register(Info());

        /// <summary>
        /// What other modules' demo code adds to this scene (the Shooter's: guns to try), called with the builder and the
        /// player before the help panel is made; each returns its rows for the panel.
        /// </summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly List<System.Func<DemoBuilder, GameObject, IEnumerable<HelpRow>>> Extras = new List<System.Func<DemoBuilder, GameObject, IEnumerable<HelpRow>>>();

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
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps · **C** crouches (while running: slide) · **Alt** dodges · **V** rolls · **Z** prone · **G** waves · **Caps Lock** strolls · **L** looks at the ball (drag it with the mouse) · **H** super hit (ragdoll) · **right mouse** turns the camera. Gamepads too (Xbox, PlayStation, Switch): the panel on the left shows the buttons of the device in use.",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta · **C** agacha (corriendo: se desliza) · **Alt** esquiva · **V** rueda · **Z** cuerpo a tierra · **G** saluda · **Bloq Mayús** camina lento · **L** mira la pelota (se arrastra con el mouse) · **H** súper golpe (ragdoll) · **botón derecho** gira la cámara. También con joystick (Xbox, PlayStation, Switch): el panel de la izquierda muestra los botones del dispositivo en uso.",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "character.event.on-action-start@1", "character.event.on-action-moment@1",
                "character.state.action@1", "character.state.is-prone@1", "character.state.is-crouching@1",
                "character.action.look-at@1", "character.action.push@1", "character.action.ragdoll@1",
                "character.action.recover@1", "character.action.teleport@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            Studio(b, Folder);

            // ---- the character
            var prefab = Prefab();
            var player = Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Actions.sets.Add(ActionSet());
            // C crouches with the Crouch action (press to crouch, press again to stand), not by holding it.
            if (character.Player is PlayerDirectional directional) directional.crouch = "";
            // It walks and runs on the spot, in the middle of the platform.
            if (character.Driver is DriverCharacterController driver) driver.inPlace = true;
            Keep(character);

            LookBall(b);
            // Where it stands again after the super hit, facing the camera.
            new GameObject("Center");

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
                follow.Distance = 7;
                follow.Pitch = 14;
                follow.Yaw = 200;
                // It looks at the middle of the body.
                var settings = new SerializedObject(follow);
                settings.FindProperty("lookHeight").floatValue = 1f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(14, 200, 0);
                mainCamera.transform.SetPositionAndRotation(Vector3.up + rotation * Vector3.back * 7, rotation);
            }

            // The bindings come from the character and its actions, so the panel shows what really works.
            var walking = character.Player as PlayerDirectional;
            string InputOf<T>() where T : CharacterActionType => character.Actions.sets.SelectMany(s => s.actions).OfType<T>().First().input;
            string prone = character.Actions.sets.SelectMany(s => s.actions).OfType<ActionStance>().First(a => a.stance == Stance.Prone).input;
            Help("Character", new[]
            {
                HelpRow.Of(walking?.move ?? "wasd", "walk"),
                HelpRow.Of(walking?.run ?? "", "run (hold)"),
                HelpRow.Of(walking?.jump ?? "", "jump"),
                HelpRow.Of(walking?.jump ?? "", "in the air: double jump"),
                HelpRow.Of(Crouch, "crouch / stand up"),
                HelpRow.Of(Crouch, "running: slide"),
                HelpRow.Of(InputOf<ActionDodge>(), "dodge"),
                HelpRow.Of(InputOf<ActionRoll>(), "roll"),
                HelpRow.Of(prone, "lie down / get up"),
                HelpRow.Of(Wave, "wave"),
                HelpRow.Of(InputOf<ActionWalkToggle>(), "stroll"),
                HelpRow.Words("Idle 6 s", "stretches"),
                HelpRow.Of(Look, "look at the ball on / off"),
                HelpRow.Of(Drag, "drag the ball"),
                HelpRow.Of(Hit, "super hit (ragdoll)"),
                HelpRow.Of(Orbit, "turn the camera")
            }.Concat(Extras.SelectMany(extra => extra(b, player))).ToArray());

            // A model crouches with its own animations: the capsule squash is only for capsules.
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder, name => prefab == null || name != "Player Body");

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Character demo created at " + Scene + ". Press Play and try every action.");
        }

        /// <summary>
        /// The studio of the module demos: a key, a fill and a rim light, trilight ambient, a plain background and the
        /// round stepped platform (its mesh saved in <paramref name="folder"/>), <paramref name="radius"/> meters across from
        /// its middle. Returns the platform.
        /// </summary>
        public static GameObject Studio(DemoBuilder b, string folder, float radius = Radius)
        {
            var stage = Stage();

            // ---- the round stepped platform
            var platform = new GameObject("Platform");
            platform.transform.SetParent(stage, false);
            var mesh = PlatformMesh(folder, radius);
            platform.AddComponent<MeshFilter>().sharedMesh = mesh;
            platform.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                b.Material("Platform Top", new Color(0.56f, 0.58f, 0.62f)),
                b.Material("Platform Stone", new Color(0.5f, 0.52f, 0.56f)),
                b.Material("Platform Base", new Color(0.16f, 0.18f, 0.22f)),
            };
            platform.AddComponent<MeshCollider>().sharedMesh = mesh;
            return platform;
        }

        /// <summary>The studio's lights (key, fill, rim) under a "Stage" object, trilight ambient and no sky. Returns the Stage.</summary>
        public static Transform Stage()
        {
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
            return stage;
        }

        /// <summary>The project's character prefab (a Strand Character with the asset label StrandDemoCharacter), or null.</summary>
        public static GameObject? Prefab() =>
            AssetDatabase.FindAssets("l:" + PrefabLabel + " t:GameObject").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null && g.TryGetComponent<StrandCharacter>(out _));

        /// <summary>The ball the character looks at, dragged with the mouse: "Look Target".</summary>
        public static GameObject LookBall(DemoBuilder b)
        {
            var ball = b.Primitive(PrimitiveType.Sphere, "Look Target", new Vector3(0.9f, 1.5f, 1.4f), Vector3.one * 0.22f,
                b.Material("Look Target", new Color(0.3f, 0.85f, 0.95f), 0.6f));
            // shortcut: the drag helper is a script in the project (Assets/Strand Third Person/Scripts), not the package; without it the ball stays put.
            var drag = TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == "StrandDemoDrag");
            if (drag != null) ball.AddComponent(drag);
            // Between the camera and the character it would push the camera in.
            ball.layer = 2; // Ignore Raycast
            return ball;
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
        static Mesh PlatformMesh(string folder, float radius)
        {
            string path = folder + "/Platform.asset";
            AssetDatabase.DeleteAsset(path);
            const int N = 96;
            float R0 = radius, R1 = R0 + 0.035f, R2 = R0 + 0.09f;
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
            set.description = "Dodge, roll, slide, crouch, wave, prone, walk toggle and an idle stretch.";
            // The states a model's controller plays; a capsule has no Animator and skips them.
            T Add<T>(T action, string state) where T : CharacterActionType
            {
                action.animation.state = state;
                set.actions.Add(action);
                return action;
            }
            Add(new ActionDodge(), "Dodge");
            Add(new ActionRoll { input = Roll }, "Roll");
            // C while running slides and then stays crouched; C again stands up.
            Add(new ActionSlide { minSpeed = 3.5f, input = Crouch, onCrouchWhileRunning = false }, "Slide");   // a 4 m/s run slides too
            set.actions.Add(new ActionStance { id = "crouch", stance = Stance.Crouched, input = Crouch });
            var wave = Add(new ActionGesture { input = Wave, duration = 2.5f }, "Wave");
            wave.moments.Add(new ActionMoment(0.5, "hello"));
            set.actions.Add(new ActionStance());
            set.actions.Add(new ActionWalkToggle { input = Stroll });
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
        public static GameObject Character(DemoBuilder b, string name, Vector3 at, Color color, GameObject? prefab)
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

        /// <summary>The controls, always on screen at the left (rich text lines). Needs uGUI.</summary>
        public static void Help(params string[] lines)
        {
#if STRAND_UGUI
            var panel = HelpPanel(new Vector2(250, 400));
            var label = new GameObject("Controls", typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            label.SetParent(panel, false);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(18, 14);
            label.offsetMax = new Vector2(-14, -14);
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 16;
            text.lineSpacing = 1.15f;
            text.color = new Color(0.92f, 0.93f, 0.95f);
            text.alignment = TextAnchor.UpperLeft;
            text.raycastTarget = false;
            text.text = string.Join("\n", lines);
#endif
        }

        /// <summary>A line of the controls panel: a binding (its picture follows the device in use) or fixed words, and what it does.</summary>
        public readonly struct HelpRow
        {
            public readonly string Binding, Fixed, Text;
            HelpRow(string binding, string words, string text) { Binding = binding; Fixed = words; Text = text; }
            public static HelpRow Of(string binding, string text) => new HelpRow(binding, "", text);
            public static HelpRow Words(string words, string text) => new HelpRow("", words, text);
        }

        /// <summary>
        /// The controls, always on screen at the left: one row per control with the button's picture for the device in
        /// use (an Input Prompt of the Input module), so it shows Space on the keyboard and A, Cross or B on a gamepad.
        /// </summary>
        public static void Help(string title, params HelpRow[] rows)
        {
#if STRAND_UGUI
            const float Row = 28, Top = 50, Key = 62, Box = Key - 8;
            var panel = HelpPanel(new Vector2(270, Top + rows.Length * Row + 14));
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text Label(string name, Transform parent, Vector2 at, Vector2 size, string text, int fontSize, bool bold, TextAnchor align = TextAnchor.MiddleLeft)
            {
                var rect = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = at;
                rect.sizeDelta = size;
                var t = rect.GetComponent<Text>();
                t.font = font;
                t.fontSize = fontSize;
                t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                t.color = new Color(0.92f, 0.93f, 0.95f);
                t.alignment = align;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = text;
                return t;
            }
            Label("Title", panel, new Vector2(18, -12), new Vector2(230, 30), title, 20, true);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = new GameObject("Row " + (i + 1) + " " + rows[i].Text, typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(panel, false);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(0, 1);
                row.anchoredPosition = new Vector2(18, -Top - i * Row);
                row.sizeDelta = new Vector2(240, Row);
                Label("Text", row, new Vector2(Key, 0), new Vector2(240 - Key, Row), rows[i].Text, 15, false);
                if (rows[i].Binding.Length == 0)
                {
                    Label("Key", row, Vector2.zero, new Vector2(Box, Row), rows[i].Fixed, 14, true, TextAnchor.MiddleCenter);
                    continue;
                }
                // The picture, centred in the key column; without one (WASD) the bold name of the key instead.
                var glyph = new GameObject("Prompt", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                glyph.SetParent(row, false);
                // Centre pivot: Preserve Aspect places the picture around it.
                glyph.anchorMin = glyph.anchorMax = new Vector2(0, 1);
                glyph.pivot = new Vector2(0.5f, 0.5f);
                glyph.anchoredPosition = new Vector2(Box / 2, -Row / 2);
                glyph.sizeDelta = new Vector2(Box, Row - 4);
                var image = glyph.GetComponent<Image>();
                image.raycastTarget = false;
                var prompt = glyph.gameObject.AddComponent<StrandInputPrompt>();
                prompt.binding = rows[i].Binding;
                prompt.image = image;
                prompt.label = Label("Key", glyph, Vector2.zero, new Vector2(Box, Row - 4), "", 14, true, TextAnchor.MiddleCenter);
                prompt.Refresh();
            }
#endif
        }

#if STRAND_UGUI
        static RectTransform HelpPanel(Vector2 size)
        {
            var canvas = new GameObject("Help", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(canvas.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 0.5f);
            panel.anchoredPosition = new Vector2(24, 0);
            panel.sizeDelta = size;
            var image = panel.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = new Color(0.08f, 0.09f, 0.11f, 0.6f);
            image.raycastTarget = false;
            return panel;
        }
#endif

        /// <summary>Script changes to a prefab instance are lost on save unless recorded as overrides.</summary>
        public static void Keep(StrandCharacter character)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(character)) PrefabUtility.RecordPrefabInstancePropertyModifications(character);
        }
    }
}
