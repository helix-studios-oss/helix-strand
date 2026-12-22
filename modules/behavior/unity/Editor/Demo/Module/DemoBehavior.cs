#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Behavior.Demo
{
    /// <summary>
    /// Behavior with Character, on the studio platform: four agents, each deciding in its own way. The Guard is a
    /// state machine (patrol, chase, search with a sub-behavior on a child object, caught), the Courier a behavior
    /// tree (greet, fetch and deliver with a blinking lamp, wander or rest), the Villager scores its options
    /// (flee, eat, sleep, wander) from its hunger and energy, and the Builder plans how to keep its fire lit (axe,
    /// wood or sticks, light). No sounds. Events: Editor/Demo/Data/behavior.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoBehavior
    {
        const string Id = "behavior";
        const string Folder = DemoLayout.Root + "/Modules/Behavior";
        const string Scene = DemoLayout.Root + "/Modules/Behavior.unity";
        const string Data = "Packages/com.helixstudios.strand.behavior/Editor/Demo/Data/behavior.json";
        const float Radius = 12f;

        static DemoBehavior() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Behavior", false, 34)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "bot",
                TitleEn = "Module: Behavior",
                TitleEs = "Módulo: Behavior",
                SummaryEn = "Four agents, four ways to decide. The red Guard is a state machine: it patrols, chases you when it sees you, searches where it lost you (a sub-behavior) and sends you back to the start. The blue Courier runs a behavior tree: it greets you while you are near, delivers a parcel with a blinking lamp, or wanders. The green Villager scores its options from its hunger and energy: eat, sleep, wander, or flee from you. The yellow Builder plans how to keep its fire lit; stand by the tree and it picks sticks instead. Select an agent while playing to see its state, plan, running node and blackboard. No sounds.",
                SummaryEs = "Cuatro agentes, cuatro formas de decidir. El Guardia rojo es una máquina de estados: patrulla, te persigue si te ve, busca donde te perdió (un sub-comportamiento) y te manda al inicio. El Mensajero azul corre un árbol de comportamiento: te saluda mientras estás cerca, entrega un paquete con una luz que parpadea, o pasea. El Aldeano verde puntúa sus opciones según su hambre y su energía: comer, dormir, pasear o huir de vos. El Constructor amarillo planea cómo mantener el fuego prendido; parate al lado del árbol y junta ramas en vez de hachar. Seleccioná un agente mientras jugás para ver su estado, su plan, el nodo que corre y su pizarra. Sin sonido.",
                ControlsEn = "**WASD** moves · **Shift** runs · select an agent in Play to see what it thinks",
                ControlsEs = "**WASD** mueve · **Shift** corre · seleccioná un agente en Play para ver lo que piensa",
                ScenePath = Scene,
                Select = "Builder",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                BehaviorIds.Plan, BehaviorIds.Action, BehaviorIds.Goal, BehaviorIds.Parallel, BehaviorIds.OnlyWhile,
                BehaviorIds.Cooldown, BehaviorIds.RepeatUntil, BehaviorIds.RandomTry, BehaviorIds.RunBehavior, BehaviorIds.OnRun,
                BehaviorIds.Best, BehaviorIds.OnEnter, BehaviorIds.WhileIn,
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
            Edge(world, Radius - 0.5f);

            var wood = b.Material("Behavior Wood", new Color(0.55f, 0.38f, 0.22f));
            var dark = b.Material("Behavior Dark Wood", new Color(0.32f, 0.22f, 0.14f));
            var leaves = b.Material("Behavior Leaves", new Color(0.24f, 0.5f, 0.24f));
            var stone = b.Material("Behavior Stone", new Color(0.42f, 0.42f, 0.45f));
            var metal = b.Material("Behavior Metal", new Color(0.25f, 0.26f, 0.28f));
            var cloth = b.Material("Behavior Cloth", new Color(0.7f, 0.3f, 0.3f));

            var prefab = DemoCharacter.Prefab();
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -2.5f), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            if (character.Motion is MotionController motion) motion.jump.airJumps.Constant = 0;
            Settle(player);
            Marker("Start", new Vector3(0, 0, -2.5f), world);

            // ---- north-west: the Guard, a state machine, with crates to hide behind
            var route = new GameObject("Guard Route");
            route.transform.SetParent(world, false);
            route.AddComponent<StrandRoute>();
            foreach (var (name, at) in new[] { ("Stop 1", new Vector3(-9.5f, 0, 2.5f)), ("Stop 2", new Vector3(-8, 0, 7.5f)), ("Stop 3", new Vector3(-4.5f, 0, 7.5f)), ("Stop 4", new Vector3(-5, 0, 3)) })
                Marker(name, at, route.transform);
            b.Primitive(PrimitiveType.Cube, "Crate Stack", new Vector3(-6.8f, 0.6f, 5), new Vector3(1.4f, 1.2f, 1.4f), wood, world);
            b.Primitive(PrimitiveType.Cube, "Crate Small", new Vector3(-6.8f, 1.55f, 5), new Vector3(0.7f, 0.7f, 0.7f), dark, world);
            var guard = Agent(b, prefab, "Guard", new Vector3(-9.5f, 0, 2.5f), 0, new Color(0.85f, 0.25f, 0.22f), "patrol");
            var guardAgent = guard.GetComponent<StrandAgent>();
            guardAgent.SightRange = 6;
            guardAgent.FieldOfView = 90;
            guardAgent.ThinkEvery = 0.2f;
            var look = new GameObject("Look Around");   // a sub-behavior on a child object: it acts for the Guard
            look.transform.SetParent(guard.transform, false);

            // ---- north-east: the Courier, a behavior tree, between a crate and a shelf
            b.Primitive(PrimitiveType.Cube, "Crate", new Vector3(8.5f, 0.45f, 6), new Vector3(0.9f, 0.9f, 0.9f), wood, world);
            var shelf = new GameObject("Shelf").transform;
            shelf.SetParent(world, false);
            shelf.localPosition = new Vector3(4.2f, 0, 8.4f);
            b.Primitive(PrimitiveType.Cube, "Shelf Back", new Vector3(0, 1, 0.25f), new Vector3(2.2f, 2, 0.12f), dark, shelf);
            for (int i = 0; i < 3; i++) b.Primitive(PrimitiveType.Cube, "Shelf Board " + (i + 1), new Vector3(0, 0.4f + i * 0.6f, 0), new Vector3(2.2f, 0.06f, 0.5f), wood, shelf);
            var courier = Agent(b, prefab, "Courier", new Vector3(6.5f, 0, 5), 200, new Color(0.25f, 0.45f, 0.95f), "");
            var parcel = b.Primitive(PrimitiveType.Cube, "Parcel", new Vector3(0, 2.1f, 0), new Vector3(0.5f, 0.35f, 0.4f), wood, courier.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Sphere, "Parcel Lamp", new Vector3(0, 0.75f, 0), new Vector3(0.45f, 0.6f, 0.55f), b.Material("Behavior Lamp", new Color(1f, 0.75f, 0.2f), 3f), parcel.transform, keepCollider: false);

            // ---- south-west: the Villager, who scores its options, with its stew pot and bed
            var pot = new GameObject("Stew Pot").transform;
            pot.SetParent(world, false);
            pot.localPosition = new Vector3(-8, 0, -4.5f);
            b.Primitive(PrimitiveType.Cylinder, "Pot", new Vector3(0, 0.35f, 0), new Vector3(0.8f, 0.35f, 0.8f), metal, pot);
            b.Primitive(PrimitiveType.Cylinder, "Stew", new Vector3(0, 0.66f, 0), new Vector3(0.7f, 0.02f, 0.7f), b.Material("Behavior Stew", new Color(0.75f, 0.45f, 0.2f), 0.6f), pot, keepCollider: false);
            var bed = new GameObject("Bed").transform;
            bed.SetParent(world, false);
            bed.localPosition = new Vector3(-4.6f, 0, -7.4f);
            b.Primitive(PrimitiveType.Cube, "Bed Frame", new Vector3(0, 0.2f, -0.6f), new Vector3(1.1f, 0.4f, 2f), dark, bed);
            b.Primitive(PrimitiveType.Cube, "Blanket", new Vector3(0, 0.43f, -0.8f), new Vector3(1.05f, 0.08f, 1.5f), cloth, bed, keepCollider: false);
            var villager = Agent(b, prefab, "Villager", new Vector3(-5.5f, 0, -4.5f), 90, new Color(0.3f, 0.75f, 0.35f), "");
            DemoBuilder.Locals(villager, DemoBuilder.Number("hunger", 30), DemoBuilder.Number("energy", 70));

            // ---- south-east: the Builder, who plans: axe, wood (or sticks), fire
            var rack = new GameObject("Axe Rack").transform;
            rack.SetParent(world, false);
            rack.localPosition = new Vector3(9.4f, 0, -2.2f);
            b.Primitive(PrimitiveType.Cube, "Rack", new Vector3(0, 0.6f, 0.3f), new Vector3(1.2f, 1.2f, 0.15f), dark, rack);
            Axe(b, "Rack Axe", rack, new Vector3(0, 0.75f, 0.15f), wood, metal);
            var tree = new GameObject("Tree").transform;
            tree.SetParent(world, false);
            tree.localPosition = new Vector3(8.2f, 0, -6.6f);
            b.Primitive(PrimitiveType.Cylinder, "Trunk", new Vector3(0, 1.3f, 0), new Vector3(0.5f, 1.3f, 0.5f), wood, tree);
            b.Primitive(PrimitiveType.Sphere, "Crown", new Vector3(0, 3.2f, 0), new Vector3(2.6f, 2.4f, 2.6f), leaves, tree, keepCollider: false);
            var bush = b.Primitive(PrimitiveType.Sphere, "Bush", new Vector3(3, 0.55f, -8.6f), new Vector3(1.8f, 1.1f, 1.8f), leaves, world);
            bush.GetComponent<Collider>().isTrigger = true;
            var camp = new GameObject("Campfire").transform;
            camp.SetParent(world, false);
            camp.localPosition = new Vector3(5.2f, 0, -4);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                b.Primitive(PrimitiveType.Cube, "Stone " + (i + 1), new Vector3(Mathf.Cos(a) * 0.55f, 0.1f, Mathf.Sin(a) * 0.55f), new Vector3(0.25f, 0.2f, 0.25f), stone, camp);
            }
            var fire = new GameObject("Fire").transform;
            fire.SetParent(camp, false);
            b.Primitive(PrimitiveType.Sphere, "Flames", new Vector3(0, 0.35f, 0), new Vector3(0.5f, 0.7f, 0.5f), b.Material("Behavior Flames", new Color(1f, 0.45f, 0.1f), 4f), fire, keepCollider: false);
            var light = new GameObject("Fire Light").AddComponent<Light>();
            light.transform.SetParent(fire, false);
            light.transform.localPosition = new Vector3(0, 0.9f, 0);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.3f);
            light.intensity = 3f;
            light.range = 6f;
            var builder = Agent(b, prefab, "Builder", new Vector3(6.8f, 0, -5.6f), 300, new Color(0.95f, 0.8f, 0.2f), "");
            DemoBuilder.Locals(builder, DemoBuilder.Bool("has-axe"), DemoBuilder.Bool("has-wood"), DemoBuilder.Bool("fire-lit"));
            Axe(b, "Held Axe", builder.transform, new Vector3(0.38f, 0.95f, 0.2f), wood, metal);
            b.Primitive(PrimitiveType.Cylinder, "Log", new Vector3(0, 1.05f, 0.42f), new Vector3(0.22f, 0.4f, 0.22f), wood, builder.transform, keepCollider: false).transform.localRotation = Quaternion.Euler(0, 0, 90);

            // ---- the camera: high above, it follows the player and never turns
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 40;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 25;
                follow.Pitch = 62;
                follow.Yaw = 0;
                var settings = new SerializedObject(follow);
                settings.FindProperty("lookHeight").floatValue = 1;
                settings.FindProperty("orbitInput").stringValue = "";
                settings.FindProperty("mouseOrbitButton").stringValue = "";
                settings.FindProperty("avoidWalls").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(62, 0, 0);
                mainCamera.transform.SetPositionAndRotation(player.transform.position + Vector3.up + rotation * Vector3.back * 25, rotation);
            }

            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Behavior",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(walking?.run ?? "", "run"),
                DemoCharacter.HelpRow.Words("Red", "Guard: states"),
                DemoCharacter.HelpRow.Words("Blue", "Courier: a tree"),
                DemoCharacter.HelpRow.Words("Green", "Villager: best score"),
                DemoCharacter.HelpRow.Words("Yellow", "Builder: plans a goal"),
                DemoCharacter.HelpRow.Words("Tree", "stand by it: no chopping"),
                DemoCharacter.HelpRow.Words("Select", "an agent: see its mind"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = builder;
            Debug.Log("[Strand] The Behavior demo created at " + Scene + ". Press Play and watch the four agents decide.");
        }

        /// <summary>An agent: the demo character tinted, not player controlled, with its state shown above it.</summary>
        static GameObject Agent(DemoBuilder b, GameObject? prefab, string name, Vector3 at, float facing, Color color, string state)
        {
            var go = DemoCharacter.Character(b, name, at, color, prefab);
            go.tag = "Untagged";   // the demo character prefab is tagged Player
            go.transform.rotation = Quaternion.Euler(0, facing, 0);
            go.GetComponent<StrandCharacter>().PlayerControlled = false;
            if (prefab != null) Tint(b, go, name, color);
            var agent = go.AddComponent<StrandAgent>();
            agent.StartState = state;
            agent.ShowState = true;
            Settle(go);
            return go;
        }

        static void Axe(DemoBuilder b, string name, Transform parent, Vector3 at, Material handle, Material head)
        {
            var axe = new GameObject(name).transform;
            axe.SetParent(parent, false);
            axe.localPosition = at;
            b.Primitive(PrimitiveType.Cube, name + " Handle", Vector3.zero, new Vector3(0.06f, 0.7f, 0.06f), handle, axe, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Head", new Vector3(0, 0.28f, 0.08f), new Vector3(0.05f, 0.18f, 0.2f), head, axe, keepCollider: false);
        }

        /// <summary>A low invisible fence round the platform's edge, so agents that flee or wander stay on it.</summary>
        static void Edge(Transform parent, float radius)
        {
            var edge = new GameObject("Edge").transform;
            edge.SetParent(parent, false);
            const int pieces = 40;
            float width = 2 * Mathf.PI * radius / pieces + 0.1f;
            for (int i = 0; i < pieces; i++)
            {
                float a = i * 2 * Mathf.PI / pieces;
                var piece = new GameObject("Edge " + (i + 1));
                piece.transform.SetParent(edge, false);
                piece.transform.localPosition = new Vector3(Mathf.Sin(a) * radius, 0.6f, Mathf.Cos(a) * radius);
                piece.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                piece.AddComponent<BoxCollider>().size = new Vector3(width, 1.2f, 0.3f);
            }
        }

        static void Marker(string name, Vector3 at, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
        }

        /// <summary>The model's materials copied and tinted.</summary>
        static void Tint(DemoBuilder b, GameObject character, string name, Color color)
        {
            foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    string path = $"{b.Sub("Agents")}/{name} {materials[i].name}.mat";
                    var tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (tinted == null)
                    {
                        tinted = new Material(materials[i]);
                        AssetDatabase.CreateAsset(tinted, path);
                    }
                    // Flat colors: the model's texture is orange, which turns blue into olive.
                    tinted.color = color;
                    if (tinted.HasProperty("_BaseMap")) tinted.SetTexture("_BaseMap", null);
                    tinted.mainTexture = null;
                    EditorUtility.SetDirty(tinted);
                    materials[i] = tinted;
                }
                renderer.sharedMaterials = materials;
                if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        /// <summary>Silent (module scenes have no sounds) and its scripted changes kept as prefab overrides.</summary>
        static void Settle(GameObject go)
        {
            var character = go.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }
    }
}
