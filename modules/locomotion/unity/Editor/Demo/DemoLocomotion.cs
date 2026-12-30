#nullable enable
using System.Collections.Generic;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Locomotion.Demo
{
    /// <summary>
    /// The Locomotion module: walk, run and sprint, turning to where it goes or to where the camera looks, aiming, and two
    /// overlays that hold a rifle or a pistol over the same legs.
    /// </summary>
    [InitializeOnLoad]
    static class DemoLocomotion
    {
        const string Id = "locomotion", Folder = DemoLayout.Root + "/Locomotion", Scene = Folder + "/Locomotion.unity";
        const string Data = "Packages/com.helixstudios.strand.locomotion/Editor/Demo/Data/locomotion.json";
        const string Turn = "<Keyboard>/r|<Gamepad>/buttonNorth", Hold = "<Keyboard>/q|<Gamepad>/rightShoulder";

        static DemoLocomotion() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Locomotion", false, 37)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "footprints",
                TitleEn = "Module: Locomotion",
                TitleEs = "Módulo: Locomotion",
                SummaryEn = "One character, many ways to move: walk, run and sprint, turn to where it goes or keep looking where the camera looks, aim, and hold a rifle or a pistol over the same legs.",
                SummaryEs = "Un personaje y muchas formas de moverse: caminar, correr y correr a fondo, girar hacia donde va o mirar siempre donde mira la cámara, apuntar, y llevar un rifle o una pistola sobre las mismas piernas.",
                ControlsEn = "**WASD** moves · **Shift** sprints · **1** walk · **2** run · **R** turn with the camera on / off · **right mouse** aims · **Q** next overlay",
                ControlsEs = "**WASD** mueve · **Shift** corre a fondo · **1** caminar · **2** correr · **R** girar con la cámara sí / no · **botón derecho** apunta · **Q** siguiente overlay",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "locomotion.action.set-gait@1", "locomotion.event.on-gait-change@1", "locomotion.state.gait@1", "locomotion.event.on-overlay-change@1", "locomotion.state.overlay@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, 24f);
            DemoCharacter.FallZone();

            var player = DemoCharacter.Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), DemoCast.Prefab());
            player.tag = "Player";
            var locomotion = player.AddComponent<StrandLocomotion>();
            // Close to the speeds the free clips were made for, so the feet do not slide.
            locomotion.Gaits.walk = new SpeedSet(1.4f, 1.3f, 1.4f);
            locomotion.Gaits.run = new SpeedSet(3.6f, 1.9f, 1.9f);
            locomotion.Gaits.sprint = new SpeedSet(5.4f, 1.9f, 1.9f);
            locomotion.Rotation.toggleInput = Turn;
            locomotion.Overlays.nextInput = Hold;
            var steel = b.Material("Gun", new Color(0.16f, 0.17f, 0.2f));
            locomotion.Overlays.list = new List<StrandOverlay?>
            {
                Overlay(b, "Rifle", "STR_Free_Aim_Rifle", Gun(b, "Rifle", steel, 0.7f), true, new Vector3(0, -0.03f, 0.2f), Vector3.up),
                Overlay(b, "Pistol", "STR_Free_Aim_Pistol", Gun(b, "Pistol", steel, 0.2f), false, new Vector3(-0.05f, -0.05f, -0.06f), Vector3.right),
            };

            DemoCharacter.Follow(player, 5f, 14, 0);
            var walking = player.GetComponent<StrandCharacter>().Player as PlayerDirectional;
            DemoHelp.Show("Locomotion",
                HelpRow.Of(walking?.move ?? "wasd", "move"),
                HelpRow.Of(walking?.run ?? "", "sprint (hold)"),
                HelpRow.Of("<Keyboard>/1|<Gamepad>/dpad/left", "walk"),
                HelpRow.Of("<Keyboard>/2|<Gamepad>/dpad/right", "run"),
                HelpRow.Of(Turn, "turn with the camera"),
                HelpRow.Of(locomotion.Aiming.input, "aim (hold)"),
                HelpRow.Of(Hold, "rifle, pistol, nothing"));

            DemoData.Attach(DemoData.LoadAt(Data), GameObject.Find, Folder);
            b.SaveScene(scene, Scene);
        }

        /// <summary>A plain gun, <paramref name="barrel"/> meters long: its grip at the origin, its barrel along +Z.</summary>
        static GameObject Gun(DemoBuilder b, string name, Material steel, float barrel)
        {
            var gun = new GameObject(name);
            b.Primitive(PrimitiveType.Cube, "Grip", new Vector3(0, -0.04f, 0), new Vector3(0.03f, 0.12f, 0.045f), steel, gun.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Barrel", new Vector3(0, 0.04f, barrel / 2 - 0.06f), new Vector3(0.04f, 0.05f, barrel), steel, gun.transform, keepCollider: false);
            return b.Prefab(gun);
        }

        /// <summary>
        /// An overlay asset: the upper body of a clip, found by name, what the right hand holds, and where the left wrist goes
        /// on it (<paramref name="palm"/>: the way that palm faces), both in the prop's axes.
        /// </summary>
        static StrandOverlay Overlay(DemoBuilder b, string name, string clip, GameObject prop, bool noSprint, Vector3 wrist, Vector3 palm)
        {
            string path = $"{Folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var overlay = ScriptableObject.CreateInstance<StrandOverlay>();
            AssetDatabase.CreateAsset(overlay, path);
            var so = new SerializedObject(overlay);
            so.FindProperty("_displayName").stringValue = name;
            so.FindProperty("_clip").objectReferenceValue = AssetDatabase.FindAssets(clip + " t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).FirstOrDefault(c => c.name == clip);
            so.FindProperty("_prop").objectReferenceValue = prop;
            // In the palm, the barrel along the fingers and the sights towards the thumb.
            so.FindProperty("_pose.PropPosition").vector3Value = new Vector3(0.08f, -0.03f, 0);
            so.FindProperty("_pose.PropRotation").vector3Value = new Vector3(0, 90, 90);
            so.FindProperty("_pose.LeftHand.Use").boolValue = true;
            so.FindProperty("_pose.LeftHand.Anchor").intValue = (int)OverlayAnchor.Prop;
            so.FindProperty("_pose.LeftHand.Position").vector3Value = wrist;
            so.FindProperty("_pose.LeftHand.Palm").vector3Value = palm;
            so.FindProperty("_noSprint").boolValue = noSprint;
            so.ApplyModifiedPropertiesWithoutUndo();
            return overlay;
        }
    }
}
