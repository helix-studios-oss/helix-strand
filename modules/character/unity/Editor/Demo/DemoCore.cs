#nullable enable
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.EventSystems;
using UnityEngine.UI;
#endif

namespace Strand.Modules.Character.Demo
{
    /// <summary>
    /// The Core toolbox on the studio platform: objects and lists as values (coins picked into a list, the nearest
    /// one found every moment), physics (an area query, Keep where, For each and an explosion on a crate pile), a
    /// pool of reused balls, a hat prop on the head bone, lock-on targets, UI controls bound to variables (game speed,
    /// hat) and the in-game console. No sounds. Events: Editor/Demo/Data/core.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCore
    {
        const string Id = "core";
        const string Folder = DemoLayout.Root + "/Modules/Core";
        const string Scene = DemoLayout.Root + "/Modules/Core.unity";
        const string Data = "Packages/com.helixstudios.strand.character/Editor/Demo/Data/core.json";
        const float Radius = 12f;

        static DemoCore() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Core", false, 19)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "boxes",
                TitleEn = "Module: Core toolbox",
                TitleEs = "Módulo: caja de herramientas",
                SummaryEn = "The everyday tools of Strand in one place. Walk near a coin and press F: the nearest one goes into a list, and the line at the top counts them and says how far the next is. B finds the crates around you, colors each one and blows them away. G throws balls that are reused instead of made again. H (or the Hat toggle) puts a hat on the character's head. Tab locks on to the nearest dummy, which turns to face you. The Game speed slider and the Hat toggle are tied to variables both ways. Press ` for the console and type spawn 5. Select Game while playing to see its lists and objects. No sounds.",
                SummaryEs = "Las herramientas de todos los días de Strand en un solo lugar. Acercate a una moneda y apretá F: la más cercana entra a una lista, y la línea de arriba las cuenta y dice a qué distancia está la próxima. B encuentra las cajas que tenés alrededor, pinta cada una y las vuela. G tira pelotas que se reusan en vez de crearse de nuevo. H (o el toggle Hat) le pone un sombrero en la cabeza al personaje. Tab fija al muñeco más cercano, que gira para mirarte. El slider Game speed y el toggle Hat están atados a variables en los dos sentidos. Apretá ` para la consola y escribí spawn 5. Seleccioná Game mientras jugás para ver sus listas y objetos. Sin sonido.",
                ControlsEn = "**WASD** moves | **F** coin | **B** blast | **G** ball | **H** hat | **Tab** lock on | **`** console",
                ControlsEs = "**WASD** mueve | **F** moneda | **B** explosión | **G** pelota | **H** sombrero | **Tab** fijar | **`** consola",
                ScenePath = Scene,
                Select = "Game",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "unity.find.nearest@1", "core.list.add@1", "core.list.keep-where@1", "core.control.for-each@1", "unity.physics.overlap@1",
                "unity.physics.explode@1", "unity.gameobject.spawn@1", "unity.lifecycle.on-enable@1", "character.prop.attach@1",
                "character.target.set@1", "character.event.on-target-change@1", "core.text.number@1", "core.color.hsv@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, Radius);
            var world = new GameObject("Grounds").transform;

            var gold = b.Material("Core Gold", new Color(1f, 0.78f, 0.2f), 1.2f);
            var wood = b.Material("Core Wood", new Color(0.62f, 0.44f, 0.26f));
            var straw = b.Material("Core Straw", new Color(0.85f, 0.75f, 0.45f));
            var cloth = b.Material("Core Hat", new Color(0.55f, 0.12f, 0.16f));
            var ring = b.Material("Core Ring", new Color(1f, 0.3f, 0.25f), 2f);

            var data = DemoData.LoadAt(Data);
            var prefab = DemoCharacter.Prefab();
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -1), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            if (character.Motion is MotionController motion) motion.jump.airJumps.Constant = 0;
            character.Footsteps.enabled = false;

            // ---- the ball (a prefab used through the pool) and the hat (a prop)
            var ball = b.Primitive(PrimitiveType.Sphere, "Ball", Vector3.zero, Vector3.one * 0.35f, b.Material("Core Ball", Color.white));
            ball.AddComponent<Rigidbody>().mass = 0.3f;
            DemoData.Attach(data, name => name == "Ball" ? ball : GameObject.Find(name), Folder, o => o == "Ball");
            b.Prefab(ball);
            var hat = new GameObject("Hat");
            b.Primitive(PrimitiveType.Cylinder, "Brim", Vector3.zero, new Vector3(0.42f, 0.012f, 0.42f), cloth, hat.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cylinder, "Crown", new Vector3(0, 0.1f, 0), new Vector3(0.24f, 0.1f, 0.24f), cloth, hat.transform, keepCollider: false);
            b.Prefab(hat);

