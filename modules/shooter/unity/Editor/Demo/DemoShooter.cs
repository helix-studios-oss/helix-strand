#nullable enable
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
    /// Everything the Shooter module does beyond the Range, on one yard: eight guns (a pistol and a rifle that aim down
    /// their sights, a sniper with a scope and a laser sight that shoots through two, a grenade launcher that draws its arc,
    /// a flamethrower, a minigun that spins up, a homing rocket and a flashlight), wind that bends flying shots, a wall of
    /// metal, wood and concrete that each answer a shot their own way, pillars to lean out from at a sentry turret, a
    /// top-down yard and a side gallery where the guns aim at the cursor. Events: Editor/Demo/Data/shooter.json.
    /// The guns' looks and sounds are the Range's (the project's own, else boxes and synthesized ones).
    /// </summary>
    [InitializeOnLoad]
    public static class DemoShooter
    {
        const string Id = "shooter-module"; // "shooter" is Nebula Run, the Advanced demo
        const string Folder = DemoLayout.Root + "/Modules/Shooter";
        const string Scene = DemoLayout.Root + "/Modules/Shooter.unity";
        const string Data = "Packages/com.helixstudios.strand.shooter/Editor/Demo/Data/shooter.json";
        // The same bindings as the Events in Data/shooter.json.
        const string View = "<Keyboard>/v|<Gamepad>/rightStickPress";
        const string Shoulder = "<Keyboard>/x";
        const string Restart = "<Keyboard>/enter|<Gamepad>/start";

        static DemoShooter() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Shooter", false, 33)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "crosshair",
                TitleEn = "Modules: Shooter",
                TitleEs = "Módulos: Shooter",
                SummaryEn = "Eight guns and what they can do: sights (down the sights, a scope, a laser), bullets that go through, a grenade arc pushed by the wind, a flamethrower, a minigun that spins up, a homing rocket, a flashlight; surfaces that answer shots their own way, leaning out of cover at a sentry turret, a top-down yard and a side gallery aimed with the mouse.",
                SummaryEs = "Ocho armas y lo que pueden hacer: miras (por la mira, un visor, un láser), balas que atraviesan, el arco de una granada que empuja el viento, un lanzallamas, una minigun que acelera, un cohete teledirigido, una linterna; superficies que responden a los disparos a su manera, asomarse de una cobertura ante una torreta, un patio cenital y una galería lateral que se apuntan con el mouse.",
                ControlsEn = "**WASD** moves · **left mouse** fires · hold **right mouse** to aim · **T** changes sight · **Q / E** lean · **R** reloads · **1-8** or the **wheel** change guns · **V** first / third person · **Enter** restarts · **Esc** frees the cursor.",
                ControlsEs = "**WASD** mueve · **botón izquierdo** dispara · mantené el **botón derecho** para apuntar · **T** cambia de mira · **Q / E** asomarse · **R** recarga · **1-8** o la **rueda** cambian de arma · **V** primera / tercera persona · **Enter** reinicia · **Esc** libera el cursor.",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "shooter.wind.set@1", "shooter.gun.set-aim@1", "shooter.gun.add-ammo@1", "camera.shot.change@1",
                "unity.physics.on-trigger-enter@1", "unity.physics.on-trigger-exit@1", "stats.attribute.on-empty@1",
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

            var concrete = b.Material("Shooter Floor", new Color(0.5f, 0.51f, 0.53f));
            var wall = b.Material("Shooter Wall", new Color(0.36f, 0.38f, 0.42f));
            var steel = b.Material("Shooter Steel", new Color(0.72f, 0.75f, 0.8f));
            var wood = b.Material("Shooter Wood", new Color(0.62f, 0.45f, 0.27f));
            var stone = b.Material("Shooter Concrete", new Color(0.62f, 0.62f, 0.6f));
            var yardColor = b.Material("Shooter Yard", new Color(0.42f, 0.5f, 0.42f));
            var galleryColor = b.Material("Shooter Gallery", new Color(0.46f, 0.44f, 0.52f));
            var windColor = b.Material("Shooter Wind Pad", new Color(0.3f, 0.6f, 0.95f), 0.4f);
            var calmColor = b.Material("Shooter Calm Pad", new Color(0.7f, 0.72f, 0.76f), 0.2f);
            var ammoColor = b.Material("Shooter Ammo", new Color(0.35f, 0.75f, 0.35f), 0.6f);
            var dummyColor = b.Material("Shooter Dummy", new Color(0.85f, 0.27f, 0.25f));
            var iron = b.Material("Shooter Iron", new Color(0.22f, 0.23f, 0.26f));
            var world = new GameObject("Yard").transform;
            b.Primitive(PrimitiveType.Cube, "Floor", new Vector3(0, -0.5f, 3), new Vector3(46, 1, 46), concrete, world);

            // ---- the player: the Range's guns (without the shotgun) and four more
            var prefab = DemoCharacter.Prefab();
            var player = DemoCharacter.Character(b, "Player", Vector3.zero, new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            var (pistol, rifle, shotgun, launcher) = DemoRange.Arm(b, player, prefab);
            Object.DestroyImmediate(shotgun.gameObject);
            Health(player, 100, 0f);
            DemoRange.Spot("Start", Vector3.zero, 0);
            var metal = b.Material("Gun Metal", new Color(0.16f, 0.17f, 0.19f));

            // Pistol and rifle: from the shoulder, or down the sights (first person brings the gun to the eye).
            pistol.Settings.Sights.Add(new GunSight { Name = "Shoulder" });
            pistol.Settings.Sights.Add(new GunSight { Name = "Iron sights", DownSight = true, Zoom = 36, Spread = 0.15 });
            rifle.Settings.Sights.Add(new GunSight { Name = "Shoulder" });
            rifle.Settings.Sights.Add(new GunSight { Name = "Red dot", DownSight = true, Zoom = 38, Spread = 0.25 });
            // Where the eye goes down the sights, on the kit models (the others: a little over the muzzle line).
            if (DemoRange.Part(pistol, "p226_Slide") != null) DemoRange.Point(pistol.transform, "Sight", new Vector3(0, 0.065f, -0.05f));
            if (DemoRange.Part(rifle, "ChargingHandle") != null) DemoRange.Point(rifle.transform, "Sight", new Vector3(0, 0.112f, -0.05f));

            // Sniper: the TPS kit's M82 where the project has it. A scope (the view closes in, the gun hides, no crosshair)
            // or a laser; each bullet goes through two bodies.
            var kitSniper = DemoRange.Named<GameObject>("SNIPER M82", "Prefab");
            var sniper = kitSniper != null
                ? DemoRange.Gun(b, player.transform, "Sniper", kitSniper, Quaternion.identity, metal,
                    grip: new Vector3(0.035f, -0.06f, -0.03f), support: new Vector3(-0.07f, 0.04f, 0.36f), stock: new Vector3(0, 0.04f, -0.34f),
                    muzzle: new Vector3(0, 0.072f, 1.12f), magazine: new Vector3(0, -0.06f, 0.16f))
                : DemoRange.Gun(b, player.transform, "Sniper", null, Quaternion.identity, metal,
                    grip: new Vector3(0.035f, 0.04f, -0.04f), support: new Vector3(-0.04f, 0.1f, 0.4f), stock: new Vector3(0, 0.12f, -0.3f),
                    muzzle: new Vector3(0, 0.15f, 0.95f), magazine: new Vector3(0, 0.05f, 0.1f));
            var s = sniper.Settings;
            s.Damage = 75; s.FireRate = 0.8; s.Magazine = 5; s.Reserve = 25; s.MaxReserve = 40; s.ReloadSeconds = 2.2;
            s.Spread = 2.5; s.AimSpread = 0.3; s.Recoil = 3.5; s.RecoilSide = 0.6; s.Range = 200; s.Force = 6; s.Pierce = 2;
            s.Sights.Add(new GunSight { Name = "Scope", Scope = true, Zoom = 9, Spread = 0, Crosshair = false });
            s.Sights.Add(new GunSight { Name = "Laser", Laser = true, Spread = 0.6 });
            Like(sniper, rifle, 0.6f);
            sniper.Kick = 2.2f; sniper.Climb = 0.5f;
            sniper.transform.SetSiblingIndex(rifle.transform.GetSiblingIndex() + 1);

            // Grenade launcher: aimed, it draws where its grenade will land; the wind pushes it.
            s = launcher.Settings;
            s.ChargeSeconds = 0; s.ProjectileSpeed = 18; s.ProjectileGravity = 9.81; s.WindInfluence = 1.5;
            s.Sights.Add(new GunSight { Name = "Arc", Trajectory = true, Crosshair = false });

            // Flamethrower: a cone of fire that hurts what is in it, while held.
            var orange = b.Material("Shooter Flamethrower", new Color(0.85f, 0.4f, 0.15f));
            var flamer = DemoRange.Gun(b, player.transform, "Flamethrower", null, Quaternion.identity, orange,
                grip: new Vector3(0.035f, 0.04f, -0.04f), support: new Vector3(-0.045f, 0.1f, 0.32f), stock: new Vector3(0, 0.12f, -0.25f),
                muzzle: new Vector3(0, 0.15f, 0.62f), magazine: new Vector3(0, 0.02f, 0.12f));
            b.Primitive(PrimitiveType.Cylinder, "Tank", new Vector3(0, 0.03f, 0.18f), new Vector3(0.12f, 0.14f, 0.12f), iron, flamer.transform, keepCollider: false)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            s = flamer.Settings;
            s.Stream = true; s.Automatic = true; s.Damage = 3; s.FireRate = 12; s.Spread = 14; s.Range = 7; s.Force = 0.4; s.Kind = "fire";
            s.Magazine = 120; s.Reserve = 240; s.MaxReserve = 360; s.ReloadSeconds = 2.2;
            flamer.Tracers = false;
            Like(flamer, rifle, 0f);
            flamer.Kick = 0.1f; flamer.Climb = 0f;

            // Minigun: held, its barrels spin up before it fires, then it doesn't stop.
            var minigun = DemoRange.Gun(b, player.transform, "Minigun", null, Quaternion.identity, metal,
                grip: new Vector3(0.035f, 0.04f, -0.04f), support: new Vector3(-0.05f, 0.1f, 0.3f), stock: new Vector3(0, 0.12f, -0.25f),
                muzzle: new Vector3(0, 0.12f, 0.75f), magazine: new Vector3(0, 0.02f, 0.12f));
            var barrels = new GameObject("Barrels").transform;
            barrels.SetParent(minigun.transform, false);
            barrels.localPosition = new Vector3(0, 0.12f, 0.45f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                b.Primitive(PrimitiveType.Cylinder, "Barrel " + (i + 1), new Vector3(Mathf.Cos(a) * 0.035f, Mathf.Sin(a) * 0.035f, 0), new Vector3(0.022f, 0.3f, 0.022f), iron, barrels, keepCollider: false)
                    .transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            minigun.Spinner = barrels;
            minigun.SpinSpeed = 1500;
            s = minigun.Settings;
            s.SpinUp = 0.7; s.Automatic = true; s.FireRate = 16; s.Damage = 7; s.Spread = 1.8; s.SpreadPerShot = 0.08; s.MaxSpread = 4;
            s.Magazine = 200; s.Reserve = 400; s.MaxReserve = 600; s.ReloadSeconds = 3; s.Recoil = 0.25; s.RecoilSide = 0.2; s.Range = 100;
            Like(minigun, rifle, 0.4f);
            minigun.Kick = 0.5f; minigun.Climb = 0.2f;

            // Rocket: flies slower, turns toward what it was fired at (a dummy under the crosshair) and blows up.
            var olive = b.Material("Shooter Rocket", new Color(0.36f, 0.42f, 0.28f));
            var rocket = DemoRange.Gun(b, player.transform, "Rocket", null, Quaternion.identity, olive,
                grip: new Vector3(0.035f, 0.04f, -0.04f), support: new Vector3(-0.05f, 0.12f, 0.3f), stock: null,
                muzzle: new Vector3(0, 0.18f, 0.7f), magazine: new Vector3(0, 0.18f, -0.3f));
            b.Primitive(PrimitiveType.Cylinder, "Tube", new Vector3(0, 0.18f, 0.2f), new Vector3(0.12f, 0.55f, 0.12f), olive, rocket.transform, keepCollider: false)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            s = rocket.Settings;
            s.ProjectileSpeed = 16; s.Homing = 110; s.BlastRadius = 3; s.Damage = 70; s.Force = 25; s.Fuse = 4; s.Kind = "explosive";
            s.Magazine = 1; s.Reserve = 8; s.MaxReserve = 12; s.ReloadSeconds = 1.6; s.Spread = 0; s.Recoil = 3;
            rocket.Tracers = false;
            Like(rocket, launcher, 0.6f);
            rocket.Kick = 1f; rocket.Climb = 0.3f;

            // Flashlight: fire switches it on and off; it lights the way and hurts no one.
            var flashlight = DemoRange.Gun(b, player.transform, "Flashlight", null, Quaternion.identity, iron,
                grip: new Vector3(0.035f, 0.04f, -0.04f), support: null, stock: null,
                muzzle: new Vector3(0, 0.12f, 0.22f), magazine: new Vector3(0, 0.04f, 0f));
            var beam = new GameObject("Beam");
            beam.transform.SetParent(flashlight.Muzzle, false);
            var light = beam.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 22;
            light.spotAngle = 38;
            light.intensity = 8;
            light.color = new Color(1f, 0.95f, 0.82f);
            light.shadows = LightShadows.Soft;
            beam.SetActive(false);
            flashlight.StreamObject = beam;
            s = flashlight.Settings;
            s.Stream = true; s.Toggle = true; s.Damage = 0; s.FireRate = 10; s.Spread = 30; s.Range = 18; s.Force = 0;
            s.Magazine = 0; s.InfiniteReserve = true; s.Recoil = 0;
            flashlight.Tracers = false;
            flashlight.MuzzleFlash = false;
            Like(flashlight, pistol, 0f);
            flashlight.Kick = 0f; flashlight.Climb = 0f;
            DemoCharacter.Keep(character);

            // ---- the pierce row: three dummies in a line from the start, for the sniper
            var row = new Vector3(-0.5f, 0, 1).normalized;
            for (int i = 0; i < 3; i++) DemoRange.Dummy(b, "Row Dummy " + (i + 1), row * (8 + i * 2.5f), prefab, dummyColor);

            // ---- the surface wall: the same shot sparks on metal, splinters wood, puffs dust off concrete
            var surfaces = new GameObject("Surfaces").transform;
            Surface(b, "Metal", new Vector3(-4, 1.5f, 20), steel, surfaces, new Color(1f, 0.75f, 0.35f), 1f, new Color(0.55f, 0.55f, 0.58f, 0.5f), 0.7f);
            Surface(b, "Wood", new Vector3(0, 1.5f, 20), wood, surfaces, Color.clear, 0f, new Color(0.5f, 0.36f, 0.2f, 0.7f), 1.2f);
            Surface(b, "Concrete", new Vector3(4, 1.5f, 20), stone, surfaces, new Color(1f, 0.8f, 0.5f), 0.25f, new Color(0.78f, 0.77f, 0.74f, 0.8f), 1f);

            // ---- wind pads: step on one to make the wind blow (it bends grenades and rockets), or to calm it
            Pad(b, "Wind Pad", new Vector3(3, 0, 2.5f), windColor, "WIND");
            Pad(b, "Calm Pad", new Vector3(5.5f, 0, 2.5f), calmColor, "CALM");
            // An ammo crate: walking in refills every gun.
            var supply = Pad(b, "Ammo Crate", new Vector3(-3, 0, -2.5f), ammoColor, "AMMO");
            b.Primitive(PrimitiveType.Cube, "Ammo Box", new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.5f, 0.6f), iron, supply.transform);

            // ---- cover and a sentry: hide behind a pillar, lean out (Q / E) and shoot back
            var cover = new GameObject("Cover").transform;
            b.Primitive(PrimitiveType.Cube, "Pillar Left", new Vector3(7, 1.3f, 7), new Vector3(1.2f, 2.6f, 1.2f), wall, cover);
            b.Primitive(PrimitiveType.Cube, "Pillar Right", new Vector3(11, 1.3f, 7), new Vector3(1.2f, 2.6f, 1.2f), wall, cover);
            Label("TURRET", new Vector3(9, 3.2f, 17), 0);
            Turret(b, new Vector3(9, 0, 17), iron, steel);

            // ---- the top-down yard, to the west: low walls, a camera high above, guns aim at the cursor
            var yard = new GameObject("Top Down Yard").transform;
            b.Primitive(PrimitiveType.Cube, "Yard Floor", new Vector3(-16, 0.005f, 4), new Vector3(10, 0.01f, 16), yardColor, yard, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Yard Wall West", new Vector3(-21, 0.4f, 4), new Vector3(0.3f, 0.8f, 16), wall, yard);
            b.Primitive(PrimitiveType.Cube, "Yard Wall North", new Vector3(-16, 0.4f, 12), new Vector3(10.3f, 0.8f, 0.3f), wall, yard);
            b.Primitive(PrimitiveType.Cube, "Yard Wall South", new Vector3(-16, 0.4f, -4), new Vector3(10.3f, 0.8f, 0.3f), wall, yard);
            b.Primitive(PrimitiveType.Cube, "Yard Wall East A", new Vector3(-11, 0.4f, -1), new Vector3(0.3f, 0.8f, 6), wall, yard);
            b.Primitive(PrimitiveType.Cube, "Yard Wall East B", new Vector3(-11, 0.4f, 9), new Vector3(0.3f, 0.8f, 6), wall, yard);
            Zone(yard, "Yard Zone", new Vector3(-16, 1, 4), new Vector3(9.4f, 2, 15.4f));
            Label("TOP DOWN", new Vector3(-11, 2.4f, 4), -90);
            DemoRange.Dummy(b, "Yard Dummy 1", new Vector3(-18, 0, 9), prefab, dummyColor);
            DemoRange.Dummy(b, "Yard Dummy 2", new Vector3(-13.5f, 0, 10), prefab, dummyColor);
            for (int i = 0; i < 4; i++)
                b.Primitive(PrimitiveType.Cube, "Yard Crate " + (i + 1), new Vector3(-19.5f + (i % 2) * 0.8f, 0.35f + (i / 2) * 0.7f, 0), Vector3.one * 0.7f, wood, yard)
                    .AddComponent<Rigidbody>().mass = 4;

            // ---- the side gallery, to the south: a corridor seen from the side, targets up on ledges
            var gallery = new GameObject("Side Gallery").transform;
            b.Primitive(PrimitiveType.Cube, "Gallery Floor", new Vector3(0, 0.005f, -13), new Vector3(24, 0.01f, 4), galleryColor, gallery, keepCollider: false);
            b.Primitive(PrimitiveType.Cube, "Gallery Back Wall", new Vector3(0, 3, -15.3f), new Vector3(24, 6, 0.4f), wall, gallery);
            b.Primitive(PrimitiveType.Cube, "Ledge Low", new Vector3(-3, 0.75f, -13.8f), new Vector3(3, 1.5f, 2.6f), stone, gallery);
            b.Primitive(PrimitiveType.Cube, "Ledge High", new Vector3(6, 1.5f, -13.8f), new Vector3(3, 3, 2.6f), stone, gallery);
            Zone(gallery, "Gallery Zone", new Vector3(0, 2, -13), new Vector3(24, 4, 4.2f));
            Label("SIDE VIEW", new Vector3(0, 6.6f, -15), 180);
            DemoRange.Dummy(b, "Gallery Dummy 1", new Vector3(-9, 0, -13.5f), prefab, dummyColor);
            DemoRange.Dummy(b, "Gallery Dummy 2", new Vector3(-3, 1.5f, -13.8f), prefab, dummyColor);
            DemoRange.Dummy(b, "Gallery Dummy 3", new Vector3(6, 3, -13.8f), prefab, dummyColor);
            foreach (var name in new[] { "Gallery Dummy 1", "Gallery Dummy 2", "Gallery Dummy 3" }) Face(name, 0);

            // ---- the shots: the Range's over the shoulder and at the eyes, and one for each yard
            var (third, _) = DemoRange.Views(player);
            var shots = third.transform.parent;
            var high = DemoRange.Shot<ShotTypeTrack>("Top Down Shot", shots, 45);
            DemoRange.Point(high.Shot.transform, "Track South", new Vector3(-16, 13, -9));
            DemoRange.Point(high.Shot.transform, "Track North", new Vector3(-16, 13, 7));
            high.Type.lookAt.height = 1f;
            var side = DemoRange.Shot<ShotTypeTrack>("Side Shot", shots, 50);
            DemoRange.Point(side.Shot.transform, "Track West", new Vector3(-11, 2.4f, -3.5f));
            DemoRange.Point(side.Shot.transform, "Track East", new Vector3(11, 2.4f, -3.5f));
            side.Type.lookAt.height = 1.3f;

#if STRAND_UGUI
            new GameObject("Gun HUD").AddComponent<StrandGunHUD>().HitSound = DemoRange.Clips("Kit Hit Marker").FirstOrDefault();
#endif

            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Shooter",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(pistol.FireInput, "fire"),
                DemoCharacter.HelpRow.Of(pistol.AimInput, "aim (hold)"),
                DemoCharacter.HelpRow.Of(pistol.SightInput, "change sight"),
                DemoCharacter.HelpRow.Words("Q / E", "lean out of cover"),
                DemoCharacter.HelpRow.Of(pistol.ReloadInput, "reload"),
                DemoCharacter.HelpRow.Words("1 - 8", "pick a gun"),
                DemoCharacter.HelpRow.Of(View, "first / third person"),
                DemoCharacter.HelpRow.Of(Shoulder, "switch shoulder"),
                DemoCharacter.HelpRow.Words("1 2", "aim: down the sights"),
                DemoCharacter.HelpRow.Words("3", "scope, laser; pierces 2"),
                DemoCharacter.HelpRow.Words("4", "aim: shows the arc"),
                DemoCharacter.HelpRow.Words("5 6", "flames | spins up"),
                DemoCharacter.HelpRow.Words("7", "homes in on a dummy"),
                DemoCharacter.HelpRow.Words("8", "fire: light on / off"),
                DemoCharacter.HelpRow.Words("Pads", "wind | calm | ammo"),
                DemoCharacter.HelpRow.Words("West", "top down: mouse aims"),
                DemoCharacter.HelpRow.Words("South", "side view: mouse aims"),
                DemoCharacter.HelpRow.Words("East", "turret: take cover"),
                DemoCharacter.HelpRow.Of(Restart, "restart"),
                DemoCharacter.HelpRow.Of("<Keyboard>/escape", "free the cursor"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Shooter demo created at " + Scene + ". Press Play; 1-8 pick a gun, T changes its sight.");
        }

        /// <summary>A new gun held like <paramref name="model"/> (its pose, grip turn, draw and fire animations) and heard like it.</summary>
        static void Like(StrandGun gun, StrandGun model, float volume)
        {
            gun.Pose = model.Pose;
            gun.FireAnimation = model.FireAnimation;
            gun.DrawAnimation = model.DrawAnimation;
            gun.PutAwayAnimation = model.PutAwayAnimation;
            gun.PutAwaySeconds = model.PutAwaySeconds;
            gun.transform.Find("Grip").localRotation = model.transform.Find("Grip").localRotation;
            gun.DrawSound = model.DrawSound;
            gun.ReloadSound = model.ReloadSound;
            gun.ReloadEndSound = model.ReloadEndSound;
            gun.EmptySound = model.EmptySound;
            gun.ImpactSounds = gun.Settings.Damage > 0 ? model.ImpactSounds : new AudioClip[0];
            gun.FireSounds = volume > 0 ? model.FireSounds : new AudioClip[0];
            gun.Volume = volume > 0 ? volume : model.Volume;
            gun.MuzzleFlashPrefab = model.MuzzleFlashPrefab;
            gun.ImpactPrefab = model.ImpactPrefab;
            gun.FleshImpactPrefab = model.FleshImpactPrefab;
            gun.HoleMaterial = model.HoleMaterial;
            EditorUtility.SetDirty(gun);
        }

        /// <summary>Health, and a bar that high over it (0: none, the player's own would fill the view).</summary>
        static void Health(GameObject go, double max, float height)
        {
            var stats = go.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry { id = "max-health", value = (float)max });
            if (height <= 0f) return;
            var bar = new SerializedObject(go.AddComponent<StrandHealthBar>());
            bar.FindProperty("height").floatValue = height;
            bar.FindProperty("size").vector2Value = new Vector2(0.9f, 0.1f);
            bar.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A panel of a wall made of one surface, with its Surface Type (made once next to the scene) and its name over it.</summary>
        static void Surface(DemoBuilder b, string name, Vector3 at, Material look, Transform parent, Color sparks, float sparkShare, Color dust, float holes)
        {
            var path = b.Folder + "/" + name + ".asset";
            var type = AssetDatabase.LoadAssetAtPath<StrandSurfaceType>(path);
            if (type == null)
            {
                type = ScriptableObject.CreateInstance<StrandSurfaceType>();
                AssetDatabase.CreateAsset(type, path);
            }
            type.Configure(name.ToLowerInvariant(), sparks, sparkShare, dust, true, holes);
            EditorUtility.SetDirty(type);
            var panel = b.Primitive(PrimitiveType.Cube, name + " Wall", at, new Vector3(3.6f, 3, 0.4f), look, parent);
            panel.AddComponent<StrandSurface>().Type = type;
            Label(name.ToUpperInvariant(), at + new Vector3(0, 1.9f, 0), 0);
        }

        /// <summary>A pad on the floor that does something when the player steps in (see the Events), with its word.</summary>
        static GameObject Pad(DemoBuilder b, string name, Vector3 at, Material look, string word)
        {
            var pad = new GameObject(name);
            pad.transform.position = at;
            var trigger = pad.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0, 0.6f, 0);
            trigger.size = new Vector3(1.6f, 1.2f, 1.6f);
            b.Primitive(PrimitiveType.Cube, "Pad", new Vector3(0, 0.02f, 0), new Vector3(1.6f, 0.04f, 1.6f), look, pad.transform, keepCollider: false);
            Label(word, at + new Vector3(0, 1.2f, 0), 0);
            return pad;
        }

        /// <summary>A trigger the player walks into (the Events change the shot and how the guns aim there).</summary>
        static void Zone(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var zone = new GameObject(name);
            zone.transform.SetParent(parent, false);
            zone.transform.position = at;
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
        }

        /// <summary>
        /// A sentry: a post, a head that turns (Yaw) and a gun that tilts (Pitch). It shoots the player on sight, sweeps when it
        /// sees no one, and stops while its health is empty.
        /// </summary>
        static void Turret(DemoBuilder b, Vector3 at, Material dark, Material light)
        {
            var root = new GameObject("Turret");
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 180, 0));
            b.Primitive(PrimitiveType.Cylinder, "Post", new Vector3(0, 0.6f, 0), new Vector3(0.5f, 0.6f, 0.5f), dark, root.transform);
            var yaw = new GameObject("Yaw").transform;
            yaw.SetParent(root.transform, false);
            yaw.localPosition = new Vector3(0, 1.3f, 0);
            b.Primitive(PrimitiveType.Cube, "Head", Vector3.zero, new Vector3(0.6f, 0.35f, 0.6f), light, yaw);
            var pitch = new GameObject("Pitch").transform;
            pitch.SetParent(yaw, false);
            pitch.localPosition = new Vector3(0, 0.1f, 0.2f);
            b.Primitive(PrimitiveType.Cube, "Barrel", new Vector3(0, 0, 0.35f), new Vector3(0.1f, 0.1f, 0.6f), dark, pitch, keepCollider: false);
            var gunObject = new GameObject("Turret Gun");
            gunObject.transform.SetParent(pitch, false);
            var gun = gunObject.AddComponent<StrandGun>();
            var so = new SerializedObject(gun);
            so.FindProperty("muzzle").objectReferenceValue = DemoRange.Point(gunObject.transform, "Muzzle", new Vector3(0, 0, 0.7f));
            so.ApplyModifiedPropertiesWithoutUndo();
            gun.PlayerControlled = false;
            gun.TracerColor = new Color(1f, 0.35f, 0.3f);
            var s = gun.Settings;
            s.Automatic = true; s.Damage = 4; s.FireRate = 5; s.Magazine = 20; s.InfiniteReserve = true; s.ReloadSeconds = 1.5;
            s.Spread = 2; s.Range = 18; s.Force = 1;
            var turret = root.AddComponent<StrandTurret>();
            turret.Gun = gun;
            turret.Configure(yaw, pitch, 14f, 90f, 45f);
            Health(root, 150, 2.1f);
        }

        /// <summary>A word floating in the world, read by someone looking toward <paramref name="yaw"/> (0: north).</summary>
        static void Label(string text, Vector3 at, float yaw)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            mesh.fontSize = 64;
            mesh.characterSize = 0.06f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.color = new Color(0.92f, 0.93f, 0.95f);
        }

        /// <summary>A dummy, and where it stands again, turned to <paramref name="yaw"/>.</summary>
        static void Face(string name, float yaw)
        {
            var turn = Quaternion.Euler(0, yaw, 0);
            GameObject.Find(name).transform.rotation = turn;
            GameObject.Find(name + " Spot").transform.rotation = turn;
        }
    }
}
