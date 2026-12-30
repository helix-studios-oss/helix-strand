#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Strand.Modules.Stats.Demo
{
    /// <summary>
    /// Stats with Character on the studio platform: hit three training dummies (straw, wood, iron) with a formula
    /// that reads your attack, a die and a critical chance, and their defense softens it; breaking one gives
    /// experience and levels you up. Zones add effects (poison stacks, regeneration, might, a curse) and a fountain
    /// cleanses; a boulder needs a strength check (d20 + STR/2 against 15). A class asset with a progression table
    /// and a trait, hearts, bars, stat texts, an effect list and floating numbers. No sounds.
    /// Events: Editor/Demo/Data/stats.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoStats
    {
        const string Id = "stats";
        const string Folder = DemoLayout.Root + "/Stats";
        const string Scene = Folder + "/Stats.unity";
        const string Data = "Packages/com.helixstudios.strand.stats/Editor/Demo/Data/stats.json";
        // The same bindings as the Events in Data/stats.json.
        const string Attack = "<Keyboard>/f|<Gamepad>/buttonWest";
        const string Push = "<Keyboard>/e|<Gamepad>/buttonNorth";
        const float Radius = 13f;

        static DemoStats() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Stats", false, 28)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "bar-chart-3",
                TitleEn = "Module: Stats",
                TitleEs = "Módulo: Stats",
                SummaryEn = "RPG stats with Character: hit training dummies with a damage formula (attack + a die, with a critical chance) that their defense softens; breaking one gives experience and levels you up. Zones add effects (stacking poison, regeneration, might, a curse) and a fountain cleanses; a boulder needs a strength roll. Hearts, bars, stat texts, an effect list and floating numbers. No sounds.",
                SummaryEs = "Stats de RPG con Character: golpeá muñecos de práctica con una fórmula de daño (ataque + un dado, con chance de crítico) que su defensa amortigua; romper uno da experiencia y te sube de nivel. Hay zonas con efectos (veneno que se apila, regeneración, fuerza, una maldición) y una fuente que limpia; una roca pide una tirada de fuerza. Corazones, barras, textos de stats, lista de efectos y números flotantes. Sin sonido.",
                ControlsEn = "**WASD** moves · **F** hits the dummy in reach (costs stamina) · **E** pushes the boulder (strength roll) · walk into the zones for effects",
                ControlsEs = "**WASD** mueve · **F** golpea al muñeco cercano (gasta estamina) · **E** empuja la roca (tirada de fuerza) · entrá a las zonas para recibir efectos",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                StatsIds.FormulaValue, StatsIds.FormulaCheck, StatsIds.AddExperience, StatsIds.OnLevelUp, StatsIds.AddEffect,
                StatsIds.ClearEffects, StatsIds.OnEffectTick, StatsIds.Deal, StatsIds.OnEmpty, StatsIds.Change,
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
            b.Globals("Stats", DemoBuilder.Bool("boulder_moved"));

            // ---- the class and its progression table: assets several characters can share
            var table = Asset<StrandProgression>(b, "Adventurer Levels");
            table.Set(ProgressionKind.Linear, 100, 50, 1.5f, 10);
            EditorUtility.SetDirty(table);
            var adventurer = Asset<StrandStatClass>(b, "Adventurer");
            adventurer.Stats.Clear();
            adventurer.Stats.Add(Stat("strength", 10, "", "Strength", "STR", new Color(1f, 0.55f, 0.35f)));
            adventurer.Stats.Add(Stat("defense", 5, "", "Defense", "DEF", new Color(0.5f, 0.75f, 1f)));
            adventurer.Stats.Add(Stat("luck", 3, "", "Luck", "LCK", new Color(0.55f, 1f, 0.6f)));
            adventurer.Stats.Add(Stat("attack", 0, "strength * 2 + level * 3", "Attack", "ATK", new Color(1f, 0.85f, 0.4f)));
            adventurer.Stats.Add(Stat("max-health", 50, "base + strength * 5 + level * 10", "Max health", "HP", new Color(1f, 0.4f, 0.45f)));
            adventurer.Stats.Add(Stat("max-stamina", 100, "", "Max stamina", "SP", new Color(0.4f, 0.85f, 1f)));
            adventurer.Attributes.Clear();
            adventurer.Attributes.Add(new StrandStats.AttributeEntry("health", "max-health"));
            adventurer.Attributes.Add(new StrandStats.AttributeEntry("stamina", "max-stamina") { regen = 25, regenDelay = 0.8f });
            adventurer.Progression = table;
            EditorUtility.SetDirty(adventurer);
            AssetDatabase.SaveAssets();

            // ---- the player: an adventurer with a trait (Strong: strength 12 instead of 10)
            var prefab = DemoCast.Prefab();
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -2.5f), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (!player.TryGetComponent<StrandStats>(out var stats)) stats = player.AddComponent<StrandStats>();
            stats.Class = adventurer;
            stats.Stats.Clear();
            stats.Stats.Add(Stat("strength", 12, "", "Strength", "STR", new Color(1f, 0.55f, 0.35f)));
            stats.Attributes.Clear();
            stats.Health = "health";
            if (PrefabUtility.IsPartOfPrefabInstance(player)) PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);

            // ---- three training dummies: the same hit hurts each less as its defense goes up
            Dummy(b, world, "Straw Dummy", new Vector3(-4.5f, 0, 4), new Color(0.9f, 0.78f, 0.4f), "Civilian", 60, 0, 40);
            Dummy(b, world, "Wood Dummy", new Vector3(0, 0, 5), new Color(0.55f, 0.36f, 0.2f), "Companion", 120, 25, 80);
            Dummy(b, world, "Iron Dummy", new Vector3(4.5f, 0, 4), new Color(0.6f, 0.63f, 0.68f), "Boss", 160, 60, 160);

            // ---- zones that add effects, and a fountain that cleanses
            Zone(b, world, "Poison Pool", new Vector3(-7.2f, 0, -3), new Color(0.45f, 0.9f, 0.25f), "Poison (stacks)");
            Zone(b, world, "Healing Shrine", new Vector3(-7.2f, 0, 2.5f), new Color(0.4f, 1f, 0.6f), "Regeneration");
            Zone(b, world, "Might Totem", new Vector3(7.2f, 0, -3), new Color(1f, 0.55f, 0.3f), "Might +50% STR");
            Zone(b, world, "Curse Stone", new Vector3(7.2f, 0, 2.5f), new Color(0.65f, 0.35f, 0.95f), "Curse -10 DEF");
            Zone(b, world, "Cleanse Fountain", new Vector3(0, 0, -9f), new Color(0.4f, 0.75f, 1f), "Cleanse");

            // ---- a boulder in front of a chest: push it with a strength roll
            var rock = b.Material("Stats Rock", new Color(0.42f, 0.4f, 0.38f));
            var boulder = b.Primitive(PrimitiveType.Sphere, "Boulder", new Vector3(0, 1.1f, 9.5f), new Vector3(2.4f, 2.2f, 2.2f), rock, world);
            var zone = boulder.AddComponent<SphereCollider>();   // the same object as the Events: Unity sends trigger messages there
            zone.isTrigger = true;
            zone.radius = 1.05f;
            DemoBuilder.Locals(boulder, DemoBuilder.Bool("in_reach"), DemoBuilder.Number("roll"), DemoBuilder.Number("bonus"), DemoBuilder.Number("total"));
            Label(boulder.transform.parent, "Boulder Label", new Vector3(0, 2.8f, 9.5f), "Strength roll: d20 + STR/2 vs 15", new Color(0.2f, 0.2f, 0.22f));
            var gold = b.Material("Stats Gold", new Color(1f, 0.8f, 0.25f), 0.6f);
            var chest = b.Primitive(PrimitiveType.Cube, "Old Chest", new Vector3(0, 0.45f, 11.6f), new Vector3(1.2f, 0.9f, 0.8f), gold, world);
            var chestZone = chest.AddComponent<BoxCollider>();
            chestZone.isTrigger = true;
            chestZone.size = new Vector3(2.4f, 2f, 2.6f);
            DemoBuilder.Locals(chest, DemoBuilder.Bool("open"));

            Hud(stats);
            Camera(player);

            var walking = character.Player as PlayerDirectional;
            DemoHelp.Show("Stats",
                HelpRow.Of(walking?.move ?? "wasd", "walk"),
                HelpRow.Of(Attack, "hit a dummy (stamina)"),
                HelpRow.Of(Push, "push the boulder (roll)"),
                HelpRow.Words("Zones", "poison, heal, might, curse"),
                HelpRow.Words("Fountain", "cleanses bad effects"),
                HelpRow.Words("Goal", "level up, open the chest"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Stats demo created at " + Scene + ". Press Play, break the dummies to level up and open the chest.");
        }

        static T Asset<T>(DemoBuilder b, string name) where T : ScriptableObject
        {
            string path = $"{b.Sub("Stats")}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static StrandStats.StatEntry Stat(string id, float value, string formula, string name, string acronym, Color color) =>
            new StrandStats.StatEntry(id, value, formula) { look = new StrandStats.Look { name = name, acronym = acronym, color = color } };

        /// <summary>A dummy with health, defense and a world health bar, and a reach zone around it.</summary>
        static void Dummy(DemoBuilder b, Transform parent, string name, Vector3 at, Color color, string role, float health, float defense, float xp)
        {
            var dummy = new GameObject(name);
            dummy.transform.SetParent(parent, false);
            dummy.transform.localPosition = at;
            var body = dummy.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0, 1, 0);
            body.height = 2;
            body.radius = 0.4f;
            if (!DemoCast.Stand(dummy.transform, role, collider: false))
            {
                var material = b.Material("Stats " + name, color);
                b.Primitive(PrimitiveType.Cylinder, "Post", new Vector3(0, 0.55f, 0), new Vector3(0.18f, 0.55f, 0.18f), material, dummy.transform, keepCollider: false);
                b.Primitive(PrimitiveType.Capsule, "Body", new Vector3(0, 1.3f, 0), new Vector3(0.7f, 0.55f, 0.7f), material, dummy.transform, keepCollider: false);
                b.Primitive(PrimitiveType.Sphere, "Head", new Vector3(0, 2.05f, 0), Vector3.one * 0.45f, material, dummy.transform, keepCollider: false);
            }
            var stats = dummy.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry("max-health", health));
            stats.Stats.Add(new StrandStats.StatEntry("defense", defense));
            stats.Stats.Add(new StrandStats.StatEntry("xp-reward", xp));
            stats.Attributes.Clear();
            stats.Attributes.Add(new StrandStats.AttributeEntry("health", "max-health"));
            stats.Health = "health";
            dummy.AddComponent<StrandHealthBar>();
            var zone = dummy.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0, 1, 0);
            zone.radius = 2.2f;
            DemoBuilder.Locals(dummy, DemoBuilder.Bool("in_reach"));
            Label(parent, name + " Label", at + new Vector3(0, 2.95f, 0), $"{name.Replace(" Dummy", "")}  DEF {defense}", new Color(0.2f, 0.2f, 0.22f));
        }

        /// <summary>A glowing disc to walk into, with its name above.</summary>
        static void Zone(DemoBuilder b, Transform parent, string name, Vector3 at, Color color, string label)
        {
            var zone = b.Primitive(PrimitiveType.Cylinder, name, at + new Vector3(0, 0.05f, 0), new Vector3(2.6f, 0.05f, 2.6f), b.Material("Stats " + name, color), parent);
            var trigger = zone.GetComponent<Collider>();
            Object.DestroyImmediate(trigger);
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.9f, 40f, 0.9f);   // in the disc's own scale: 2.3 m wide, 2 m tall
            box.center = new Vector3(0, 19f, 0);
            Label(parent, name + " Label", at + new Vector3(0, 1.2f, -1.6f), label, color * 0.55f);
        }

        static void Label(Transform parent, string name, Vector3 at, string text, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(55, 0, 0);   // facing the camera
            var mesh = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            color.a = 1;
            mesh.color = color;
            mesh.fontSize = 48;
            mesh.characterSize = 0.06f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        /// <summary>The HUD at the top right: hearts, stamina and experience bars, stat texts, the effects, and damage numbers.</summary>
        static void Hud(StrandStats player)
        {
            var canvas = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvas.transform;

            Place(root, "Hearts", 24, 26).gameObject.AddComponent<StrandAttributeUnits>().Set(player, "health", 25, new Color(0.95f, 0.28f, 0.34f));
            Place(root, "Stamina", 58, 18).gameObject.AddComponent<StrandAttributeBar>().Set(player, "stamina", new Color(0.35f, 0.8f, 1f), "Stamina {value}");
            Place(root, "Experience", 82, 16).gameObject.AddComponent<StrandAttributeBar>().Set(player, "", new Color(0.75f, 0.55f, 1f), "{name}  {percent}%");
            float y = 108;
            foreach (var (name, show, id, format) in new[]
            {
                ("Level", StrandStatText.Show.Level, "level", "Level {level}  |  {next} XP to next"),
                ("Strength", StrandStatText.Show.Stat, "strength", "{acronym} {value}"),
                ("Attack", StrandStatText.Show.Stat, "attack", "{acronym} {value}   (STR x2 + level x3)"),
                ("Defense", StrandStatText.Show.Stat, "defense", "{acronym} {value}"),
                ("Health", StrandStatText.Show.Attribute, "health", "HP {value} / {max}"),
            })
            {
                var rect = Place(root, name, y, 22);
                var text = rect.gameObject.AddComponent<Text>();
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = 16;
                text.alignment = TextAnchor.MiddleRight;
                text.color = new Color(0.92f, 0.93f, 0.95f);
                text.raycastTarget = false;
                rect.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
                rect.gameObject.AddComponent<StrandStatText>().Set(player, show, id, format);
                y += 22;
            }
            var effects = Place(root, "Effects", y + 10, 200);
            effects.sizeDelta = new Vector2(180, 200);
            var list = effects.gameObject.AddComponent<StrandEffectList>();
            list.Looks.Add(new StrandEffectList.EffectLook { effect = "might", name = "Might +50% STR" });
            list.Looks.Add(new StrandEffectList.EffectLook { effect = "curse", name = "Curse -10 DEF" });
            new GameObject("Damage Numbers").AddComponent<StrandDamageNumbers>();
        }

        static RectTransform Place(Transform parent, string name, float top, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
            rect.sizeDelta = new Vector2(300, height);
            rect.anchoredPosition = new Vector2(-24, -top);
            return rect;
        }

        /// <summary>High above the platform; follows the player and never turns.</summary>
        static void Camera(GameObject player)
        {
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            camera.fieldOfView = 40;
            var follow = camera.gameObject.AddComponent<StrandFollowCamera>();
            follow.Target = player.transform;
            follow.Distance = 20;
            follow.Pitch = 55;
            follow.Yaw = 0;
            var settings = new SerializedObject(follow);
            settings.FindProperty("lookHeight").floatValue = 1;
            settings.FindProperty("orbitInput").stringValue = "";
            settings.FindProperty("mouseOrbitButton").stringValue = "";
            settings.FindProperty("avoidWalls").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var rotation = Quaternion.Euler(55, 0, 0);
            camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up + rotation * Vector3.back * 20, rotation);
        }
    }
}
