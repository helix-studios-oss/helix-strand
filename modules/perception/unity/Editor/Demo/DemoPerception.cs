#nullable enable
using Strand.Modules.Behavior;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Strand.Modules.Perception.Demo
{
    /// <summary>
    /// Perception with Behavior and Character, at night on a big round platform: steal the gem from its pedestal and
    /// get back to the gate. Two guards patrol and a tracker rests by a campfire; lamps light pools, bushes and tall
    /// grass hide you, a hedge hides but lets sound through, a glass pane shows you but muffles sound, and a
    /// generator drowns your steps. Q whistles. No sounds. Events: Editor/Demo/Data/perception.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoPerception
    {
        const string Id = "perception";
        const string Folder = DemoLayout.Root + "/Modules/Perception";
        const string Scene = DemoLayout.Root + "/Modules/Perception.unity";
        const string Data = "Packages/com.helixstudios.strand.perception/Editor/Demo/Data/perception.json";
        // The same bindings as the Whistle and Restart Events in Data/perception.json.
        const string Whistle = "<Keyboard>/q|<Gamepad>/buttonNorth";
        const string Restart = "<Keyboard>/enter|<Gamepad>/start";
        const float Radius = 13f;

        static DemoPerception() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Perception", false, 27)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "eye",
                TitleEn = "Module: Perception",
                TitleEs = "Módulo: Perception",
                SummaryEn = "Stealth at night with Behavior and Character: steal the gem and get back to the gate. Guards notice you faster in lamplight, up close and when you run; bushes, tall grass (crouched) and darkness hide you, a hedge hides you but not your steps, a glass pane shows you but muffles them, a generator drowns them. A tracker follows your scent, guards alert each other, and the empty pedestal gives you away. No sounds.",
                SummaryEs = "Sigilo de noche con Behavior y Character: robá la gema y volvé a la puerta. Los guardias te notan más rápido bajo las lámparas, de cerca y si corrés; los arbustos, el pasto alto (agachado) y la oscuridad te esconden, un seto te tapa pero no tus pasos, un vidrio te deja ver pero los apaga, un generador los tapa. Un rastreador sigue tu olor, los guardias se avisan entre ellos y el pedestal vacío te delata. Sin sonido.",
                ControlsEn = "**WASD** moves · **Shift** runs (loud) · **C** crouches (quiet, harder to see) · **Q** whistles to lure a guard · **Enter** restarts",
                ControlsEs = "**WASD** mueve · **Shift** corre (hace ruido) · **C** se agacha (silencioso, más difícil de ver) · **Q** silba para atraer a un guardia · **Enter** reinicia",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                PerceptionIds.OnChange, PerceptionIds.OnHear, PerceptionIds.OnNotice, PerceptionIds.LastKnown, PerceptionIds.Scent,
                PerceptionIds.Share, PerceptionIds.MakeNoise, PerceptionIds.Tamper, "behavior.state.set@1", "behavior.move.to-position@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, Radius);
            Night();
            var game = new GameObject("Game");
            game.AddComponent<StrandAwarenessHUD>();
            b.Globals("Perception", DemoBuilder.Bool("has_gem"));

            var stone = b.Material("Perception Stone", new Color(0.45f, 0.45f, 0.48f));
            var leaves = b.Material("Perception Leaves", new Color(0.16f, 0.36f, 0.2f));
            var grass = b.Material("Perception Grass", new Color(0.3f, 0.45f, 0.18f));
            var hedge = b.Material("Perception Hedge", new Color(0.12f, 0.3f, 0.16f));
            var metal = b.Material("Perception Metal", new Color(0.18f, 0.19f, 0.21f));
            var glass = Glass(b);
            var world = new GameObject("Grounds").transform;

            // ---- the gem, the pedestal that gives the theft away, and the gate to escape through
            var pedestal = b.Primitive(PrimitiveType.Cylinder, "Pedestal", new Vector3(0, 0.5f, 10), new Vector3(0.8f, 0.5f, 0.8f), stone, world);
            pedestal.AddComponent<StrandEvidence>();
            var gem = b.Primitive(PrimitiveType.Cube, "Gem", new Vector3(0, 1.3f, 10), Vector3.one * 0.32f, b.Material("Perception Gem", new Color(0.3f, 0.95f, 1f), 2f), world, keepCollider: false);
            gem.transform.rotation = Quaternion.Euler(45, 0, 45);
            var reach = gem.AddComponent<SphereCollider>();
            reach.isTrigger = true;
            reach.radius = 3.5f;
            var gate = new GameObject("Gate");
            gate.transform.SetParent(world, false);
            gate.transform.localPosition = new Vector3(0, 1, -11.3f);
            var gateZone = gate.AddComponent<BoxCollider>();
            gateZone.isTrigger = true;
            gateZone.size = new Vector3(3.6f, 2, 1.6f);
            b.Primitive(PrimitiveType.Cube, "Gate Post L", new Vector3(-1.9f, 1.2f, -11.3f), new Vector3(0.3f, 2.4f, 0.3f), stone, world);
            b.Primitive(PrimitiveType.Cube, "Gate Post R", new Vector3(1.9f, 1.2f, -11.3f), new Vector3(0.3f, 2.4f, 0.3f), stone, world);
            b.Primitive(PrimitiveType.Cube, "Gate Beam", new Vector3(0, 2.5f, -11.3f), new Vector3(4.1f, 0.25f, 0.3f), stone, world);

            // ---- light: three lamps and a campfire; the rest is moonlight
            var lampGlow = b.Material("Perception Lamp", new Color(1f, 0.78f, 0.45f), 3f);
            Lamp(b, world, "Lamp West", new Vector3(-6.5f, 0, -2.5f), metal, lampGlow);
            Lamp(b, world, "Lamp East", new Vector3(6.5f, 0, 2f), metal, lampGlow);
            Lamp(b, world, "Lamp Gem", new Vector3(2.2f, 0, 10.6f), metal, lampGlow);
            var camp = new GameObject("Campfire").transform;
            camp.SetParent(world, false);
            camp.localPosition = new Vector3(-7.5f, 0, 8.5f);
            b.Primitive(PrimitiveType.Cylinder, "Embers", new Vector3(0, 0.08f, 0), new Vector3(0.9f, 0.08f, 0.9f), b.Material("Perception Embers", new Color(1f, 0.4f, 0.1f), 2.5f), camp, keepCollider: false);
            var fire = new GameObject("Fire Light").AddComponent<Light>();
            fire.transform.SetParent(camp, false);
            fire.transform.localPosition = new Vector3(0, 0.8f, 0);
            fire.type = LightType.Point;
            fire.color = new Color(1f, 0.55f, 0.25f);
            fire.intensity = 2.5f;
            fire.range = 5f;
            Marker("Campfire Spot", new Vector3(-6.3f, 0, 7.6f), world);

            // ---- cover: walls block sight and muffle steps, a hedge hides you but lets sound through, glass the opposite
            b.Primitive(PrimitiveType.Cube, "Wall West", new Vector3(-3, 1.1f, 1), new Vector3(3, 2.2f, 0.4f), stone, world);
            b.Primitive(PrimitiveType.Cube, "Wall Camp", new Vector3(-2.6f, 1.1f, 7), new Vector3(0.4f, 2.2f, 3), stone, world);
            var hedgeRow = b.Primitive(PrimitiveType.Cube, "Hedge", new Vector3(0, 0.65f, -4), new Vector3(3.2f, 1.3f, 0.7f), hedge, world);
            var leafy = hedgeRow.AddComponent<StrandObstruction>();
            leafy.Sight = 0.2f;
            leafy.Sound = 1f;
            var pane = b.Primitive(PrimitiveType.Cube, "Glass Pane", new Vector3(0, 1.1f, 4), new Vector3(3, 2.2f, 0.08f), glass, world);
            var clear = pane.AddComponent<StrandObstruction>();
            clear.Sight = 1f;
            clear.Sound = 0.2f;
            b.Primitive(PrimitiveType.Cube, "Glass Frame", new Vector3(0, 2.25f, 4), new Vector3(3.1f, 0.1f, 0.14f), metal, world, keepCollider: false);

            // Bushes to hide in (walk in: their colliders are triggers), and tall grass that hides you while crouched.
            foreach (var (name, at) in new[] { ("Bush 1", new Vector3(-2.6f, 0, -8)), ("Bush 2", new Vector3(3.2f, 0, -1.5f)), ("Bush 3", new Vector3(-4.2f, 0, 3f)), ("Bush 4", new Vector3(3.8f, 0, 9.6f)), ("Bush 5", new Vector3(-0.6f, 0, 6.8f)) })
            {
                var bush = b.Primitive(PrimitiveType.Sphere, name, at + new Vector3(0, 0.55f, 0), new Vector3(2.1f, 1.3f, 2.1f), leaves, world);
                bush.GetComponent<Collider>().isTrigger = true;
                bush.AddComponent<StrandCamouflage>().Visibility = 0.15f;
            }
            var tall = b.Primitive(PrimitiveType.Cube, "Tall Grass", new Vector3(5.6f, 0.35f, -7.2f), new Vector3(3.6f, 0.7f, 3f), grass, world);
            tall.GetComponent<Collider>().isTrigger = true;
            var hide = tall.AddComponent<StrandCamouflage>();
            hide.Visibility = 0.2f;
            hide.CrouchedOnly = true;

            // A generator: its din drowns your steps nearby.
            var generator = b.Primitive(PrimitiveType.Cube, "Generator", new Vector3(9.2f, 0.55f, -5.5f), new Vector3(1.6f, 1.1f, 1f), metal, world);
            b.Primitive(PrimitiveType.Cube, "Generator Light", new Vector3(9.2f, 0.9f, -5.98f), new Vector3(0.18f, 0.18f, 0.05f), b.Material("Perception Generator Light", new Color(1f, 0.6f, 0.15f), 3f), world, keepCollider: false);
            var din = generator.AddComponent<StrandDin>();
            din.Radius = 5f;
            din.Din = 0.85f;

            // ---- the player: leaves a scent trail for the tracker
            var prefab = DemoCharacter.Prefab();
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -9.2f), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            if (character.Motion is MotionController motion) motion.jump.airJumps.Constant = 0;
            var stealth = player.AddComponent<StrandStealth>();
            stealth.Scent = true;
            stealth.ScentEvery = 0.4f;
            stealth.ScentLasts = 25f;
            Settle(player);

            // ---- the guards
            var guards = new GameObject("Guards").transform;
            Route("Route West", guards, new Vector3(-8.5f, 0, -7), new Vector3(-8.5f, 0, 4.2f), new Vector3(-5.6f, 0, 4.2f), new Vector3(-5.6f, 0, -7));
            Route("Route East", guards, new Vector3(2.4f, 0, 8), new Vector3(8.2f, 0, 8), new Vector3(8.2f, 0, -3), new Vector3(5.6f, 0, -3));
            var red = new Color(0.85f, 0.25f, 0.22f);
            Guard(b, guards, prefab, "Guard West", new Vector3(-8.5f, 0, -7), 0, red, "patrol", smell: false);
            Guard(b, guards, prefab, "Guard East", new Vector3(2.4f, 0, 8), 90, red, "patrol", smell: false);
            Guard(b, guards, prefab, "Tracker", new Vector3(-6.3f, 0, 7.6f), 120, new Color(0.9f, 0.6f, 0.2f), "rest", smell: true);

            // ---- the camera: high above the grounds, it follows the player and never turns
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
                mainCamera.fieldOfView = 40;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 17;
                follow.Pitch = 58;
                follow.Yaw = 0;
                var settings = new SerializedObject(follow);
                settings.FindProperty("lookHeight").floatValue = 1;
                settings.FindProperty("orbitInput").stringValue = "";
                settings.FindProperty("mouseOrbitButton").stringValue = "";
                settings.FindProperty("avoidWalls").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(58, 0, 0);
                mainCamera.transform.SetPositionAndRotation(player.transform.position + Vector3.up + rotation * Vector3.back * 17, rotation);
            }

            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Perception",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(walking?.run ?? "", "run (loud)"),
                DemoCharacter.HelpRow.Of(walking?.crouch ?? "", "crouch (quiet, hidden in grass)"),
                DemoCharacter.HelpRow.Of(Whistle, "whistle: lure a guard"),
                DemoCharacter.HelpRow.Of(Restart, "restart"),
                DemoCharacter.HelpRow.Words("Goal", "steal the gem, back to the gate"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Perception demo created at " + Scene + ". Press Play, steal the gem and get back to the gate unseen.");
        }

        /// <summary>Moonlight: the studio's lights dimmed and blue. Only a little of the key light counts as light on targets.</summary>
        static void Night()
        {
            foreach (var (name, intensity, weight) in new[] { ("Key Light", 0.5f, 0.35f), ("Fill Light", 0.12f, 0f), ("Rim Light", 0.25f, 0f) })
            {
                var go = GameObject.Find(name);
                if (go == null || !go.TryGetComponent<Light>(out var light)) continue;
                light.intensity = intensity;
                light.color = new Color(0.6f, 0.7f, 1f);
                go.AddComponent<StrandLuminance>().Weight = weight;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.16f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.06f);
        }

        static void Lamp(DemoBuilder b, Transform parent, string name, Vector3 at, Material metal, Material glow)
        {
            var lamp = new GameObject(name).transform;
            lamp.SetParent(parent, false);
            lamp.localPosition = at;
            b.Primitive(PrimitiveType.Cylinder, "Post", new Vector3(0, 1.4f, 0), new Vector3(0.12f, 1.4f, 0.12f), metal, lamp);
            b.Primitive(PrimitiveType.Sphere, "Bulb", new Vector3(0, 2.9f, 0), Vector3.one * 0.35f, glow, lamp, keepCollider: false);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(lamp, false);
            light.transform.localPosition = new Vector3(0, 2.75f, 0);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.55f);
            light.intensity = 5f;
            light.range = 6.5f;
            light.shadows = LightShadows.Soft;
        }

        static Material Glass(DemoBuilder b)
        {
            var glass = b.Material("Perception Glass", new Color(0.6f, 0.8f, 0.9f, 0.25f));
            // URP Lit, transparent.
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_Blend", 0);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(glass);
            return glass;
        }

        static void Route(string name, Transform parent, params Vector3[] stops)
        {
            var route = new GameObject(name);
            route.transform.SetParent(parent, false);
            route.AddComponent<StrandRoute>();
            for (int i = 0; i < stops.Length; i++) Marker("Stop " + (i + 1), stops[i], route.transform);
        }

        static void Marker(string name, Vector3 at, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
        }

        /// <summary>A guard: the demo character tinted, not player controlled, with an Agent and its senses.</summary>
        static void Guard(DemoBuilder b, Transform parent, GameObject? prefab, string name, Vector3 at, float facing, Color color, string state, bool smell)
        {
            var guard = DemoCharacter.Character(b, name, at, color, prefab);
            guard.transform.SetParent(parent, true);
            guard.tag = "Untagged";   // the demo character prefab is tagged Player
            guard.transform.rotation = Quaternion.Euler(0, facing, 0);
            guard.GetComponent<StrandCharacter>().PlayerControlled = false;
            if (prefab != null) Tint(b, guard, name, color);
            var agent = guard.AddComponent<StrandAgent>();
            agent.StartState = state;
            var senses = guard.AddComponent<StrandPerception>();
            senses.SightRange = smell ? 9 : 13;
            senses.ForgetDelay = 2.5f;
            senses.ForgetSpeed = 0.15f;
            senses.Smell = smell;
            senses.SmellRange = 4.5f;   // the camp is safe to pass at a distance
            Settle(guard);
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
                    string path = $"{b.Sub("Guards")}/{name} {materials[i].name}.mat";
                    var tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (tinted == null)
                    {
                        tinted = new Material(materials[i]) { color = color };
                        AssetDatabase.CreateAsset(tinted, path);
                    }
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
