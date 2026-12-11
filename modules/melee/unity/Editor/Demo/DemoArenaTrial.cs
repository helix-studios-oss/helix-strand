#nullable enable
using System;
using Strand.Modules.Character;
using Strand.Modules.Shooter;
using Strand.Modules.Stats;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Melee.Demo
{
    /// <summary>
    /// Combat demo "Arena Trial": two waves of enemies come through the gate of an arena. The player has a
    /// sword and shield (Melee) and a spark wand (Shooter); goblins and a brute chase with the Behavior module
    /// and swing with Melee; a crossbow tower shoots; all health is Stats. Events: Editor/Demo/Data/arena-trial.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoArenaTrial
    {
        const string Id = "arena-trial";
        const string Folder = DemoLayout.Root + "/7 Combat";
        const string Scene = DemoLayout.Scenes + "/7 Combat - Arena Trial.unity";
        const string Data = "Packages/com.helixstudios.strand.melee/Editor/Demo/Data/arena-trial.json";
        const int Rate = 44100;

        static DemoArenaTrial() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Combat: Arena Trial", false, 8)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "swords",
                TitleEn = "Combat: Arena Trial",
                TitleEs = "Combate: La prueba de la arena",
                SummaryEn = "Two waves of enemies come through the arena gate. Fight with a sword and shield (combos, blocks, parries) and a spark wand; goblins and a brute chase you and swing, a crossbow tower shoots, and health bars show who is winning. Melee, Shooter, Stats, Character and Behavior working together, all with Events.",
                SummaryEs = "Dos oleadas de enemigos entran por el portón de la arena. Peleá con espada y escudo (combos, bloqueos, contraataques) y una varita de chispas; goblins y un bruto te persiguen y atacan, una torre con ballesta dispara y las barras de vida muestran quién va ganando. Melee, Shooter, Stats, Character y Behavior juntos, todo con Events.",
                ControlsEn = "**WASD** moves · **left mouse** attacks (again for a combo) · **right mouse** blocks (just before a hit: parry) · **F** casts a spark · **Space** jumps · **middle mouse** turns the camera · **Enter** restarts",
                ControlsEs = "**WASD** mueve · **botón izquierdo** ataca (otra vez para el combo) · **botón derecho** cubre (justo antes de un golpe: contraataque) · **F** lanza una chispa · **Espacio** salta · **botón del medio** gira la cámara · **Enter** reinicia",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "melee.fighter.attack@1", "melee.fighter.in-reach@1", "melee.fighter.block@1", "melee.event.on-parry@1",
                "shooter.gun.aim-at@1", "shooter.gun.fire@1", "stats.damage.on-damage@1", "stats.attribute.on-empty@1",
                "behavior.move.to@1", "core.control.wait-until@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();

            // ---- a warm evening
            var sun = GameObject.Find("Directional Light");
            if (sun != null)
            {
                sun.name = "Sun";
                sun.transform.rotation = Quaternion.Euler(38, -40, 0);
                var light = sun.GetComponent<Light>();
                if (light != null)
                {
                    light.color = new Color(1f, 0.8f, 0.6f);
                    light.intensity = 1.1f;
                }
            }
            var sky = new Color(0.36f, 0.3f, 0.42f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.42f, 0.52f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 35;
            RenderSettings.fogEndDistance = 110;

            // ---- assets
            b.Sound("Swish", Swish());
            b.Sound("Clang", Clang());
            b.Sound("Parry", Parry());
            b.Sound("Hit", DemoAudio.Hit());
            b.Sound("Hurt", DemoAudio.Hurt());
            b.Sound("Poof", Poof());
            b.Sound("Horn", Horn());
            b.Sound("Spark", DemoAudio.Laser());
            b.Sound("Recharge", Recharge());
            b.Sound("Twang", DemoAudio.EnemyShot());
            b.Sound("Boom", DemoAudio.Explosion());
            b.Sound("PowerUp", DemoAudio.PowerUp());
            b.Sound("Fanfare", DemoAudio.Fanfare());
            b.Sound("Defeat", Defeat());
            b.Globals("Arena Trial", DemoBuilder.Number("wave"), DemoBuilder.Number("enemies"), DemoBuilder.Bool("won"), DemoBuilder.Bool("over"));

            var sand = b.Material("Sand", new Color(0.84f, 0.72f, 0.52f));
            var wall = b.Material("Wall", new Color(0.62f, 0.5f, 0.42f));
            var stone = b.Material("Stone", new Color(0.55f, 0.55f, 0.6f));
            var wood = b.Material("Wood", new Color(0.5f, 0.34f, 0.2f));
            var iron = b.Material("Iron", new Color(0.32f, 0.33f, 0.38f), 0.1f);
            var steel = b.Material("Steel", new Color(0.82f, 0.85f, 0.9f), 0.2f);
            var banner = b.Material("Banner", new Color(0.36f, 0.25f, 0.69f));
            var fire = b.Material("Fire", new Color(1f, 0.55f, 0.2f), 2f);

            // ---- the arena: a sand floor, walls, pillars and torches
            var arena = new GameObject("Arena").transform;
            b.Primitive(PrimitiveType.Cube, "Arena Floor", new Vector3(0, -0.5f, 0), new Vector3(30, 1, 30), sand, arena);
            b.Primitive(PrimitiveType.Cube, "Wall South", new Vector3(0, 1.1f, -15.5f), new Vector3(32, 2.2f, 1), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Wall East", new Vector3(15.5f, 1.1f, 0), new Vector3(1, 2.2f, 30), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Wall West", new Vector3(-15.5f, 1.1f, 0), new Vector3(1, 2.2f, 30), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Wall North Left", new Vector3(-8.75f, 1.1f, 15.5f), new Vector3(14.5f, 2.2f, 1), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Wall North Right", new Vector3(8.75f, 1.1f, 15.5f), new Vector3(14.5f, 2.2f, 1), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Gate Arch", new Vector3(0, 3.6f, 15.5f), new Vector3(4.6f, 0.8f, 1.2f), stone, arena);
            b.Primitive(PrimitiveType.Cube, "Gate Post Left", new Vector3(-2, 1.6f, 15.5f), new Vector3(0.6f, 3.2f, 1.2f), stone, arena);
            b.Primitive(PrimitiveType.Cube, "Gate Post Right", new Vector3(2, 1.6f, 15.5f), new Vector3(0.6f, 3.2f, 1.2f), stone, arena);
            b.Primitive(PrimitiveType.Cube, "Gate", new Vector3(0, 1.6f, 15.5f), new Vector3(3.4f, 3.2f, 0.4f), iron);

            // The pen behind the gate, where the waves wait.
            b.Primitive(PrimitiveType.Cube, "Pen Floor", new Vector3(0, -0.5f, 20), new Vector3(9, 1, 8), sand, arena);
            b.Primitive(PrimitiveType.Cube, "Pen Wall Back", new Vector3(0, 1.1f, 24.5f), new Vector3(10, 2.2f, 1), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Pen Wall Left", new Vector3(-5, 1.1f, 20), new Vector3(1, 2.2f, 8), wall, arena);
            b.Primitive(PrimitiveType.Cube, "Pen Wall Right", new Vector3(5, 1.1f, 20), new Vector3(1, 2.2f, 8), wall, arena);

            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(i % 2 == 0 ? -7 : 7, 0, i < 2 ? -7 : 7);
                b.Primitive(PrimitiveType.Cylinder, "Pillar " + (i + 1), at + new Vector3(0, 1.5f, 0), new Vector3(1.4f, 1.5f, 1.4f), stone, arena);
                b.Primitive(PrimitiveType.Cube, "Torch " + (i + 1), at + new Vector3(0, 3.15f, 0), new Vector3(0.35f, 0.3f, 0.35f), fire, arena, keepCollider: false);
                var torch = new GameObject("Torch Light " + (i + 1)).AddComponent<Light>();
                torch.transform.SetParent(arena, false);
                torch.transform.position = at + new Vector3(0, 3.6f, 0);
                torch.type = LightType.Point;
                torch.color = new Color(1f, 0.62f, 0.3f);
                torch.range = 11;
                torch.intensity = 1.6f;
            }
            for (int i = 0; i < 3; i++)
            {
                var flag = b.Primitive(PrimitiveType.Cube, "Banner " + (i + 1), new Vector3(-8 + 8 * i, 2.2f, -15f), new Vector3(1.6f, 2.4f, 0.05f), banner, arena, keepCollider: false);
                flag.transform.localRotation = Quaternion.identity;
            }

            // ---- the player: sword, shield and a spark wand
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0, 0, -9);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.4f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.stepOffset = 0.3f;
            player.AddComponent<StrandCharacter>();
            Stats(player, 100);
            HealthBar(player, 2.25f, new Vector2(1f, 0.12f));
            var heroColor = b.Material("Player", new Color(0.655f, 0.545f, 0.98f));
            b.Primitive(PrimitiveType.Capsule, "Player Body", new Vector3(0, 0.9f, 0), new Vector3(0.75f, 0.9f, 0.75f), heroColor, player.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Player Visor", new Vector3(0, 1.45f, 0.3f), new Vector3(0.5f, 0.16f, 0.16f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), player.transform, keepCollider: false);
            var sword = Pivot("Sword Pivot", player.transform, new Vector3(0.45f, 1.05f, 0.15f));
            b.Primitive(PrimitiveType.Cube, "Sword Blade", new Vector3(0, 0, 0.6f), new Vector3(0.07f, 0.12f, 1f), steel, sword, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Sword Guard", new Vector3(0, 0, 0.08f), new Vector3(0.3f, 0.07f, 0.07f), wood, sword, keepCollider: false);
            var shield = b.Primitive(PrimitiveType.Cube, "Shield", new Vector3(-0.42f, 0.95f, 0.28f), new Vector3(0.55f, 0.7f, 0.08f), banner, player.transform, keepCollider: false);
            var melee = player.AddComponent<StrandMelee>();
            melee.Weapon = sword;
            melee.Shield = shield.transform;
            melee.Settings.ParryWindow = 0.22;

            var wand = new GameObject("Spark Wand");
            wand.transform.SetParent(player.transform, false);
            wand.transform.localPosition = new Vector3(0.3f, 1.25f, 0.45f);
            b.Primitive(PrimitiveType.Cylinder, "Wand Tip", Vector3.zero, new Vector3(0.08f, 0.04f, 0.08f), b.Material("Spark", new Color(0.5f, 0.85f, 1f), 2f), wand.transform, keepCollider: false);
            var gun = wand.AddComponent<StrandGun>();
            gun.FireInput = "<Keyboard>/f|<Gamepad>/rightTrigger";
            gun.ReloadInput = "<Keyboard>/r|<Gamepad>/buttonNorth";
            gun.Aim = GunAim.Muzzle;
            gun.Tracers = false;
            var s = gun.Settings;
            s.Damage = 12;
            s.FireRate = 3;
            s.Magazine = 4;
            s.InfiniteReserve = true;
            s.ReloadSeconds = 1.4;
            s.Spread = 0;
            s.ProjectileSpeed = 26;
            s.Range = 30;
            s.Force = 3;
            s.Kind = "magic";

            // ---- the waves, waiting in the pen behind the gate
            var goblinColor = b.Material("Goblin", new Color(0.42f, 0.66f, 0.3f));
            Goblin(b, "Goblin 1", new Vector3(-1.5f, 0, 18), goblinColor, iron);
            Goblin(b, "Goblin 2", new Vector3(1.5f, 0, 18), goblinColor, iron);
            Goblin(b, "Goblin 3", new Vector3(-1.2f, 0, 21.5f), goblinColor, iron);
            Brute(b, "Brute", new Vector3(1.5f, 0, 21.5f), b.Material("Brute", new Color(0.62f, 0.32f, 0.26f)), wood, iron);

            // ---- the crossbow tower
            var tower = new GameObject("Tower");
            tower.transform.SetPositionAndRotation(new Vector3(10, 0, 3), Quaternion.Euler(0, -90, 0));
            Stats(tower, 40);
            HealthBar(tower, 2.6f, new Vector2(1.1f, 0.12f));
            b.Primitive(PrimitiveType.Cylinder, "Tower Base", new Vector3(0, 0.8f, 0), new Vector3(1.3f, 0.8f, 1.3f), stone, tower.transform);
            b.Primitive(PrimitiveType.Cube, "Tower Top", new Vector3(0, 1.7f, 0), new Vector3(1.1f, 0.2f, 1.1f), wood, tower.transform, keepCollider: false);
            var crossbow = new GameObject("Crossbow");
            crossbow.transform.SetParent(tower.transform, false);
            crossbow.transform.localPosition = new Vector3(0, 2.05f, 0);
            b.Primitive(PrimitiveType.Cube, "Crossbow Stock", new Vector3(0, 0, 0.1f), new Vector3(0.12f, 0.12f, 0.8f), wood, crossbow.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Crossbow Bow", new Vector3(0, 0, 0.45f), new Vector3(0.9f, 0.06f, 0.06f), iron, crossbow.transform, keepCollider: false);
            var bow = crossbow.AddComponent<StrandGun>();
            bow.PlayerControlled = false;
            bow.Aim = GunAim.Muzzle;
            bow.Tracers = false;
            var bs = bow.Settings;
            bs.Damage = 8;
            bs.FireRate = 1;
            bs.Magazine = 0;
            bs.InfiniteReserve = true;
            bs.Spread = 2;
            bs.ProjectileSpeed = 18;
            bs.Range = 40;
            bs.Kind = "bolt";

            // ---- the camera
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = sky;
                mainCamera.fieldOfView = 55;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 10;
                follow.Pitch = 38;
                // The right mouse button blocks here, so the middle one turns the camera.
                var so = new SerializedObject(follow);
                so.FindProperty("mouseOrbitButton").stringValue = "<Mouse>/middleButton";
                so.ApplyModifiedPropertiesWithoutUndo();
                mainCamera.transform.SetPositionAndRotation(new Vector3(0, 7.6f, -16.8f), Quaternion.Euler(38, 0, 0));
            }

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            // ---- Events
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Arena Trial demo created at " + Scene + ". Press Play and survive two waves.");
        }

        static void Goblin(DemoBuilder b, string name, Vector3 at, Material skin, Material blade)
        {
            var go = Fighter(name, at, 1.3f, 0.35f);
            Stats(go, 30);
            HealthBar(go, 1.75f, new Vector2(0.8f, 0.1f));
            b.Primitive(PrimitiveType.Capsule, name + " Body", new Vector3(0, 0.65f, 0), new Vector3(0.7f, 0.65f, 0.7f), skin, go.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Ears", new Vector3(0, 1.1f, 0), new Vector3(0.95f, 0.12f, 0.08f), skin, go.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Eyes", new Vector3(0, 1.0f, 0.3f), new Vector3(0.35f, 0.08f, 0.08f), b.Material("Goblin Eyes", new Color(1f, 0.9f, 0.2f), 1.5f), go.transform, keepCollider: false);
            var dagger = Pivot(name + " Dagger", go.transform, new Vector3(0.35f, 0.75f, 0.1f));
            b.Primitive(PrimitiveType.Cube, name + " Dagger Blade", new Vector3(0, 0, 0.35f), new Vector3(0.06f, 0.08f, 0.55f), blade, dagger, keepCollider: false);
            var melee = go.AddComponent<StrandMelee>();
            melee.PlayerControlled = false;
            melee.Weapon = dagger;
            melee.Settings.Attacks.Clear();
            melee.Settings.Attacks.Add(new MeleeAttack { Name = "Stab", Damage = 8, Windup = 0.4, Active = 0.12, Recovery = 0.5, Reach = 1.5, Arc = 90, Force = 1, Stagger = 0.3 });
            melee.Settings.Attacks.Add(new MeleeAttack { Name = "Slash", Damage = 10, Windup = 0.45, Active = 0.14, Recovery = 0.6, Reach = 1.6, Arc = 110, Force = 2, Stagger = 0.35 });
        }

        static void Brute(DemoBuilder b, string name, Vector3 at, Material skin, Material club, Material plate)
        {
            var go = Fighter(name, at, 2.3f, 0.55f);
            var stats = Stats(go, 90);
            stats.Stats.Add(new StrandStats.StatEntry { id = "defense", value = 20 });
            HealthBar(go, 2.8f, new Vector2(1.4f, 0.14f));
            b.Primitive(PrimitiveType.Capsule, name + " Body", new Vector3(0, 1.15f, 0), new Vector3(1.1f, 1.15f, 1.1f), skin, go.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Helmet", new Vector3(0, 2.1f, 0), new Vector3(0.7f, 0.3f, 0.7f), plate, go.transform, keepCollider: false);
            var pivot = Pivot(name + " Club", go.transform, new Vector3(0.65f, 1.4f, 0.1f));
            b.Primitive(PrimitiveType.Cylinder, name + " Club Head", new Vector3(0, 0, 0.75f), new Vector3(0.28f, 0.45f, 0.28f), club, pivot, keepCollider: false).transform.localRotation = Quaternion.Euler(90, 0, 0);
            var shield = b.Primitive(PrimitiveType.Cube, name + " Shield", new Vector3(-0.6f, 1.3f, 0.45f), new Vector3(0.9f, 1.1f, 0.1f), plate, go.transform, keepCollider: false);
            var melee = go.AddComponent<StrandMelee>();
            melee.PlayerControlled = false;
            melee.Weapon = pivot;
            melee.Shield = shield.transform;
            var s = melee.Settings;
            s.BlockReduction = 85;
            s.ParryWindow = 0.25;
            s.ParryStagger = 1.2;
            s.Attacks.Clear();
            s.Attacks.Add(new MeleeAttack { Name = "Smash", Damage = 22, Windup = 0.75, Active = 0.18, Recovery = 0.8, Reach = 2.3, Arc = 130, Force = 8, Stagger = 0.8 });
            s.Attacks.Add(new MeleeAttack { Name = "Sweep", Damage = 16, Windup = 0.6, Active = 0.2, Recovery = 0.7, Reach = 2.4, Arc = 180, Force = 6, Stagger = 0.6 });
        }

        static GameObject Fighter(string name, Vector3 at, float height, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 180, 0));
            var controller = go.AddComponent<CharacterController>();
            controller.height = height;
            controller.radius = radius;
            controller.center = new Vector3(0, height / 2f, 0);
            controller.stepOffset = 0.25f;
            return go;
        }

        static StrandStats Stats(GameObject go, float health)
        {
            var stats = go.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry { id = "max-health", value = health });
            return stats;
        }

        static void HealthBar(GameObject go, float height, Vector2 size)
        {
            var bar = go.AddComponent<StrandHealthBar>();
            var so = new SerializedObject(bar);
            so.FindProperty("height").floatValue = height;
            so.FindProperty("size").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Pivot(string name, Transform parent, Vector3 at)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = at;
            return pivot;
        }

        // ---- sounds, synthesized so the package ships no audio files

        static float[] Tone(float seconds, Func<float, float> pitch, Func<float, float> envelope, float volume, float noise = 0f, int seed = 1)
        {
            var samples = new float[(int)(Rate * seconds)];
            var random = new System.Random(seed);
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)samples.Length;
                phase += 2 * Math.PI * pitch(t) / Rate;
                float n = noise > 0 ? (float)(random.NextDouble() * 2 - 1) * noise : 0f;
                samples[i] = ((float)Math.Sin(phase) * (1 - noise) + n) * volume * envelope(t);
            }
            return samples;
        }

        static float[] Swish() => Tone(0.18f, t => Mathf.Lerp(700, 260, t), t => Mathf.Sin(t * Mathf.PI), 0.35f, 0.85f, 11);
        static float[] Clang() => Tone(0.35f, t => 1240 + 30 * Mathf.Sin(t * 90f), t => Mathf.Min(1f, t * 80f) * (1 - t) * (1 - t), 0.3f, 0.25f, 13);
        static float[] Parry() => Tone(0.45f, t => t < 0.2f ? 1568 : 2093, t => Mathf.Min(1f, t * 60f) * (1 - t), 0.3f, 0.1f, 17);
        static float[] Poof() => Tone(0.35f, t => Mathf.Lerp(300, 90, t), t => Mathf.Min(1f, t * 30f) * (1 - t), 0.45f, 0.7f, 19);
        static float[] Horn() => Tone(1.1f, t => t < 0.45f ? 196 : 262, t => Mathf.Min(1f, t * 10f) * Mathf.Min(1f, (1 - t) * 5f), 0.3f, 0.05f, 23);
        static float[] Recharge() => Tone(0.5f, t => Mathf.Lerp(300, 1200, t), t => Mathf.Min(1f, t * 20f) * (1 - t * 0.5f), 0.15f);
        static float[] Defeat() => Tone(1.2f, t => Mathf.Lerp(330, 110, t), t => Mathf.Min(1f, t * 20f) * (1 - t), 0.35f, 0.1f, 29);
    }
}
