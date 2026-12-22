#nullable enable
using System.Linq;
using Strand.Modules.Camera;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Modules.Melee;
using Strand.Modules.Shooter;
using Strand.Modules.Shooter.Demo;
using Strand.Modules.Stats;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strand.Modules.Destruction.Demo
{
    /// <summary>
    /// Destruction with Shooter, Melee, Camera and Character on a big round platform: the demo character has a sword
    /// (empty hands) and the Range's pistol, shotgun and grenade launcher (1-3). Three dummies lose limbs to bullets,
    /// pellets, blasts and slashes, fall into their ragdoll when they die and stand up whole again; crates, explosive
    /// barrels, stone pillars and a plank wall break into pieces and come back. No sounds. Events: Editor/Demo/Data/destruction.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoDestruction
    {
        const string Id = "destruction";
        const string Folder = DemoLayout.Root + "/Modules/Destruction";
        const string Scene = DemoLayout.Root + "/Modules/Destruction.unity";
        const string Data = "Packages/com.helixstudios.strand.destruction/Editor/Demo/Data/destruction.json";
        // Borrowed third-party models in a private local package: never published. Without it, a box blade.
        const string BorrowedSword = "Packages/com.helixstudios.strand.borrowed/Models/SM_Wep_Sword_01.fbx";
        // The same binding as the Restart Event in Data/destruction.json.
        const string Restart = "<Keyboard>/enter|<Gamepad>/start";
        const float Radius = 9f;

        static DemoDestruction() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Destruction", false, 26)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "bone",
                TitleEn = "Module: Destruction",
                TitleEs = "Módulo: Destruction",
                SummaryEn = "Dismemberment and destructible objects with Shooter and Melee: a sword and three guns against dummies that lose their limbs (cut off with caps and blood) and fall into their ragdoll, and crates, explosive barrels, stone pillars and a plank wall that break into pieces cut from their own mesh and come back. No sounds.",
                SummaryEs = "Desmembramiento y objetos destructibles con Shooter y Melee: una espada y tres armas contra muñecos que pierden los miembros (cortados con tapas y sangre) y caen en ragdoll, y cajas, barriles explosivos, columnas de piedra y una pared de tablas que se rompen en pedazos cortados de su propia malla y vuelven a aparecer. Sin sonido.",
                ControlsEn = "**WASD** moves · **Shift** runs · **Space** jumps · with empty hands, **left mouse** swings the sword (again for the combo) and **right mouse** blocks · **1 / 2 / 3** take the pistol, the shotgun or the grenade launcher (the same key again: back to the sword) · with a gun, **left mouse** fires, **right mouse** aims, **R** reloads · **Enter** restarts · **Esc** frees the cursor",
                ControlsEs = "**WASD** mueve · **Shift** corre · **Espacio** salta · con las manos vacías, el **botón izquierdo** golpea con la espada (otra vez para el combo) y el **derecho** cubre · **1 / 2 / 3** toman la pistola, la escopeta o el lanzagranadas (la misma tecla otra vez: vuelve la espada) · con un arma, el **botón izquierdo** dispara, el **derecho** apunta, **R** recarga · **Enter** reinicia · **Esc** libera el cursor",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                DestructionIds.Mend, DestructionIds.OnSever, DestructionIds.OnBreak,
                "stats.attribute.on-empty@1", "character.action.ragdoll@1", "character.action.recover@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, Radius);
            new GameObject("Game");

            // ---- the player: a sword with empty hands, three guns on 1 to 3
            var prefab = DemoCharacter.Prefab();
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -5), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            var (pistol, rifle, shotgun, launcher) = DemoRange.Arm(b, player, prefab);
            Object.DestroyImmediate(rifle.gameObject);
            var loadout = player.GetComponent<StrandLoadout>();
            loadout.EmptyHands = true;
            var settings = new SerializedObject(loadout);
            settings.FindProperty("start").intValue = -1;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Sword(b, player);
            // shortcut: the helper that shares the hands between the sword and the guns is a script in the project
            // (Assets/Strand Third Person/Scripts), not the package; without it the sword also swings with a gun out.
            var hands = TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == "StrandDemoHands");
            if (hands != null) player.AddComponent(hands);

            // ---- three dummies to cut up
            var red = b.Material("Destruction Dummy", new Color(0.85f, 0.27f, 0.25f));
            Dummy(b, "Dummy 1", new Vector3(-3, 0, 1.5f), 160, prefab, red);
            Dummy(b, "Dummy 2", new Vector3(0, 0, 3), 180, prefab, red);
            Dummy(b, "Dummy 3", new Vector3(3, 0, 1.5f), 200, prefab, red);

            // ---- things to break
            var wood = b.Material("Destruction Wood", new Color(0.62f, 0.45f, 0.27f));
            var woodInside = b.Material("Destruction Wood Inside", new Color(0.78f, 0.62f, 0.42f));
            var stone = b.Material("Destruction Stone", new Color(0.62f, 0.6f, 0.58f));
            var stoneInside = b.Material("Destruction Stone Inside", new Color(0.45f, 0.43f, 0.42f));
            var barrel = b.Material("Destruction Barrel", new Color(0.78f, 0.16f, 0.12f));
            var band = b.Material("Destruction Barrel Band", new Color(0.95f, 0.78f, 0.2f), 0.4f);
            var things = new GameObject("Destructibles").transform;

            // Crates stacked on the left: they fall, and a hard landing breaks them too.
            var crates = new GameObject("Crates").transform;
            crates.SetParent(things, false);
            crates.localPosition = new Vector3(-6.2f, 0, 2.5f);
            int n = 0;
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3 - row; i++)
                {
                    var crate = b.Primitive(PrimitiveType.Cube, "Crate " + ++n, new Vector3((i - (2 - row) / 2f) * 0.75f, 0.35f + row * 0.7f, 0), Vector3.one * 0.7f, wood, crates);
                    crate.AddComponent<Rigidbody>().mass = 4;
                    Breakable(crate, 25, 8, woodInside, 4, new Color(0.62f, 0.5f, 0.36f), 8, breakSpeed: 7);
                }

            // Explosive barrels on the right: a blast hurts and pushes everything near, and sets the others off.
            var barrels = new GameObject("Barrels").transform;
            barrels.SetParent(things, false);
            barrels.localPosition = new Vector3(6, 0, 2.5f);
            foreach (var (name, at) in new[] { ("Barrel 1", new Vector3(0, 0, 0)), ("Barrel 2", new Vector3(0.75f, 0, 0.9f)), ("Barrel 3", new Vector3(-0.6f, 0, 1.2f)) })
            {
                var go = b.Primitive(PrimitiveType.Cylinder, name, at + new Vector3(0, 0.5f, 0), new Vector3(0.6f, 0.5f, 0.6f), barrel, barrels, keepCollider: false);
                go.AddComponent<MeshCollider>().convex = true;
                b.Primitive(PrimitiveType.Cylinder, "Band", new Vector3(0, 0.5f, 0), new Vector3(1.02f, 0.06f, 1.02f), band, go.transform, keepCollider: false);
                go.AddComponent<Rigidbody>().mass = 20;
                var d = Breakable(go, 20, 10, barrel, 20, new Color(0.3f, 0.28f, 0.26f), 10);
                d.Explosion.enabled = true;
                d.Explosion.radius = 4;
                d.Explosion.damage = 70;
                d.Explosion.force = 9;
            }

            // Stone pillars by the dummies: they stay put until they break.
            Breakable(b.Primitive(PrimitiveType.Cylinder, "Pillar Left", new Vector3(-4.8f, 1.2f, -1.2f), new Vector3(0.9f, 1.2f, 0.9f), stone, things), 120, 24, stoneInside, 120, new Color(0.6f, 0.58f, 0.55f), 10);
            Breakable(b.Primitive(PrimitiveType.Cylinder, "Pillar Right", new Vector3(4.8f, 1.2f, -1.2f), new Vector3(0.9f, 1.2f, 0.9f), stone, things), 120, 24, stoneInside, 120, new Color(0.6f, 0.58f, 0.55f), 10);
            // A plank wall behind the dummies.
            Breakable(b.Primitive(PrimitiveType.Cube, "Plank Wall", new Vector3(0, 0.9f, 6.2f), new Vector3(4.2f, 1.8f, 0.16f), wood, things), 120, 32, woodInside, 40, new Color(0.62f, 0.5f, 0.36f), 10);

            // ---- the camera over the shoulder, closer while aiming, as in the Range
            var shots = new GameObject("Shots").transform;
            var go3 = new GameObject("Third Person Shot");
            go3.transform.SetParent(shots, false);
            var shot = go3.AddComponent<StrandShotCamera>();
            shot.FieldOfView.Constant = 50;
            shot.IsMain = true;
            var third = shot.Use<ShotTypeThirdPerson>();
            third.thirdPerson.distance.Constant = 3.2f;
            third.thirdPerson.side.Constant = 0.5f;
            third.thirdPerson.pivotHeight = 1.5f;
            third.thirdPerson.pitch = 12;
            third.thirdPerson.minPitch = -40;
            third.thirdPerson.maxPitch = 60;
            third.thirdPerson.damping = 0.02f;
            third.look.mouse = PlayerLook.MouseMode.Always;
            // The wheel changes guns here, not the distance.
            third.zoom.scrollWheel = false;
            third.aim.enabled = true;
            third.aim.distance = 2.2f;
            third.aim.side = 0.45f;
            third.aim.fieldOfView = 42;

            var mainCamera = UnityEngine.Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = DemoCharacter.Background;
                mainCamera.fieldOfView = 50;
                mainCamera.nearClipPlane = 0.05f;
                mainCamera.transform.SetPositionAndRotation(new Vector3(0.6f, 2.1f, -8.4f), Quaternion.Euler(12, 0, 0));
                var main = mainCamera.gameObject.AddComponent<StrandMainCamera>();
                // The mouse turns the camera without a button, like a game; Esc frees the cursor.
                main.LockCursor = true;
                var cameraSettings = new SerializedObject(main);
                cameraSettings.FindProperty("wallLayers").intValue = Physics.DefaultRaycastLayers;
                cameraSettings.ApplyModifiedPropertiesWithoutUndo();
            }
