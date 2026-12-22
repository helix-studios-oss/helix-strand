#nullable enable
using System;
using System.IO;
using Strand.Modules.Behavior;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Modules.Dialogue;
using Strand.Modules.Input;
using Strand.Modules.Inventory;
using Strand.Modules.Quests;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strand.Modules.Interaction.Demo
{
    /// <summary>
    /// The Plaza: Dialogue, Quest, Interaction, Behavior and Inventory together, around four NPCs (the demo character
    /// in other colours). Rosa wants apples for her pie and tells pears from apples; old Tom sits on a bench and lost
    /// his glasses; Ivy walks her garden watering it; Pip follows you if you let him. Every NPC talks (the interact
    /// button), greets, reacts and has gestures of its own; picked things go to the backpack. The player walks
    /// anywhere under a high diagonal camera that follows without turning. Events: Editor/Demo/Data/plaza.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoPlaza
    {
        const string Id = "plaza";
        const string Folder = DemoLayout.Root + "/Modules/Plaza";
        const string Scene = DemoLayout.Root + "/Modules/Plaza.unity";
        const string Data = "Packages/com.helixstudios.strand.interaction/Editor/Demo/Data/plaza.json";
        const float Half = 20;                                  // the floor is 40 x 40 m
        const float Yaw = 215, Pitch = 57, Distance = 13;       // the camera: from a corner, high, never turning
        const string Backpack = "<Keyboard>/i|<Keyboard>/tab|<Gamepad>/buttonNorth";
        const string Journal = "<Keyboard>/j|<Gamepad>/select";
        const string Next = "<Keyboard>/space|<Gamepad>/buttonSouth";

        static DemoPlaza() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Plaza", false, 22)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "users",
                TitleEn = "Modules: Plaza",
                TitleEs = "Módulos: Plaza",
                SummaryEn = "Dialogue, Quest, Interaction, Behavior and Inventory around four NPCs: Rosa wants apples (and knows a pear when she sees one), Tom lost his glasses, Ivy waters her garden and Pip follows you. Everyone talks, greets and reacts.",
                SummaryEs = "Dialogue, Quest, Interaction, Behavior e Inventory alrededor de cuatro NPC: Rosa quiere manzanas (y distingue una pera), Tom perdió sus anteojos, Ivy riega su jardín y Pip te sigue. Todos hablan, saludan y reaccionan.",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps (and goes on in a conversation) · **C** crouches · **E** talks, picks up and sits · **I** backpack · **J** quest journal. Gamepads too: the panel on the left shows the buttons of the device in use.",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta (y avanza en una conversación) · **C** se agacha · **E** habla, levanta y se sienta · **I** mochila · **J** diario de misiones. También con joystick: el panel de la izquierda muestra los botones del dispositivo en uso.",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "interaction.event.on-use@1", "interaction.action.interact@1", "dialogue.choice.menu@1", "quest.quest.start@1",
                "quest.task.add-progress@1", "inventory.item.has@1", "inventory.item.remove@1", "behavior.state.set@1",
                "behavior.state.on-enter@1", "behavior.sense.on-see@1", "character.action.walk-to@1", "character.action.do@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        // Positions are metres right and ahead of the plaza's middle, as the camera sees it.
        static Vector3 At(float right, float ahead) => Quaternion.Euler(0, Yaw, 0) * new Vector3(right, 0, ahead);
        // 0 faces away from the camera, 180 toward it.
        static Quaternion Facing(float degrees) => Quaternion.Euler(0, Yaw + degrees, 0);

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            // The NPCs' paint and actions are made again each time, so a new colour or model shows.
            AssetDatabase.DeleteAsset(Folder + "/NPCs");
            var stage = DemoCharacter.Stage();
            Floor(b, stage);

            // ---- items and quests (in Resources, where the modules find them by id)
            string icons = b.Sub("Icons");
            Item(b, "Apple", "apple", "A red apple from the orchard.", Icon(icons, "Apple", Apple));
            Item(b, "Pear", "pear", "A yellow pear. Not an apple, whatever it looks like from afar.", Icon(icons, "Pear", Pear));
            Item(b, "Tom's Glasses", "glasses", "Round glasses with thick lenses. Somebody must miss them.", Icon(icons, "Glasses", Glasses));
            Item(b, "Apple Pie", "pie", "A warm slice of Rosa's apple pie.", Icon(icons, "Pie", Pie));
            Item(b, "Lucky Coin", "lucky-coin", "Tom's lucky coin. It brought him back his glasses.", Icon(icons, "Coin", Coin));
            Quest(b, "apples-for-rosa", "Apples for Rosa", "Rosa is baking an apple pie and ran out of apples.",
                new StrandQuest.Task { id = "pick", title = "Pick red apples", description = "They grow in the orchard past Rosa's stall.", required = 3 },
                new StrandQuest.Task { id = "bring", title = "Bring them to Rosa", description = "Her stall is on the east side of the plaza." });
            Quest(b, "toms-glasses", "Tom's Glasses", "Old Tom lost his glasses and can barely see the plaza.",
                new StrandQuest.Task { id = "find", title = "Find Tom's glasses", description = "He was smelling the flowers in Ivy's garden this morning." },
                new StrandQuest.Task { id = "bring", title = "Give them back to Tom", description = "He sits on the bench by the fountain." });

            // ---- the plaza
            var stone = b.Material("Stone", new Color(0.62f, 0.63f, 0.67f));
            var wood = b.Material("Wood", new Color(0.55f, 0.38f, 0.24f));
            var dark = b.Material("Dark Wood", new Color(0.33f, 0.23f, 0.16f));
            var water = b.Material("Water", new Color(0.35f, 0.6f, 0.85f), 0.15f);
            var leaves = b.Material("Leaves", new Color(0.33f, 0.56f, 0.32f));
            var soil = b.Material("Soil", new Color(0.38f, 0.29f, 0.22f));
            var world = new GameObject("Plaza").transform;

            var fountain = new GameObject("Fountain").transform;
            fountain.SetParent(world, false);
            b.Primitive(PrimitiveType.Cylinder, "Basin", new Vector3(0, 0.25f, 0), new Vector3(3.6f, 0.25f, 3.6f), stone, fountain);
            b.Primitive(PrimitiveType.Cylinder, "Water", new Vector3(0, 0.46f, 0), new Vector3(3.2f, 0.05f, 3.2f), water, fountain, keepCollider: false);
            b.Primitive(PrimitiveType.Cylinder, "Column", new Vector3(0, 0.9f, 0), new Vector3(0.45f, 0.7f, 0.45f), stone, fountain);
            b.Primitive(PrimitiveType.Sphere, "Top", new Vector3(0, 1.7f, 0), new Vector3(0.9f, 0.35f, 0.9f), water, fountain, keepCollider: false);

            // Tom's bench, by the fountain, facing the camera: Tom sits on the left, the right seat is free.
            var bench = Bench(b, world, At(-5, -1), Facing(180), wood, dark);
            // Rosa's stall and the orchard behind it.
            Stall(b, world, At(8.5f, 2.5f), Facing(180), wood, b.Material("Awning", new Color(0.85f, 0.42f, 0.45f)), b.Material("Apples", new Color(0.82f, 0.16f, 0.18f)));
            var orchard = new GameObject("Orchard").transform;
            orchard.SetParent(world, false);
            foreach (var (name, x, z) in new[] { ("Apple Tree 1", 8f, 9f), ("Apple Tree 2", 11.5f, 11.5f), ("Apple Tree 3", 8.5f, 14f), ("Pear Tree 1", 13.5f, 7.5f), ("Pear Tree 2", 14.5f, 14f) })
                Tree(b, orchard, name, At(x, z), wood, leaves);
            // Ivy's garden: four flower beds and the hedge where Tom's glasses fell.
            var garden = new GameObject("Garden").transform;
            garden.SetParent(world, false);
            var colours = new[] { new Color(0.95f, 0.35f, 0.4f), new Color(0.98f, 0.8f, 0.25f), new Color(0.7f, 0.45f, 0.95f), new Color(1f, 0.6f, 0.3f) };
            var beds = new[] { (-12f, 5.5f), (-8f, 5.5f), (-8f, 9.5f), (-12f, 9.5f) };
            for (int i = 0; i < beds.Length; i++) Bed(b, garden, "Flower Bed " + (i + 1), At(beds[i].Item1, beds[i].Item2), soil, b.Material("Flowers " + (i + 1), colours[i]));
            Marker("Garden Center", At(-10, 7.5f), garden);
            var hedge = b.Primitive(PrimitiveType.Cube, "Hedge", At(-14.5f, 14), new Vector3(4, 1.1f, 1), leaves, garden);
            hedge.transform.position += Vector3.up * 0.55f;
            hedge.transform.rotation = Facing(0);

            // Where NPCs walk: Ivy's rounds of the garden, Tom's stroll once he sees again.
            var paths = new GameObject("Paths").transform;
            Marker("Ivy Stop 1", At(-10, 3.6f), paths);
            Marker("Ivy Stop 2", At(-5.9f, 7.5f), paths);
            Marker("Ivy Stop 3", At(-10, 11.4f), paths);
            Marker("Ivy Stop 4", At(-14.1f, 7.5f), paths);
            Marker("Tom Fountain Spot", At(-2.7f, 0.3f), paths);
            Marker("Tom Stall Spot", At(6.2f, 0.6f), paths);

            // ---- things to pick up: they go to the backpack
            var pickups = new GameObject("Pickups").transform;
            var apple = b.Material("Apple", new Color(0.85f, 0.15f, 0.17f));
            var pear = b.Material("Pear", new Color(0.86f, 0.82f, 0.3f));
            foreach (var (name, x, z) in new[] { ("Apple 1", 6.6f, 8.2f), ("Apple 2", 9.6f, 10.2f), ("Apple 3", 12.8f, 10.4f), ("Apple 4", 7f, 13.4f), ("Apple 5", 10.2f, 13.2f) })
                Pickup(b, pickups, name, At(x, z), new Vector3(0.24f, 0.24f, 0.24f), apple, "Pick up the apple");
            foreach (var (name, x, z) in new[] { ("Pear 1", 12f, 6.6f), ("Pear 2", 15f, 8.6f), ("Pear 3", 13.2f, 13.2f) })
                Pickup(b, pickups, name, At(x, z), new Vector3(0.2f, 0.28f, 0.2f), pear, "Pick up the pear");
            Glasses(b, pickups, At(-13.6f, 12.7f));

            // ---- the player: basic actions only (no air jump), talks, picks up and sits with the interact button
            var prefab = DemoCharacter.Prefab();
            var start = At(0, -7);
            var player = DemoCharacter.Character(b, "Player", start, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            player.transform.rotation = Facing(0);
            var character = player.GetComponent<StrandCharacter>();
            if (character.Motion is MotionController motion) motion.jump.airJumps.Constant = 0;
            var interactor = Get<StrandInteractor>(player);
            interactor.Focus.showPrompt = false;   // the Prompt below the player shows it instead
            Speaker(player, "You", new Color(0.98f, 0.72f, 0.3f));
            Get<StrandInventory>(player).Configure("Backpack", 12);
            Settle(player);

            // ---- the NPCs
            var npcs = new GameObject("NPCs").transform;
            var rosa = Npc(b, npcs, prefab, "Rosa", new Color(1f, 0.35f, 0.6f), At(6.6f, 2.2f), Facing(180), "idle", 7, "tap", "watch");
            var tom = Npc(b, npcs, prefab, "Tom", new Color(0.25f, 0.55f, 1f), bench.position, Facing(180), "sitting", 0);
            Get<StrandInteractor>(tom).Focus.showPrompt = false;   // he sits with the Interaction module, like the player
            var ivy = Npc(b, npcs, prefab, "Ivy", new Color(0.3f, 0.8f, 0.35f), At(-10, 3.6f), Facing(0), "patrol", 0);
            var pip = Npc(b, npcs, prefab, "Pip", new Color(0.6f, 0.4f, 1f), At(3.5f, -4.5f), Facing(200), "wait", 4, "look", "yawn");
            DemoBuilder.Locals(rosa, DemoBuilder.Bool("greeted"), DemoBuilder.Bool("decided"));
            DemoBuilder.Locals(tom, DemoBuilder.Bool("noticed"), DemoBuilder.Bool("decided"), DemoBuilder.Bool("thanked"));
            DemoBuilder.Locals(ivy, DemoBuilder.Bool("decided"));
            DemoBuilder.Locals(pip, DemoBuilder.Bool("greeted"));
            var bubbles = new[] { Bubble(rosa), Bubble(tom), Bubble(ivy), Bubble(pip) };

            new GameObject("Game").transform.SetAsFirstSibling();

            // ---- the camera: high and from a corner, it follows the player and never turns
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 35;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = Distance;
                follow.Pitch = Pitch;
                follow.Yaw = Yaw;
                var settings = new SerializedObject(follow);
                settings.FindProperty("lookHeight").floatValue = 1;
                settings.FindProperty("orbitInput").stringValue = "";
                settings.FindProperty("mouseOrbitButton").stringValue = "";
                // Nothing on the floor should push it in: NPCs between it and the player stay in view.
                settings.FindProperty("avoidWalls").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(Pitch, Yaw, 0);
                mainCamera.transform.SetPositionAndRotation(start + Vector3.up + rotation * Vector3.back * Distance, rotation);
            }

            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Plaza",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(walking?.run ?? "", "run (hold)"),
                DemoCharacter.HelpRow.Of(walking?.jump ?? "", "jump"),
                DemoCharacter.HelpRow.Of(walking?.crouch ?? "", "crouch (hold)"),
                DemoCharacter.HelpRow.Of(interactor.Input.interact, "talk, pick up, sit"),
                DemoCharacter.HelpRow.Of(Next, "talking: next line"),
                DemoCharacter.HelpRow.Of(Backpack, "backpack"),
                DemoCharacter.HelpRow.Of(Journal, "quest journal"));
            var prompt = Prompt(interactor.Input.interact);

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            // Hidden until an Event shows them (found by name above, so only now).
            prompt.SetActive(false);
            foreach (var bubble in bubbles) bubble.SetActive(false);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Plaza demo created at " + Scene + ". Press Play and talk to Rosa, Tom, Ivy and Pip (E).");
        }

        /// <summary>A square stepped floor (the studio platform's colours), with invisible walls at its edge.</summary>
        static void Floor(DemoBuilder b, Transform stage)
        {
            var floor = b.Primitive(PrimitiveType.Cube, "Floor", new Vector3(0, -0.035f, 0), new Vector3(Half * 2, 0.07f, Half * 2),
                b.Material("Platform Top", new Color(0.56f, 0.58f, 0.62f)), stage);
            b.Primitive(PrimitiveType.Cube, "Floor Step", new Vector3(0, -0.0925f, 0), new Vector3(Half * 2 + 0.07f, 0.045f, Half * 2 + 0.07f),
                b.Material("Platform Stone", new Color(0.5f, 0.52f, 0.56f)), floor.transform.parent, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Floor Base", new Vector3(0, -0.215f, 0), new Vector3(Half * 2 + 0.18f, 0.2f, Half * 2 + 0.18f),
                b.Material("Platform Base", new Color(0.16f, 0.18f, 0.22f)), floor.transform.parent, keepCollider: false);
            var edges = new GameObject("Edges").transform;
            edges.SetParent(stage, false);
            for (int i = 0; i < 4; i++)
            {
                var edge = new GameObject("Edge " + (i + 1)).AddComponent<BoxCollider>();
                edge.transform.SetParent(edges, false);
                edge.transform.localRotation = Quaternion.Euler(0, i * 90, 0);
                // Its inner face a little inside the edge, so the feet stop on the floor, not over the side.
                edge.transform.localPosition = edge.transform.localRotation * new Vector3(0, 1.5f, Half);
                edge.size = new Vector3(Half * 2 + 1, 3, 0.5f);
            }
        }

        // ---- the NPCs

        /// <summary>
        /// An NPC: the demo character in <paramref name="color"/>, not player controlled, with a Speaker, an Agent that
        /// starts in <paramref name="state"/>, gestures of its own (idle ones after <paramref name="idleAfter"/> s) and
        /// a talk interactive: the player's interact button walks up to it and fires When used on its Events.
        /// </summary>
        static GameObject Npc(DemoBuilder b, Transform parent, GameObject? prefab, string name, Color color, Vector3 at, Quaternion facing,
            string state, float idleAfter, params string[] idle)
        {
            var npc = DemoCharacter.Character(b, name, at, color, prefab);
            npc.transform.SetParent(parent, true);
            npc.transform.rotation = facing;
            var character = npc.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            character.Actions.sets.Add(Gestures(b, name, idleAfter, idle));
            if (prefab != null) Paint(b, npc, name, color);
            Speaker(npc, name, color);
            var agent = Get<StrandAgent>(npc);
            agent.StartState = state;
            agent.SightRange = 12;
            agent.FieldOfView = 200;
            var talk = Get<StrandInteractive>(npc);
            talk.Use<InteractiveUse>();
            talk.Usage.verb = "Talk to " + name;
            talk.Usage.range = 2.2f;
            talk.Usage.approach = 1.25f;
            talk.Usage.hand = InteractiveUsage.HandChoice.None;
            talk.Timing.enabled = true;
            talk.Timing.reach = 0.05f;
            talk.Timing.hold = 0.05f;
            talk.Timing.back = 0.05f;
            Settle(npc);
            return npc;
        }

        /// <summary>The gestures every NPC knows (wave, nod, cheer, point, react, tap, look, yawn, watch, water), and its idle ones.</summary>
        static StrandActionSet Gestures(DemoBuilder b, string name, float idleAfter, string[] idle)
        {
            var set = ScriptableObject.CreateInstance<StrandActionSet>();
            set.description = name + "'s gestures: Events play them with Do action.";
            void Add(string id, string state, float seconds, bool interruptible = false) =>
                set.actions.Add(new ActionGesture { id = id, duration = seconds, interruptible = interruptible, animation = { state = state } });
            Add("wave", "Wave", 2.5f);
            Add("nod", "Nod", 1.8f);
            Add("cheer", "Cheer", 3.2f);
            Add("point", "Point", 2.4f);
            Add("react", "Hit React", 0.9f);
            Add("tap", "Foot Tap", 2.6f, true);
            Add("look", "Look Around", 3.4f, true);
            Add("yawn", "Yawn", 3.3f, true);
            Add("watch", "Check Watch", 2.6f, true);
            Add("water", "Reach Low", 2.9f);
            set.idle.enabled = idle.Length > 0;
            set.idle.after = Mathf.Max(0.5f, idleAfter);
            set.idle.gestures.AddRange(idle);
            AssetDatabase.CreateAsset(set, $"{b.Sub("NPCs")}/{name} Actions.asset");
            return set;
        }

        /// <summary>
        /// A speech bubble over an NPC's head for short reactions ("&lt;Name&gt; Bubble", its text "&lt;Name&gt; Bubble Text"):
        /// a world space canvas that follows the NPC with a Position Constraint and keeps facing the camera, which never turns.
        /// </summary>
        static GameObject Bubble(GameObject npc)
        {
            var root = new GameObject(npc.name + " Bubble", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(600, 200);
            rect.pivot = new Vector2(0.5f, 0);          // the bubble grows up from over the head
            rect.localScale = Vector3.one * 0.01f;
            rect.SetPositionAndRotation(npc.transform.position + Vector3.up * 2.05f, Quaternion.Euler(Pitch, Yaw, 0));
            var follow = root.AddComponent<PositionConstraint>();
            follow.AddSource(new ConstraintSource { sourceTransform = npc.transform, weight = 1 });
            follow.translationOffset = Vector3.up * 2.05f;
            follow.constraintActive = true;
            follow.locked = true;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            panel.SetParent(rect, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0);
            var image = panel.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = new Color(0.08f, 0.09f, 0.11f, 0.85f);
            var layout = panel.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 10, 10);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = panel.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var text = new GameObject(npc.name + " Bubble Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(panel, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 30;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.text = "...";
            return root;
        }

        static void Speaker(GameObject go, string name, Color color)
        {
            var speaker = Get<StrandSpeaker>(go);
            speaker.DisplayName = name;
            speaker.Color = color;
        }

        // ---- the props

        /// <summary>A bench with two seats ("Tom Seat" on the left, "Bench Seat" on the right). Returns Tom's seat.</summary>
        static Transform Bench(DemoBuilder b, Transform parent, Vector3 at, Quaternion facing, Material wood, Material dark)
        {
            var bench = new GameObject("Bench").transform;
            bench.SetParent(parent, false);
            bench.SetPositionAndRotation(at, facing);
            // Its blue axis is the way the sitters face; the seat is behind the seat points.
            b.Primitive(PrimitiveType.Cube, "Seat Board", new Vector3(0, 0.44f, -0.22f), new Vector3(2.4f, 0.08f, 0.5f), wood, bench);
            b.Primitive(PrimitiveType.Cube, "Back", new Vector3(0, 0.8f, -0.46f), new Vector3(2.4f, 0.5f, 0.07f), wood, bench, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Leg Left", new Vector3(-1.05f, 0.2f, -0.22f), new Vector3(0.1f, 0.4f, 0.45f), dark, bench, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Leg Right", new Vector3(1.05f, 0.2f, -0.22f), new Vector3(0.1f, 0.4f, 0.45f), dark, bench, keepCollider: false);
            Transform Seat(string name, float x)
            {
                var seat = new GameObject(name).transform;
                seat.SetParent(bench, false);
                seat.localPosition = new Vector3(x, 0, 0);
                var interactive = seat.gameObject.AddComponent<StrandInteractive>();
                interactive.Use<InteractiveSeat>();
                interactive.Usage.verb = "Sit";
                interactive.Usage.range = 1.6f;
                return seat;
            }
            var tom = Seat("Tom Seat", -0.6f);
            Seat("Bench Seat", 0.6f);
            return tom;
        }

        static void Stall(DemoBuilder b, Transform parent, Vector3 at, Quaternion facing, Material wood, Material awning, Material apples)
        {
            var stall = new GameObject("Rosa's Stall").transform;
            stall.SetParent(parent, false);
            stall.SetPositionAndRotation(at, facing);
            b.Primitive(PrimitiveType.Cube, "Counter", new Vector3(0, 0.45f, 0), new Vector3(2.6f, 0.9f, 1f), wood, stall);
            for (int i = 0; i < 4; i++)
                b.Primitive(PrimitiveType.Cube, "Post " + (i + 1), new Vector3(i < 2 ? -1.25f : 1.25f, 1.25f, i % 2 == 0 ? -0.45f : 0.45f), new Vector3(0.08f, 2.5f, 0.08f), wood, stall, keepCollider: false);
            var roof = b.Primitive(PrimitiveType.Cube, "Awning", new Vector3(0, 2.55f, 0.1f), new Vector3(3f, 0.08f, 1.6f), awning, stall, keepCollider: false);
            roof.transform.localRotation = Quaternion.Euler(-12, 0, 0);
            for (int i = 0; i < 6; i++)
                b.Primitive(PrimitiveType.Sphere, "Apple Crate " + (i + 1), new Vector3(-0.9f + i * 0.36f, 0.98f, 0.1f), Vector3.one * 0.2f, apples, stall, keepCollider: false);
        }

        static void Tree(DemoBuilder b, Transform parent, string name, Vector3 at, Material trunk, Material leaves)
        {
            var tree = new GameObject(name).transform;
            tree.SetParent(parent, false);
            tree.position = at;
            // Small enough that the high camera still sees the player behind it.
            b.Primitive(PrimitiveType.Cylinder, "Trunk", new Vector3(0, 0.8f, 0), new Vector3(0.28f, 0.8f, 0.28f), trunk, tree);
            b.Primitive(PrimitiveType.Sphere, "Crown", new Vector3(0, 2.05f, 0), new Vector3(1.6f, 1.35f, 1.6f), leaves, tree, keepCollider: false);
        }

        static void Bed(DemoBuilder b, Transform parent, string name, Vector3 at, Material soil, Material flowers)
        {
            var bed = new GameObject(name).transform;
            bed.SetParent(parent, false);
            bed.SetPositionAndRotation(at, Facing(0));
            b.Primitive(PrimitiveType.Cube, "Soil", new Vector3(0, 0.08f, 0), new Vector3(2.4f, 0.16f, 1.4f), soil, bed, keepCollider: false);
            for (int x = 0; x < 5; x++)
                for (int z = 0; z < 3; z++)
                    b.Primitive(PrimitiveType.Sphere, "Flower", new Vector3(-0.96f + x * 0.48f, 0.3f, -0.42f + z * 0.42f), Vector3.one * 0.22f, flowers, bed, keepCollider: false);
        }

        /// <summary>Something on the floor the player picks up with the interact button: the hand reaches it during Pick Up.</summary>
        static GameObject Pickup(DemoBuilder b, Transform parent, string name, Vector3 at, Vector3 size, Material material, string verb)
        {
            var go = b.Primitive(PrimitiveType.Sphere, name, at + Vector3.up * size.y * 0.5f, size, material, parent, keepCollider: false);
            Pickable(go, verb);
            return go;
        }

        static void Glasses(DemoBuilder b, Transform parent, Vector3 at)
        {
            var frame = b.Material("Glasses", new Color(0.12f, 0.12f, 0.14f));
            var go = new GameObject("Glasses");
            go.transform.SetParent(parent, false);
            go.transform.position = at + Vector3.up * 0.03f;
            var turn = Facing(30);
            b.Primitive(PrimitiveType.Cylinder, "Lens Left", turn * new Vector3(-0.09f, 0, 0), new Vector3(0.14f, 0.012f, 0.14f), frame, go.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cylinder, "Lens Right", turn * new Vector3(0.09f, 0, 0), new Vector3(0.14f, 0.012f, 0.14f), frame, go.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Bridge", Vector3.zero, new Vector3(0.06f, 0.012f, 0.015f), frame, go.transform, keepCollider: false).transform.localRotation = turn;
            Pickable(go, "Pick up the glasses");
        }

        static void Pickable(GameObject go, string verb)
        {
            // Its blue axis points up: then it is picked up from any side, from where the player comes.
            var children = new Transform[go.transform.childCount];
            for (int i = 0; i < children.Length; i++) children[i] = go.transform.GetChild(i);
            foreach (var child in children) child.SetParent(null, true);
            go.transform.rotation = Quaternion.Euler(-90, 0, 0);
            if (go.TryGetComponent<MeshFilter>(out _)) go.transform.localScale = new Vector3(go.transform.localScale.x, go.transform.localScale.z, go.transform.localScale.y);
            foreach (var child in children) child.SetParent(go.transform, true);
            var interactive = go.AddComponent<StrandInteractive>();
            interactive.Use<InteractiveUse>();
            interactive.Usage.verb = verb;
            interactive.Usage.range = 1.5f;
            interactive.Usage.hand = InteractiveUsage.HandChoice.Nearer;
            interactive.Usage.animation = "Pick Up";
        }

        static void Marker(string name, Vector3 at, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
        }

        // ---- the screen

        /// <summary>
        /// What the interact button would do, under the player (the camera keeps it in the middle): the button's picture
        /// for the device in use and the verb ("Talk Prompt", its text "Talk Prompt Text"). Shown by the player's focus Events.
        /// </summary>
        static GameObject Prompt(string binding)
        {
            var canvas = new GameObject("Talk Prompt Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Talk Prompt", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            panel.SetParent(canvas.transform, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 1);
            panel.anchoredPosition = new Vector2(0, -70);
            var image = panel.GetComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = new Color(0.08f, 0.09f, 0.11f, 0.75f);
            image.raycastTarget = false;
            var layout = panel.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 16, 6, 6);
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = panel.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var glyph = new GameObject("Glyph", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            glyph.transform.SetParent(panel, false);
            var size = glyph.GetComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 28;
            var picture = glyph.GetComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            var key = new GameObject("Key", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            key.transform.SetParent(glyph.transform, false);
            var keyRect = key.GetComponent<RectTransform>();
            keyRect.anchorMin = Vector2.zero;
            keyRect.anchorMax = Vector2.one;
            keyRect.offsetMin = keyRect.offsetMax = Vector2.zero;
            key.font = font;
            key.fontSize = 14;
            key.fontStyle = FontStyle.Bold;
            key.alignment = TextAnchor.MiddleCenter;
            key.raycastTarget = false;
            var prompt = glyph.AddComponent<StrandInputPrompt>();
            prompt.binding = binding;
            prompt.image = picture;
            prompt.label = key;
            prompt.Refresh();

            var text = new GameObject("Talk Prompt Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(panel, false);
            text.font = font;
            text.fontSize = 17;
            text.color = new Color(0.92f, 0.93f, 0.95f);
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = "Talk";
            return panel.gameObject;
        }

        // ---- items, quests, icons

        static void Item(DemoBuilder b, string name, string id, string description, Sprite? icon)
        {
            string path = b.Sub("Resources/Items") + "/" + name + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<StrandItem>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<StrandItem>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.Configure(id, name, description, icon, 10, false);
            EditorUtility.SetDirty(item);
        }

        static void Quest(DemoBuilder b, string id, string title, string description, params StrandQuest.Task[] tasks)
        {
            string path = b.Sub("Resources/Quests") + "/" + title + ".asset";
            var quest = AssetDatabase.LoadAssetAtPath<StrandQuest>(path);
            if (quest == null)
            {
                quest = ScriptableObject.CreateInstance<StrandQuest>();
                AssetDatabase.CreateAsset(quest, path);
            }
            quest.Configure(id, title, description, TaskOrder.InOrder, true, tasks);
            EditorUtility.SetDirty(quest);
        }

        /// <summary>A 64 px item icon drawn in code, so the package ships no image files.</summary>
        static Sprite? Icon(string folder, string name, Func<int, int, Color> pixel)
        {
            string path = folder + "/" + name + ".png";
            const int Size = 64;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    texture.SetPixel(x, y, pixel(x, y));
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        static Color Apple(int x, int y)
        {
            if (x >= 30 && x <= 33 && y >= 46 && y <= 57) return Hex("#6B4423");
            if (Dist(x, y, 40, 52) < 6 && y > 48) return Hex("#4CAF50");
            float d = Mathf.Min(Dist(x, y, 24, 28), Dist(x, y, 40, 28));
            if (d < 17 && y < 47) return Dist(x, y, 22, 34) < 4 ? Hex("#FFD1D1") : d > 14.5f ? Hex("#A8161B") : Hex("#E0282E");
            return Color.clear;
        }

        static Color Pear(int x, int y)
        {
            if (x >= 30 && x <= 33 && y >= 52 && y <= 60) return Hex("#6B4423");
            float d = y < 30 ? Dist(x, y, 32, 22) / 17 : Dist(x, y, 32, 40) / 11;
            if (d < 1 || (y >= 24 && y <= 40 && Mathf.Abs(x - 32) < Mathf.Lerp(17, 11, (y - 24) / 16f))) return Dist(x, y, 26, 26) < 4 ? Hex("#FFF8C4") : Hex("#D8CC3C");
            return Color.clear;
        }

        static Color Glasses(int x, int y)
        {
            float l = Dist(x, y, 19, 32), r = Dist(x, y, 45, 32);
            if ((l > 9 && l < 13) || (r > 9 && r < 13) || (y >= 32 && y <= 35 && x > 29 && x < 35)) return Hex("#2D2A32");
            if (l <= 9 || r <= 9) return Hex("#BFE3F2");
            return Color.clear;
        }

        static Color Pie(int x, int y)
        {
            if (y < 14 || y > 46 || x < 8 || x > 56) return Color.clear;
            float edge = 8 + (y - 14) * 0.75f;
            if (x < edge) return Color.clear;
            if (y > 40) return Hex("#C98A3E");
            return (x + y) % 9 < 2 ? Hex("#E8C27A") : Hex("#F2D38E");
        }

        static Color Coin(int x, int y)
        {
            float d = Dist(x, y, 32, 32);
            if (d >= 26) return Color.clear;
            if (d > 23) return Hex("#B7791F");
            if (Mathf.Abs(x - 32) < 3 && Mathf.Abs(y - 32) < 11 || Mathf.Abs(y - 32) < 3 && Mathf.Abs(x - 32) < 11) return Hex("#3F9C4A");
            return Hex("#F6C343");
        }

        // ---- shared helpers

        static T Get<T>(GameObject go) where T : Component => go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();

        /// <summary>
        /// Gives the character's model <paramref name="color"/>: each material is copied, and on its texture the
        /// coloured parts (the dummy's orange) take that colour, while greys, black and white stay.
        /// </summary>
        static void Paint(DemoBuilder b, GameObject character, string name, Color color)
        {
            foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    string path = $"{b.Sub("NPCs")}/{name} {materials[i].name}.mat";
                    var painted = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (painted == null)
                    {
                        painted = new Material(materials[i]);
                        if (painted.mainTexture != null) painted.mainTexture = Recolor(painted.mainTexture, color, $"{b.Sub("NPCs")}/{name} {materials[i].name}.png");
                        else painted.color = color;
                        AssetDatabase.CreateAsset(painted, path);
                    }
                    materials[i] = painted;
                }
                renderer.sharedMaterials = materials;
                if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        /// <summary>A 512 px copy of <paramref name="source"/> whose saturated pixels take the hue of <paramref name="color"/>.</summary>
        static Texture2D Recolor(Texture source, Color color, string path)
        {
            const int Size = 512;
            // The source is rarely readable: draw it into a render texture and read that back.
            var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            Color.RGBToHSV(color, out float h, out float s, out float v);
            var pixels = copy.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color.RGBToHSV(pixels[i], out _, out float ps, out float pv);
                if (ps < 0.35f || pv < 0.2f) continue;
                var painted = Color.HSVToRGB(h, s, v * pv);
                painted.a = pixels[i].a;
                pixels[i] = painted;
            }
            copy.SetPixels(pixels);
            File.WriteAllBytes(path, copy.EncodeToPNG());
            Object.DestroyImmediate(copy);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
