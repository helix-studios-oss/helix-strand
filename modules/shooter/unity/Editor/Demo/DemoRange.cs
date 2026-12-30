#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strand.Modules.Camera;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Modules.Stats;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strand.Modules.Shooter.Demo
{
    /// <summary>
    /// Shooter, Camera and Character together on a shooting range. The demo character carries four guns (a pistol, an
    /// automatic rifle, a shotgun and a grenade launcher) and holds them in both hands with IK: lowered while it walks,
    /// raised to where the camera looks while it aims or fires; its left hand changes the magazine in a reload. The
    /// camera goes over the shoulder and closes in while aiming, or to the eyes (first person). Dummies fall into
    /// their ragdoll when their health runs out and stand up again, steel plates swing, crates fly, an ammo crate
    /// refills. Events: Editor/Demo/Data/range.json.
    /// The guns are the project's models named below (the TPS kit's P226, UMP and Benelli M4, else Geo_handGun and so
    /// on), else boxes, and their sounds the project's clips by file name ("Kit Pistol Shot 1", "Pistol Shot 1", "Rifle
    /// Reload In", "Gun Blast 2"...), else synthesized; with the kit, also its muzzle flash, impacts, bullet holes, cases
    /// and steps. None of it ships with the package. Kicks are hard and the recoil climbs, as in the kit.
    /// With the project's gun animations (see <see cref="DemoRangeAnimations"/>) the character walks, aims and fires with
    /// them, and the IK only corrects where the gun points.
    /// </summary>
    [InitializeOnLoad]
    public static class DemoRange
    {
        const string Id = "range";
        const string Folder = DemoLayout.Root + "/Range";
        const string Scene = Folder + "/Range.unity";
        const string Data = "Packages/com.helixstudios.strand.shooter/Editor/Demo/Data/range.json";
        // The same bindings as the Events in Data/range.json.
        const string View = "<Keyboard>/v|<Gamepad>/rightStickPress";
        const string Shoulder = "<Keyboard>/x|<Gamepad>/dpad/left";
        const string Restart = "<Keyboard>/enter|<Gamepad>/start";
        internal const string Backpack = "<Keyboard>/i|<Keyboard>/tab";
        // First person: the eyes, from the head bone.
        const float EyesForward = 0.14f, EyesUp = -0.01f;   // low: the mannequin's neck is long, and the guns would show too far down

        static DemoRange() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Range", false, 23)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "crosshair",
                TitleEn = "Modules: Shooting Range",
                TitleEs = "Módulos: Campo de tiro",
                SummaryEn = "Shooter, Camera and Character together: four guns held with IK (pistol, rifle, shotgun, grenade launcher), aiming over the shoulder or in first person, reloads by hand, recoil, spread, muzzle flashes, impacts, 3D sounds, a crosshair and ammo HUD, dummies that fall into their ragdoll and stand up again, swinging plates and crates to blow up.",
                SummaryEs = "Shooter, Camera y Character juntos: cuatro armas sostenidas con IK (pistola, rifle, escopeta, lanzagranadas), apuntar sobre el hombro o en primera persona, recarga a mano, retroceso, dispersión, fogonazos, impactos, sonido 3D, mira y munición en pantalla, muñecos que caen en ragdoll y se levantan, placas que se balancean y cajas para volar.",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps · **left mouse** fires · hold **right mouse** to aim · **R** reloads · **1-4** or the **wheel** change guns · **V** first / third person · **X** switches shoulder · **Enter** restarts · **Esc** frees the cursor. Gamepads too: the panel on the left shows the buttons of the device in use.",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta · **botón izquierdo** dispara · mantené el **botón derecho** para apuntar · **R** recarga · **1-4** o la **rueda** cambian de arma · **V** primera / tercera persona · **X** cambia de hombro · **Enter** reinicia · **Esc** libera el cursor. También con joystick: el panel de la izquierda muestra los botones del dispositivo en uso.",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "camera.shot.change@1", "camera.shot.is-current@1", "camera.shot.switch-shoulder@1",
                "stats.attribute.on-empty@1", "stats.attribute.fill@1", "character.action.ragdoll@1",
                "character.action.walk-to@1", "shooter.gun.add-ammo@1", "unity.physics.on-trigger-enter@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Stage();
            new GameObject("Game");

            // ---- the range: a floor with distance lines, low side walls and a high backstop
            var concrete = b.Material("Range Concrete", new Color(0.52f, 0.53f, 0.55f));
            var wall = b.Material("Range Wall", new Color(0.36f, 0.38f, 0.42f));
            var line = b.Material("Range Line", new Color(0.86f, 0.87f, 0.9f));
            var yellow = b.Material("Range Firing Line", new Color(0.95f, 0.75f, 0.2f));
            var steel = b.Material("Range Steel", new Color(0.78f, 0.8f, 0.84f));
            var iron = b.Material("Range Iron", new Color(0.22f, 0.23f, 0.26f));
            var wood = b.Material("Range Wood", new Color(0.62f, 0.45f, 0.27f));
            var ammo = b.Material("Range Ammo", new Color(0.35f, 0.75f, 0.35f), 0.6f);
            var range = new GameObject("Range").transform;
            b.Primitive(PrimitiveType.Cube, "Floor", new Vector3(0, -0.5f, 13), new Vector3(24, 1, 36), concrete, range);
            b.Primitive(PrimitiveType.Cube, "Backstop", new Vector3(0, 2.5f, 31.5f), new Vector3(26, 5, 1), wall, range);
            b.Primitive(PrimitiveType.Cube, "Wall Left", new Vector3(-12.5f, 1, 13), new Vector3(1, 2, 36), wall, range);
            b.Primitive(PrimitiveType.Cube, "Wall Right", new Vector3(12.5f, 1, 13), new Vector3(1, 2, 36), wall, range);
            b.Primitive(PrimitiveType.Cube, "Firing Line", new Vector3(0, 0.005f, 3), new Vector3(23.9f, 0.01f, 0.12f), yellow, range, keepCollider: false);
            foreach (int z in new[] { 10, 20 })
                b.Primitive(PrimitiveType.Cube, "Line " + z + " m", new Vector3(0, 0.005f, 3 + z), new Vector3(23.9f, 0.01f, 0.08f), line, range, keepCollider: false);

            // ---- the player, with four guns as children (the Loadout takes one in its hands at a time)
            var prefab = DemoCast.Prefab();
            var player = DemoCharacter.Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();

            var (pistol, rifle, shotgun, launcher) = Arm(b, player, prefab);
            // Left on the d-pad switches the shoulder here, so the guns lean with Q and E only.
            foreach (var g in new[] { pistol, rifle, shotgun, launcher }) { g.LeanLeftInput = "<Keyboard>/q"; g.LeanRightInput = "<Keyboard>/e"; }
#if STRAND_INVENTORY
            Wear(b, player, (pistol, "hip"), (rifle, "back"));
#endif

            // ---- targets: dummies that fall into their ragdoll and stand up again, one walking across
            var dummyColor = b.Material("Range Dummy", new Color(0.85f, 0.27f, 0.25f));
            Dummy(b, "Dummy 1", new Vector3(-2.5f, 0, 10), prefab, dummyColor);
            Dummy(b, "Dummy 2", new Vector3(2.5f, 0, 14), prefab, dummyColor);
            Dummy(b, "Runner", new Vector3(-5, 0, 21), prefab, dummyColor);
            Spot("Runner A", new Vector3(-5, 0, 21), 90);
            Spot("Runner B", new Vector3(5, 0, 21), -90);

            // Everyone's steps on concrete, the TPS kit's where the project has them.
            var steps = Clips("Kit Step Concrete");
            if (steps.Length > 0)
#if UNITY_6000_7_OR_NEWER
                foreach (var walker in Object.FindObjectsByType<StrandCharacter>())
#else
                foreach (var walker in Object.FindObjectsByType<StrandCharacter>(FindObjectsSortMode.None))
#endif
                {
                    walker.Footsteps.clips = walker.Footsteps.runClips = walker.Footsteps.crouchClips = steps;
                    DemoCharacter.Keep(walker);
                }

            // ---- steel plates hanging from a rack, on the left: shots swing them
            var rack = new GameObject("Plate Rack").transform;
            rack.position = new Vector3(-8, 0, 15);
            b.Primitive(PrimitiveType.Cube, "Rack Post Left", new Vector3(-2.2f, 1.1f, 0), new Vector3(0.12f, 2.2f, 0.12f), iron, rack);
            b.Primitive(PrimitiveType.Cube, "Rack Post Right", new Vector3(2.2f, 1.1f, 0), new Vector3(0.12f, 2.2f, 0.12f), iron, rack);
            b.Primitive(PrimitiveType.Cube, "Rack Bar", new Vector3(0, 2.2f, 0), new Vector3(4.5f, 0.1f, 0.1f), iron, rack);
            for (int i = 0; i < 4; i++)
            {
                var plate = new GameObject("Plate " + (i + 1)).transform;
                plate.SetParent(rack, false);
                plate.localPosition = new Vector3(-1.5f + i, 2.2f, 0);
                b.Primitive(PrimitiveType.Cube, "Plate Chain", new Vector3(0, -0.2f, 0), new Vector3(0.02f, 0.4f, 0.02f), iron, plate, keepCollider: false);
                b.Primitive(PrimitiveType.Cube, "Plate Face", new Vector3(0, -0.7f, 0), new Vector3(0.55f, 0.6f, 0.04f), steel, plate);
                var body = plate.gameObject.AddComponent<Rigidbody>();
                body.mass = 3;
                body.angularDamping = 0.4f;
                plate.gameObject.AddComponent<HingeJoint>().axis = Vector3.right;
            }

            // ---- a stack of crates on the right, for the grenade launcher
            var crates = new GameObject("Crates").transform;
            crates.position = new Vector3(8, 0, 13);
            int n = 0;
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3 - row; i++)
                {
                    var crate = b.Primitive(PrimitiveType.Cube, "Crate " + ++n, new Vector3((i - (2 - row) / 2f) * 0.75f, 0.35f + row * 0.7f, 0), Vector3.one * 0.7f, wood, crates);
                    crate.AddComponent<Rigidbody>().mass = 4;
                }

            // ---- the ammo crate: walking in gives every gun spare bullets
            var supply = new GameObject("Ammo Crate");
            supply.transform.position = new Vector3(-3, 0, 1.5f);
            var trigger = supply.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0, 0.6f, 0);
            trigger.size = new Vector3(1.6f, 1.2f, 1.6f);
            b.Primitive(PrimitiveType.Cube, "Ammo Box", new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.5f, 0.6f), iron, supply.transform);
            b.Primitive(PrimitiveType.Cube, "Ammo Stripe", new Vector3(0, 0.505f, 0), new Vector3(0.92f, 0.02f, 0.2f), ammo, supply.transform, keepCollider: false);
