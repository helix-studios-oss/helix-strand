#nullable enable
using System;
using System.Linq;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Character.Demo
{
    /// <summary>
    /// The Character module on its own: a yard where the player walks, runs, jumps, crouches under a low roof,
    /// crawls prone under a lower one and tries every action of an Action Set (dodge, roll, slide, wave, prone,
    /// walk toggle, an idle gesture), and a guide character that Instructions walk between two posts.
    /// Events: Editor/Demo/Data/character.json.
    /// The characters are capsules, unless the project has a model prefab with the asset label
    /// <c>StrandCharacterModel</c> (a humanoid with an Animator whose controller has the default Animator Parameters
    /// and the states Dodge, Roll, Slide, Wave and Stretch): then both wear it. No model ships with the package.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCharacter
    {
        const string Id = "character";
        const string Folder = DemoLayout.Root + "/Modules/Character";
        const string Scene = DemoLayout.Root + "/Modules/Character.unity";
        const string Data = "Packages/com.helixstudios.strand.character/Editor/Demo/Data/character.json";
        const int Rate = 44100;
        const string ModelLabel = "StrandCharacterModel";

        static DemoCharacter() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Character", false, 20)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "person-standing",
                TitleEn = "Module: Character",
                TitleEs = "Módulo: Character",
                SummaryEn = "The Character module alone: walk, run, jump, crouch and every action of an Action Set (dodge, roll, slide, wave, prone, walk toggle, an idle gesture), and a guide that Instructions walk between two posts.",
                SummaryEs = "El módulo Character solo: caminar, correr, saltar, agacharse y cada acción de un Action Set (esquivar, rodar, deslizarse, saludar, cuerpo a tierra, caminar lento, un gesto en reposo), y un guía que las Instructions llevan entre dos postes.",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps · **C** crouches (while running: slide) · **Alt** dodges · **V** rolls · **Z** prone · **G** waves · **Caps Lock** strolls · **right mouse** turns the camera · **R** restarts",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta · **C** agacha (corriendo: se desliza) · **Alt** esquiva · **V** rueda · **Z** cuerpo a tierra · **G** saluda · **Bloq Mayús** camina lento · **botón derecho** gira la cámara · **R** reinicia",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "character.event.on-action-start@1", "character.event.on-action-moment@1", "character.action.do@1",
                "character.action.walk-to@1", "character.event.on-step@1", "character.event.on-jump@1", "character.event.on-land@1",
                "character.state.is-prone@1", "character.state.is-crouching@1",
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
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            }
            var sky = new Color(0.62f, 0.74f, 0.88f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.6f, 0.62f, 0.7f);

            // ---- assets
            b.Sound("Step", Tone(0.07f, t => Mathf.Lerp(220, 120, t), t => Mathf.Min(1f, t * 40f) * (1 - t) * (1 - t), 0.5f, 0.6f, 3));
            b.Sound("Jump", Tone(0.16f, t => Mathf.Lerp(330, 760, t), t => Mathf.Min(1f, t * 25f) * (1 - t), 0.3f));
            b.Sound("Thud", Tone(0.22f, t => Mathf.Lerp(140, 55, t), t => Mathf.Min(1f, t * 60f) * (1 - t) * (1 - t), 0.6f, 0.35f, 5));
            b.Sound("Whoosh", Tone(0.25f, t => Mathf.Lerp(500, 250, t), t => Mathf.Min(1f, t * 10f) * (1 - t), 0.2f, 0.8f, 7));
            b.Sound("Chime", DemoAudio.Chime());

            var floor = b.Material("Floor", new Color(0.55f, 0.6f, 0.55f));
            var stone = b.Material("Stone", new Color(0.66f, 0.66f, 0.7f));
            var wood = b.Material("Wood", new Color(0.55f, 0.38f, 0.22f));
            var roof = b.Material("Roof", new Color(0.94f, 0.55f, 0.25f));
            var low = b.Material("Low Roof", new Color(0.93f, 0.36f, 0.42f));

            // ---- the yard: a floor, blocks to jump on, a ramp, a low roof to crouch under, a lower one to crawl under
            var yard = new GameObject("Yard").transform;
            b.Primitive(PrimitiveType.Cube, "Floor", new Vector3(0, -0.25f, 0), new Vector3(40, 0.5f, 40), floor, yard);
            b.Primitive(PrimitiveType.Cube, "Block Low", new Vector3(-6, 0.25f, 6), new Vector3(2, 0.5f, 2), stone, yard);
            b.Primitive(PrimitiveType.Cube, "Block Mid", new Vector3(-6, 0.5f, 9), new Vector3(2, 1f, 2), stone, yard);
            b.Primitive(PrimitiveType.Cube, "Block High", new Vector3(-6, 0.75f, 12), new Vector3(2, 1.5f, 2), stone, yard);
            var ramp = b.Primitive(PrimitiveType.Cube, "Ramp", new Vector3(-12, 0.9f, 8), new Vector3(3, 0.3f, 8), stone, yard);
            ramp.transform.rotation = Quaternion.Euler(-14, 0, 0);

            // Crouch: 1.3 m under the roof (standing is 1.8, crouching 1.1).
            Tunnel(b, "Crouch Roof", new Vector3(6, 0, 8), 1.3f, roof, wood, yard);
            // Prone: 0.7 m (prone is 0.5).
            Tunnel(b, "Prone Roof", new Vector3(12, 0, 8), 0.7f, low, wood, yard);

            var model = AssetDatabase.FindAssets("l:" + ModelLabel + " t:GameObject").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null);

            // ---- the player
            var spawn = new GameObject("Spawn");
            spawn.transform.position = new Vector3(0, 0, -4);
            var player = Character(b, "Player", spawn.transform.position, new Color(0.655f, 0.545f, 0.98f), model);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            var set = ActionSet();
            character.Actions.sets.Add(set);

            // ---- a guide the Instructions move: Walk to, then Do action
            var guide = Character(b, "Guide", new Vector3(-3, 0, 16), new Color(0.98f, 0.75f, 0.3f), model);
            var guideCharacter = guide.GetComponent<StrandCharacter>();
            guideCharacter.PlayerControlled = false;
            guideCharacter.Actions.sets.Add(set);
            Post(b, "Post A", new Vector3(-3, 0, 16), wood, yard);
            Post(b, "Post B", new Vector3(5, 0, 16), wood, yard);

            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = sky;
                mainCamera.fieldOfView = 55;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 7;
                follow.Pitch = 20;
                mainCamera.transform.SetPositionAndRotation(new Vector3(0, 3.4f, -10.6f), Quaternion.Euler(20, 0, 0));
            }

            var game = new GameObject("Game");
            game.transform.SetAsFirstSibling();

            // A model crouches with its own animations: the capsule squash is only for capsules.
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder, name => model == null || name != "Player Body");

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Character demo created at " + Scene + ". Press Play and try every action.");
        }

        /// <summary>The Action Set both characters share, saved as an asset to open in the Inspector.</summary>
        static StrandActionSet ActionSet()
        {
            string path = Folder + "/Character Actions.asset";
            AssetDatabase.DeleteAsset(path);
            var set = ScriptableObject.CreateInstance<StrandActionSet>();
            set.description = "Dodge, roll, slide, wave, prone, walk toggle and an idle stretch.";
            // The states a model's controller plays; a capsule has no Animator and skips them.
            T Add<T>(T action, string state) where T : CharacterActionType
            {
                action.animation.state = state;
                set.actions.Add(action);
                return action;
            }
            Add(new ActionDodge(), "Dodge");
            Add(new ActionRoll { input = "<Keyboard>/v|<Gamepad>/buttonNorth" }, "Roll");
            Add(new ActionSlide(), "Slide");
            var wave = Add(new ActionGesture { input = "<Keyboard>/g", duration = 2.5f }, "Wave");
            wave.moments.Add(new ActionMoment(0.5, "hello"));
            set.actions.Add(new ActionStance());
            set.actions.Add(new ActionWalkToggle());
            Add(new ActionGesture { id = "stretch", duration = 3f, interruptible = true }, "Stretch");
            set.idle.enabled = true;
            set.idle.after = 6;
            set.idle.gestures.Add("stretch");
            AssetDatabase.CreateAsset(set, path);
            return set;
        }

        /// <summary>
        /// A character wearing the project's model, or a capsule whose Body pivots at the feet, so Events can squash it
        /// when it crouches or lies prone.
        /// </summary>
        static GameObject Character(DemoBuilder b, string name, Vector3 at, Color color, GameObject? model)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.stepOffset = 0.3f;
            var character = go.AddComponent<StrandCharacter>();
            if (model != null)
            {
                var worn = (GameObject)PrefabUtility.InstantiatePrefab(model, go.scene);
                worn.name = name + " Model";
                worn.transform.SetParent(go.transform, false);
                if (worn.TryGetComponent<Animator>(out var animator)) animator.applyRootMotion = false;
                character.Use<AnimationAnimator>();
                return go;
            }
            character.Use<AnimationNone>();
            var body = new GameObject(name + " Body").transform;
            body.SetParent(go.transform, false);
            b.Primitive(PrimitiveType.Capsule, name + " Capsule", new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), b.Material(name, color), body, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, name + " Visor", new Vector3(0, 1.4f, 0.3f), new Vector3(0.5f, 0.16f, 0.16f), b.Material("Visor", new Color(0.18f, 0.14f, 0.3f)), body, keepCollider: false);
            return go;
        }

        static void Tunnel(DemoBuilder b, string name, Vector3 at, float clearance, Material top, Material legs, Transform parent)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.position = at;
            b.Primitive(PrimitiveType.Cube, name + " Top", new Vector3(0, clearance + 0.1f, 0), new Vector3(3, 0.2f, 6), top, go);
            b.Primitive(PrimitiveType.Cube, name + " Left", new Vector3(-1.6f, (clearance + 0.2f) / 2f, 0), new Vector3(0.2f, clearance + 0.2f, 6), legs, go);
            b.Primitive(PrimitiveType.Cube, name + " Right", new Vector3(1.6f, (clearance + 0.2f) / 2f, 0), new Vector3(0.2f, clearance + 0.2f, 6), legs, go);
        }

        static void Post(DemoBuilder b, string name, Vector3 at, Material wood, Transform parent)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.position = at;
            b.Primitive(PrimitiveType.Cylinder, name + " Pole", new Vector3(0.8f, 0.6f, 0), new Vector3(0.12f, 0.6f, 0.12f), wood, go, keepCollider: false);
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
