#nullable enable
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
#if STRAND_UGUI
using UnityEngine.UI;
#endif

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Advanced: Nebula Run, a vertical space shooter. Lasers, enemies, explosions and power-ups are
    /// prefabs with their own Events; a spawner sends waves, the game levels up every 20 seconds and
    /// keeps a saved high score. Events: Editor/Demos/Data/shooter.json.
    /// </summary>
    internal static class DemoShooter
    {
        const string Folder = DemoLayout.Root + "/3 Advanced";
        const string Scene = DemoLayout.Scenes + "/3 Advanced - Nebula Run.unity";

        public static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = "shooter",
                Level = "advanced",
                Icon = "rocket",
                TitleEn = "Advanced: Nebula Run",
                TitleEs = "Avanzado: Nebula Run",
                SummaryEn = "A vertical space shooter: waves of enemies, lasers, explosions, a power-up, lives, levels and a saved high score. Every bullet and enemy is a prefab with its own Events.",
                SummaryEs = "Un shooter espacial vertical: oleadas de enemigos, láseres, explosiones, un power-up, vidas, niveles y récord guardado. Cada bala y cada enemigo es un prefab con sus propios Events.",
                ControlsEn = "**Arrows** or **WASD** move · hold **Space** to fire · **Enter** plays again",
                ControlsEs = "**Flechas** o **WASD** mueven · mantené **Espacio** para disparar · **Enter** juega de nuevo",
                ScenePath = Scene,
                Select = "Ship",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "topic:recipe-shooter-bullets", "unity.gameobject.spawn@1", "unity.transform.keep-moving@1", "input.move.with-input@1",
                "input.button.is-held@1", "unity.physics.on-trigger-enter@1", "unity.random.chance@1", "topic:reentry", "topic:self-and-target",
            });
            foreach (var e in DemoData.Load("shooter.json")) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            var camera = Camera.main;
            if (camera != null)
            {
                camera.orthographic = true;
                camera.orthographicSize = 6f;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.transform.rotation = Quaternion.identity;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = StrandEditorStyles.Hex("#05040C");
            }
            var sun = GameObject.Find("Directional Light");
            if (sun != null) sun.transform.rotation = Quaternion.Euler(20, -15, 0);

            b.Sound("Laser", DemoAudio.Laser());
            b.Sound("Enemy Shot", DemoAudio.EnemyShot());
            b.Sound("Explosion", DemoAudio.Explosion());
            b.Sound("Hit", DemoAudio.Hit());
            b.Sound("Power Up", DemoAudio.PowerUp());
            b.Sound("Hurt", DemoAudio.Hurt());
            b.Globals("Nebula Run Globals",
                DemoBuilder.Number("score"), DemoBuilder.Number("hiScore"), DemoBuilder.Number("lives", 3),
                DemoBuilder.Number("level", 1), DemoBuilder.Number("power"), DemoBuilder.Bool("gameOver"));

            var events = DemoData.Load("shooter.json");
            var sources = new Dictionary<string, GameObject>();
            GameObject? Source(string name) => sources.TryGetValue(name, out var go) ? go : null;
            void SavePrefab(GameObject go)
            {
                sources[go.name] = go;
                DemoData.Attach(events, Source, Folder, name => name == go.name);
                b.Prefab(go);
            }

            // Prefabs that others spawn come first, so the Events that spawn them find them.
            var laser = Body(b.Primitive(PrimitiveType.Cube, "Laser", Vector3.zero, new Vector3(0.12f, 0.55f, 0.12f), b.Material("Laser", Hex("#67E8F9"), 2f)));
            SavePrefab(laser);
            var shot = Body(b.Primitive(PrimitiveType.Sphere, "Enemy Shot", Vector3.zero, Vector3.one * 0.3f, b.Material("Enemy Shot", Hex("#FB7185"), 2f)));
            SavePrefab(shot);
            var explosion = b.Primitive(PrimitiveType.Sphere, "Explosion", Vector3.zero, Vector3.one * 0.7f, b.Material("Explosion", Hex("#FDE047"), 2.5f), keepCollider: false);
            SavePrefab(explosion);
            var power = Body(b.Primitive(PrimitiveType.Cube, "Power Up", Vector3.zero, Vector3.one * 0.5f, b.Material("Power Up", Hex("#34D399"), 1.5f)));
            b.Primitive(PrimitiveType.Sphere, "Core", Vector3.zero, Vector3.one * 0.75f, b.Material("Power Core", Hex("#ECFDF5"), 2f), power.transform, keepCollider: false);
            SavePrefab(power);

            var dark = b.Material("Enemy Wing", Hex("#3B1E3A"));
            var eye = b.Material("Enemy Eye", Hex("#FEF08A"), 2f);

            var drone = Enemy(b.Primitive(PrimitiveType.Sphere, "Enemy Drone", Vector3.zero, Vector3.one * 0.8f, b.Material("Enemy Drone", Hex("#F87171"))), hp: 1, points: 100);
            Part(b, PrimitiveType.Cube, "Wing L", drone, new Vector3(-0.7f, 0.1f, 0), new Vector3(0.8f, 0.18f, 0.35f), dark, 15);
            Part(b, PrimitiveType.Cube, "Wing R", drone, new Vector3(0.7f, 0.1f, 0), new Vector3(0.8f, 0.18f, 0.35f), dark, -15);
            Part(b, PrimitiveType.Sphere, "Eye", drone, new Vector3(0, -0.2f, -0.38f), Vector3.one * 0.32f, eye);
            SavePrefab(drone);

            var zigzag = Enemy(b.Primitive(PrimitiveType.Cube, "Enemy Zigzag", Vector3.zero, Vector3.one * 0.7f, b.Material("Enemy Zigzag", Hex("#F5B040"))), hp: 2, points: 200);
            Part(b, PrimitiveType.Cube, "Fin L", zigzag, new Vector3(-0.65f, 0.25f, 0), new Vector3(0.3f, 0.9f, 0.3f), dark, 35);
            Part(b, PrimitiveType.Cube, "Fin R", zigzag, new Vector3(0.65f, 0.25f, 0), new Vector3(0.3f, 0.9f, 0.3f), dark, -35);
            Part(b, PrimitiveType.Sphere, "Eye", zigzag, new Vector3(0, -0.1f, -0.52f), Vector3.one * 0.38f, eye);
            SavePrefab(zigzag);

            var heavy = Enemy(b.Primitive(PrimitiveType.Sphere, "Enemy Heavy", Vector3.zero, Vector3.one * 1.3f, b.Material("Enemy Heavy", Hex("#F472B6"))), hp: 5, points: 500);
            Part(b, PrimitiveType.Cube, "Armor", heavy, new Vector3(0, 0.12f, 0), new Vector3(1.5f, 0.3f, 0.6f), dark);
            Part(b, PrimitiveType.Cube, "Cannon", heavy, new Vector3(0, -0.55f, 0), new Vector3(0.22f, 0.45f, 0.22f), dark);
            Part(b, PrimitiveType.Sphere, "Eye", heavy, new Vector3(0, -0.1f, -0.42f), Vector3.one * 0.3f, eye);
            SavePrefab(heavy);

            // The background: two layers of stars, each two identical 12-unit tiles, so a layer can
            // scroll down 12 units and jump back without a seam.
            Stars(b, "Stars Far", 70, 10f, 0.05f, 0.09f, b.Material("Star Far", Hex("#7C6FB0"), 1.2f), 11);
            Stars(b, "Stars Near", 36, 6f, 0.09f, 0.15f, b.Material("Star Near", Hex("#E9E4FF"), 2f), 29);

            // The ship: a trigger on the root, the look in "Ship Body" (hidden while it blinks).
            var ship = new GameObject("Ship");
            ship.tag = "Player";
            ship.transform.position = new Vector3(0, -4.2f, 0);
            Kinematic(ship);
            var box = ship.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.1f, 1.0f, 1f);
            var body = new GameObject("Ship Body").transform;
            body.SetParent(ship.transform, false);
            var hull = b.Material("Ship Hull", Hex("#A78BFA"));
            var wing = b.Material("Ship Wing", Hex("#5B3FB0"));
            b.Primitive(PrimitiveType.Cube, "Hull", new Vector3(0, 0.05f, 0), new Vector3(0.42f, 1.1f, 0.4f), hull, body, keepCollider: false);
            b.Primitive(PrimitiveType.Sphere, "Cockpit", new Vector3(0, 0.2f, -0.2f), new Vector3(0.28f, 0.4f, 0.2f), b.Material("Cockpit", Hex("#E0F2FE"), 1.5f), body, keepCollider: false);
            var wings = b.Primitive(PrimitiveType.Cube, "Wings", new Vector3(0, -0.2f, 0), new Vector3(1.4f, 0.28f, 0.25f), wing, body, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Tip L", new Vector3(-0.68f, -0.05f, 0), new Vector3(0.12f, 0.45f, 0.2f), hull, body, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Tip R", new Vector3(0.68f, -0.05f, 0), new Vector3(0.12f, 0.45f, 0.2f), hull, body, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Engine", new Vector3(0, -0.6f, 0), new Vector3(0.26f, 0.18f, 0.26f), b.Material("Engine", Hex("#FDBA74"), 2.5f), body, keepCollider: false);
            wings.transform.SetAsFirstSibling();

            var spawner = new GameObject("Spawner");
            spawner.transform.position = new Vector3(0, 7.5f, 0);
            new GameObject("Game");

#if STRAND_UGUI
            var canvas = DemoUI.Canvas("HUD").transform;
            DemoUI.Label("Score Label", canvas, new Vector2(-470, 320), new Vector2(320, 40), "SCORE 0", 28, "#FFFFFF", TextAnchor.MiddleLeft, bold: true);
            DemoUI.Label("Hi Score Label", canvas, new Vector2(0, 320), new Vector2(320, 40), "HI 0", 24, "#A78BFA", bold: true);
            DemoUI.Label("Lives Label", canvas, new Vector2(470, 320), new Vector2(320, 40), "LIVES 3", 28, "#FFFFFF", TextAnchor.MiddleRight, bold: true);
            DemoUI.Label("Level Label", canvas, new Vector2(-470, 284), new Vector2(320, 32), "LEVEL 1", 20, "#C9C6DA", TextAnchor.MiddleLeft);
            DemoUI.Label("Power Label", canvas, new Vector2(470, 284), new Vector2(320, 32), "", 20, "#34D399", TextAnchor.MiddleRight, bold: true);

            var over = DemoUI.Fill("Game Over", canvas);
            DemoUI.Panel(over, "#05040CD0");
            var card = DemoUI.Rect("Game Over Card", over, Vector2.zero, new Vector2(560, 320));
            DemoUI.Panel(card, "#1D1A2E", DemoUI.Rounded);
            DemoUI.Label("Game Over Title", card, new Vector2(0, 90), new Vector2(520, 70), "GAME OVER", 52, "#F87171", bold: true);
            DemoUI.Label("Final Score", card, new Vector2(0, 10), new Vector2(520, 50), "Score 0", 34, bold: true);
            DemoUI.Label("Hint", card, new Vector2(0, -90), new Vector2(520, 40), "Press Enter to play again", 22, "#C9C6DA");
            over.localScale = new Vector3(0.9f, 0.9f, 1f);
#endif

            var named = new Dictionary<string, GameObject>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) named[t.name] = t.gameObject;
            DemoData.Attach(events, name => named.TryGetValue(name, out var go) ? go : null, Folder, name => !sources.ContainsKey(name));
