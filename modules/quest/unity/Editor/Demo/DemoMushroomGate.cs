#nullable enable
using System.Collections.Generic;
using Strand.Modules.Dialogue;
using Strand.Modules.Inventory;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Quests.Demo
{
    /// <summary>
    /// Modules demo "The Mushroom Gate": a guard (Dialogue) asks for three mushrooms (Quest), the player
    /// picks them up and finds potions in a chest (Inventory), and the gate opens. Needs the Inventory,
    /// Quest and Dialogue modules. Events: Editor/Demo/Data/mushroom-gate.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoMushroomGate
    {
        const string Id = "mushroom-gate";
        const string Folder = DemoLayout.Root + "/4 Modules";
        const string Scene = DemoLayout.Scenes + "/4 Modules - The Mushroom Gate.unity";
        const string Data = "Packages/com.helixstudios.strand.quest/Editor/Demo/Data/mushroom-gate.json";
        const string QuestId = "mushrooms-for-the-healer";

        static DemoMushroomGate() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules: The Mushroom Gate", false, 5)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "scroll-text",
                TitleEn = "Modules: The Mushroom Gate",
                TitleEs = "Módulos: El portón de los hongos",
                SummaryEn = "A small village with Dialogue, Quest and Inventory: talk to the guard, accept his quest, pick mushrooms, loot a chest, drink a potion and open the gate. Save and load keep it all.",
                SummaryEs = "Un pueblito con Dialogue, Quest e Inventory: hablá con el guardia, aceptá su misión, juntá hongos, saqueá un cofre, tomá una poción y abrí el portón. Guardar y cargar lo mantiene todo.",
                ControlsEn = "**WASD** moves · **E** talks and opens · **Space** or a click goes on · **1-3** pick an answer · **I** backpack · **J** journal · **F5** saves · **F9** loads",
                ControlsEs = "**WASD** mueve · **E** habla y abre · **Espacio** o un click sigue · **1-3** eligen respuesta · **I** mochila · **J** diario · **F5** guarda · **F9** carga",
                ScenePath = Scene,
                Select = "Guard",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "dialogue.line.say@1", "dialogue.choice.menu@1", "dialogue.choice.option@1", "quest.quest.start@1",
                "quest.task.add-progress@1", "quest.quest.on-change@1", "inventory.item.add@1", "inventory.bag.move-all@1",
                "inventory.item.on-used@1", "input.move.with-input@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            var sun = GameObject.Find("Directional Light");
            if (sun != null) sun.transform.rotation = Quaternion.Euler(45, -30, 0);
            var mainCamera = Camera.main;

            // ---- assets: sounds, icons, items, the quest
            b.Sound("Pickup", DemoAudio.Pickup());
            b.Sound("Saved", DemoAudio.Chime());
            b.Sound("Potion", DemoAudio.PowerUp());
            b.Sound("Chest", DemoAudio.Click());
            b.Sound("Gate", DemoAudio.Door());
            b.Sound("Fanfare", DemoAudio.Fanfare());

            string icons = b.Sub("Icons");
            var mushroom = Item(b, "Red Mushroom", "mushroom", "A red mushroom with white spots. The healer makes medicine with these.", DemoIcons.Mushroom(icons), 20, false);
            var potion = Item(b, "Healing Potion", "potion", "Restores health. Click it in the backpack to drink it.", DemoIcons.Potion(icons), 10, true,
                DemoBuilder.Number("heal", 25));
            var coin = Item(b, "Coin", "coin", "The village's money.", DemoIcons.Coin(icons), 999, false);

            string questPath = b.Sub("Resources/Quests") + "/Mushrooms for the Healer.asset";
            var quest = AssetDatabase.LoadAssetAtPath<StrandQuest>(questPath);
            if (quest == null)
            {
                quest = ScriptableObject.CreateInstance<StrandQuest>();
                AssetDatabase.CreateAsset(quest, questPath);
            }
            quest.Configure(QuestId, "Mushrooms for the Healer",
                "The village healer is out of red mushrooms, and Bram won't open the gate to the hills until she has three.",
                TaskOrder.InOrder, true, new[]
                {
                    new StrandQuest.Task { id = "pick", title = "Pick red mushrooms", description = "They grow under the old trees.", required = 3 },
                    new StrandQuest.Task { id = "bring", title = "Bring them to Bram", description = "Bram guards the north gate." },
                });
            EditorUtility.SetDirty(quest);

            // ---- the village
            var grass = b.Material("Grass", new Color(0.42f, 0.62f, 0.33f));
            var path = b.Material("Path", new Color(0.76f, 0.66f, 0.48f));
            var wood = b.Material("Fence", new Color(0.52f, 0.36f, 0.22f));
            var wall = b.Material("House", new Color(0.93f, 0.89f, 0.8f));
            var roof = b.Material("Roof", new Color(0.72f, 0.3f, 0.25f));
            var trunk = b.Material("Trunk", new Color(0.4f, 0.27f, 0.17f));
            var leaves = b.Material("Leaves", new Color(0.25f, 0.5f, 0.27f));
            var stone = b.Material("Stone", new Color(0.62f, 0.62f, 0.66f));

            var world = new GameObject("Village").transform;
            b.Primitive(PrimitiveType.Plane, "Ground", new Vector3(0, 0, 3), new Vector3(4, 1, 4), grass, world);
            b.Primitive(PrimitiveType.Cube, "Path", new Vector3(0, 0.01f, -1), new Vector3(2.4f, 0.02f, 22), path, world, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Path Hills", new Vector3(0, 0.01f, 15), new Vector3(2.4f, 0.02f, 10), path, world, keepCollider: false);

            var fences = new GameObject("Fences").transform;
            fences.SetParent(world, false);
            void Fence(string name, Vector3 at, Vector3 size) => b.Primitive(PrimitiveType.Cube, name, at, size, wood, fences);
            Fence("Fence North West", new Vector3(-8.25f, 0.7f, 10), new Vector3(13.5f, 1.4f, 0.3f));
            Fence("Fence North East", new Vector3(8.25f, 0.7f, 10), new Vector3(13.5f, 1.4f, 0.3f));
            Fence("Fence South", new Vector3(0, 0.7f, -14), new Vector3(30, 1.4f, 0.3f));
            Fence("Fence West", new Vector3(-15, 0.7f, -2), new Vector3(0.3f, 1.4f, 24));
            Fence("Fence East", new Vector3(15, 0.7f, -2), new Vector3(0.3f, 1.4f, 24));
            Fence("Fence Hills West", new Vector3(-6, 0.7f, 15), new Vector3(0.3f, 1.4f, 10));
            Fence("Fence Hills East", new Vector3(6, 0.7f, 15), new Vector3(0.3f, 1.4f, 10));
            Fence("Fence Hills North", new Vector3(0, 0.7f, 20), new Vector3(12, 1.4f, 0.3f));
            b.Primitive(PrimitiveType.Cube, "Gate Post West", new Vector3(-1.65f, 1.4f, 10), new Vector3(0.4f, 2.8f, 0.4f), stone, fences);
            b.Primitive(PrimitiveType.Cube, "Gate Post East", new Vector3(1.65f, 1.4f, 10), new Vector3(0.4f, 2.8f, 0.4f), stone, fences);

            var houses = new GameObject("Houses").transform;
            houses.SetParent(world, false);
            House(b, houses, "House 1", new Vector3(-8.5f, 0, 4), 0, wall, roof);
            House(b, houses, "House 2", new Vector3(8.5f, 0, 3), 90, wall, roof);
            House(b, houses, "Healer's House", new Vector3(-8, 0, -8), 0, wall, roof);

            var trees = new GameObject("Old Trees").transform;
            trees.SetParent(world, false);
            var treeSpots = new[] { new Vector3(6, 0, -6), new Vector3(10, 0, -10), new Vector3(11.5f, 0, -3), new Vector3(4.5f, 0, -11), new Vector3(-3.5f, 0, 6.5f), new Vector3(-12, 0, -1) };
            for (int i = 0; i < treeSpots.Length; i++) Tree(b, trees, "Tree " + (i + 1), treeSpots[i], trunk, leaves);

            // ---- mushrooms under the trees
            var capMaterial = b.Material("Mushroom Cap", new Color(0.9f, 0.28f, 0.3f));
            var stemMaterial = b.Material("Mushroom Stem", new Color(0.95f, 0.9f, 0.8f));
            var mushroomSpots = new[] { new Vector3(7.2f, 0, -5.2f), new Vector3(9, 0, -11), new Vector3(12.3f, 0, -4.4f), new Vector3(3.6f, 0, -10), new Vector3(-11, 0, -2) };
            var mushrooms = new GameObject("Mushrooms").transform;
            for (int i = 0; i < mushroomSpots.Length; i++)
            {
                var m = new GameObject("Mushroom " + (i + 1));
                m.transform.SetParent(mushrooms, false);
                m.transform.position = mushroomSpots[i];
                b.Primitive(PrimitiveType.Cylinder, "Stem", new Vector3(0, 0.18f, 0), new Vector3(0.14f, 0.18f, 0.14f), stemMaterial, m.transform, keepCollider: false);
                b.Primitive(PrimitiveType.Sphere, "Cap", new Vector3(0, 0.38f, 0), new Vector3(0.5f, 0.28f, 0.5f), capMaterial, m.transform, keepCollider: false);
                Trigger(m, 0.7f, new Vector3(0, 0.4f, 0));
                DemoBuilder.AddSaveState(m, "village-mushroom-" + (i + 1), active: true, transform: false);
            }

            // ---- the player
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0, 0, -10);
            var controller = player.AddComponent<CharacterController>();
            controller.center = new Vector3(0, 1, 0);
            controller.height = 2;
            controller.radius = 0.45f;
            var body = b.Primitive(PrimitiveType.Capsule, "Player Body", new Vector3(0, 1, 0), Vector3.one, b.Material("Player", new Color(0.655f, 0.545f, 0.98f)), player.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Visor", new Vector3(0, 1.45f, 0.42f), new Vector3(0.6f, 0.18f, 0.2f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), player.transform, keepCollider: false);
            if (mainCamera != null)
            {
                mainCamera.transform.SetParent(player.transform, false);
                mainCamera.transform.localPosition = new Vector3(0, 9, -8);
                mainCamera.transform.localRotation = Quaternion.Euler(48, 0, 0);
            }
            var playerSpeaker = player.AddComponent<StrandSpeaker>();
            playerSpeaker.DisplayName = "You";
            playerSpeaker.Color = new Color(0.655f, 0.545f, 0.98f);
            player.AddComponent<StrandInventory>().Configure("Backpack", 12);
            DemoBuilder.AddSaveState(player, "village-player", active: false, transform: true);
            body.name = "Player Body";

            // ---- the guard
            var guard = new GameObject("Guard");
            guard.transform.position = new Vector3(2.6f, 0, 8.6f);
            guard.transform.rotation = Quaternion.Euler(0, 200, 0);
            var solid = guard.AddComponent<CapsuleCollider>();
            solid.center = new Vector3(0, 1, 0);
            solid.height = 2;
            solid.radius = 0.5f;
            Trigger(guard, 2.6f, new Vector3(0, 1, 0));
            var armor = b.Material("Guard", new Color(0.25f, 0.45f, 0.75f));
            b.Primitive(PrimitiveType.Capsule, "Guard Body", new Vector3(0, 1, 0), Vector3.one, armor, guard.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cylinder, "Helmet", new Vector3(0, 1.85f, 0), new Vector3(0.75f, 0.12f, 0.75f), stone, guard.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cylinder, "Spear", new Vector3(0.6f, 1.3f, 0.1f), new Vector3(0.07f, 1.3f, 0.07f), wood, guard.transform, keepCollider: false);
            var guardSpeaker = guard.AddComponent<StrandSpeaker>();
            guardSpeaker.DisplayName = "Bram";
            guardSpeaker.Color = new Color(0.96f, 0.62f, 0.04f);
            DemoBuilder.Locals(guard, DemoBuilder.Bool("near"), DemoBuilder.Bool("decided"));

            // ---- the chest
            var chest = new GameObject("Chest");
            chest.transform.position = new Vector3(-4.4f, 0, -10.6f);
            chest.transform.rotation = Quaternion.Euler(0, 20, 0);
            var box = chest.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.45f, 0);
            box.size = new Vector3(1.4f, 0.9f, 0.9f);
            Trigger(chest, 2f, new Vector3(0, 0.45f, 0));
            var chestWood = b.Material("Chest", new Color(0.6f, 0.38f, 0.2f));
            b.Primitive(PrimitiveType.Cube, "Base", new Vector3(0, 0.35f, 0), new Vector3(1.4f, 0.7f, 0.9f), chestWood, chest.transform, keepCollider: false);
            var lid = new GameObject("Lid");
            lid.transform.SetParent(chest.transform, false);
            lid.transform.localPosition = new Vector3(0, 0.7f, 0.45f);
            b.Primitive(PrimitiveType.Cube, "Lid Board", new Vector3(0, 0.1f, -0.45f), new Vector3(1.45f, 0.2f, 0.95f), chestWood, lid.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Lock", new Vector3(0, 0.05f, -0.93f), new Vector3(0.18f, 0.22f, 0.06f), b.Material("Gold", new Color(0.95f, 0.75f, 0.2f)), lid.transform, keepCollider: false);
            chest.AddComponent<StrandInventory>().Configure("Old Chest", 8, (potion, 2), (coin, 10));
            DemoBuilder.Locals(chest, DemoBuilder.Bool("near"));
            DemoBuilder.AddSaveState(chest, "village-chest", active: false, transform: false);
            DemoBuilder.AddSaveState(lid, "village-chest-lid", active: false, transform: true);

            // ---- the gate and the shrine behind it
            var gate = b.Primitive(PrimitiveType.Cube, "Gate", new Vector3(0, 1.2f, 10), new Vector3(2.9f, 2.4f, 0.25f), b.Material("Gate", new Color(0.45f, 0.3f, 0.18f)));
            DemoBuilder.AddSaveState(gate, "village-gate", active: false, transform: true);

            var shrine = new GameObject("Shrine");
            shrine.transform.position = new Vector3(0, 0, 17);
            Trigger(shrine, 2.2f, new Vector3(0, 1, 0));
            b.Primitive(PrimitiveType.Cylinder, "Pedestal", new Vector3(0, 0.4f, 0), new Vector3(1.2f, 0.4f, 1.2f), stone, shrine.transform);
            b.Primitive(PrimitiveType.Sphere, "Shrine Light", new Vector3(0, 1.6f, 0), Vector3.one * 0.7f, b.Material("Shrine Light", new Color(0.65f, 0.55f, 0.98f), 2.5f), shrine.transform, keepCollider: false);

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            // ---- Events
            var events = DemoData.LoadAt(Data);
            DemoData.Attach(events, name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = guard;
            EditorGUIUtility.PingObject(guard);
            Debug.Log("[Strand] The Mushroom Gate demo created at " + Scene + ". Press Play, walk with WASD and press E next to Bram.");
        }

        static StrandItem Item(DemoBuilder b, string name, string id, string description, Sprite? icon, int stack, bool consumed, params StrandVariable[] properties)
        {
            string assetPath = b.Sub("Resources/Items") + "/" + name + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<StrandItem>(assetPath);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<StrandItem>();
                AssetDatabase.CreateAsset(item, assetPath);
            }
            item.Configure(id, name, description, icon, stack, consumed, properties);
            EditorUtility.SetDirty(item);
            return item;
        }

        static void Trigger(GameObject go, float radius, Vector3 center)
        {
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = radius;
            sphere.center = center;
        }

        static void House(DemoBuilder b, Transform parent, string name, Vector3 at, float turn, Material wall, Material roof)
        {
            var house = new GameObject(name).transform;
            house.SetParent(parent, false);
            house.position = at;
            house.rotation = Quaternion.Euler(0, turn, 0);
            b.Primitive(PrimitiveType.Cube, "Walls", new Vector3(0, 1.3f, 0), new Vector3(4, 2.6f, 3.4f), wall, house);
            var top = b.Primitive(PrimitiveType.Cube, "Roof", new Vector3(0, 3.1f, 0), new Vector3(4.4f, 1.6f, 1.6f), roof, house, keepCollider: false);
            top.transform.localRotation = Quaternion.Euler(45, 0, 0);
            top.transform.localScale = new Vector3(4.4f, 2.5f, 2.5f);
            b.Primitive(PrimitiveType.Cube, "Door", new Vector3(0, 0.8f, -1.72f), new Vector3(0.9f, 1.6f, 0.06f), b.Material("Door", new Color(0.45f, 0.28f, 0.16f)), house, keepCollider: false);
        }

        static void Tree(DemoBuilder b, Transform parent, string name, Vector3 at, Material trunk, Material leaves)
        {
            var tree = new GameObject(name).transform;
            tree.SetParent(parent, false);
            tree.position = at;
            b.Primitive(PrimitiveType.Cylinder, "Trunk", new Vector3(0, 1.1f, 0), new Vector3(0.5f, 1.1f, 0.5f), trunk, tree);
            b.Primitive(PrimitiveType.Sphere, "Crown", new Vector3(0, 2.9f, 0), new Vector3(2.6f, 2.2f, 2.6f), leaves, tree, keepCollider: false);
        }
    }
}
