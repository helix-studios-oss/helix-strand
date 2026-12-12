#nullable enable
using System;
using Strand.Modules.Character;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Traversal.Demo
{
    /// <summary>
    /// Character and Traversal demo "Cloud Climb": a course of floating islands. Jump across stepping
    /// stones, ride a lift, climb a ladder, take a double-jump feather, catch a ledge and ride a zip line
    /// down to the cloud island. Coins, checkpoints and a fall back to the last one.
    /// Events: Editor/Demo/Data/cloud-climb.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCloudClimb
    {
        const string Id = "cloud-climb";
        const string Folder = DemoLayout.Root + "/6 Character";
        const string Scene = DemoLayout.Scenes + "/6 Character - Cloud Climb.unity";
        const string Data = "Packages/com.helixstudios.strand.traversal/Editor/Demo/Data/cloud-climb.json";
        const int Rate = 44100;

        static DemoCloudClimb() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Character: Cloud Climb", false, 7)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "mountain",
                TitleEn = "Character: Cloud Climb",
                TitleEs = "Character: Subida a las nubes",
                SummaryEn = "A course of floating islands for a Strand Character: stepping stones, a moving lift, a ladder, a double-jump feather, a ledge to catch and a zip line down to the cloud island. Coins, checkpoints, footsteps and landings, all with Events.",
                SummaryEs = "Un recorrido de islas flotantes para un Strand Character: piedras para saltar, un ascensor que se mueve, una escalera, una pluma de doble salto, un borde para agarrarse y una tirolesa hasta la isla de las nubes. Monedas, checkpoints, pasos y aterrizajes, todo con Events.",
                ControlsEn = "**WASD** moves · **Space** jumps (hold it to go higher) · **Shift** runs · **C** crouches · **Q** dashes · **right mouse** turns the camera · **R** restarts",
                ControlsEs = "**WASD** mueve · **Espacio** salta (mantenelo para subir más) · **Shift** corre · **C** agacha · **Q** dash · **botón derecho** gira la cámara · **R** reinicia",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "character.event.on-step@1", "character.event.on-jump@1", "character.event.on-land@1", "character.action.dash@1",
                "character.action.launch@1", "character.settings.jump@1", "character.action.teleport@1", "character.control.set-player@1",
                "traversal.event.on-start@1", "traversal.state.is@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();

            // ---- a sunny sky
            var sun = GameObject.Find("Directional Light");
            if (sun != null)
            {
                sun.name = "Sun";
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
                var light = sun.GetComponent<Light>();
                if (light != null)
                {
                    light.color = new Color(1f, 0.96f, 0.88f);
                    light.intensity = 1.15f;
                }
            }
            var sky = new Color(0.56f, 0.76f, 0.96f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.64f, 0.76f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 45;
            RenderSettings.fogEndDistance = 150;

            // ---- assets
            b.Sound("Step", Step());
            b.Sound("Jump", Jump());
            b.Sound("Thud", Thud());
            b.Sound("Grab", Grab());
            b.Sound("Zip", Zip());
            b.Sound("Boing", Boing());
            b.Sound("Coin", Coin());
            b.Sound("PowerUp", DemoAudio.PowerUp());
            b.Sound("Chime", DemoAudio.Chime());
            b.Sound("Fanfare", DemoAudio.Fanfare());
            b.Globals("Cloud Climb", DemoBuilder.Number("coins"), DemoBuilder.Number("checkpoint", 1), DemoBuilder.Bool("won"));

            var grass = b.Material("Grass", new Color(0.42f, 0.74f, 0.36f));
            var rock = b.Material("Rock", new Color(0.52f, 0.43f, 0.36f));
            var stone = b.Material("Stone", new Color(0.66f, 0.66f, 0.7f));
            var wood = b.Material("Wood", new Color(0.55f, 0.38f, 0.22f));
            var gold = b.Material("Gold", new Color(1f, 0.8f, 0.2f), 0.6f);
            var cable = b.Material("Cable", new Color(0.18f, 0.18f, 0.22f));
            var red = b.Material("Flag", new Color(0.94f, 0.33f, 0.31f));

            var world = new GameObject("Course").transform;
            void Island(string name, Vector3 center, Vector2 size, float top)
            {
                b.Primitive(PrimitiveType.Cube, name, new Vector3(center.x, top - 0.25f, center.z), new Vector3(size.x, 0.5f, size.y), grass, world);
                b.Primitive(PrimitiveType.Cube, name + " Rock", new Vector3(center.x, top - 2.5f, center.z), new Vector3(size.x - 1.5f, 4f, size.y - 1.5f), rock, world);
            }

            // ---- start island, stepping stones
            Island("Start Island", new Vector3(0, 0, 0), new Vector2(12, 12), 0f);
            b.Primitive(PrimitiveType.Cube, "Stone 1", new Vector3(0, 0f, 9), new Vector3(2, 1, 2), stone, world);
            b.Primitive(PrimitiveType.Cube, "Stone 2", new Vector3(0, 0.5f, 12.5f), new Vector3(2, 1, 2), stone, world);
            b.Primitive(PrimitiveType.Cube, "Stone 3", new Vector3(0, 1f, 16), new Vector3(2, 1, 2), stone, world);

            var pad = new GameObject("Jump Pad");
            pad.transform.position = new Vector3(4, 0, 0);
            var padTrigger = pad.AddComponent<BoxCollider>();
            padTrigger.isTrigger = true;
            padTrigger.center = new Vector3(0, 0.5f, 0);
            padTrigger.size = new Vector3(1.6f, 1f, 1.6f);
            b.Primitive(PrimitiveType.Cylinder, "Jump Pad Top", new Vector3(0, 0.05f, 0), new Vector3(1.6f, 0.05f, 1.6f), b.Material("Pad", new Color(0.93f, 0.36f, 0.62f), 0.4f), pad.transform, keepCollider: false);

            // ---- the lift
            var lift = b.Primitive(PrimitiveType.Cube, "Lift", new Vector3(0, 1.25f, 20), new Vector3(3, 0.5f, 3), b.Material("Lift", new Color(0.98f, 0.57f, 0.24f)), world);
            var liftBody = lift.AddComponent<Rigidbody>();
            liftBody.isKinematic = true;
            liftBody.interpolation = RigidbodyInterpolation.Interpolate;

            // ---- island 2, the tower and its ladder
            Island("Island 2", new Vector3(0, 0, 42), new Vector2(12, 18), 1.5f);
            Checkpoint(b, "Checkpoint 2", new Vector3(0, 1.5f, 36), red, wood);
            b.Primitive(PrimitiveType.Cube, "Tower", new Vector3(0, 4.5f, 48), new Vector3(4, 6, 4), stone, world);
            var ladder = new GameObject("Ladder");
            ladder.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 46), Quaternion.Euler(0, 180, 0));
            var climbable = ladder.AddComponent<StrandClimbable>();
            climbable.Height = 6;
            climbable.Speed = 2.5f;
            b.Primitive(PrimitiveType.Cube, "Rail Left", new Vector3(-0.35f, 3f, 0.08f), new Vector3(0.08f, 6f, 0.08f), wood, ladder.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Rail Right", new Vector3(0.35f, 3f, 0.08f), new Vector3(0.08f, 6f, 0.08f), wood, ladder.transform, keepCollider: false);
            for (int i = 0; i < 15; i++)
                b.Primitive(PrimitiveType.Cube, "Rung " + (i + 1), new Vector3(0, 0.3f + 0.4f * i, 0.08f), new Vector3(0.7f, 0.06f, 0.06f), wood, ladder.transform, keepCollider: false);

            var feather = new GameObject("Feather");
            feather.transform.position = new Vector3(0, 8.3f, 48.6f);
            var featherTrigger = feather.AddComponent<SphereCollider>();
            featherTrigger.isTrigger = true;
            featherTrigger.radius = 0.7f;
            var plume = b.Primitive(PrimitiveType.Capsule, "Feather Plume", Vector3.zero, new Vector3(0.25f, 0.45f, 0.08f), b.Material("Feather", new Color(0.55f, 0.95f, 1f), 1.2f), feather.transform, keepCollider: false);
            plume.transform.localRotation = Quaternion.Euler(0, 0, 25);

            // ---- the cliff, its ledge and the zip line
            b.Primitive(PrimitiveType.Cube, "Cliff", new Vector3(0, 3.5f, 60), new Vector3(8, 12, 8), rock, world);
            b.Primitive(PrimitiveType.Cube, "Cliff Top", new Vector3(0, 9.3f, 60), new Vector3(8.02f, 0.4f, 8.02f), grass, world, keepCollider: false);
            var ledge = new GameObject("Ledge");
            ledge.transform.SetPositionAndRotation(new Vector3(0, 9.5f, 56), Quaternion.Euler(0, 180, 0));
            ledge.AddComponent<StrandLedge>().Length = 8;
            Checkpoint(b, "Checkpoint 3", new Vector3(0, 9.5f, 59), red, wood);

            var start = new Vector3(0, 11.6f, 63.5f);
            var end = new Vector3(20, 4.6f, 83);
            b.Primitive(PrimitiveType.Cylinder, "Zip Post", new Vector3(0, 10.7f, 63.6f), new Vector3(0.18f, 1.2f, 0.18f), wood, world);
            b.Primitive(PrimitiveType.Cylinder, "Zip Post End", new Vector3(20, 3.4f, 83.2f), new Vector3(0.18f, 1.4f, 0.18f), wood, world);
            var zip = new GameObject("Zip Line");
            zip.transform.position = start;
            var line = zip.AddComponent<StrandZipline>();
            line.Speed = 11;
            var zipEnd = new GameObject("Zip Line End").transform;
            zipEnd.SetParent(zip.transform, false);
            zipEnd.position = end;
            line.End = zipEnd;
            var wire = b.Primitive(PrimitiveType.Cylinder, "Cable", (start + end) / 2f, new Vector3(0.05f, Vector3.Distance(start, end) / 2f, 0.05f), cable, zip.transform, keepCollider: false);
            wire.transform.rotation = Quaternion.FromToRotation(Vector3.up, end - start);

            // ---- the cloud island and the goal
            Island("Cloud Island", new Vector3(20, 0, 86), new Vector2(14, 16), 2f);
            var goal = new GameObject("Goal");
            goal.transform.position = new Vector3(20, 2, 89);
            var goalTrigger = goal.AddComponent<BoxCollider>();
            goalTrigger.isTrigger = true;
            goalTrigger.center = new Vector3(0, 1.5f, 0);
            goalTrigger.size = new Vector3(4, 3, 4);
            b.Primitive(PrimitiveType.Cylinder, "Goal Pole", new Vector3(0, 2f, 0), new Vector3(0.15f, 2f, 0.15f), wood, goal.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Goal Flag", new Vector3(0.7f, 3.4f, 0), new Vector3(1.4f, 0.9f, 0.05f), gold, goal.transform, keepCollider: false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60 * Mathf.Deg2Rad;
                b.Primitive(PrimitiveType.Sphere, "Cloud " + (i + 1), new Vector3(20 + Mathf.Cos(a) * 9, -0.5f, 86 + Mathf.Sin(a) * 10), new Vector3(5, 2.2f, 4), b.Material("Cloud", Color.white, 0.15f), world, keepCollider: false);
            }

            // ---- coins
            var coinSpots = new[]
            {
                new Vector3(0, 1f, 3), new Vector3(0, 1.5f, 9), new Vector3(0, 2f, 12.5f), new Vector3(0, 2.5f, 16),
                new Vector3(4, 6.5f, 0), new Vector3(3, 2.5f, 40), new Vector3(-1.2f, 8.3f, 47.2f), new Vector3(0, 10.5f, 61),
            };
            var coins = new GameObject("Coins").transform;
            for (int i = 0; i < coinSpots.Length; i++)
            {
                var coin = new GameObject("Coin " + (i + 1));
                coin.transform.SetParent(coins, false);
                coin.transform.position = coinSpots[i];
                var trigger = coin.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 0.6f;
                var disc = b.Primitive(PrimitiveType.Cylinder, "Coin Disc", Vector3.zero, new Vector3(0.6f, 0.05f, 0.6f), gold, coin.transform, keepCollider: false);
                disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }

            // ---- falling, spawning
            var killZone = new GameObject("Kill Zone");
            killZone.transform.position = new Vector3(10, -14, 45);
            var kill = killZone.AddComponent<BoxCollider>();
            kill.isTrigger = true;
            kill.size = new Vector3(160, 4, 200);
            var spawn = new GameObject("Spawn");
            spawn.transform.position = new Vector3(0, 0, -3);

            // ---- the player and the camera
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = spawn.transform.position;
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.stepOffset = 0.3f;
            var character = player.AddComponent<StrandCharacter>();
            character.Use<DriverCharacterController>().slopeLimit = 50;
            b.Primitive(PrimitiveType.Capsule, "Player Body", new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), b.Material("Player", new Color(0.655f, 0.545f, 0.98f)), player.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Player Visor", new Vector3(0, 1.4f, 0.3f), new Vector3(0.5f, 0.16f, 0.16f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), player.transform, keepCollider: false);

            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = sky;
                mainCamera.fieldOfView = 55;
                mainCamera.farClipPlane = 300;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 8;
                follow.Pitch = 22;
                mainCamera.transform.SetPositionAndRotation(new Vector3(0, 4.4f, -10.4f), Quaternion.Euler(22, 0, 0));
            }

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            // ---- Events
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Cloud Climb demo created at " + Scene + ". Press Play and climb to the cloud island.");
        }

        static void Checkpoint(DemoBuilder b, string name, Vector3 at, Material flag, Material pole)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0, 1.5f, 0);
            trigger.size = new Vector3(5, 3, 2);
            b.Primitive(PrimitiveType.Cylinder, name + " Pole", new Vector3(2.2f, 1.2f, 0), new Vector3(0.1f, 1.2f, 0.1f), pole, go.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Flag", new Vector3(2.6f, 2.1f, 0), new Vector3(0.8f, 0.5f, 0.04f), flag, go.transform, keepCollider: false);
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

        static float[] Step() => Tone(0.07f, t => Mathf.Lerp(220, 120, t), t => Mathf.Min(1f, t * 40f) * (1 - t) * (1 - t), 0.5f, 0.6f, 3);
        static float[] Jump() => Tone(0.16f, t => Mathf.Lerp(330, 760, t), t => Mathf.Min(1f, t * 25f) * (1 - t), 0.3f);
        static float[] Thud() => Tone(0.22f, t => Mathf.Lerp(140, 55, t), t => Mathf.Min(1f, t * 60f) * (1 - t) * (1 - t), 0.6f, 0.35f, 5);
        static float[] Grab() => Tone(0.08f, t => Mathf.Lerp(900, 500, t), t => Mathf.Min(1f, t * 50f) * (1 - t), 0.3f, 0.5f, 7);
        static float[] Zip() => Tone(1.6f, t => Mathf.Lerp(380, 620, t), t => Mathf.Min(1f, t * 6f) * Mathf.Min(1f, (1 - t) * 4f), 0.18f, 0.55f, 9);
        static float[] Boing() => Tone(0.45f, t => 260 + 180 * Mathf.Sin(t * 30f) * (1 - t) + 300 * t, t => Mathf.Min(1f, t * 30f) * (1 - t), 0.35f);
        static float[] Coin() => Tone(0.22f, t => t < 0.35f ? 988 : 1319, t => Mathf.Min(1f, t * 40f) * (1 - t), 0.28f);
    }
}