#if STRAND_INVENTORY
            // ---- boxes of one kind of ammo each, on the floor to the left: into the backpack, back after a while
            var boxes = new GameObject("Ammo Boxes").transform;
            AmmoBox(b, "Pistol Ammo Box", new Vector3(-10, 0, 1.5f), Ammo(b, pistol, "Pistol Ammo"), 24, b.Material("Range Pistol Ammo", new Color(0.85f, 0.7f, 0.25f)), boxes);
            AmmoBox(b, "Rifle Ammo Box", new Vector3(-9, 0, 1.5f), Ammo(b, rifle, "Rifle Ammo"), 60, b.Material("Range Rifle Ammo", new Color(0.35f, 0.55f, 0.85f)), boxes);
            AmmoBox(b, "Shotgun Shells Box", new Vector3(-8, 0, 1.5f), Ammo(b, shotgun, "Shotgun Shells"), 12, b.Material("Range Shells", new Color(0.85f, 0.3f, 0.25f)), boxes);
            AmmoBox(b, "Grenades Box", new Vector3(-7, 0, 1.5f), Ammo(b, launcher, "Grenades"), 4, ammo, boxes);
            // A supply crate: a random roll of ammo (a loot table), back after a while.
            var table = AssetDatabase.LoadAssetAtPath<Inventory.StrandLootTable>(Shared(b, "Strand Gear") + "/Supply Crate.asset");
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<Inventory.StrandLootTable>();
                AssetDatabase.CreateAsset(table, Shared(b, "Strand Gear") + "/Supply Crate.asset");
            }
            table.Configure((Ammo(b, pistol, "Pistol Ammo"), 0.8f, 12, 24), (Ammo(b, rifle, "Rifle Ammo"), 0.6f, 30, 60),
                (Ammo(b, shotgun, "Shotgun Shells"), 0.5f, 6, 12), (Ammo(b, launcher, "Grenades"), 0.25f, 1, 2));
            EditorUtility.SetDirty(table);
            AmmoBox(b, "Supply Crate", new Vector3(-5.5f, 0, 1.5f), Ammo(b, pistol, "Pistol Ammo"), 1, iron, boxes);
            var supplyCrate = boxes.Find("Supply Crate");
            supplyCrate.localScale = Vector3.one * 1.6f;
            var cratePickup = supplyCrate.GetComponent<Inventory.StrandPickup>();
            cratePickup.Loot = table;
            cratePickup.Respawn = 15f;
            cratePickup.Item = null;