            // ---- west: coins to pick up
            var coins = new GameObject("Coins").transform;
            coins.SetParent(world, false);
            var coinAt = new[] { new Vector3(-3, 0, 2), new Vector3(-5.5f, 0, -0.5f), new Vector3(-7, 0, 3), new Vector3(-4.5f, 0, 6),
                                 new Vector3(-6.5f, 0, -3.5f), new Vector3(-2.5f, 0, -4.5f), new Vector3(-4.5f, 0, -7), new Vector3(-1.5f, 0, 5.5f) };
            for (int i = 0; i < coinAt.Length; i++)
            {
                var coin = b.Primitive(PrimitiveType.Cylinder, "Coin " + (i + 1), coinAt[i] + Vector3.up * 0.6f, new Vector3(0.55f, 0.04f, 0.55f), gold, coins, keepCollider: false);
                coin.transform.rotation = Quaternion.Euler(-35, 0, 0); // faces the camera
            }

            // ---- north-east: a pile of crates
            var crates = new GameObject("Crates").transform;
            crates.SetParent(world, false);
            int n = 0;
            for (int level = 0; level < 3; level++)
                for (int x = 0; x < 3 - level; x++)
                    for (int z = 0; z < 2; z++)
                    {
                        var at = new Vector3(4.2f + x * 0.82f + level * 0.41f, 0.4f + level * 0.8f, 5f + z * 0.82f);
                        var crate = b.Primitive(PrimitiveType.Cube, "Crate " + ++n, at, Vector3.one * 0.78f, (n % 2 == 0) ? wood : straw, crates);
                        crate.AddComponent<Rigidbody>().mass = 1f;
                    }

            // ---- east: training dummies to lock on to
            var dummies = new GameObject("Dummies").transform;
            dummies.SetParent(world, false);
            var dummyAt = new[] { new Vector3(7.5f, 0, -1.5f), new Vector3(5.5f, 0, -6), new Vector3(9.5f, 0, -5) };
            for (int i = 0; i < dummyAt.Length; i++)
            {
                var dummy = new GameObject("Dummy " + (i + 1)).transform;
                dummy.SetParent(dummies, false);
                dummy.localPosition = dummyAt[i];
                dummy.localRotation = Quaternion.Euler(0, 200 + i * 40, 0);
                b.Primitive(PrimitiveType.Cylinder, "Post", new Vector3(0, 0.5f, 0), new Vector3(0.12f, 0.5f, 0.12f), wood, dummy);
                b.Primitive(PrimitiveType.Capsule, "Body", new Vector3(0, 1.35f, 0), new Vector3(0.6f, 0.45f, 0.45f), straw, dummy);
                b.Primitive(PrimitiveType.Sphere, "Head", new Vector3(0, 2.05f, 0), Vector3.one * 0.42f, straw, dummy, keepCollider: false);
                b.Primitive(PrimitiveType.Cube, "Face", new Vector3(0, 2.07f, 0.2f), new Vector3(0.22f, 0.08f, 0.05f), cloth, dummy, keepCollider: false);
            }
            b.Primitive(PrimitiveType.Cylinder, "Target Ring", new Vector3(0, -20, 0), new Vector3(1.5f, 0.01f, 1.5f), ring, world, keepCollider: false);

            // ---- the Game object: its variables (lists and objects) and the in-game console
            var game = new GameObject("Game");
            DemoBuilder.Locals(game,
                new StrandVariable { name = "collected", type = StrandVariableType.List },
                new StrandVariable { name = "nearest", type = StrandVariableType.Object },
                new StrandVariable { name = "pick", type = StrandVariableType.Object },
                new StrandVariable { name = "hit", type = StrandVariableType.List },
                new StrandVariable { name = "ball", type = StrandVariableType.Object },
                DemoBuilder.Bool("hat"),
                DemoBuilder.Number("game speed", 1));
            game.AddComponent<StrandConsole>();

            Hud(game);

