#nullable enable
using UnityEditor;
using UnityEngine;
using D = Strand.Unity.Editing.StrandDemoDocuments;

namespace Strand.Unity.Editing
{
    /// <summary>Basics: a key, a door and a lamp. Variables, input, tweens, sounds, save and load.</summary>
    internal static class DemoBasics
    {
        const string Folder = DemoLayout.Root + "/1 Basics";
        const string Scene = DemoLayout.Scenes + "/1 Basics.unity";

        public static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = "basics",
                Level = "basics",
                Icon = "key-round",
                TitleEn = "Basics: the door and the key",
                TitleEs = "Basics: la puerta y la llave",
                SummaryEn = "Pick up a key, watch the lamp turn green and open the door. Small Events that each do one thing.",
                SummaryEs = "Agarrá una llave, mirá cómo la lámpara se pone verde y abrí la puerta. Events chicos que hacen una sola cosa.",
                ControlsEn = "**K** picks up the key · **Space** opens the door · **F5** saves · **F9** loads",
                ControlsEs = "**K** agarra la llave · **Espacio** abre la puerta · **F5** guarda · **F9** carga",
                ScenePath = Scene,
                Select = "Door",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "core.lifecycle.on-start@1", "input.button.on-press@1", "core.variables.set@1", "core.variables.on-change@1",
                "core.control.if@1", "core.control.else@1", "tween.transform.move-by@1", "audio.sound.play@1", "save.game.save@1",
            });
            info.Events.AddRange(new[]
            {
                ("Game", D.Welcome), ("Game", D.Save), ("Game", D.Load), ("Key", D.Spin), ("Key", D.Float),
                ("Key", D.PickUp), ("Lamp", D.LampColor), ("Door", D.OpenDoor),
            });
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0, 4.5f, -9f);
                camera.transform.rotation = Quaternion.Euler(18, 0, 0);
            }

            var ground = b.Primitive(PrimitiveType.Plane, "Ground", Vector3.zero, new Vector3(2, 1, 2), b.Material("Ground", new Color(0.55f, 0.57f, 0.6f)));
            var wall = b.Material("Wall", new Color(0.78f, 0.76f, 0.72f));
            b.Primitive(PrimitiveType.Cube, "Wall Left", new Vector3(-3.1f, 1.25f, 3), new Vector3(4, 2.5f, 0.3f), wall);
            b.Primitive(PrimitiveType.Cube, "Wall Right", new Vector3(3.1f, 1.25f, 3), new Vector3(4, 2.5f, 0.3f), wall);
            var door = b.Primitive(PrimitiveType.Cube, "Door", new Vector3(0, 1.25f, 3), new Vector3(2.2f, 2.5f, 0.25f), b.Material("Door", new Color(0.55f, 0.33f, 0.2f)));
            var lamp = b.Primitive(PrimitiveType.Sphere, "Lamp", new Vector3(0, 2.95f, 2.75f), Vector3.one * 0.4f, b.Material("Lamp", new Color(0.9f, 0.2f, 0.2f)));
            var key = b.Primitive(PrimitiveType.Cube, "Key", new Vector3(-3, 0.8f, 0), new Vector3(0.25f, 0.25f, 0.9f), b.Material("Key", new Color(1f, 0.8f, 0.15f)));
            var game = new GameObject("Game");
            ground.transform.SetAsFirstSibling();

            b.Globals("Basics Globals", DemoBuilder.Bool("hasKey"));
            var pickup = b.Sound("Pickup", DemoAudio.Pickup());
            var open = b.Sound("Door", DemoAudio.Door());
            var locked = b.Sound("Locked", DemoAudio.Locked());
            var chime = b.Sound("Saved", DemoAudio.Chime());

            DemoBuilder.AddEvent(game, D.Welcome);
            DemoBuilder.AddEvent(game, D.Save, chime);
            DemoBuilder.AddEvent(game, D.Load, chime);
            DemoBuilder.AddEvent(key, D.Spin);
            DemoBuilder.AddEvent(key, D.Float);
            DemoBuilder.AddEvent(key, D.PickUp, pickup);
            DemoBuilder.AddEvent(lamp, D.LampColor);
            DemoBuilder.AddEvent(door, D.OpenDoor, open, locked, lamp);
            DemoBuilder.AddSaveState(key, "demo-key", active: true);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = door;
            EditorGUIUtility.PingObject(door);
            Debug.Log("[Strand] Basics demo created at " + Scene + ". Press Play: K picks up the key, Space opens the door, F5 saves, F9 loads.");
        }
    }
}
