#nullable enable
using System;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Behavior.Demo
{
    /// <summary>
    /// Behavior demo "The Night Watch": steal an idol from a courtyard. A guard patrols with states
    /// (patrol, investigate, chase, search, caught), sees with a field of view blocked by crates, and hears
    /// the player's whistle and the hens, who flee from the player and cluck.
    /// Events: Editor/Demo/Data/night-watch.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoNightWatch
    {
        const string Id = "night-watch";
        const string Folder = DemoLayout.Root + "/5 Behavior";
        const string Scene = DemoLayout.Scenes + "/5 Behavior - The Night Watch.unity";
        const string Data = "Packages/com.helixstudios.strand.behavior/Editor/Demo/Data/night-watch.json";
        const float SightRange = 9f;
        const float FieldOfView = 100f;
        const int Rate = 44100;

        static DemoNightWatch() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Behavior: The Night Watch", false, 6)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "bot",
                TitleEn = "Behavior: The Night Watch",
                TitleEs = "Behavior: La guardia nocturna",
                SummaryEn = "Steal an idol from a guarded courtyard. The guard has states (patrol, investigate, chase, search), sees with a field of view that crates block, and hears your whistle and the hens, who flee from you and cluck.",
                SummaryEs = "Robá un ídolo de un patio vigilado. El guardia tiene estados (patrulla, investiga, persigue, busca), ve con un campo de visión que tapan los cajones, y escucha tu silbido y a las gallinas, que huyen de vos y cacarean.",
                ControlsEn = "**WASD** moves · **Q** whistles to lure the guard · **R** restarts",
                ControlsEs = "**WASD** mueve · **Q** silba para atraer al guardia · **R** reinicia",
                ScenePath = Scene,
                Select = "Guard",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "behavior.state.on-enter@1", "behavior.state.set@1", "behavior.sense.on-see@1", "behavior.sense.on-lose-sight@1",
                "behavior.sense.on-hear@1", "behavior.sense.make-noise@1", "behavior.move.patrol@1", "behavior.move.to@1",
                "behavior.sense.last-seen@1", "behavior.decide.best@1", "behavior.move.flee@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();

            // ---- night
            var moon = GameObject.Find("Directional Light");
            if (moon != null)
            {
                moon.name = "Moonlight";
                moon.transform.rotation = Quaternion.Euler(55, -40, 0);
                var light = moon.GetComponent<Light>();
                if (light != null)
                {
                    light.color = new Color(0.6f, 0.7f, 1f);
                    light.intensity = 0.5f;
                }
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.2f, 0.22f, 0.32f);
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.transform.position = new Vector3(0, 25, -15);
                mainCamera.transform.rotation = Quaternion.Euler(62, 0, 0);
                mainCamera.fieldOfView = 50;
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0.04f, 0.05f, 0.1f);
            }

            // ---- assets
            b.Sound("Whistle", Whistle());
            b.Sound("Cluck", Cluck());
            b.Sound("Alarm", Alarm());
            b.Sound("Caught", DemoAudio.Hurt());
            b.Sound("Pickup", DemoAudio.Pickup());
            b.Sound("Fanfare", DemoAudio.Fanfare());
            b.Globals("Night Watch", DemoBuilder.Bool("has_idol"));

            var floor = b.Material("Courtyard", new Color(0.24f, 0.25f, 0.3f));
            var stone = b.Material("Wall", new Color(0.42f, 0.42f, 0.48f));
            var wood = b.Material("Crate", new Color(0.5f, 0.35f, 0.2f));
            var flame = b.Material("Flame", new Color(1f, 0.6f, 0.2f), 3f);

            // ---- the courtyard
            var world = new GameObject("Courtyard").transform;
            b.Primitive(PrimitiveType.Plane, "Ground", new Vector3(0, 0, 1), new Vector3(4, 1, 4), floor, world);
            void Wall(string name, Vector3 at, Vector3 size) => b.Primitive(PrimitiveType.Cube, name, at, size, stone, world);
            Wall("Wall North", new Vector3(0, 1.2f, 14.3f), new Vector3(29.2f, 2.4f, 0.6f));
            Wall("Wall West", new Vector3(-14.3f, 1.2f, 1), new Vector3(0.6f, 2.4f, 26.6f));
            Wall("Wall East", new Vector3(14.3f, 1.2f, 1), new Vector3(0.6f, 2.4f, 26.6f));
            Wall("Wall South West", new Vector3(-8.15f, 1.2f, -12.3f), new Vector3(12.3f, 2.4f, 0.6f));
            Wall("Wall South East", new Vector3(8.15f, 1.2f, -12.3f), new Vector3(12.3f, 2.4f, 0.6f));
            Wall("Gate Post West", new Vector3(-2.2f, 1.6f, -12.3f), new Vector3(0.8f, 3.2f, 0.8f));
            Wall("Gate Post East", new Vector3(2.2f, 1.6f, -12.3f), new Vector3(0.8f, 3.2f, 0.8f));

            var crates = new GameObject("Crates").transform;
            crates.SetParent(world, false);
            var crateSpots = new[] { new Vector3(-5, 0, -1), new Vector3(5, 0, -1), new Vector3(0, 0, 3.5f), new Vector3(-5, 0, 6.5f), new Vector3(5, 0, 6.5f) };
            for (int i = 0; i < crateSpots.Length; i++)
            {
                var crate = b.Primitive(PrimitiveType.Cube, "Crate " + (i + 1), crateSpots[i] + new Vector3(0, 0.9f, 0), new Vector3(1.8f, 1.8f, 1.8f), wood, crates);
                crate.transform.rotation = Quaternion.Euler(0, 12 * i, 0);
            }

            Torch(b, world, "Torch Gate West", new Vector3(-2.2f, 3.4f, -12.3f), flame);
            Torch(b, world, "Torch Gate East", new Vector3(2.2f, 3.4f, -12.3f), flame);
            Torch(b, world, "Torch North West", new Vector3(-13.6f, 2.6f, 13.6f), flame);
            Torch(b, world, "Torch North East", new Vector3(13.6f, 2.6f, 13.6f), flame);

            // ---- the altar and the idol
            b.Primitive(PrimitiveType.Cylinder, "Altar", new Vector3(0, 0.5f, 12), new Vector3(1.4f, 0.5f, 1.4f), stone, world);
            var idol = new GameObject("Idol");
            idol.transform.position = new Vector3(0, 0, 12);
            var pickup = idol.AddComponent<SphereCollider>();
            pickup.isTrigger = true;
            pickup.radius = 1.4f;
            pickup.center = new Vector3(0, 1, 0);
            var gem = b.Primitive(PrimitiveType.Sphere, "Idol Gem", new Vector3(0, 1.35f, 0), new Vector3(0.45f, 0.6f, 0.45f), b.Material("Gold", new Color(1f, 0.78f, 0.25f), 1.5f), idol.transform, keepCollider: false);
            var glow = new GameObject("Idol Glow").AddComponent<Light>();
            glow.transform.SetParent(gem.transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.8f, 0.35f);
            glow.range = 4;
            glow.intensity = 1.5f;

            var wayOut = new GameObject("Way Out");
            wayOut.transform.position = new Vector3(0, 0, -13.6f);
            var exit = wayOut.AddComponent<BoxCollider>();
            exit.isTrigger = true;
            exit.center = new Vector3(0, 1.5f, 0);
            exit.size = new Vector3(3.6f, 3, 2);

            // ---- the player
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0, 0, -10);
            var controller = player.AddComponent<CharacterController>();
            controller.center = new Vector3(0, 1, 0);
            controller.height = 2;
            controller.radius = 0.45f;
            b.Primitive(PrimitiveType.Capsule, "Player Body", new Vector3(0, 1, 0), Vector3.one, b.Material("Player", new Color(0.655f, 0.545f, 0.98f)), player.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Player Visor", new Vector3(0, 1.45f, 0.42f), new Vector3(0.6f, 0.18f, 0.2f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), player.transform, keepCollider: false);

            // ---- the guard and its route
            var route = new GameObject("Guard Route");
            route.AddComponent<StrandRoute>();
            var stops = new[] { new Vector3(-10, 0, -6), new Vector3(10, 0, -6), new Vector3(10, 0, 10), new Vector3(-10, 0, 10) };
            for (int i = 0; i < stops.Length; i++)
            {
                var stop = new GameObject("Stop " + (i + 1)).transform;
                stop.SetParent(route.transform, false);
                stop.position = stops[i];
            }

            var guard = new GameObject("Guard");
            guard.transform.position = new Vector3(10, 0, 10);
            guard.transform.rotation = Quaternion.Euler(0, -90, 0);
            var guardController = guard.AddComponent<CharacterController>();
            guardController.center = new Vector3(0, 1, 0);
            guardController.height = 2;
            guardController.radius = 0.4f;
            var agent = guard.AddComponent<StrandAgent>();
            agent.StartState = "patrol";
            agent.SightRange = SightRange;
            agent.FieldOfView = FieldOfView;
            agent.EyeHeight = 1.6f;
            agent.ShowState = true;
            b.Primitive(PrimitiveType.Capsule, "Guard Body", new Vector3(0, 1, 0), Vector3.one, b.Material("Guard", new Color(0.2f, 0.3f, 0.55f)), guard.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cylinder, "Guard Helmet", new Vector3(0, 1.85f, 0), new Vector3(0.7f, 0.12f, 0.7f), stone, guard.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Sphere, "Guard Mood", new Vector3(0, 2.45f, 0), Vector3.one * 0.32f, b.Material("Mood", new Color(0.29f, 0.87f, 0.5f)), guard.transform, keepCollider: false);
            var lantern = b.Primitive(PrimitiveType.Cube, "Lantern", new Vector3(0.45f, 1.2f, 0.35f), new Vector3(0.2f, 0.28f, 0.2f), flame, guard.transform, keepCollider: false);
            var lanternLight = new GameObject("Lantern Light").AddComponent<Light>();
            lanternLight.transform.SetParent(lantern.transform, false);
            lanternLight.type = LightType.Point;
            lanternLight.color = new Color(1f, 0.75f, 0.4f);
            lanternLight.range = 7;
            lanternLight.intensity = 2;

            var vision = new GameObject("Guard Vision");
            vision.transform.SetParent(guard.transform, false);
            vision.transform.localPosition = new Vector3(0, 0.03f, 0);
            vision.AddComponent<MeshFilter>().sharedMesh = Fan(b.Sub("Meshes") + "/Vision Cone.asset", SightRange, FieldOfView, 32);
            var visionRenderer = vision.AddComponent<MeshRenderer>();
            visionRenderer.sharedMaterial = b.Material("Vision", new Color(0.42f, 0.38f, 0.16f), 0.6f);
            visionRenderer.shadowCastingMode = ShadowCastingMode.Off;
            visionRenderer.receiveShadows = false;

            // ---- hens
            var white = b.Material("Hen", new Color(0.95f, 0.93f, 0.88f));
            var red = b.Material("Comb", new Color(0.85f, 0.2f, 0.2f));
            var orange = b.Material("Beak", new Color(1f, 0.6f, 0.15f));
            var henSpots = new[] { new Vector3(-2, 0, 1), new Vector3(2, 0, 0), new Vector3(0, 0, -2.5f) };
            for (int i = 0; i < henSpots.Length; i++)
            {
                var hen = new GameObject("Hen " + (i + 1));
                hen.transform.position = henSpots[i];
                hen.transform.rotation = Quaternion.Euler(0, 70 * i, 0);
                var henController = hen.AddComponent<CharacterController>();
                henController.center = new Vector3(0, 0.3f, 0);
                henController.height = 0.6f;
                henController.radius = 0.25f;
                henController.stepOffset = 0.2f;
                b.Primitive(PrimitiveType.Sphere, "Hen Body", new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.45f, 0.6f), white, hen.transform, keepCollider: false);
                b.Primitive(PrimitiveType.Sphere, "Hen Head", new Vector3(0, 0.6f, 0.22f), Vector3.one * 0.28f, white, hen.transform, keepCollider: false);
                b.Primitive(PrimitiveType.Cube, "Hen Comb", new Vector3(0, 0.76f, 0.22f), new Vector3(0.05f, 0.1f, 0.14f), red, hen.transform, keepCollider: false);
                b.Primitive(PrimitiveType.Cube, "Hen Beak", new Vector3(0, 0.6f, 0.38f), new Vector3(0.08f, 0.06f, 0.1f), orange, hen.transform, keepCollider: false);
            }

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            // ---- Events
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = guard;
            EditorGUIUtility.PingObject(guard);
            Debug.Log("[Strand] The Night Watch demo created at " + Scene + ". Press Play: steal the idol at the far end and get out unseen.");
        }

        static void Torch(DemoBuilder b, Transform parent, string name, Vector3 at, Material flame)
        {
            var torch = b.Primitive(PrimitiveType.Cube, name, at, Vector3.one * 0.25f, flame, parent, keepCollider: false);
            var light = new GameObject(name + " Light").AddComponent<Light>();
            light.transform.SetParent(torch.transform, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.3f);
            light.range = 8;
            light.intensity = 1.6f;
        }

        /// <summary>A flat fan on the ground showing the guard's sight: <paramref name="angle"/> degrees, <paramref name="radius"/> meters.</summary>
        static Mesh Fan(string path, float radius, float angle, int segments)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Vision Cone" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            for (int i = 0; i <= segments; i++)
            {
                float a = (-angle / 2 + angle * i / segments) * Mathf.Deg2Rad;
                vertices[i + 1] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ---- sounds, synthesized so the package ships no audio files

        static float[] Whistle()
        {
            var samples = new float[(int)(Rate * 0.55f)];
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)samples.Length;
                float pitch = t < 0.45f ? Mathf.Lerp(1500, 2300, t / 0.45f) : Mathf.Lerp(2300, 1700, (t - 0.45f) / 0.55f);
                phase += 2 * Math.PI * pitch / Rate;
                float envelope = Mathf.Min(1f, t * 20f) * Mathf.Min(1f, (1 - t) * 8f);
                samples[i] = (float)Math.Sin(phase) * 0.3f * envelope;
            }
            return samples;
        }

        static float[] Cluck()
        {
            var samples = new float[(int)(Rate * 0.4f)];
            var random = new System.Random(11);
            for (int k = 0; k < 3; k++)
            {
                int start = (int)(Rate * (0.02f + 0.12f * k));
                int length = (int)(Rate * 0.07f);
                double phase = 0;
                for (int i = 0; i < length && start + i < samples.Length; i++)
                {
                    float t = i / (float)length;
                    phase += 2 * Math.PI * Mathf.Lerp(900 - 120 * k, 500, t) / Rate;
                    float envelope = Mathf.Min(1f, t * 30f) * (1 - t);
                    float noise = (float)(random.NextDouble() * 2 - 1) * 0.25f;
                    samples[start + i] += ((float)Math.Sin(phase) * 0.35f + noise * 0.4f) * envelope;
                }
            }
            return samples;
        }

        static float[] Alarm()
        {
            var samples = new float[(int)(Rate * 0.6f)];
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)samples.Length;
                float pitch = (int)(t * 4) % 2 == 0 ? 880 : 660;
                phase += 2 * Math.PI * pitch / Rate;
                float envelope = Mathf.Min(1f, t * 40f) * Mathf.Min(1f, (1 - t) * 6f);
                samples[i] = Mathf.Sign((float)Math.Sin(phase)) * 0.12f * envelope;
            }
            return samples;
        }
    }
}