#endif

            Views(player);

#if STRAND_UGUI
            // The crosshair, the hit marker and the ammo of the gun in its hands.
            new GameObject("Gun HUD").AddComponent<StrandGunHUD>().HitSound = Clips("Kit Hit Marker").FirstOrDefault();
#endif

            // The bindings come from the character and the guns, so the panel shows what really works.
            var walking = character.Player as PlayerDirectional;
            DemoHelp.Show("Shooting Range",
                HelpRow.Of(walking?.move ?? "wasd", "walk"),
                HelpRow.Of(walking?.run ?? "", "run (hold)"),
                HelpRow.Of(walking?.jump ?? "", "jump"),
                HelpRow.Of(walking?.crouch ?? "", "crouch"),
                HelpRow.Of(pistol.FireInput, "fire"),
                HelpRow.Of(pistol.AimInput, "aim (hold)"),
                HelpRow.Of(pistol.ReloadInput, "reload"),
                HelpRow.Words("1 - 4", "pick a gun"),
                HelpRow.Of("<Mouse>/scroll|<Gamepad>/buttonNorth", "next gun"),
                HelpRow.Of(View, "first / third person"),
                HelpRow.Of(Shoulder, "switch shoulder"),
                HelpRow.Words("Crate", "walk in: more ammo"),
#if STRAND_INVENTORY
                HelpRow.Words("Boxes", "walk over: ammo to the backpack"),
                HelpRow.Words("Supply crate", "walk over: random ammo"),
                HelpRow.Of(Backpack, "backpack"),
#endif
                HelpRow.Words("R again", "in the green: quick reload"),
                HelpRow.Words("Launcher", "hold fire to charge"),
                HelpRow.Of(Restart, "restart"),
                HelpRow.Of("<Keyboard>/escape", "free the cursor"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Shooting Range demo created at " + Scene + ". Press Play, aim with the right mouse button and fire.");
        }

        /// <summary>
        /// The shots of the Range, also the Shooter demo's: over the shoulder (the main one) and at the eyes, both closing in
        /// while aiming, and the main camera that shows them with the cursor locked.
        /// </summary>
        internal static (StrandShotCamera Third, StrandShotCamera First) Views(GameObject player)
        {
            var animator = player.GetComponentInChildren<Animator>();
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var neck = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            var shots = new GameObject("Shots").transform;
            var third = Shot<ShotTypeThirdPerson>("Third Person Shot", shots, 50);
            third.Shot.IsMain = true;
            // The TPS kit's distance and shoulder.
            third.Type.thirdPerson.distance.Constant = 3f;
            third.Type.thirdPerson.side.Constant = 0.5f;
            third.Type.thirdPerson.pivotHeight = 1.5f;
            third.Type.thirdPerson.pitch = 8;
            third.Type.thirdPerson.minPitch = -40;
            third.Type.thirdPerson.maxPitch = 60;
            third.Type.thirdPerson.damping = 0.02f;
            third.Type.look.mouse = PlayerLook.MouseMode.Always;
            // The wheel changes guns here, not the distance.
            third.Type.zoom.scrollWheel = false;
            third.Type.aim.enabled = true;
            // Aiming closes in, but not so close that the character goes behind the help panel.
            third.Type.aim.distance = 2.2f;
            third.Type.aim.side = 0.45f;
            third.Type.aim.fieldOfView = 42;

            // Wide as in the TPS kit's first person, narrower while aiming.
            var first = Shot<ShotTypeFirstPerson>("First Person Shot", shots, 75);
            first.Type.aim.fieldOfView = 50;
            // At the eyes, on the neck bone: the view moves with the body, and the head hides while this shot shows.
            if (head != null)
            {
                var eyes = new GameObject("First Person Eyes").transform;
                eyes.position = head.position + player.transform.forward * EyesForward + Vector3.up * EyesUp;
                eyes.SetParent(neck != null ? neck : head, true);
                first.Type.firstPerson.target.Target = eyes;
                first.Type.firstPerson.eyeHeight.Constant = 0;
            }
            first.Type.firstPerson.hideHead = true;
            first.Type.headBobbing.enabled = false;
            first.Type.look.mouse = PlayerLook.MouseMode.Always;
            first.Type.aim.enabled = true;

            var mainCamera = UnityEngine.Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 50;
                mainCamera.nearClipPlane = 0.05f;
                mainCamera.transform.SetPositionAndRotation(new Vector3(0.6f, 1.95f, -3.2f), Quaternion.Euler(8, 0, 0));
                var main = mainCamera.gameObject.AddComponent<StrandMainCamera>();
                // The mouse turns the camera without a button, like a game; Esc frees the cursor.
                main.LockCursor = true;
                var settings = new SerializedObject(main);
                settings.FindProperty("wallLayers").intValue = Physics.DefaultRaycastLayers;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            return (third.Shot, first.Shot);
        }

        /// <summary>
        /// Arms <paramref name="player"/> (a <see cref="DemoCharacter.Prefab"/> instance) as in the Range: its IK: Aim on, four
        /// guns as children (pistol, rifle, shotgun, grenade launcher) with their sounds, kicks and effects, held the TPS Game
        /// Kit's way when the project has its clips, and a Loadout. The Character demo uses it too.
        /// </summary>
        public static (StrandGun Pistol, StrandGun Rifle, StrandGun Shotgun, StrandGun Launcher) Arm(DemoBuilder b, GameObject player, GameObject? prefab)
        {
            var character = player.GetComponent<StrandCharacter>();
            // The IK: Aim section with its defaults, on.
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new CharacterAim()), character.Aim);
            character.Aim.enabled = true;
            DemoCharacter.Keep(character);

            var metal = b.Material("Gun Metal", new Color(0.16f, 0.17f, 0.19f));
            // Points in the gun's space: right, up, forward (the barrel). The TPS kit's guns (P226, UMP, Benelli M4)
            // when the project has them; else the project's models, which point along +X and so turn; else boxes.
            // A Grip is the hand bone: at mid handle height, a little behind the handle.
            var turned = Quaternion.Euler(0, -90, 0);
            var kitPistol = Named<GameObject>("P226", "Prefab");
            var pistol = kitPistol != null
                ? Gun(b, player.transform, "Pistol", kitPistol, Quaternion.identity, metal,
                    grip: new Vector3(0.035f, -0.057f, -0.141f), support: new Vector3(-0.035f, -0.067f, -0.131f), stock: null, muzzle: new Vector3(0, 0.048f, 0.094f),
                    magazine: new Vector3(0, -0.1f, -0.095f))
                : Gun(b, player.transform, "Pistol", Model("Geo_handGun"), turned, metal,
                    grip: new Vector3(0.035f, 0.05f, -0.04f), support: new Vector3(-0.035f, 0.04f, -0.03f), stock: null, muzzle: new Vector3(0, 0.159f, 0.25f),
                    magazine: new Vector3(0, -0.01f, -0.02f));
            var s = pistol.Settings;
            s.Damage = 20; s.FireRate = 6; s.Magazine = 12; s.Reserve = 48; s.MaxReserve = 96; s.ReloadSeconds = 1.4;
            s.Spread = 0.6; s.SpreadPerShot = 0.9; s.MaxSpread = 4; s.Recoil = 1.2; s.RecoilSide = 0.3; s.Range = 80; s.Force = 3;
            s.MoveSpread = 1.8; s.AirSpread = 3;
            // Reload pressed again in the green part of the bar ends it at once; too early or late, it fumbles.
            s.QuickReloadFrom = 0.45; s.QuickReloadTo = 0.62;
            pistol.Laser = true;

            var kitRifle = Named<GameObject>("UMP", "Prefab");
            var rifle = kitRifle != null
                ? Gun(b, player.transform, "Rifle", kitRifle, Quaternion.identity, metal,
                    grip: new Vector3(0.035f, -0.059f, -0.11f), support: new Vector3(-0.04f, -0.014f, 0.24f), stock: new Vector3(0, -0.004f, -0.33f), muzzle: new Vector3(0, 0.046f, 0.363f),
                    magazine: new Vector3(0, -0.07f, 0.14f))
                : Gun(b, player.transform, "Rifle", Model("Geo_assaultRifle"), turned, metal,
                    grip: new Vector3(0.035f, 0.05f, -0.06f), support: new Vector3(-0.04f, 0.1f, 0.32f), stock: new Vector3(0, 0.1f, -0.22f), muzzle: new Vector3(0, 0.15f, 0.75f),
                    magazine: new Vector3(0, -0.02f, 0.15f));
            s = rifle.Settings;
            s.Damage = 14; s.FireRate = 10; s.Automatic = true; s.Magazine = 30; s.Reserve = 120; s.MaxReserve = 240; s.ReloadSeconds = 1.6;
            s.Spread = 0.8; s.SpreadPerShot = 0.35; s.MaxSpread = 5; s.Recoil = 0.7; s.RecoilSide = 0.4; s.Range = 120; s.Force = 2;
            s.MoveSpread = 2; s.AirSpread = 3;
            // Now and then a round jams it: the trigger clicks until a reload racks it clear.
            s.JamChance = 0.025; s.UnjamSeconds = 0.9;
            s.QuickReloadFrom = 0.4; s.QuickReloadTo = 0.55;

            var kitShotgun = Named<GameObject>("Benelli M4", "Prefab");
            var shotgun = kitShotgun != null
                ? Gun(b, player.transform, "Shotgun", kitShotgun, Quaternion.identity, metal,
                    grip: new Vector3(0.035f, -0.016f, -0.069f), support: new Vector3(-0.045f, 0.035f, 0.32f), stock: new Vector3(0, 0.04f, -0.27f), muzzle: new Vector3(0, 0.089f, 0.728f),
                    magazine: new Vector3(0, 0.03f, 0.06f))
                : Gun(b, player.transform, "Shotgun", Model("Geo_shotgun"), turned, metal,
                    grip: new Vector3(0.035f, 0.05f, -0.06f), support: new Vector3(-0.045f, 0.13f, 0.36f), stock: new Vector3(0, 0.13f, -0.22f), muzzle: new Vector3(0, 0.16f, 0.6f),
                    magazine: new Vector3(0, 0.09f, 0.15f));
            s = shotgun.Settings;
            // Shell by shell, and a pull of the trigger stops the reload to shoot.
            s.Damage = 9; s.Pellets = 8; s.FireRate = 1.4; s.Magazine = 6; s.Reserve = 24; s.MaxReserve = 48; s.ReloadSeconds = 0.55; s.ReloadAmount = 1;
            s.Spread = 5; s.AimSpread = 0.7; s.Recoil = 4; s.RecoilSide = 1; s.Range = 40; s.Force = 4;
            s.MoveSpread = 1.3; s.AirSpread = 1.6;
            // Its pump: the model's forearm slides back after each shot, with the left hand on it.
            var pump = shotgun.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("forearm", StringComparison.OrdinalIgnoreCase));
            if (pump != null)
            {
                shotgun.Slide = pump;
                shotgun.SlideTravel = 0.06f;
                shotgun.SlideDelay = 0.22f;
                shotgun.SlideSound = Clips("Shotgun Pump").FirstOrDefault();
                shotgun.transform.Find("Support").SetParent(pump, true);
            }

            var launcher = Gun(b, player.transform, "Grenade Launcher", Model("Geo_GrenadeLauncher"), turned, metal,
                grip: new Vector3(0.035f, 0.05f, -0.06f), support: new Vector3(-0.04f, 0.05f, 0.3f), stock: new Vector3(0, 0.12f, -0.21f), muzzle: new Vector3(0, 0.13f, 0.56f),
                magazine: new Vector3(-0.05f, -0.01f, 0.19f));
            launcher.Tracers = false;
            s = launcher.Settings;
            s.Damage = 60; s.FireRate = 1; s.Magazine = 4; s.Reserve = 8; s.MaxReserve = 16; s.ReloadSeconds = 2.5;
            s.Spread = 0; s.ProjectileSpeed = 30; s.ProjectileGravity = 4; s.BlastRadius = 3.5; s.Force = 30; s.Recoil = 3; s.Kind = "explosive";
            // Held, the trigger charges the shot (the bar fills); let go, it flies: farther and harder the longer it was held.
            s.ChargeSeconds = 1.2; s.ChargeMin = 0.35;

            // With the TPS Game Kit's clips: the guns carried and aimed as the kit does, instead of the IK alone.
            if (DemoRangeAnimations.Use(b, player, prefab, pistol, rifle, shotgun, launcher))
            {
                character.Aim.hold = CharacterAim.HoldMode.Kit;
                // The kit's hand places are for its camera, half a meter over the head; this one is at the head, which
                // would hide a gun at the eyes: further out to the right and lower, the arm out (the shot sees it).
                character.Aim.fireHold = new Vector3(0.3f, 0.12f, 0.5f);
                character.Aim.fireLongHold = new Vector3(0.3f, 0.05f, 0.25f);
                DemoCharacter.Keep(character);
            }

            // ---- their sounds: the TPS kit's (copies named "Kit Pistol Shot 1"...) where the project has them, else the
            // project's clips by file name, else (none of them there) synthesized ones
            AudioClip[] Find(string name) { var kit = Clips("Kit " + name); return kit.Length > 0 ? kit : Clips(name); }
            bool own = Find("Pistol Shot").Length > 0;
            var bang = own ? null : b.Sound("Range Shot", DemoAudio.Explosion());
            var click = own ? null : b.Sound("Range Click", DemoAudio.Click());
            var thud = own ? null : b.Sound("Range Impact", DemoAudio.Hit());
            void Sounds(StrandGun gun, string name, float volume, bool magazine)
            {
                AudioClip[] Or(AudioClip[] found, AudioClip? made) => found.Length > 0 || made == null ? found : new[] { made };
                gun.FireSounds = Or(Find(name + " Shot"), bang);
                gun.ReloadSound = Or(Clips(name + " Reload Out"), click).FirstOrDefault();
                // The kit's click of a magazine going in, for the guns that have one.
                var magazineIn = magazine ? Clips("Kit Reload In") : new AudioClip[0];
                gun.ReloadEndSound = Or(magazineIn.Length > 0 ? magazineIn : Clips(name + " Reload In"), click).FirstOrDefault();
                gun.EmptySound = Or(Find("Gun Empty"), click).FirstOrDefault();
                gun.ImpactSounds = gun.Settings.BlastRadius > 0 ? Or(Clips("Gun Blast"), bang) : Or(Find("Gun Impact"), thud);
                gun.DrawSound = Find("Gun Draw").FirstOrDefault();
                gun.Volume = volume;
            }
            Sounds(pistol, "Pistol", 0.5f, true);
            Sounds(rifle, "Rifle", 0.45f, true);
            Sounds(shotgun, "Shotgun", 0.6f, false);
            Sounds(launcher, "Launcher", 0.6f, false);
            // A jam and its clearing: the project's clips where it has them (Game Creator's Shooter demos name them so).
            rifle.JamSound = Clips("Gun_Jam").FirstOrDefault() ?? Find("Gun Empty").FirstOrDefault();
            rifle.UnjamSound = Clips("Gun_Unjam").FirstOrDefault() ?? Clips("Gun_Rack").FirstOrDefault();

            // ---- the TPS kit's feel: kicks in the hands that are harder, recoil that climbs while it keeps firing (the
            // player pulls it down), and, where the project has the kit's pieces, its slide and cases, its flash, impacts and holes
            pistol.Kick = 2.5f; pistol.Climb = 0.6f;
            rifle.Kick = 1.8f; rifle.Climb = 0.6f;
            shotgun.Kick = 1.5f; shotgun.Climb = 0.4f;
            launcher.Kick = 1f; launcher.Climb = 0.3f;
            var flash = Named<GameObject>("MuzzleFlash", "Prefab");
            var hit = Named<GameObject>("Default Bullet Hit", "Prefab");
            var blood = Named<GameObject>("BloodHit", "Prefab");
            var hole = Named<Material>("BulletHole", "Material");
            foreach (var gun in new[] { pistol, rifle, shotgun })
            {
                if (flash != null) gun.MuzzleFlashPrefab = flash;
                gun.ImpactPrefab = hit;
                gun.FleshImpactPrefab = blood;
                gun.HoleMaterial = hole;
                // The kit's guns carry a particle system of cases.
                gun.Casings = gun.GetComponentInChildren<ParticleSystem>(true);
            }
            if (kitShotgun != null && shotgun.Casings == null && Named<GameObject>("Bullet Shell Particle", "Prefab") is GameObject shells)
            {
                var made = (GameObject)PrefabUtility.InstantiatePrefab(shells, shotgun.transform);
                PrefabUtility.UnpackPrefabInstance(made, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                // Out of the port on its right side, up and to the right.
                made.transform.SetLocalPositionAndRotation(new Vector3(0.03f, 0.07f, 0.08f), Quaternion.Euler(340, 90, 0));
                shotgun.Casings = made.GetComponent<ParticleSystem>();
            }
            if (Part(pistol, "p226_Slide") is Transform slide) { pistol.Slide = slide; pistol.SlideTravel = 0.05f; }
            if (Part(rifle, "ChargingHandle") is Transform handle) { rifle.Slide = handle; rifle.SlideTravel = 0.07f; }
            // Firing from the hip turns it to the aim for as long as the kit's fire mode lasts (the camera too, see GunRecoil);
            // it strafes there, running too, as the kit's.
            character.Aim.stay = 1.5f;
            DemoCharacter.Keep(character);

            player.AddComponent<StrandLoadout>();
#if STRAND_INVENTORY
            // The spare bullets are items in a backpack: the pistol's, the rifle's, shells and grenades.
            var bag = player.GetComponent<Inventory.StrandInventory>() ?? player.AddComponent<Inventory.StrandInventory>();
            bag.Configure("Backpack", 0, (Ammo(b, pistol, "Pistol Ammo", 0.01f), 48), (Ammo(b, rifle, "Rifle Ammo", 0.015f), 120),
                (Ammo(b, shotgun, "Shotgun Shells", 0.04f), 24), (Ammo(b, launcher, "Grenades", 0.4f), 8));
            // It carries 30 kg at most; I or Tab opens it.
            bag.MaxWeight = 30;
            bag.OpenInput = Backpack;
            EditorUtility.SetDirty(bag);
#endif
            return (pistol, rifle, shotgun, launcher);
        }

