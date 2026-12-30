#nullable enable
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Camera.Demo
{
    /// <summary>
    /// The Camera module on its own, on the Character demo's studio: the same round platform and character, who walks
    /// and runs on the spot in the middle. Keys 1 to 6 change between Shot Cameras set up in the Inspector (third
    /// person, first person, top down, fixed side, an orbit and a lock-on to the ball), the wheel zooms, X switches
    /// shoulder, Q shakes, E kicks. H knocks the character into its ragdoll: a shot follows the flight and the camera
    /// shakes when the body lands. Events: Editor/Demo/Data/camera.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoCamera
    {
        const string Id = "camera";
        const string Folder = DemoLayout.Root + "/Camera";
        const string Scene = Folder + "/Camera.unity";
        const string Data = "Packages/com.helixstudios.strand.camera/Editor/Demo/Data/camera.json";

        static DemoCamera() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Camera", false, 21)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "video",
                TitleEn = "Module: Camera",
                TitleEs = "Módulo: Camera",
                SummaryEn = "The Camera module alone, around the Character demo's platform: third person, first person, top down, a fixed side shot, an orbit and a lock-on, with blends, zoom, shoulder switch, shake, kick and a shot that follows the ragdoll.",
                SummaryEs = "El módulo Camera solo, alrededor de la plataforma de la demo de Character: tercera persona, primera persona, cenital, una toma fija lateral, una órbita y un lock-on, con blends, zoom, cambio de hombro, shake, kick y una toma que sigue al ragdoll.",
                ControlsEn = "**1-6** change shot · **mouse** looks around (1, 2) · **L** looks at the ball or stops · **wheel** zooms · **X** switches shoulder · **Q** shakes · **E** kicks · **H** super hit (ragdoll) · **Esc** frees the cursor · **WASD** moves · **Shift** runs · **Space** jumps",
                ControlsEs = "**1-6** cambian de toma · **mouse** mira alrededor (1, 2) · **L** mira la pelota o deja de mirarla · **rueda** zoom · **X** cambia de hombro · **Q** sacude · **E** kick · **H** súper golpe (ragdoll) · **Esc** libera el cursor · **WASD** mueve · **Shift** corre · **Espacio** salta",
                ScenePath = Scene,
                Select = "Main Camera",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "camera.shot.change@1", "camera.shot.revert@1", "camera.shot.is-current@1", "camera.shot.switch-shoulder@1",
                "camera.effect.shake@1", "camera.effect.kick@1", "unity.physics.on-collision-enter@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        // First person: the eyes, from the head bone, and the start angle below the horizon.
        const float EyesForward = 0.12f, EyesUp = 0.09f, FirstPitch = 24;

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder);

            // ---- four low posts at the edge, to see each framing and each blend
            var posts = new GameObject("Posts").transform;
            var violet = b.Material("Camera Violet", new Color(0.506f, 0.549f, 0.973f), 0.4f);
            for (int i = 0; i < 4; i++)
            {
                float a = (45 + i * 90) * Mathf.Deg2Rad;
                b.Primitive(PrimitiveType.Cylinder, "Post " + (i + 1), new Vector3(Mathf.Cos(a) * 1.4f, 0.25f, Mathf.Sin(a) * 1.4f), new Vector3(0.12f, 0.25f, 0.12f), violet, posts);
            }

            // ---- the character, on the spot in the middle
            var prefab = DemoCast.Prefab();
            var player = DemoCharacter.Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            if (character.Driver is DriverCharacterController driver) driver.inPlace = true;
            DemoCharacter.Keep(character);
            var animator = player.GetComponentInChildren<Animator>();
            var hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;

            // The point the character looks at (L turns it on and off), lower and farther than in the Character demo, so
            // the lock-on sees it past the head. Fixed: a camera that follows a dragged ball makes it wander off.
            var ball = DemoCharacter.LookBall(b);
            var drag = ball.GetComponent("StrandDemoDrag");
            if (drag != null) Object.DestroyImmediate(drag);
            ball.transform.position = new Vector3(1.31f, 1, 1.51f);
            // Where it stands again after the super hit, facing the camera.
            new GameObject("Center");

            // ---- the shots, set up like you would in the Inspector
            var shots = new GameObject("Shots").transform;

            var third = Shot<ShotTypeThirdPerson>("Third Person Shot", shots, Vector3.zero, 35);
            third.Shot.IsMain = true;
            third.Type.thirdPerson.distance.Constant = 7;
            // Over the left shoulder: the character stands right of the help panel.
            third.Type.thirdPerson.side.Constant = -0.6f;
            third.Type.thirdPerson.pivotHeight = 1;
            third.Type.thirdPerson.yaw = 200;
            // Shaped by three rings (select the shot to drag them): the middle one is where it starts, low it swings
            // in near the feet, high it looks down from close over the head. Min Pitch is the bottom ring, Max the top.
            third.Type.thirdPerson.pitch = 15;
            third.Type.thirdPerson.minPitch = -30;
            third.Type.thirdPerson.maxPitch = 60;
            third.Type.orbitRings.enabled = true;
            third.Type.orbitRings.top = new OrbitRingsSystem.Ring(6, 3.5f);
            third.Type.orbitRings.middle = new OrbitRingsSystem.Ring(2.7f, 6.8f);
            third.Type.orbitRings.bottom = new OrbitRingsSystem.Ring(0.4f, 4.5f);
            third.Type.zoom.minDistance = 2.5f;
            third.Type.look.mouse = PlayerLook.MouseMode.Always;

            var first = Shot<ShotTypeFirstPerson>("First Person Shot", shots, Vector3.zero, 65);
            Eyes(first.Shot, first.Type, player);
            first.Type.firstPerson.pitch = FirstPitch;
            first.Type.look.mouse = PlayerLook.MouseMode.Always;

            // High and from a corner, not straight down.
            var top = Shot<ShotTypeFixed>("Top Down Shot", shots, new Vector3(3.2f, 7.5f, 4.6f), 35);
            top.Type.lookAt.target.Kind = StrandTarget.Mode.Player;
            top.Type.lookAt.height = 0.9f;

            var side = Shot<ShotTypeFixed>("Side Shot", shots, new Vector3(6.2f, 1.1f, 1.2f), 30);
            side.Type.lookAt.target.Kind = StrandTarget.Mode.Player;
            side.Type.lookAt.height = 1;
            side.Type.noise.enabled = true;

            // An animation shot that loops along a circle around the platform.
            var orbit = Shot<ShotTypeAnimation>("Orbit Shot", shots, Vector3.zero, 35);
            const int Points = 32;
            for (int i = 0; i <= Points; i++)
            {
                float a = (20 + i * 360f / Points) * Mathf.Deg2Rad;
                var point = new GameObject("Orbit Point " + (i + 1)).transform;
                point.SetParent(orbit.Shot.transform, false);
                point.position = new Vector3(Mathf.Sin(a) * 6.5f, 2.4f, Mathf.Cos(a) * 6.5f);
            }
            orbit.Type.animation.duration.Constant = 14;
            orbit.Type.animation.easing = StrandShotCamera.Curve.Linear;
            orbit.Type.animation.loop = true;
            orbit.Type.lookAt.target.Kind = StrandTarget.Mode.Player;
            orbit.Type.lookAt.height = 1;

            var lockOn = Shot<ShotTypeLockOn>("Lock On Shot", shots, Vector3.zero, 40);
            lockOn.Type.lockOn.enemy.Target = ball.transform;
            lockOn.Type.lockOn.distance.Constant = 4.5f;
            lockOn.Type.lockOn.height = 1.3f;
            lockOn.Type.lockOn.side = -1;
            // Also the ball's height above itself: lower keeps both the body and the ball in frame.
            lockOn.Type.lockOn.lookHeight = 0.8f;
            lockOn.Type.zoom.minDistance = 2.5f;

            // H changes to it: it follows the hips through the flight, from where the camera was looking.
            var ragdoll = Shot<ShotTypeThirdPerson>("Ragdoll Shot", shots, Vector3.zero, 40);
            if (hips != null) ragdoll.Type.thirdPerson.target.Target = hips;
            ragdoll.Type.thirdPerson.distance.Constant = 6;
            ragdoll.Type.thirdPerson.pivotHeight = 0.3f;
            ragdoll.Type.thirdPerson.damping = 0.08f;
            ragdoll.Type.thirdPerson.minPitch = 5;
            ragdoll.Type.thirdPerson.maxPitch = 80;
            ragdoll.Type.zoom.minDistance = 2.5f;
            ragdoll.Type.look.mouse = PlayerLook.MouseMode.Always;
            // The empty character capsule left standing in the middle would push it in.
            ragdoll.Shot.AvoidWalls = false;

            // ---- the camera
            var mainCamera = UnityEngine.Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 35;
                mainCamera.nearClipPlane = 0.05f;
                var rotation = Quaternion.Euler(14, 200, 0);
                mainCamera.transform.SetPositionAndRotation(Vector3.up + rotation * Vector3.back * 7, rotation);
                var main = mainCamera.gameObject.AddComponent<StrandMainCamera>();
                // The mouse turns the third and first person cameras without a button, like a game; Esc frees the cursor.
                main.LockCursor = true;
                // The ball (Ignore Raycast) never pushes the camera in.
                var settings = new SerializedObject(main);
                settings.FindProperty("wallLayers").intValue = Physics.DefaultRaycastLayers;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            DemoHelp.Show(
                "<size=20><b>Camera</b></size>",
                "",
                "<b>1</b>  third person",
                "<b>2</b>  first person",
                "<b>3</b>  top down",
                "<b>4</b>  fixed side",
                "<b>5</b>  orbit",
                "<b>6</b>  lock-on to the ball",
                "<b>Mouse</b>  look around (1, 2)",
                "<b>L</b>  look at the ball, or stop",
                "<b>Wheel</b>  zoom (1, 6)",
                "<b>X</b>  switch shoulder (1, 6)",
                "<b>Q</b>  shake   <b>E</b>  kick",
                "<b>H</b>  super hit (ragdoll)",
                "<b>Esc</b>  free the cursor",
                "<b>WASD</b>  walk  <b>Shift</b>  run",
                "<b>Space</b>  jump");

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = mainCamera != null ? mainCamera.gameObject : player;
            Debug.Log("[Strand] The Camera demo created at " + Scene + ". Press Play and change shots with 1 to 6.");
        }

        /// <summary>
        /// A first person shot at the eyes, on the neck bone (the head shrinks away while the shot is shown): the view moves
        /// with the body as it walks, and looking down shows the chest, the arms and the hands. The body turns with the view,
        /// so WASD walks where you look.
        /// </summary>
        internal static void Eyes(StrandShotCamera shot, ShotTypeFirstPerson type, GameObject player)
        {
            var animator = player.GetComponentInChildren<Animator>();
            bool human = animator != null && animator.isHuman;
            var head = human ? animator!.GetBoneTransform(HumanBodyBones.Head) : null;
            var neck = human ? animator!.GetBoneTransform(HumanBodyBones.Neck) : null;
            if (head != null)
            {
                var eyes = new GameObject("First Person Eyes").transform;
                eyes.position = head.position + player.transform.forward * EyesForward + Vector3.up * EyesUp;
                eyes.SetParent(neck != null ? neck : head, true);
                type.firstPerson.target.Target = eyes;
                type.firstPerson.eyeHeight.Constant = 0;
            }
            type.headBobbing.enabled = false;
            // It looks where the character faces, not back at the third person camera behind its head.
            type.firstPerson.matchView = false;
            var body = AddProjectScript(player, "StrandDemoFirstPersonBody");
            if (body == null) return;
            var so = new SerializedObject(body);
            so.FindProperty("shot").objectReferenceValue = shot;
            so.FindProperty("head").objectReferenceValue = head;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// shortcut: the demo helper StrandDemoFirstPersonBody is a script in the project (Assets/Strand Characters/Scripts),
        /// not the package; without it the body turns as it walks and the head stays in first person.
        /// </summary>
        static Component? AddProjectScript(GameObject go, string name)
        {
            var type = TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == name);
            return type != null ? go.AddComponent(type) : null;
        }

        /// <summary>A Shot Camera of type <typeparamref name="T"/>, like GameObject > Strand > Camera makes.</summary>
        static (StrandShotCamera Shot, T Type) Shot<T>(string name, Transform parent, Vector3 position, float fov) where T : ShotType, new()
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var shot = go.AddComponent<StrandShotCamera>();
            shot.FieldOfView.Constant = fov;
            return (shot, shot.Use<T>());
        }
    }
}
