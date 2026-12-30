#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Traversal.Demo
{
    /// <summary>
    /// The Traversal module: a low wall to vault, a bar to slide under, a block to climb, a ledge to hang from, a ladder and
    /// a zip line, each one a plain box with one component on it.
    /// </summary>
    [InitializeOnLoad]
    static class DemoTraversal
    {
        const string Id = "traversal", Folder = DemoLayout.Root + "/Traversal", Scene = Folder + "/Traversal.unity";
        const string Data = "Packages/com.helixstudios.strand.traversal/Editor/Demo/Data/traversal.json";

        static DemoTraversal() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Traversal", false, 38)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "mountain",
                TitleEn = "Module: Traversal",
                TitleEs = "Módulo: Traversal",
                SummaryEn = "A small course: vault a low wall, slide under a bar, climb onto a block, hang from a ledge, go up a ladder and come down a zip line. Jump and crouch do it all; the character measures what is in front of it.",
                SummaryEs = "Un circuito chico: saltar una pared baja, pasar por debajo de una barra, subir a un bloque, colgarse de un borde, trepar una escalera y bajar por una tirolesa. Se hace todo con saltar y agacharse; el personaje mide lo que tiene delante.",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** vaults, climbs, grabs a ledge, lets go · **C** slides (running) or drops from an edge · walk into the ladder to climb it",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta la pared, sube, agarra un borde, se suelta · **C** se desliza (corriendo) o baja de un borde · caminá contra la escalera para treparla",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "traversal.event.on-parkour@1", "traversal.state.parkour@1", "traversal.event.on-start@1", "traversal.event.on-end@1", "traversal.action.let-go@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, 13f);
            DemoCharacter.FallZone();

            // ---- the course, from left to right
            var stone = b.Material("Stone", new Color(0.72f, 0.7f, 0.66f));
            var wood = b.Material("Wood", new Color(0.5f, 0.34f, 0.2f));
            GameObject Box(string name, Vector3 floor, Vector3 size, Material m) => b.Primitive(PrimitiveType.Cube, name, floor + Vector3.up * size.y / 2, size, m);
            Box("Low Wall", new Vector3(-6, 0, 0), new Vector3(3, 0.9f, 0.35f), stone);
            Box("Bar", new Vector3(-6, 1.15f, 5), new Vector3(3, 0.9f, 0.35f), wood);
            Box("Bar Post Left", new Vector3(-7.6f, 0, 5), new Vector3(0.2f, 2.05f, 0.35f), wood);
            Box("Bar Post Right", new Vector3(-4.4f, 0, 5), new Vector3(0.2f, 2.05f, 0.35f), wood);
            Box("Block", new Vector3(-1.5f, 0, 4), new Vector3(3, 1.8f, 3), stone);
            Box("High Block", new Vector3(3, 0, 4), new Vector3(3, 2.5f, 3), stone);
            var ledge = new GameObject("Ledge").AddComponent<StrandLedge>();
            ledge.transform.SetPositionAndRotation(new Vector3(3, 2.5f, 2.5f), Quaternion.Euler(0, 180, 0));
            ledge.Length = 2.6f;

            const float Tower = 4f;
            Box("Tower", new Vector3(8, 0, 4), new Vector3(3, Tower, 3), stone);
            var ladder = new GameObject("Ladder").AddComponent<StrandClimbable>();
            ladder.transform.SetPositionAndRotation(new Vector3(8, 0, 2.42f), Quaternion.Euler(0, 180, 0));
            ladder.Height = Tower;
            foreach (float side in new[] { -0.28f, 0.28f }) b.Primitive(PrimitiveType.Cube, "Rail", new Vector3(side, Tower / 2, 0), new Vector3(0.06f, Tower, 0.06f), wood, ladder.transform, keepCollider: false);
            for (float y = 0.3f; y < Tower; y += 0.35f) b.Primitive(PrimitiveType.Cube, "Rung", new Vector3(0, y, 0), new Vector3(0.56f, 0.05f, 0.05f), wood, ladder.transform, keepCollider: false);

            var line = new GameObject("Zip Line").AddComponent<StrandZipline>();
            var top = new Vector3(7.4f, Tower + 2.3f, 3.2f);
            var end = new GameObject("Zip Line End").transform;
            end.position = new Vector3(-3, 2.3f, -7);
            line.transform.SetPositionAndRotation(top, Quaternion.LookRotation(end.position - top));
            line.End = end;
            line.Speed = 7;
            var rope = b.Primitive(PrimitiveType.Cylinder, "Rope", (top + end.position) / 2, new Vector3(0.05f, Vector3.Distance(top, end.position) / 2, 0.05f), wood, keepCollider: false);
            rope.transform.up = end.position - top;
            Box("Post High", new Vector3(top.x + 0.2f, Tower, top.z + 0.2f), new Vector3(0.15f, top.y - Tower + 0.2f, 0.15f), wood);
            Box("Post Low", new Vector3(end.position.x - 0.3f, 0, end.position.z - 0.4f), new Vector3(0.15f, end.position.y + 0.2f, 0.15f), wood);

            // ---- the character
            var player = DemoCharacter.Character(b, "Player", new Vector3(-6, 0, -4), new Color(0.655f, 0.545f, 0.98f), DemoCast.Prefab());
            player.tag = "Player";
            var parkour = player.AddComponent<StrandParkour>();
            // The free clips are a vault, a climb, a hang and a roll: each move uses the nearest one.
            var states = parkour.AnimationStates;
            (states.vaultOver, states.stepUp, states.slide) = ("Vault", "Vault", "Roll");
            (states.climb, states.zipline) = ("Hang", "Hang");
            (states.ledgeGrab, states.dropToLedge, states.jumpDown) = ("Jump", "", "");
            states.speedParameter = "ActionSpeed";

            DemoCharacter.Follow(player, 6.5f, 18, 0);
            var walking = player.GetComponent<StrandCharacter>().Player as PlayerDirectional;
            DemoHelp.Show("Traversal",
                HelpRow.Of(walking?.move ?? "wasd", "walk, climb, shimmy"),
                HelpRow.Of(walking?.run ?? "", "run (hold)"),
                HelpRow.Of(walking?.jump ?? "", "low wall: vault"),
                HelpRow.Of(walking?.jump ?? "", "block: climb up"),
                HelpRow.Of(walking?.jump ?? "", "ledge: grab it"),
                HelpRow.Of(walking?.crouch ?? "", "running: slide under"),
                HelpRow.Of(walking?.crouch ?? "", "at an edge: hang"),
                HelpRow.Words("Ladder", "walk into it"),
                HelpRow.Words("Rope", "jump at it"),
                HelpRow.Of("<Keyboard>/enter|<Gamepad>/start", "restart"));

            DemoData.Attach(DemoData.LoadAt(Data), GameObject.Find, Folder);
            b.SaveScene(scene, Scene);
        }
    }
}
