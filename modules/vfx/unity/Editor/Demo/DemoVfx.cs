#nullable enable
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Modules.Stats;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Vfx.Demo
{
    /// <summary>
    /// The death effect with Character and Stats on the studio platform: three dummies and the player, each with a
    /// Strand Death Effect. 1, 2 and 3 kill a dummy (the first as it stands, the second falls into its ragdoll and
    /// breaks up on the floor, the third with bigger cubes and a harder burst), K kills them all, 4 kills the player.
    /// Everyone comes back a moment after their effect ends. No sounds. Events: Editor/Demo/Data/vfx.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoVfx
    {
        const string Id = "vfx";
        const string Folder = DemoLayout.Root + "/Modules/VFX";
        const string Scene = DemoLayout.Root + "/Modules/VFX.unity";
        const string Data = "Packages/com.helixstudios.strand.vfx/Editor/Demo/Data/vfx.json";
        // The same bindings as the Events in Data/vfx.json.
        const string Kill1 = "<Keyboard>/1|<Gamepad>/dpad/left";
        const string Kill2 = "<Keyboard>/2|<Gamepad>/dpad/up";
        const string Kill3 = "<Keyboard>/3|<Gamepad>/dpad/right";
        const string KillAll = "<Keyboard>/k|<Gamepad>/buttonNorth";
        const string KillPlayer = "<Keyboard>/4|<Gamepad>/dpad/down";
        const string Restart = "<Keyboard>/enter|<Gamepad>/start";
        const string Orbit = "<Mouse>/rightButton|<Gamepad>/rightStick";
        const float Radius = 7f;

        static DemoVfx() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/VFX", false, 35)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "sparkles",
                TitleEn = "Module: VFX",
                TitleEs = "Módulo: VFX",
                SummaryEn = "The death effect with Character and Stats: three dummies and the player break into translucent cubes that glitch, fall, bounce and go out like sparks. One dies as it stands, one falls into its ragdoll first, one bursts with bigger cubes. Everyone comes back. No sounds.",
                SummaryEs = "El efecto de muerte con Character y Stats: tres muñecos y el jugador se deshacen en cubitos translúcidos que saltan como glitches, caen, rebotan y se apagan como chispas. Uno muere de pie, otro cae primero en ragdoll y el tercero estalla con cubos más grandes. Todos vuelven a aparecer. Sin sonido.",
                ControlsEn = "**WASD** moves · **Shift** runs · **1 / 2 / 3** kill a dummy · **K** kills the three · **4** kills you · **right mouse** turns the camera · **Enter** restarts",
                ControlsEs = "**WASD** mueve · **Shift** corre · **1 / 2 / 3** matan a un muñeco · **K** mata a los tres · **4** te mata a vos · **botón derecho** gira la cámara · **Enter** reinicia",
                ScenePath = Scene,
                Select = "Dummy 1",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                VfxModule.OnEnd, VfxModule.OnStart, VfxModule.Play, VfxModule.Restore,
                "stats.damage.deal@1", "stats.attribute.on-empty@1", "stats.attribute.fill@1", "character.action.ragdoll@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            var platform = DemoCharacter.Studio(b, Folder, Radius);
            // A dark floor: the cubes are white, and on the studio's pale stone they would hardly show.
            var stone = platform.GetComponent<MeshRenderer>().sharedMaterials;
            var floor = b.Material("VFX Floor", new Color(0.115f, 0.125f, 0.16f));
            // Matt, so the key light leaves no bright patch on it.
            if (floor.HasProperty("_Smoothness")) floor.SetFloat("_Smoothness", 0.1f);
            if (floor.HasProperty("_Glossiness")) floor.SetFloat("_Glossiness", 0.1f);
            if (floor.HasProperty("_SpecularHighlights"))
            {
                floor.SetFloat("_SpecularHighlights", 0f);
                floor.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            stone[0] = floor;
            platform.GetComponent<MeshRenderer>().sharedMaterials = stone;
            new GameObject("Game");

            // ---- the player: it can die too
            var prefab = DemoCharacter.Prefab();
            var start = new Vector3(0, 0, -1.8f);
            var player = DemoCharacter.Character(b, "Player", start, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            Settle(player);
            Health(player, false);
            player.AddComponent<StrandDeathEffect>();
            new GameObject("Player Spot").transform.SetPositionAndRotation(start, Quaternion.identity);

            // ---- three dummies, three ways to go
            var red = b.Material("VFX Dummy", new Color(0.85f, 0.27f, 0.25f));
            // 1: as it stands, with the effect as it comes.
            Dummy(b, "Dummy 1", new Vector3(-2.2f, 0, 0.9f), 160, prefab, red);
            // 2: its Events drop it into its ragdoll, and it breaks up on the floor a moment later.
            var fallen = Dummy(b, "Dummy 2", new Vector3(0, 0, 1.9f), 180, prefab, red);
            fallen.When.delay = 1.3f;
            // 3: bigger cubes, a harder burst, all in jerks.
            var loud = Dummy(b, "Dummy 3", new Vector3(2.2f, 0, 0.9f), 200, prefab, red);
            var cubes = loud.Use<DeathEffectGlitchCubes>();
            cubes.cubes.size = 0.06f;
            cubes.cubes.opacity = 0.4f;
            cubes.burst.force = 1.7f;
            cubes.glitch.amount = 1f;
            cubes.fall.gravity = 1f;
            cubes.fall.bounce = 0.5f;
            cubes.fade.life = 2.4f;

            // ---- the camera: behind the player and a little to its right, so the player hides none of the dummies
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 40;
                mainCamera.nearClipPlane = 0.05f;
                var follow = mainCamera.gameObject.AddComponent<StrandFollowCamera>();
                follow.Target = player.transform;
                follow.Distance = 5f;
                follow.Pitch = 14;
                follow.Yaw = -18;
                var settings = new SerializedObject(follow);
                settings.FindProperty("lookHeight").floatValue = 1.1f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var rotation = Quaternion.Euler(14, -18, 0);
                mainCamera.transform.SetPositionAndRotation(start + Vector3.up * 1.1f + rotation * Vector3.back * 5f, rotation);
            }

            var walking = player.GetComponent<StrandCharacter>().Player as PlayerDirectional;
            DemoCharacter.Help("VFX",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(walking?.run ?? "", "run (hold)"),
                DemoCharacter.HelpRow.Of(Kill1, "kill dummy 1 (as it stands)"),
                DemoCharacter.HelpRow.Of(Kill2, "kill dummy 2 (ragdoll first)"),
                DemoCharacter.HelpRow.Of(Kill3, "kill dummy 3 (big cubes)"),
                DemoCharacter.HelpRow.Of(KillAll, "kill the three"),
                DemoCharacter.HelpRow.Of(KillPlayer, "kill yourself"),
                DemoCharacter.HelpRow.Of(Orbit, "turn the camera"),
                DemoCharacter.HelpRow.Of(Restart, "restart"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            var first = GameObject.Find("Dummy 1");
            Selection.activeGameObject = first;
            EditorGUIUtility.PingObject(first);
            Debug.Log("[Strand] The VFX demo created at " + Scene + ". Press Play and kill the dummies with 1, 2 and 3, or select one and press Preview in its Strand Death Effect.");
        }

        /// <summary>Silent, and its changes kept when it is a prefab instance.</summary>
        static void Settle(GameObject go)
        {
            var character = go.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }

        /// <summary>100 health, and a bar over the head for the dummies.</summary>
        static void Health(GameObject go, bool bar)
        {
            if (!go.TryGetComponent<StrandStats>(out var stats)) stats = go.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry("max-health", 100));
            stats.Attributes.Clear();
            stats.Attributes.Add(new StrandStats.AttributeEntry("health", "max-health"));
            stats.Health = "health";
            if (!bar) return;
            var settings = new SerializedObject(go.AddComponent<StrandHealthBar>());
            settings.FindProperty("height").floatValue = 2.15f;
            settings.FindProperty("size").vector2Value = new Vector2(0.9f, 0.1f);
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A dummy: the demo character in red, facing the player, with health, a bar and a Strand Death Effect.</summary>
        static StrandDeathEffect Dummy(DemoBuilder b, string name, Vector3 at, float yaw, GameObject? prefab, Material color)
        {
            var go = DemoCharacter.Character(b, name, at, color.color, prefab);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.tag = "Untagged";   // the demo character prefab is tagged Player
            go.GetComponent<StrandCharacter>().PlayerControlled = false;
            Settle(go);
            if (prefab != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterials = Enumerable.Repeat(color, r.sharedMaterials.Length).ToArray();
                    if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            Health(go, true);
            // Where it stands again when it comes back.
            new GameObject(name + " Spot").transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            return go.AddComponent<StrandDeathEffect>();
        }
    }
}