#if STRAND_UGUI
            // The crosshair and the ammo of the gun in its hands.
            new GameObject("Gun HUD").AddComponent<StrandGunHUD>();
#endif

            var walking = character.Player as PlayerDirectional;
            var melee = player.GetComponent<StrandMelee>();
            DemoCharacter.Help("Destruction",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(walking?.run ?? "", "run (hold)"),
                DemoCharacter.HelpRow.Of(walking?.jump ?? "", "jump"),
                DemoCharacter.HelpRow.Of(melee.AttackInput, "sword: slash (again: combo)"),
                DemoCharacter.HelpRow.Of(melee.BlockInput, "sword: block"),
                DemoCharacter.HelpRow.Words("1 / 2 / 3", "pistol / shotgun / launcher"),
                DemoCharacter.HelpRow.Words("Same key", "back to the sword"),
                DemoCharacter.HelpRow.Of(pistol.FireInput, "gun: fire"),
                DemoCharacter.HelpRow.Of(pistol.AimInput, "gun: aim (hold)"),
                DemoCharacter.HelpRow.Of(pistol.ReloadInput, "gun: reload"),
                DemoCharacter.HelpRow.Words("Limbs", "wounded enough: off"),
                DemoCharacter.HelpRow.Words("Barrels", "explode"),
                DemoCharacter.HelpRow.Words("Walls", "break bit by bit"),
                DemoCharacter.HelpRow.Of(Restart, "restart"),
                DemoCharacter.HelpRow.Of("<Keyboard>/escape", "free the cursor"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            // Silent, as every module demo: no clips anywhere (guns, steps, the HUD).
#if UNITY_6000_7_OR_NEWER
            foreach (var c in Object.FindObjectsByType<MonoBehaviour>()) Mute(c);
#else
            foreach (var c in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) Mute(c);
#endif

            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            EditorGUIUtility.PingObject(player);
            Debug.Log("[Strand] The Destruction demo created at " + Scene + ". Press Play and cut the dummies up.");
        }

        /// <summary>
        /// A Strand Melee with one sword in the right hand (the borrowed Synty sword, else a box blade), out from the start
        /// and never put away by itself; the demo character's Animator plays its Slash, Slash 2 and Slash 3.
        /// </summary>
        static void Sword(DemoBuilder b, GameObject player)
        {
            var animator = player.GetComponentInChildren<Animator>();
            var melee = player.AddComponent<StrandMelee>();
            var weapon = new StrandMeleeWeapon
            {
                name = "Sword",
                drawSeconds = 0.6f,
                sheatheSeconds = 0.6f,
                grabAt = 0.45f,
                releaseAt = 0.6f,
                hand = HumanBodyBones.RightHand,
            };
            foreach (var (name, damage, windup, active, recovery) in new[] { ("Slash", 25.0, 0.33, 0.14, 0.27), ("Slash 2", 25.0, 0.167, 0.133, 0.313), ("Slash 3", 40.0, 0.367, 0.133, 0.175) })
                weapon.attacks.Add(new MeleeAttack { Name = name, Damage = damage, Windup = windup, Active = active, Recovery = recovery, Reach = 1.9, Arc = 120, Force = 3, Stagger = 0.45 });
            var parent = animator != null ? animator.transform : player.transform;
            var steel = b.Material("Destruction Sword Steel", new Color(0.72f, 0.74f, 0.78f));
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(BorrowedSword);
            GameObject model;
            if (source != null)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(steel, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
            }
            else
            {
                // A box blade, its pivot at the guard like the Synty sword (blade +Y).
                model = new GameObject();
                b.Primitive(PrimitiveType.Cube, "Blade", new Vector3(0, 0.38f, 0), new Vector3(0.03f, 0.9f, 0.09f), steel, model.transform, keepCollider: false);
            }
            foreach (var col in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            model.name = "Sword";
            model.transform.SetParent(parent, false);
            model.transform.localScale = Vector3.one / Mathf.Max(0.0001f, parent.lossyScale.x);
            weapon.model = model.transform;
            if (animator != null && animator.isHuman && animator.GetBoneTransform(HumanBodyBones.RightHand) is Transform hand) Grip(animator, hand, weapon);
            melee.Weapons.weapons.Clear();
            melee.Weapons.weapons.Add(weapon);
            melee.Weapons.startDrawn = true;
            melee.Weapons.sheatheAfter = 0;
            melee.Weapons.sheatheAfterInCombat = 0;
            var a = melee.Animation;
            a.attackPrefix = "";
            a.counterState = "Counter";
            a.hitState = "Hit React";
            a.parryState = "Parry";
            a.blockHitState = "";
            a.drawState = "Draw";
            a.sheatheState = "Sheathe";
            a.endState = "Empty";
        }

        /// <summary>
        /// Where the sword sits in the right hand, from the model's bind pose: the handle across the fist (the guard just
        /// above the index finger), the blade out of the thumb side, the edge where the knuckles point.
        /// </summary>
        static void Grip(Animator animator, Transform hand, StrandMeleeWeapon weapon)
        {
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var thumb = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal);
            var along = middle != null ? (middle.position - hand.position).normalized : hand.right;
            var across = index != null && little != null ? index.position - little.position
                : thumb != null ? thumb.position - hand.position : animator.transform.forward;
            var blade = Vector3.ProjectOnPlane(across, along).normalized;
            var palm = Vector3.Cross(along, blade).normalized;
            var fist = (middle != null ? Vector3.Lerp(hand.position, middle.position, 0.8f) : hand.position + along * 0.08f) + palm * 0.03f;
            var guard = fist + blade * 0.08f;
            var rotation = Quaternion.LookRotation(along, blade);
            weapon.gripPosition = hand.InverseTransformPoint(guard);
            weapon.gripRotation = (Quaternion.Inverse(hand.rotation) * rotation).eulerAngles;
        }

        /// <summary>A dummy: the demo character in red, with health and a bar, facing the middle, that loses limbs.</summary>
        static void Dummy(DemoBuilder b, string name, Vector3 at, float yaw, GameObject? prefab, Material color)
        {
            var go = DemoCharacter.Character(b, name, at, color.color, prefab);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var character = go.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            if (prefab != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterials = Enumerable.Repeat(color, r.sharedMaterials.Length).ToArray();
                    if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            var stats = go.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry { id = "max-health", value = 100 });
            var bar = new SerializedObject(go.AddComponent<StrandHealthBar>());
            bar.FindProperty("height").floatValue = 2.15f;
            bar.FindProperty("size").vector2Value = new Vector2(0.9f, 0.1f);
            bar.ApplyModifiedPropertiesWithoutUndo();
            var dismember = go.AddComponent<StrandDismember>();
            // A sword slash (25) takes a limb, a pistol needs two shots on it, a close shotgun blast one.
            dismember.Hits.limbHealth = 24;
            // Where it stands again after falling.
            new GameObject(name + " Spot").transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        }

        static StrandDestructible Breakable(GameObject go, float health, int pieces, Material inside, float mass, Color dust, float respawn, float breakSpeed = 0f)
        {
            var d = go.AddComponent<StrandDestructible>();
            d.Health.health = health;
            d.Health.respawnSeconds = respawn;
            d.Health.breakSpeed = breakSpeed;
            d.Pieces.count = pieces;
            d.Pieces.inside = inside;
            d.Pieces.mass = mass;
            d.Pieces.dust = dust;
            return d;
        }

        /// <summary>Takes every sound clip off a component (one clip, or a list of them).</summary>
        static void Mute(MonoBehaviour c)
        {
            if (c == null) return;
            var so = new SerializedObject(c);
            var p = so.GetIterator();
            bool changed = false, enter = true;
            while (p.Next(enter))
            {
                enter = true;
                if (p.isArray && p.propertyType == SerializedPropertyType.Generic && p.arrayElementType.Contains("AudioClip"))
                {
                    changed |= p.arraySize > 0;
                    p.arraySize = 0;
                    enter = false;
                }
                else if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue is AudioClip)
                {
                    p.objectReferenceValue = null;
                    changed = true;
                }
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