#if STRAND_UGUI
            over.gameObject.SetActive(false);
#endif

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = ship;
            EditorGUIUtility.PingObject(ship);
            Debug.Log("[Strand] Space shooter demo created at " + Scene + ". Press Play: arrows or WASD move, hold Space to fire. The prefabs in " + Folder + "/Prefabs hold the Events of lasers, enemies and power-ups.");
        }

        static Color Hex(string hex) => StrandEditorStyles.Hex(hex);

        static void Kinematic(GameObject go)
        {
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        /// <summary>A moving object that triggers: a kinematic Rigidbody and a trigger collider on the root.</summary>
        static GameObject Body(GameObject go)
        {
            go.GetComponent<Collider>().isTrigger = true;
            Kinematic(go);
            return go;
        }

        static GameObject Enemy(GameObject go, int hp, int points)
        {
            Body(go);
            DemoBuilder.Locals(go, DemoBuilder.Number("hp", hp), DemoBuilder.Number("points", points));
            return go;
        }

        static void Part(DemoBuilder b, PrimitiveType type, string name, GameObject parent, Vector3 position, Vector3 size, Material material, float roll = 0)
        {
            // Parts are sized in world units, so they look the same whatever the root's scale is.
            var scale = parent.transform.localScale;
            var part = b.Primitive(type, name, new Vector3(position.x / scale.x, position.y / scale.y, position.z / scale.z),
                new Vector3(size.x / scale.x, size.y / scale.y, size.z / scale.z), material, parent.transform, keepCollider: false);
            part.transform.localRotation = Quaternion.Euler(0, 0, roll);
        }

        static void Stars(DemoBuilder b, string name, int count, float depth, float min, float max, Material material, int seed)
        {
            var layer = new GameObject(name).transform;
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float x = (float)(random.NextDouble() * 22 - 11);
                float y = (float)(random.NextDouble() * 12 - 6);
                float size = Mathf.Lerp(min, max, (float)random.NextDouble());
                for (int tile = 0; tile < 2; tile++)
                    b.Primitive(PrimitiveType.Cube, "Star", new Vector3(x, y + tile * 12, depth), Vector3.one * size, material, layer, keepCollider: false);
            }
        }
    }
}
