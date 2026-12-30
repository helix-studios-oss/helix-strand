#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Ragdoll.Demo
{
    /// <summary>
    /// The Ragdoll module: three dummies and the player, all with a Strand Ragdoll. A light hit swings a limb, a hard one
    /// knocks the body down, an arm can go limp, and whoever falls gets up by itself.
    /// </summary>
    [InitializeOnLoad]
    static class DemoRagdoll
    {
        const string Id = "ragdoll", Folder = DemoLayout.Root + "/Ragdoll", Scene = Folder + "/Ragdoll.unity";
        const string Data = "Packages/com.helixstudios.strand.ragdoll/Editor/Demo/Data/ragdoll.json";

        static DemoRagdoll() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Ragdoll", false, 36)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "zap",
                TitleEn = "Module: Ragdoll",
                TitleEs = "Módulo: Ragdoll",
                SummaryEn = "Four bodies and four ways to hit them: a light blow swings a limb, a hard one knocks the body down, an arm goes limp, and you can fall too. Whoever falls gets up by itself, from its back or from its belly.",
                SummaryEs = "Cuatro cuerpos y cuatro formas de golpearlos: un golpe suave sacude una parte, uno fuerte tira el cuerpo, un brazo queda flojo, y vos también podés caerte. El que cae se levanta solo, boca arriba o boca abajo.",
                ControlsEn = "**WASD** moves · **Shift** runs · **1** light hit · **2** hard hit · **3** limp arm on / off · **F** you fall · **Enter** restarts",
                ControlsEs = "**WASD** mueve · **Shift** corre · **1** golpe suave · **2** golpe fuerte · **3** brazo flojo sí / no · **F** te caés · **Enter** reinicia",
                ScenePath = Scene,
                Select = "Hard",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "ragdoll.action.hit@1", "ragdoll.action.fall@1", "ragdoll.action.limp@1", "ragdoll.action.unlimp@1", "ragdoll.event.on-get-up@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, 9f);
            new GameObject("Game");

            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -2.5f), new Color(0.655f, 0.545f, 0.98f), DemoCast.Prefab());
            player.tag = "Player";
            player.AddComponent<StrandRagdoll>();
            foreach (var (name, role, x) in new[] { ("Light", "Civilian", -2.4f), ("Hard", "Enemy", 0f), ("Arm", "Healer", 2.4f) })
                DemoCharacter.Npc(b, name, role, new Vector3(x, 0, 1.4f), 180, new Color(0.85f, 0.3f, 0.25f)).AddComponent<StrandRagdoll>();

            DemoCharacter.Follow(player, 6f, 16, 0);
            var walking = player.GetComponent<StrandCharacter>().Player as PlayerDirectional;
            DemoHelp.Show("Ragdoll",
                HelpRow.Of(walking?.move ?? "wasd", "walk"),
                HelpRow.Of(walking?.run ?? "", "run (hold)"),
                HelpRow.Of("<Keyboard>/1|<Gamepad>/dpad/left", "light hit: a limb swings"),
                HelpRow.Of("<Keyboard>/2|<Gamepad>/dpad/up", "hard hit: down it goes"),
                HelpRow.Of("<Keyboard>/3|<Gamepad>/dpad/right", "limp arm on / off"),
                HelpRow.Of("<Keyboard>/f|<Gamepad>/buttonNorth", "you fall"),
                HelpRow.Of("<Keyboard>/enter|<Gamepad>/start", "restart"));

            DemoData.Attach(DemoData.LoadAt(Data), GameObject.Find, Folder);
            b.SaveScene(scene, Scene);
        }
    }
}
