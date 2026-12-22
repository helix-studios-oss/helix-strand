#nullable enable
using Strand.Modules.Camera;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Modules.Dialogue;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Quests.Demo
{
    /// <summary>
    /// Quests with Character, Camera and Dialogue on the studio platform. The Warden hands out a quest with a
    /// task tree (squash five slimes and their nest, then report) and an escort (Pip follows you home). Field
    /// Notes has hidden tasks found by walking up to creatures; the Vault opens with a key OR five crystals,
    /// a task whose progress is a global variable. Points of interest show on the compass, the screen
    /// markers and the minimap; J opens the journal. No sounds. Events: Editor/Demo/Data/quests.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoQuests
    {
        const string Id = "quests";
        const string Folder = DemoLayout.Root + "/Modules/Quests";
        const string Scene = DemoLayout.Root + "/Modules/Quests.unity";
        const string Data = "Packages/com.helixstudios.strand.quest/Editor/Demo/Data/quests.json";
        // The same binding as the Events in Data/quests.json.
        const string Talk = "<Keyboard>/e|<Gamepad>/buttonWest";
        const float Radius = 18f;

        static readonly Color SlimeGreen = StrandUI.Hex("#4ADE80"), PipAmber = StrandUI.Hex("#F59E0B"), NotesSky = StrandUI.Hex("#38BDF8"), VaultPink = StrandUI.Hex("#F472B6");

        static DemoQuests() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Quests", false, 31)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "scroll-text",
                TitleEn = "Module: Quests",
                TitleEs = "Módulo: Quests",
                SummaryEn = "Quests with Character, Camera and Dialogue: the Warden hands out a quest with a task tree (squash five slimes and their nest, then report) and an escort (Pip follows you home). Field Notes hides its tasks until you find each creature, and the Vault opens with a key or five crystals, counted from a variable. A compass, screen markers and a minimap point the way; J opens the journal with tabs and tracking. No sounds.",
                SummaryEs = "Misiones con Character, Camera y Dialogue: el Guardián da una misión con un árbol de tareas (aplastá cinco slimes y su nido, después avisale) y una escolta (Pip te sigue a casa). Notas de campo esconde sus tareas hasta que encontrás cada criatura, y la Bóveda se abre con una llave o cinco cristales, contados desde una variable. Una brújula, marcadores en pantalla y un minimapa marcan el camino; J abre el diario con pestañas y seguimiento. Sin sonido.",
                ControlsEn = "**WASD** moves · **E** talks to the Warden · **1-9** pick an answer · **J** journal · walk into slimes, crystals and creatures",
                ControlsEs = "**WASD** mueve · **E** habla con el Guardián · **1-9** eligen respuesta · **J** diario · caminá hacia slimes, cristales y criaturas",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                QuestIds.Start, QuestIds.AddProgress, QuestIds.CompleteTask, QuestIds.ShowPoint, QuestIds.ToggleJournal,
                QuestIds.TaskIs, QuestIds.Count, QuestIds.OnTaskChange, QuestIds.OnQuestChange, QuestIds.OnTrack,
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
            var prefab = DemoCharacter.Prefab();
            b.Globals("Quests", DemoBuilder.Number("crystals"), DemoBuilder.Bool("has_key"));
            Quests(b);

            // ---- the player
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -9f), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            var you = player.AddComponent<StrandSpeaker>();
            you.DisplayName = "You";
            you.Color = new Color(0.655f, 0.545f, 0.98f);

            // ---- the Warden, by the middle, marked until the first talk
            var warden = Npc(b, prefab, "Warden", new Vector3(0, 0, -3.5f), new Color(0.75f, 0.6f, 0.4f));
            var speaker = warden.AddComponent<StrandSpeaker>();
            speaker.DisplayName = "Warden";
            speaker.Color = new Color(0.95f, 0.75f, 0.45f);
            speaker.GestureLayer = "Upper Body";
            Point(warden, "slime-trouble", "report", "Warden");
            Prop(b, world, "Stool", new Vector3(1.2f, 0.25f, -3.2f), new Vector3(0.6f, 0.5f, 0.6f), new Color(0.5f, 0.34f, 0.2f), PrimitiveType.Cylinder);

            // ---- the east field: five slimes and their nest
            var field = new GameObject("Slime Field").transform;
            field.SetParent(world, false);
            field.position = new Vector3(10, 0, 4);
            Point(field.gameObject, "slime-trouble", "slimes", "Slime field").HideWithin = 6;
            Prop(b, world, "Field", new Vector3(10, 0.01f, 5), new Vector3(9, 0.02f, 9), new Color(0.36f, 0.5f, 0.3f), keepCollider: false);
            var spots = new[] { new Vector3(7.5f, 0, 2), new Vector3(11, 0, 1.5f), new Vector3(13, 0, 4.5f), new Vector3(8.5f, 0, 6.5f), new Vector3(11.5f, 0, 8f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var slime = Prop(b, world, "Slime " + (i + 1), spots[i] + new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.6f, 0.9f), SlimeGreen, PrimitiveType.Sphere);
                Touch(slime, 1.6f);
            }
            var nest = Prop(b, world, "Slime Nest", new Vector3(12.5f, 0.35f, 10.5f), new Vector3(2.2f, 0.7f, 2.2f), new Color(0.2f, 0.32f, 0.2f), PrimitiveType.Sphere);
            Touch(nest, 1.2f);
            Point(nest, "slime-trouble", "nest", "Slime nest").Height = 1.4f;

            // ---- Pip, lost by the west trees, and the pen in the south-west
            for (int i = 0; i < 5; i++)
                Tree(b, world, "West Tree " + (i + 1), new Vector3(-14.5f + (i % 2) * 2.2f, 0, 3 + i * 2.2f));
            var pip = Npc(b, prefab, "Pip", new Vector3(-12.5f, 0, 8f), PipAmber, reach: true, scale: 0.7f);
            var pipSpeaker = pip.AddComponent<StrandSpeaker>();
            pipSpeaker.DisplayName = "Pip";
            pipSpeaker.Color = PipAmber;
            Point(pip, "lost-pip", "find", "Pip").Height = 1.6f;
            var wood = new Color(0.52f, 0.36f, 0.22f);
            var penAt = new Vector3(-10.5f, 0, -9.5f);
            // Open, with posts at the corners: Pip walks straight at you and never goes around a fence.
            Prop(b, world, "Pen Floor", penAt + new Vector3(0, 0.02f, 0), new Vector3(4.4f, 0.04f, 4.4f), new Color(0.62f, 0.5f, 0.32f), keepCollider: false);
            for (int i = 0; i < 4; i++)
                Prop(b, world, "Pen Post " + (i + 1), penAt + new Vector3(i % 2 == 0 ? -2.1f : 2.1f, 0.5f, i < 2 ? -2.1f : 2.1f), new Vector3(0.25f, 1, 0.25f), wood);
            var pen = new GameObject("Pen");
            pen.transform.SetParent(world, false);
            pen.transform.position = penAt + new Vector3(0, 1, 0);
            var penZone = pen.AddComponent<BoxCollider>();
            penZone.isTrigger = true;
            penZone.size = new Vector3(4.4f, 2, 4.4f);
            Point(pen, "lost-pip", "lead", "The pen").Height = 0.6f;
            var penMiddle = new GameObject("Pen Middle");
            penMiddle.transform.SetParent(world, false);
            penMiddle.transform.position = penAt + new Vector3(-0.6f, 0, 0.3f);
            Label(world, "Pen Label", penAt + new Vector3(0, 1.4f, -2.4f), "PEN", wood * 0.6f);

            // ---- creatures to discover (hidden tasks)
            Prop(b, world, "Pond", new Vector3(-6, 0.04f, 4), new Vector3(4, 0.04f, 4), new Color(0.3f, 0.6f, 0.85f), PrimitiveType.Cylinder, keepCollider: false);
            Touch(Prop(b, world, "Pond Frog", new Vector3(-4.3f, 0.2f, 4.5f), new Vector3(0.45f, 0.35f, 0.45f), new Color(0.35f, 0.7f, 0.25f), PrimitiveType.Sphere), 5f);
            Prop(b, world, "Owl Post", new Vector3(6, 1.2f, -12), new Vector3(0.3f, 2.4f, 0.3f), wood);
            Touch(Prop(b, world, "Night Owl", new Vector3(6, 2.7f, -12), new Vector3(0.55f, 0.7f, 0.5f), new Color(0.45f, 0.35f, 0.28f), PrimitiveType.Capsule), 5f);
            var glowcap = Prop(b, world, "Glowcap", new Vector3(-15, 0.3f, -3), new Vector3(0.6f, 0.15f, 0.6f), new Color(0.6f, 1f, 0.85f), PrimitiveType.Cylinder);
            Touch(glowcap, 8f);
            glowcap.GetComponent<Renderer>().sharedMaterial = b.Material("Quests Glowcap", new Color(0.6f, 1f, 0.85f), 0.5f);

            // ---- the vault up north, its key in the south-east and seven crystals around
            var stone = new Color(0.52f, 0.5f, 0.55f);
            var vaultAt = new Vector3(0, 0, 14.5f);
            Prop(b, world, "Vault Left", vaultAt + new Vector3(-2.2f, 1.6f, 0), new Vector3(1, 3.2f, 1.2f), stone);
            Prop(b, world, "Vault Right", vaultAt + new Vector3(2.2f, 1.6f, 0), new Vector3(1, 3.2f, 1.2f), stone);
            Prop(b, world, "Vault Top", vaultAt + new Vector3(0, 3.45f, 0), new Vector3(5.4f, 0.5f, 1.2f), stone);
            var door = Prop(b, world, "Vault Door", vaultAt + new Vector3(0, 1.6f, 0), new Vector3(3.4f, 3.2f, 0.4f), VaultPink * 0.75f);
            var doorZone = door.AddComponent<BoxCollider>();
            doorZone.isTrigger = true;
            doorZone.center = new Vector3(0, -0.1f, -3f);   // in the door's own scale: 3.4 × 2.5 × 2.4 m in front of it
            doorZone.size = new Vector3(1, 0.8f, 6f);
            Point(door, "the-vault", "", "The vault").Height = 2f;
            Prop(b, world, "Treasure", vaultAt + new Vector3(0, 0.4f, 1.6f), new Vector3(1.2f, 0.8f, 0.8f), new Color(0.95f, 0.75f, 0.2f));
            var key = Prop(b, world, "Vault Key", new Vector3(13, 1, -10), new Vector3(0.25f, 0.7f, 0.1f), new Color(0.95f, 0.8f, 0.3f));
            Touch(key, 4f);
            Prop(b, world, "Key Stand", new Vector3(13, 0.3f, -10), new Vector3(0.8f, 0.6f, 0.8f), stone);
            Point(key, "the-vault", "key", "Vault key").Height = 0.8f;
            var crystalSpots = new[] { new Vector3(-3, 0, -12), new Vector3(3.5f, 0, 9), new Vector3(-9, 0, -2), new Vector3(15, 0, -3), new Vector3(-2, 0, 11), new Vector3(8, 0, 13), new Vector3(-13, 0, -13) };
            for (int i = 0; i < crystalSpots.Length; i++)
            {
                var crystal = Prop(b, world, "Crystal " + (i + 1), crystalSpots[i] + new Vector3(0, 0.5f, 0), new Vector3(0.35f, 0.6f, 0.35f), new Color(0.45f, 0.9f, 1f));
                crystal.transform.rotation = Quaternion.Euler(0, 45, 35);
                Touch(crystal, 2.5f);
                var p = Point(crystal, "the-vault", "toll", "Crystal");
                p.OnCompass = false;
                p.OnIndicator = false;
            }

            Cameras(player);
            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Quests",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(Talk, "talk to the Warden"),
                DemoCharacter.HelpRow.Words("1-9", "pick an answer"),
                DemoCharacter.HelpRow.Of("<Keyboard>/j", "journal: tabs, track quests"),
                DemoCharacter.HelpRow.Of("<Mouse>/rightButton", "hold: turn the camera"),
                DemoCharacter.HelpRow.Words("Slimes", "walk into them"),
                DemoCharacter.HelpRow.Words("Crystals", "walk into them"),
                DemoCharacter.HelpRow.Words("Markers", "compass, screen, minimap"));

            AssetDatabase.SaveAssets();
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Quests demo created at " + Scene + ". Press Play and talk to the Warden.");
        }

        /// <summary>The four quests, as assets in a Resources folder so the module finds them.</summary>
        static void Quests(DemoBuilder b)
        {
            string folder = b.Sub("Resources/Quests");
            Quest(folder, "slime-trouble", "Slime Trouble", "Slimes took the east field. The Warden wants it back.", TaskOrder.InOrder, SlimeGreen,
                new StrandQuest.Task { id = "clear", title = "Clear the east field", description = "Everything there has to go.", subtasks = TaskOrder.Together },
                new StrandQuest.Task { id = "slimes", title = "Squash slimes", description = "Walk into them.", required = 5, parent = "clear" },
                new StrandQuest.Task { id = "nest", title = "Smash their nest", description = "A dark dome at the far end of the field.", parent = "clear" },
                new StrandQuest.Task { id = "report", title = "Report to the Warden", description = "He waits by his stool." });
            Quest(folder, "lost-pip", "Pip Is Lost", "The Warden's nephew wandered off to the west trees.", TaskOrder.InOrder, PipAmber,
                new StrandQuest.Task { id = "find", title = "Find Pip", description = "Somewhere by the west trees." },
                new StrandQuest.Task { id = "lead", title = "Lead Pip to the pen", description = "He follows you. The pen is in the south-west." });
            Quest(folder, "field-notes", "Field Notes", "Something lives on this platform besides slimes. Find out what.", TaskOrder.Together, NotesSky,
                new StrandQuest.Task { id = "creatures", title = "Discover three creatures", description = "Walk up to anything that looks alive.", subtasks = TaskOrder.Together },
                new StrandQuest.Task { id = "frog", title = "The pond frog", description = "Green, damp, unimpressed.", parent = "creatures", hidden = true },
                new StrandQuest.Task { id = "owl", title = "The night owl", description = "Awake at the wrong time of day.", parent = "creatures", hidden = true },
                new StrandQuest.Task { id = "glowcap", title = "The glowcap mushroom", description = "It glows. That is all it does.", parent = "creatures", hidden = true });
            Quest(folder, "the-vault", "Open the Vault", "A vault up north. A key opens it, or five crystals pay the toll.", TaskOrder.Any, VaultPink,
                new StrandQuest.Task { id = "key", title = "Find the vault key", description = "Somewhere in the south-east." },
                new StrandQuest.Task { id = "toll", title = "Bring five crystals", description = "Counted from the crystals variable.", required = 5, variable = "crystals" });
        }

        static void Quest(string folder, string id, string title, string description, TaskOrder order, Color color, params StrandQuest.Task[] tasks)
        {
            string path = $"{folder}/{title}.asset";
            var quest = AssetDatabase.LoadAssetAtPath<StrandQuest>(path);
            if (quest == null)
            {
                quest = ScriptableObject.CreateInstance<StrandQuest>();
                AssetDatabase.CreateAsset(quest, path);
            }
            quest.Configure(id, title, description, order, true, tasks, questColor: color);
            EditorUtility.SetDirty(quest);
        }

        static StrandQuestPoint Point(GameObject go, string quest, string task, string label)
        {
            var point = go.AddComponent<StrandQuestPoint>();
            point.Quest = quest;
            point.Task = task;
            point.LabelText = label;
            return point;
        }

        /// <summary>The demo character, standing still (no player input), facing the middle, with a reach zone.</summary>
        static GameObject Npc(DemoBuilder b, GameObject? prefab, string name, Vector3 at, Color color, bool reach = true, float scale = 1f)
        {
            var go = DemoCharacter.Character(b, name, at, color, prefab);
            go.tag = "Untagged";
            go.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, -9f) - at);
            go.transform.localScale = Vector3.one * scale;
            var character = go.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (reach)
            {
                Reach(go, new Vector3(0, 1, 0), 2.3f / scale);
                DemoBuilder.Locals(go, DemoBuilder.Bool("in_reach"));
            }
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        /// <summary>A trigger on the object itself: Unity sends trigger messages to the collider's own GameObject, where the Events are.</summary>
        static void Reach(GameObject go, Vector3 center, float radius)
        {
            var zone = go.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.center = center;
            zone.radius = radius;
        }

        /// <summary>Turns the object's own collider into a trigger, grown by a factor (in its own scale), so walking into it fires.</summary>
        static void Touch(GameObject go, float grow)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            var zone = go.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 0.5f * grow;
        }

        static GameObject Prop(DemoBuilder b, Transform parent, string name, Vector3 at, Vector3 size, Color color, PrimitiveType type = PrimitiveType.Cube, bool keepCollider = true) =>
            b.Primitive(type, name, at, size, b.Material("Quests " + name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' '), color), parent, keepCollider: keepCollider);

        static void Tree(DemoBuilder b, Transform parent, string name, Vector3 at)
        {
            Prop(b, parent, name + " Trunk", at + new Vector3(0, 1, 0), new Vector3(0.4f, 2, 0.4f), new Color(0.4f, 0.27f, 0.17f), PrimitiveType.Cylinder);
            Prop(b, parent, name + " Leaves", at + new Vector3(0, 2.6f, 0), new Vector3(2, 2, 2), new Color(0.25f, 0.5f, 0.27f), PrimitiveType.Sphere, keepCollider: false);
        }

        /// <summary>A third-person shot (right mouse turns it, so the cursor stays free for the answers) as the main camera.</summary>
        static void Cameras(GameObject player)
        {
            var go = new GameObject("Third Person Shot");
            go.transform.SetParent(new GameObject("Shots").transform, false);
            var main = go.AddComponent<StrandShotCamera>();
            main.FieldOfView.Constant = 45;
            var third = main.Use<ShotTypeThirdPerson>();
            main.IsMain = true;
            third.thirdPerson.distance.Constant = 9f;
            third.thirdPerson.pivotHeight = 1.2f;
            third.thirdPerson.yaw = 0;
            third.thirdPerson.pitch = 35;
            third.thirdPerson.minPitch = 5;
            third.thirdPerson.maxPitch = 70;
            third.look.mouse = PlayerLook.MouseMode.WhileHeld;
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DemoCharacter.Background;
            camera.fieldOfView = 45;
            camera.nearClipPlane = 0.05f;
            var rotation = Quaternion.Euler(35, 0, 0);
            camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up * 1.2f + rotation * Vector3.back * 9f, rotation);
            camera.gameObject.AddComponent<StrandMainCamera>().LockCursor = false;
        }

        static void Label(Transform parent, string name, Vector3 at, string text, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(30, 0, 0);   // facing the camera
            var mesh = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            color.a = 1;
            mesh.color = color;
            mesh.fontSize = 48;
            mesh.characterSize = 0.05f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
    }
}
