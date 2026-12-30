#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Mounts.Demo
{
    /// <summary>
    /// The Mounts module: a hover bike made of plain shapes, to get on, ride, jump with, leave and whistle for. A horse is
    /// the same component on a model with an Animator.
    /// </summary>
    [InitializeOnLoad]
    static class DemoMounts
    {
        const string Id = "mounts", Folder = DemoLayout.Root + "/Mounts", Scene = Folder + "/Mounts.unity";
        const string Data = "Packages/com.helixstudios.strand.mounts/Editor/Demo/Data/mounts.json";

        static DemoMounts() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Mounts", false, 39)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "bike",
                TitleEn = "Module: Mounts",
                TitleEs = "Módulo: Mounts",
                SummaryEn = "A hover bike to ride: get on from the nearest side, speed up through its gaits, jump, get off and whistle for it. A horse is the same component on a model with its animations.",
                SummaryEs = "Una moto flotante para montar: subite por el lado más cercano, acelerá pasando por sus marchas, saltá, bajate y llamala con un silbido. Un caballo es el mismo componente sobre un modelo con sus animaciones.",
                ControlsEn = "**WASD** moves · **E** gets on and off · **Shift** speeds up · **Space** jumps · **U** whistles for it",
                ControlsEs = "**WASD** mueve · **E** sube y baja · **Shift** acelera · **Espacio** salta · **U** la llama con un silbido",
                ScenePath = Scene,
                Select = "Hover Bike",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "mounts.event.on-mount@1", "mounts.event.on-dismount@1", "mounts.event.on-gait@1", "mounts.mount.gait@1", "mounts.event.on-call@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, 45f);
            DemoCharacter.FallZone();
            var post = b.Material("Post", new Color(0.95f, 0.75f, 0.25f));
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5;
                b.Primitive(PrimitiveType.Cylinder, "Post", new Vector3(Mathf.Cos(a) * 18, 0.6f, Mathf.Sin(a) * 18), new Vector3(0.3f, 0.6f, 0.3f), post);
            }
            b.Primitive(PrimitiveType.Cube, "Hurdle", new Vector3(0, 0.25f, 12), new Vector3(5, 0.5f, 0.3f), post);

            var bike = Bike(b);
            bike.transform.position = new Vector3(1.8f, 0, 1.5f);

            var player = DemoCharacter.Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), DemoCast.Prefab());
            player.tag = "Player";
            var rider = player.AddComponent<StrandRider>();

            DemoCharacter.Follow(player, 7f, 16, 0);
            var walking = player.GetComponent<StrandCharacter>().Player as PlayerDirectional;
            DemoHelp.Show("Mounts",
                HelpRow.Of(walking?.move ?? "wasd", "walk, steer"),
                HelpRow.Of(rider.Player.mount, "get on / off"),
                HelpRow.Of(walking?.run ?? "", "riding: speed up (hold)"),
                HelpRow.Of(walking?.jump ?? "", "riding: jump"),
                HelpRow.Of(rider.Player.whistle, "whistle for it"));

            DemoData.Attach(DemoData.LoadAt(Data), GameObject.Find, Folder);
            b.SaveScene(scene, Scene);
        }

        /// <summary>A bike of plain shapes on a Strand Mount, with the points the rider's hands, feet and knees go to.</summary>
        static GameObject Bike(DemoBuilder b)
        {
            var go = new GameObject("Hover Bike");
            var body = b.Material("Bike", new Color(0.2f, 0.55f, 0.85f));
            var dark = b.Material("Bike Dark", new Color(0.14f, 0.15f, 0.18f));
            var glow = b.Material("Bike Glow", new Color(0.4f, 0.95f, 1f), 1.5f);
            var trunk = go.AddComponent<BoxCollider>();
            (trunk.center, trunk.size) = (new Vector3(0, 0.75f, 0), new Vector3(0.5f, 0.6f, 2.1f));

            Transform Point(string name, Transform parent, Vector3 at, Vector3 forward)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.SetLocalPositionAndRotation(at, Quaternion.LookRotation(forward));
                return t;
            }
            void Part(PrimitiveType shape, string name, Vector3 at, Vector3 size, Material m, float pitch = 0, float roll = 0) =>
                b.Primitive(shape, name, at, size, m, go.transform, keepCollider: false).transform.localRotation = Quaternion.Euler(pitch, 0, roll);
            Part(PrimitiveType.Capsule, "Body", new Vector3(0, 0.75f, 0), new Vector3(0.36f, 1.05f, 0.42f), body, 90);
            Part(PrimitiveType.Cube, "Saddle", new Vector3(0, 0.96f, -0.2f), new Vector3(0.3f, 0.08f, 0.7f), dark);
            Part(PrimitiveType.Cylinder, "Column", new Vector3(0, 1.08f, 0.52f), new Vector3(0.07f, 0.24f, 0.07f), dark, -20);
            Part(PrimitiveType.Cylinder, "Handlebar", new Vector3(0, 1.28f, 0.45f), new Vector3(0.05f, 0.34f, 0.05f), dark, 0, 90);
            Part(PrimitiveType.Cylinder, "Footrest", new Vector3(0, 0.42f, 0.02f), new Vector3(0.06f, 0.42f, 0.06f), dark, 0, 90);
            foreach (float z in new[] { -0.75f, 0.75f }) Part(PrimitiveType.Cylinder, "Hover Disc", new Vector3(0, 0.38f, z), new Vector3(0.55f, 0.05f, 0.55f), glow);

            var mount = go.AddComponent<StrandMount>();
            var seat = Point("Seat", go.transform, new Vector3(0, 1f, -0.1f), Vector3.forward);
            var points = mount.Seat;
            points.seat = seat;
            foreach (int side in new[] { -1, 1 })
            {
                string name = side < 0 ? " L" : " R";
                var foot = Point("Footrest" + name, seat, new Vector3(0.32f * side, -0.52f, 0.12f), Vector3.forward);
                var knee = Point("Knee" + name, seat, new Vector3(0.55f * side, 0, 0.6f), Vector3.forward);
                var hand = Point("Grip" + name, seat, new Vector3(0.27f * side, 0.3f, 0.52f), Vector3.forward);
                if (side < 0) (points.leftFoot, points.leftKnee, points.leftHand) = (foot, knee, hand);
                else (points.rightFoot, points.rightKnee, points.rightHand) = (foot, knee, hand);
            }
            return go;
        }
    }
}
