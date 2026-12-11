#nullable enable
using System;
using Strand.Modules.Character;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Camera.Demo
{
    /// <summary>
    /// Camera demo "Camera Tour": a park with one station per kind of shot. An orbit camera over the shoulder
    /// follows the player; a tower camera tracks them; a rail slides along a gallery; a group shot frames a
    /// circle of totems; Q locks on to a dummy, F aims, X switches shoulder, V looks through the player's eyes.
    /// A lever plays a gate cutscene, a pad shakes the camera. Needs the Character module.
    /// Events: Editor/Demo/Data/camera-tour.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCameraTour
    {
        const string Id = "camera-tour";
        const string Folder = DemoLayout.Root + "/8 Camera";
        const string Scene = DemoLayout.Scenes + "/8 Camera - Camera Tour.unity";
        const string Data = "Packages/com.helixstudios.strand.camera/Editor/Demo/Data/camera-tour.json";
        const int Rate = 44100;

        static DemoCameraTour() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Camera: Camera Tour", false, 9)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "video",
                TitleEn = "Camera: Camera Tour",
                TitleEs = "Camera: Recorrido de cámaras",
                SummaryEn = "A park with a station for each kind of camera shot: an over-the-shoulder orbit camera, a tower camera that tracks you, a rail along a gallery, a group shot around a circle of totems, lock-on, aiming, first person, a gate cutscene and camera shake. Zones switch shots with no Events; buttons do it with a few.",
                SummaryEs = "Un parque con una estación por cada tipo de toma: una cámara orbit sobre el hombro, una cámara de torre que te sigue con la mirada, un riel por una galería, una toma de grupo en un círculo de tótems, lock-on, apuntar, primera persona, una cinemática del portón y sacudidas. Las zonas cambian de toma sin Events; los botones lo hacen con pocos.",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps · **right mouse** turns the camera · **Q** lock-on · **F** aim · **X** switch shoulder · **V** first person · **K** kick · **R** restarts",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta · **botón derecho** gira la cámara · **Q** lock-on · **F** apuntar · **X** cambiar de hombro · **V** primera persona · **K** kick · **R** reinicia",
                ScenePath = Scene,
                Select = "Main Camera",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "camera.shot.activate@1", "camera.shot.release@1", "camera.shot.set-look-at@1", "camera.shot.switch-shoulder@1",
                "camera.shot.zoom@1", "camera.effect.shake@1", "camera.effect.kick@1", "camera.event.on-shot-change@1", "camera.shot.is-live@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();

            var sun = GameObject.Find("Directional Light");
            if (sun != null)
            {
                sun.name = "Sun";
                sun.transform.rotation = Quaternion.Euler(45, -40, 0);
            }
            var sky = new Color(0.62f, 0.74f, 0.9f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.68f);

            // ---- assets
            b.Sound("Pop", Tone(0.09f, t => Mathf.Lerp(520, 300, t), t => Mathf.Min(1f, t * 60f) * (1 - t), 0.35f, 0.3f, 2));
            b.Sound("Boom", Tone(0.9f, t => Mathf.Lerp(90, 35, t), t => Mathf.Min(1f, t * 80f) * (1 - t) * (1 - t), 0.8f, 0.7f, 4));
            b.Sound("Click", DemoAudio.Click());
            b.Sound("Chime", DemoAudio.Chime());
            b.Globals("Camera Tour", DemoBuilder.Bool("gateOpen"), DemoBuilder.Bool("arrived"));

            var grass = b.Material("Lawn", new Color(0.45f, 0.68f, 0.4f));
            var path = b.Material("Path", new Color(0.78f, 0.72f, 0.6f));
            var stone = b.Material("Stone", new Color(0.62f, 0.62f, 0.68f));
            var brick = b.Material("Brick", new Color(0.7f, 0.42f, 0.35f));
            var wood = b.Material("Wood", new Color(0.55f, 0.38f, 0.22f));
            var accent = b.Material("Camera Violet", new Color(0.506f, 0.549f, 0.973f), 0.5f);
            var red = b.Material("Red", new Color(0.92f, 0.3f, 0.3f), 0.4f);
            var gold = b.Material("Gold", new Color(1f, 0.8f, 0.2f), 0.8f);

            var park = new GameObject("Park").transform;
            b.Primitive(PrimitiveType.Cube, "Ground", new Vector3(0, -0.25f, 20), new Vector3(60, 0.5f, 80), grass, park);
            b.Primitive(PrimitiveType.Cube, "Walk", new Vector3(0, 0.01f, 20), new Vector3(3, 0.02f, 64), path, park, keepCollider: false);

            // A hedge behind the start: the orbit camera moves in front of it.
            b.Primitive(PrimitiveType.Cube, "Hedge", new Vector3(0, 1.5f, -14), new Vector3(10, 3, 0.8f), b.Material("Hedge", new Color(0.24f, 0.45f, 0.24f)), park);

            // ---- the player
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0, 0, -9);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0, 0.9f, 0);
            player.AddComponent<StrandCharacter>();
            b.Primitive(PrimitiveType.Capsule, "Player Body", new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), b.Material("Player", new Color(0.655f, 0.545f, 0.98f)), player.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Player Visor", new Vector3(0, 1.4f, 0.3f), new Vector3(0.5f, 0.16f, 0.16f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), player.transform, keepCollider: false);

            // ---- the player's shots
            var shots = new GameObject("Shots").transform;
            var orbit = Shot("Orbit Shot", shots, StrandShot.Kind.Orbit, player.transform.position, 0, live: true);
            orbit.Follow = player.transform;
            orbit.Distance = 5.5f;
            orbit.Side = 0.45f;
            orbit.Pitch = 15;
            var aim = Shot("Aim Shot", shots, StrandShot.Kind.Orbit, player.transform.position, 20);
            aim.Follow = player.transform;
            aim.Distance = 2.3f;
            aim.Side = 0.75f;
            aim.Pitch = 6;
            aim.FieldOfView = 42;
            var eyes = Shot("Eyes Shot", shots, StrandShot.Kind.FirstPerson, player.transform.position, 25);
            eyes.Follow = player.transform;
            eyes.Pitch = 5;
            var lockShot = Shot("Lock Shot", shots, StrandShot.Kind.LockOn, player.transform.position, 30);
            lockShot.Follow = player.transform;
            lockShot.Distance = 4.5f;
            lockShot.Height = 1.2f;
            lockShot.Side = 0.6f;

            // ---- the dummy to lock on to
            var dummy = new GameObject("Target Dummy");
            dummy.transform.position = new Vector3(9, 0, -9);
            b.Primitive(PrimitiveType.Cylinder, "Dummy Post", new Vector3(0, 0.6f, 0), new Vector3(0.15f, 0.6f, 0.15f), wood, dummy.transform);
            b.Primitive(PrimitiveType.Capsule, "Dummy Body", new Vector3(0, 1.6f, 0), new Vector3(0.8f, 0.6f, 0.8f), b.Material("Straw", new Color(0.86f, 0.74f, 0.42f)), dummy.transform);
            b.Primitive(PrimitiveType.Sphere, "Dummy Target", new Vector3(0, 1.7f, -0.38f), new Vector3(0.4f, 0.4f, 0.06f), red, dummy.transform, keepCollider: false);

            // ---- the boom pad
            var pad = Trigger("Boom Pad", new Vector3(5, 0, -4), new Vector3(2, 1, 2));
            b.Primitive(PrimitiveType.Cylinder, "Boom Pad Top", new Vector3(0, 0.05f, 0), new Vector3(2f, 0.05f, 2f), red, pad.transform, keepCollider: false);

            // ---- station 1: a tower camera that tracks the player
            b.Primitive(PrimitiveType.Cube, "Tower", new Vector3(-20, 5, 0), new Vector3(3, 10, 3), stone, park);
            var tower = Shot("Tower Shot", shots, StrandShot.Kind.Track, new Vector3(-20, 10.8f, 0), 10);
            tower.Follow = player.transform;
            tower.LookHeight = 1;
            Zone(b, "Tower Zone", new Vector3(-12, 1.5f, 4), new Vector3(10, 3, 10), tower, accent);

            // ---- station 2: a rail along the gallery
            b.Primitive(PrimitiveType.Cube, "Gallery Wall West", new Vector3(9, 1.5f, 20), new Vector3(0.5f, 3, 24), brick, park);
            b.Primitive(PrimitiveType.Cube, "Gallery Wall East", new Vector3(19, 1.5f, 20), new Vector3(0.5f, 3, 24), brick, park);
            for (int i = 0; i < 4; i++)
                b.Primitive(PrimitiveType.Cube, "Gallery Arch " + (i + 1), new Vector3(14, 3.2f, 11 + i * 6), new Vector3(10.5f, 0.4f, 0.5f), brick, park);
            var rail = Shot("Gallery Shot", shots, StrandShot.Kind.Rail, new Vector3(24, 4, 8), 10);
            rail.Follow = player.transform;
            foreach (var z in new[] { 8f, 20f, 32f })
            {
                var point = new GameObject("Rail Point " + z);
                point.transform.SetParent(rail.transform, false);
                point.transform.position = new Vector3(24, 4, z);
            }
            Zone(b, "Gallery Zone", new Vector3(14, 1.5f, 20), new Vector3(9, 3, 24), rail, accent);

            // ---- station 3: a group shot around the totems
            var circle = new Vector3(-13, 0, 26);
            var group = Shot("Totem Shot", shots, StrandShot.Kind.Group, circle, 10);
            group.transform.rotation = Quaternion.Euler(38, 20, 0);
            group.Follow = player.transform;
            group.LookHeight = 1;
            group.Margin = 1.5f;
            var colors = new[] { new Color(0.95f, 0.55f, 0.25f), new Color(0.3f, 0.75f, 0.85f), new Color(0.85f, 0.4f, 0.75f) };
            for (int i = 0; i < 3; i++)
            {
                float a = (90 + i * 120) * Mathf.Deg2Rad;
                var totem = b.Primitive(PrimitiveType.Capsule, "Totem " + (i + 1), circle + new Vector3(Mathf.Cos(a) * 5, 1.5f, Mathf.Sin(a) * 5), new Vector3(1, 1.5f, 1), b.Material("Totem " + (i + 1), colors[i], 0.3f), park);
                group.Targets.Add(totem.transform);
            }
            Zone(b, "Totem Zone", circle + new Vector3(0, 1.5f, 0), new Vector3(14, 3, 14), group, accent);

            // ---- the gate, its lever and the cutscene shot
            b.Primitive(PrimitiveType.Cube, "Gate Post Left", new Vector3(-4.5f, 2, 40), new Vector3(1, 4, 1), stone, park);
            b.Primitive(PrimitiveType.Cube, "Gate Post Right", new Vector3(4.5f, 2, 40), new Vector3(1, 4, 1), stone, park);
            b.Primitive(PrimitiveType.Cube, "Wall Left", new Vector3(-17.5f, 1.5f, 40), new Vector3(25, 3, 0.8f), stone, park);
            b.Primitive(PrimitiveType.Cube, "Wall Right", new Vector3(17.5f, 1.5f, 40), new Vector3(25, 3, 0.8f), stone, park);
            var gate = b.Primitive(PrimitiveType.Cube, "Gate", new Vector3(0, 1.6f, 40), new Vector3(8, 3.2f, 0.5f), wood, park);
            var gateShot = Shot("Gate Shot", shots, StrandShot.Kind.Fixed, new Vector3(7, 4.5f, 31), 40);
            gateShot.LookAt = gate.transform;
            gateShot.LookHeight = 0;
            gateShot.FieldOfView = 50;
            var lever = Trigger("Lever", new Vector3(0, 0, 30), new Vector3(2.5f, 2, 2.5f));
            b.Primitive(PrimitiveType.Cube, "Lever Base", new Vector3(1.6f, 0.3f, 0), new Vector3(0.6f, 0.6f, 0.6f), stone, lever.transform);
            var handle = b.Primitive(PrimitiveType.Cylinder, "Lever Handle", new Vector3(1.6f, 0.9f, 0), new Vector3(0.1f, 0.5f, 0.1f), red, lever.transform, keepCollider: false);
            handle.transform.localRotation = Quaternion.Euler(0, 0, 25);

            // ---- the beacon behind the gate
            var beacon = Trigger("Beacon", new Vector3(0, 0, 50), new Vector3(4, 3, 4));
            b.Primitive(PrimitiveType.Cylinder, "Beacon Light", new Vector3(0, 1.5f, 0), new Vector3(0.6f, 1.5f, 0.6f), gold, beacon.transform, keepCollider: false);

            // ---- the camera
            var mainCamera = UnityEngine.Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = sky;
                mainCamera.farClipPlane = 300;
                mainCamera.transform.SetPositionAndRotation(new Vector3(0.45f, 3, -14.3f), Quaternion.Euler(15, 0, 0));
                var brain = mainCamera.gameObject.AddComponent<StrandCameraBrain>();
                brain.HideObstacles = true;
            }

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = mainCamera != null ? mainCamera.gameObject : player;
            Debug.Log("[Strand] The Camera Tour demo created at " + Scene + ". Press Play and walk to each station.");
        }

        static StrandShot Shot(string name, Transform parent, StrandShot.Kind kind, Vector3 position, int priority, bool live = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var shot = go.AddComponent<StrandShot>();
            shot.ShotKind = kind;
            shot.Priority = priority;
            shot.StartLive = live;
            return shot;
        }

        static GameObject Trigger(string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0, size.y / 2f, 0);
            box.size = size;
            return go;
        }

        static void Zone(DemoBuilder b, string name, Vector3 center, Vector3 size, StrandShot shot, Material marker)
        {
            var go = new GameObject(name);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            go.AddComponent<StrandCameraZone>().Shot = shot;
            b.Primitive(PrimitiveType.Cube, name + " Marker", new Vector3(0, -center.y + 0.02f, 0), new Vector3(size.x, 0.02f, size.z), marker, go.transform, keepCollider: false);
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
    }
}