            // ---- the camera: high above, it follows the player and never turns
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 40;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 19;
                follow.Pitch = 55;
                follow.Yaw = 0;
                var settings = new SerializedObject(follow);
                settings.FindProperty("lookHeight").floatValue = 1;
                settings.FindProperty("orbitInput").stringValue = "";
                settings.FindProperty("mouseOrbitButton").stringValue = "";
                settings.FindProperty("avoidWalls").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(55, 0, 0);
                mainCamera.transform.SetPositionAndRotation(player.transform.position + Vector3.up + rotation * Vector3.back * 19, rotation);
            }

            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Core toolbox",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(walking?.run ?? "", "run"),
                DemoCharacter.HelpRow.Of("<Keyboard>/f|<Gamepad>/buttonWest", "pick up a coin"),
                DemoCharacter.HelpRow.Of("<Keyboard>/b|<Gamepad>/buttonNorth", "blast the crates"),
                DemoCharacter.HelpRow.Of("<Keyboard>/g|<Gamepad>/rightTrigger", "throw a ball"),
                DemoCharacter.HelpRow.Of("<Keyboard>/h|<Gamepad>/dpad/up", "hat on / off"),
                DemoCharacter.HelpRow.Of("<Keyboard>/tab|<Gamepad>/rightShoulder", "lock on a dummy"),
                DemoCharacter.HelpRow.Words("`", "console: spawn 5"),
                DemoCharacter.HelpRow.Words("Select", "Game: its lists"));

            DemoData.Attach(data, name => GameObject.Find(name), Folder, o => o != "Ball");
            DemoCharacter.Keep(character);
            if (PrefabUtility.IsPartOfPrefabInstance(player)) PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = game;
            Debug.Log("[Strand] The Core toolbox demo created at " + Scene + ". Press Play and try F, B, G, H and Tab.");
        }

        /// <summary>The status line at the top, the target line, and the options panel bound to the Game's variables.</summary>
        static void Hud(GameObject game)
        {
#if STRAND_UGUI
            var canvas = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Text Line(string name, float y, int size, string text)
            {
                var rect = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
                rect.SetParent(canvas.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1);
                rect.anchoredPosition = new Vector2(120, y);
                rect.sizeDelta = new Vector2(820, 30);
                var t = rect.GetComponent<Text>();
                t.font = font;
                t.fontSize = size;
                t.color = new Color(0.95f, 0.95f, 0.97f);
                t.alignment = TextAnchor.MiddleCenter;
                t.raycastTarget = false;
                t.text = text;
                var shadow = rect.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0, 0, 0, 0.6f);
                return t;
            }
            Line("Status", -22, 20, "Coins: 0 of 8");
            Line("Target Label", -50, 17, "Target: none");

            var resources = new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
            };
            var panel = new GameObject("Options", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(canvas.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1, 0);
            panel.anchoredPosition = new Vector2(-24, 24);
            panel.sizeDelta = new Vector2(250, 96);
            var back = panel.GetComponent<Image>();
            back.sprite = resources.standard;
            back.type = Image.Type.Sliced;
            back.color = new Color(0.08f, 0.09f, 0.11f, 0.6f);

            var label = new GameObject("Speed Label", typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
            label.SetParent(panel, false);
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(0, 1);
            label.anchoredPosition = new Vector2(16, -10);
            label.sizeDelta = new Vector2(220, 22);
            var labelText = label.GetComponent<Text>();
            labelText.font = font;
            labelText.fontSize = 15;
            labelText.color = new Color(0.92f, 0.93f, 0.95f);
            labelText.text = "Game speed";

            var slider = DefaultControls.CreateSlider(resources);
            slider.name = "Game Speed";
            var sliderRect = (RectTransform)slider.transform;
            sliderRect.SetParent(panel, false);
            sliderRect.anchorMin = sliderRect.anchorMax = sliderRect.pivot = new Vector2(0, 1);
            sliderRect.anchoredPosition = new Vector2(16, -38);
            sliderRect.sizeDelta = new Vector2(218, 20);
            var s = slider.GetComponent<Slider>();
            s.minValue = 0.2f;
            s.maxValue = 1f;
            s.value = 1f;
            Bind(slider, game, "game speed");

            var toggle = DefaultControls.CreateToggle(resources);
            toggle.name = "Hat Toggle";
            var toggleRect = (RectTransform)toggle.transform;
            toggleRect.SetParent(panel, false);
            toggleRect.anchorMin = toggleRect.anchorMax = toggleRect.pivot = new Vector2(0, 1);
            toggleRect.anchoredPosition = new Vector2(16, -64);
            toggleRect.sizeDelta = new Vector2(218, 22);
            toggle.GetComponent<Toggle>().isOn = false;
            var toggleText = toggle.GetComponentInChildren<Text>();
            toggleText.text = "Hat";
            toggleText.font = font;
            toggleText.fontSize = 15;
            toggleText.color = new Color(0.92f, 0.93f, 0.95f);
            Bind(toggle, game, "hat");

            var events = new GameObject("EventSystem", typeof(EventSystem));
            var module = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (module != null) events.AddComponent(module);
            else events.AddComponent<StandaloneInputModule>();
#endif
        }

        static void Bind(GameObject control, GameObject owner, string variable)
        {
            var bound = new SerializedObject(control.AddComponent<StrandBoundControl>());
            bound.FindProperty("scope").enumValueIndex = (int)StrandBoundControl.Scope.Local;
            bound.FindProperty("variable").stringValue = variable;
            bound.FindProperty("owner").objectReferenceValue = owner;
            bound.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