#if STRAND_INVENTORY
        /// <summary>
        /// The item a gun's spare bullets are, made once in a Resources folder (Strand finds items there) and shared by the
        /// Range and the Character demo; the gun takes them from its holder's bag.
        /// </summary>
        internal static Inventory.StrandItem Ammo(DemoBuilder b, StrandGun gun, string name, float weight = -1f)
        {
            var path = Shared(b, "Strand Ammo") + "/" + name + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<Inventory.StrandItem>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<Inventory.StrandItem>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.Configure(Inventory.StrandItem.IdFrom(name), name, "Spare bullets for the " + gun.name.ToLowerInvariant() + ".", null, 999, false);
            if (weight >= 0f) item.Weight = weight;
            EditorUtility.SetDirty(item);
            gun.Settings.AmmoItem = item.Id;
            EditorUtility.SetDirty(gun);
            return item;
        }

        /// <summary>
        /// A folder in a Resources folder (Strand finds items there): the project's own, wherever it keeps it, or one made
        /// once in the demos' Resources.
        /// </summary>
        static string Shared(DemoBuilder b, string name)
        {
            var kept = AssetDatabase.FindAssets("\"" + name + "\" t:Folder", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.EndsWith("/Resources/" + name));
            if (kept != null) return kept;
            var folder = Path.GetDirectoryName(b.Folder)!.Replace('\\', '/') + "/Resources/" + name;
            void Make(string path)
            {
                if (AssetDatabase.IsValidFolder(path)) return;
                Make(Path.GetDirectoryName(path)!.Replace('\\', '/'));
                AssetDatabase.CreateFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'), Path.GetFileName(path));
            }
            Make(folder);
            return folder;
        }

        /// <summary>
        /// Guns worn on the body (a Strand Equipment): each gun is an item in the backpack, worn in its slot (hip, back)
        /// from the start; the worn copy is the gun's looks, saved once as a prefab next to the item. The player can
        /// only take a gun it wears, and the worn one hides while the gun is in its hands.
        /// </summary>
        internal static void Wear(DemoBuilder b, GameObject player, params (StrandGun Gun, string Slot)[] guns)
        {
            var animator = player.GetComponentInChildren<Animator>();
            var bag = player.GetComponent<Inventory.StrandInventory>();
            if (animator == null || !animator.isHuman || bag == null) return;
            var root = player.transform;
            var slots = new List<Inventory.StrandEquipment.Slot>();
            foreach (var (gun, slot) in guns)
            {
                var folder = Shared(b, "Strand Gear");
                var item = AssetDatabase.LoadAssetAtPath<Inventory.StrandItem>(folder + "/" + gun.name + ".asset");
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<Inventory.StrandItem>();
                    AssetDatabase.CreateAsset(item, folder + "/" + gun.name + ".asset");
                }
                item.Configure(Inventory.StrandItem.IdFrom(gun.name), gun.name, "Worn at the " + slot + "; use it to put it on or take it off.", null, 1, false);
                var looks = Looks(gun, folder + "/" + gun.name + " Worn.prefab");
                item.ConfigureEquipment(slot, looks);
                item.Weight = gun.Settings.Magazine <= 12 ? 1f : 3.5f;
                EditorUtility.SetDirty(item);
                gun.Settings.Item = item.Id;
                EditorUtility.SetDirty(gun);
                bag.StartingItems.Add(new Inventory.StrandInventory.Entry { item = item, amount = 1 });

                // Where it sits, in the character's space from the bone (right, up, forward) and which way its barrel
                // and its top point; turned into the bone's space at rest (as the scene has it now).
                bool back = slot == "back";
                var bone = back ? animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest) : animator.GetBoneTransform(HumanBodyBones.Hips);
                var at = new Vector3(0.17f, -0.1f, 0.03f);
                var turn = Quaternion.LookRotation(new Vector3(0, -1, 0.12f), new Vector3(0, 0, 1));
                if (back)
                {
                    // Flat across its back, the barrel up over the right shoulder: its side on the back (the mannequin's back
                    // is 0.13 m behind the chest bone), its middle on the spine.
                    turn = Quaternion.LookRotation(new Vector3(0.5f, 0.866f, 0), new Vector3(-0.866f, 0.5f, 0));
                    var size = Size(looks);
                    at = new Vector3(0, 0.02f, -0.135f - size.extents.x) - turn * size.center;
                }
                slots.Add(new Inventory.StrandEquipment.Slot
                {
                    name = slot,
                    bone = back ? (animator.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest) : HumanBodyBones.Hips,
                    position = bone.InverseTransformPoint(bone.position + root.rotation * at),
                    rotation = (Quaternion.Inverse(bone.rotation) * root.rotation * turn).eulerAngles,
                    item = item,
                });
            }
            var equipment = player.GetComponent<Inventory.StrandEquipment>() ?? player.AddComponent<Inventory.StrandEquipment>();
            equipment.Configure(slots.ToArray());
            EditorUtility.SetDirty(equipment);
            EditorUtility.SetDirty(bag);
        }

        /// <summary>A prefab of a gun's looks: its children with renderers (the model, or the boxes), where they sit in it.</summary>
        static GameObject Looks(StrandGun gun, string path)
        {
            var copy = new GameObject(gun.name + " Worn");
            foreach (Transform child in gun.transform)
            {
                if (child.GetComponentInChildren<Renderer>(true) == null) continue;
                var made = Object.Instantiate(child.gameObject, copy.transform, false);
                made.name = child.name;
                made.transform.localPosition = child.localPosition;
                made.transform.localRotation = child.localRotation;
                made.transform.localScale = child.localScale;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(copy, path);
            Object.DestroyImmediate(copy);
            return prefab;
        }

        /// <summary>The box around a model's renderers, in its own space.</summary>
        static Bounds Size(GameObject prefab)
        {
            var copy = Object.Instantiate(prefab);
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            copy.transform.localScale = Vector3.one;
            var box = new Bounds();
            bool first = true;
            foreach (var r in copy.GetComponentsInChildren<Renderer>())
            {
                if (first) box = r.bounds;
                else box.Encapsulate(r.bounds);
                first = false;
            }
            Object.DestroyImmediate(copy);
            return box;
        }

        /// <summary>A box of ammo on the floor: walking over it puts it in the backpack; it is back after a while.</summary>
        static void AmmoBox(DemoBuilder b, string name, Vector3 at, Inventory.StrandItem item, int amount, Material color, Transform parent)
        {
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            b.Primitive(PrimitiveType.Cube, "Box", new Vector3(0, 0.18f, 0), new Vector3(0.45f, 0.25f, 0.3f), color, box.transform, keepCollider: false);
            var trigger = box.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0, 0.4f, 0);
            trigger.radius = 0.6f;
            var pickup = box.AddComponent<Inventory.StrandPickup>();
            pickup.Item = item;
            pickup.Amount = amount;
            pickup.Respawn = 8f;
        }
#endif

        /// <summary>
        /// A gun child of the player: the project's model (or a box), its Grip, Support, Stock, Magazine and Muzzle
        /// points (see the Character's IK: Aim) and a Strand Gun.
        /// </summary>
        internal static StrandGun Gun(DemoBuilder b, Transform player, string name, GameObject? asset, Quaternion turn, Material fallback,
            Vector3 grip, Vector3? support, Vector3? stock, Vector3 muzzle, Vector3 magazine)
        {
            var root = new GameObject(name).transform;
            root.SetParent(player, false);
            root.localPosition = new Vector3(0.25f, 1.1f, 0.35f);
            if (asset != null)
            {
                var made = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
                made.name = "Model";
                made.transform.localRotation = turn;
                if (!PrefabUtility.IsPartOfModelPrefab(asset))
                {
                    // A gun prefab of its own (the kit's): only its looks and its cases; the Strand Gun does the rest.
                    PrefabUtility.UnpackPrefabInstance(made, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (var c in made.GetComponentsInChildren<Component>(true))
                        if (c is Rigidbody || c is Collider || c is AudioSource) Object.DestroyImmediate(c);
                    foreach (var helper in new[] { "Shooting Position", "Left Hand IK Position" })
                        if (made.transform.Find(helper) is Transform t) Object.DestroyImmediate(t.gameObject);
                }
            }
            else
            {
                float back = stock?.z ?? -0.08f;
                b.Primitive(PrimitiveType.Cube, "Body", new Vector3(0, muzzle.y - 0.03f, (muzzle.z + back) / 2), new Vector3(0.05f, 0.09f, muzzle.z - back), fallback, root, keepCollider: false);
                b.Primitive(PrimitiveType.Cube, "Handle", new Vector3(0, 0.04f, 0), new Vector3(0.04f, 0.12f, 0.06f), fallback, root, keepCollider: false);
            }
            Point(root, "Grip", grip);
            if (support is Vector3 left) Point(root, "Support", left);
            if (stock is Vector3 butt) Point(root, "Stock", butt);
            Point(root, "Magazine", magazine);
            var gun = root.gameObject.AddComponent<StrandGun>();
            var so = new SerializedObject(gun);
            so.FindProperty("muzzle").objectReferenceValue = Point(root, "Muzzle", muzzle);
            so.ApplyModifiedPropertiesWithoutUndo();
            return gun;
        }

        internal static Transform Point(Transform parent, string name, Vector3 at)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = at;
            return point;
        }

        /// <summary>The project's sounds whose file name starts with a prefix ("Pistol Shot": Pistol Shot 1, 2, 3), in order.</summary>
        internal static AudioClip[] Clips(string prefix) =>
            AssetDatabase.FindAssets(prefix + " t:AudioClip").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c != null).ToArray();

        /// <summary>An asset of the project by its file name and type ("P226", "Prefab"), or null.</summary>
        internal static T? Named<T>(string name, string type) where T : Object =>
            AssetDatabase.FindAssets(name + " t:" + type).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase))
                .Select(AssetDatabase.LoadAssetAtPath<T>).FirstOrDefault(a => a != null);

        /// <summary>A part of a gun's model by name, at any depth, or null.</summary>
        internal static Transform? Part(StrandGun gun, string name) =>
            gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>A model of the project by its file name (Geo_handGun.fbx), or null.</summary>
        internal static GameObject? Model(string name) =>
            AssetDatabase.FindAssets(name + " t:Model").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase))
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null);

        /// <summary>A target: the demo character in another colour, with health and a health bar, facing the player.</summary>
        internal static void Dummy(DemoBuilder b, string name, Vector3 at, GameObject? prefab, Material color)
        {
            var go = DemoCharacter.Character(b, name, at, color.color, prefab);
            go.transform.rotation = Quaternion.Euler(0, 180, 0);
            var character = go.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            DemoCharacter.Keep(character);
            // The demo character is tagged Player: a target isn't (triggers and turrets look for the player by tag).
            go.tag = "Untagged";
            if (PrefabUtility.IsPartOfPrefabInstance(go))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            }
            if (prefab != null && !DemoCast.Dress(go, "Enemy"))
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterials = Enumerable.Repeat(color, r.sharedMaterials.Length).ToArray();
                    if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            var stats = go.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry { id = "max-health", value = 60 });
            var bar = new SerializedObject(go.AddComponent<StrandHealthBar>());
            bar.FindProperty("height").floatValue = 2.15f;
            bar.FindProperty("size").vector2Value = new Vector2(0.9f, 0.1f);
            bar.ApplyModifiedPropertiesWithoutUndo();
            // Where it stands again after falling.
            Spot(name + " Spot", at, 180);
        }

        internal static void Spot(string name, Vector3 at, float yaw) =>
            new GameObject(name).transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));

        /// <summary>A Shot Camera of type <typeparamref name="T"/>, like GameObject > Strand > Camera makes.</summary>
        internal static (StrandShotCamera Shot, T Type) Shot<T>(string name, Transform parent, float fov) where T : ShotType, new()
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var shot = go.AddComponent<StrandShotCamera>();
            shot.FieldOfView.Constant = fov;
            return (shot, shot.Use<T>());
        }
    }
}
