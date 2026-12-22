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
using UnityEngine.UI;

namespace Strand.Modules.Melee.ModuleDemo
{
    /// <summary>
    /// Melee on the studio platform: a sword with a combo tree (taps, a heavy button that branches, a charged slash
    /// from a skill asset, attacks gated by stamina), blade sweeps with a trail, hit pause, lunges toward the target,
    /// lock-on with a camera that frames both, a shield knight whose guard breaks, an armored brute whose poise holds
    /// until it breaks, and executions on whoever is open. Three training dummies to try it all. No sounds.
    /// Events: Editor/Demo/Data/melee.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoMelee
    {
        const string Id = "melee";
        const string Folder = DemoLayout.Root + "/Modules/Melee";
        const string Scene = DemoLayout.Root + "/Modules/Melee.unity";
        const string Data = "Packages/com.helixstudios.strand.melee/Editor/Demo/Data/melee.json";
        const string BorrowedSword = "Packages/com.helixstudios.strand.borrowed/Models/SM_Wep_Sword_01.fbx";
        // The same bindings as the Events in Data/melee.json.
        const string Execute = "<Keyboard>/f|<Gamepad>/buttonEast";
        const string Heavy = "<Keyboard>/e|<Gamepad>/buttonNorth";
        const string Target = "<Keyboard>/tab|<Gamepad>/rightStickPress";
        const string NextTarget = "<Keyboard>/q|<Gamepad>/rightShoulder";
        const float Radius = 13f;

        static DemoMelee() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Melee", false, 29)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "swords",
                TitleEn = "Module: Melee",
                TitleEs = "Módulo: Melee",
                SummaryEn = "Sword combat with Character and Stats: a combo tree (taps, a heavy button that branches, a charged slash, attacks that cost stamina), blade sweeps with a trail, hit pause, lunges, lock-on with a camera that frames you and your target, a shield knight whose guard breaks, an armored brute whose poise holds until it breaks, and executions. No sounds.",
                SummaryEs = "Combate con espada usando Character y Stats: un árbol de combos (toques, un botón pesado que ramifica, un tajo cargado, ataques que gastan estamina), la hoja que barre con estela, pausa al golpear, embestidas, fijar objetivo con una cámara que encuadra a los dos, un caballero con escudo cuya guardia se rompe, un bruto con armadura que aguanta hasta que se le rompe la postura, y ejecuciones. Sin sonido.",
                ControlsEn = "**WASD** moves · **mouse** turns the camera · **left mouse** slashes (again: combo; hold: charged slash) · **E** heavy (after two slashes: spin) · **right mouse** blocks (just in time: parry) · **Tab** locks on · **Q** next target · **F** executes an open foe · **Esc** frees the cursor",
                ControlsEs = "**WASD** mueve · **mouse** gira la cámara · **botón izquierdo** tajo (otra vez: combo; mantener: tajo cargado) · **E** pesado (después de dos tajos: giro) · **botón derecho** cubre (justo a tiempo: desvía) · **Tab** fija objetivo · **Q** siguiente objetivo · **F** ejecuta a un enemigo expuesto · **Esc** libera el cursor",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                MeleeIds.Attack, MeleeIds.Execute, MeleeIds.SelectTarget, MeleeIds.Block, MeleeIds.OnTargetChange,
                MeleeIds.OnGuardBreak, MeleeIds.OnPoiseBreak, MeleeIds.OnHurt, MeleeIds.OnExecute, MeleeIds.InReach,
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, Radius);
            var world = new GameObject("Grounds").transform;
            var prefab = DemoCharacter.Prefab();
            var steel = b.Material("Melee Steel", new Color(0.72f, 0.74f, 0.78f));

            // ---- a skill asset: the charged slash, shared like any asset
            string skillPath = $"{b.Sub("Melee")}/Charged Slash.asset";
            var charged = AssetDatabase.LoadAssetAtPath<StrandMeleeSkill>(skillPath);
            if (charged == null)
            {
                charged = ScriptableObject.CreateInstance<StrandMeleeSkill>();
                AssetDatabase.CreateAsset(charged, skillPath);
            }
            Copy(new MeleeAttack
            {
                Name = "Charged Slash", State = "Slash 3", Charge = 0.6, Damage = 40, Windup = 0.25, Active = 0.15, Recovery = 0.45,
                Reach = 2.2, Arc = 160, Force = 9, Stagger = 0.9, HitPause = 0.12, PoiseDamage = 70, GuardDamage = 60, Sweep = true, Lunge = 1.2,
            }, charged.Attack);
            EditorUtility.SetDirty(charged);
            AssetDatabase.SaveAssets();

            // ---- the player: a sword, a stamina bar, and a combo tree
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -4f), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            var stats = Stats(player, 100);
            stats.Attributes.Add(new StrandStats.AttributeEntry("stamina", "max-stamina") { regen = 22, regenDelay = 0.8f });
            stats.Stats.Add(new StrandStats.StatEntry("max-stamina", 100));
            var melee = Sword(b, player, steel, true);
            melee.PlayerControlled = true;
            melee.HeavyInput = Heavy;
            melee.TargetInput = Target;
            melee.NextTargetInput = NextTarget;
            var w = melee.Weapons.weapons[0];
            w.attacks.Clear();
            w.attacks.Add(new MeleeAttack { Name = "Slash", Damage = 12, Windup = 0.33, Active = 0.14, Recovery = 0.27, Reach = 1.9, Arc = 120, Force = 3, Stagger = 0.45, Sweep = true, Lunge = 0.8, PoiseDamage = 20, GuardDamage = 15 });
            w.attacks.Add(new MeleeAttack { Name = "Slash 2", After = "Slash", Damage = 12, Windup = 0.167, Active = 0.133, Recovery = 0.313, Reach = 1.9, Arc = 120, Force = 3, Stagger = 0.45, Sweep = true, Lunge = 0.6, PoiseDamage = 20, GuardDamage = 15 });
            w.attacks.Add(new MeleeAttack { Name = "Slash 3", After = "Slash 2", Damage = 20, Windup = 0.367, Active = 0.133, Recovery = 0.175, Reach = 2, Arc = 140, Force = 6, Stagger = 0.6, Sweep = true, Lunge = 0.8, HitPause = 0.09, PoiseDamage = 30, GuardDamage = 25 });
            w.attacks.Add(new MeleeAttack { Name = "Thrust", Input = "heavy", Condition = "stamina >= 25", State = "Counter", Damage = 18, Windup = 0.4, Active = 0.15, Recovery = 0.4, Reach = 2.3, Arc = 60, Force = 5, Stagger = 0.6, Lunge = 1.6, PoiseDamage = 25, GuardDamage = 40, Parryable = false });
            w.attacks.Add(new MeleeAttack { Name = "Spin", Input = "heavy", After = "Slash 2", Condition = "stamina >= 25", State = "Slash 3", Damage = 16, Windup = 0.2, Active = 0.2, Recovery = 0.4, Reach = 2.2, Arc = 360, Force = 7, Stagger = 0.6, HitPause = 0.08, PoiseDamage = 25, GuardDamage = 20 });
            w.skills.Clear();
            w.skills.Add(charged);
            w.trail = true;
            w.trailColor = new Color(0.85f, 0.8f, 1f, 0.6f);
            var s = melee.Settings;
            s.InputBuffer = 0.35;
            s.ParryWindow = 0.22;
            s.TargetRadius = 14;
            var marker = b.Primitive(PrimitiveType.Sphere, "Target Marker", Vector3.zero, new Vector3(0.28f, 0.28f, 0.28f), b.Material("Melee Marker", new Color(1f, 0.82f, 0.3f), 1.2f), null, keepCollider: false);
            marker.SetActive(false);
            melee.TargetMarker = marker.transform;
            melee.Animation.executeState = "Slash 3";
            Keep(melee);

            // ---- a knight that never lowers its shield: wear its guard down, then execute it
            var knight = Foe(b, prefab, "Shield Knight", new Vector3(-4.5f, 0, 4.5f), 150, steel);
            var knightMelee = knight.GetComponent<StrandMelee>();
            knightMelee.Settings.Shields.Add(new MeleeShield { Name = "Kite Shield", Priority = 1, Guard = 60, BlockReduction = 100, BlockArc = 160, ParryWindow = 0, Cooldown = 2.6, Push = 3 });
            knightMelee.Settings.GuardBreakStagger = 2.4;
            knightMelee.Settings.GuardRecovery = 12;
            knightMelee.Settings.GuardDelay = 1.5;
            Shield(b, knight, knightMelee, b.Material("Melee Shield", new Color(0.3f, 0.45f, 0.75f)));
            Keep(knightMelee);
            Label(world, "Shield Knight Label", new Vector3(-4.5f, 2.6f, 4.5f), "Shield Knight: break its guard", new Color(0.2f, 0.3f, 0.5f));

            // ---- a brute in heavy armor: it shrugs hits off until its poise breaks, and swings back (parry it)
            var brute = Foe(b, prefab, "Armored Brute", new Vector3(4.5f, 0, 4.5f), 220, steel);
            var bruteMelee = brute.GetComponent<StrandMelee>();
            var bs = bruteMelee.Settings;
            bs.Poise = 60;
            bs.PoiseRecovery = 25;
            bs.PoiseDelay = 1.5;
            var bw = bruteMelee.Weapons.weapons[0];
            bw.attacks.Clear();
            bw.attacks.Add(new MeleeAttack { Name = "Smash", State = "Slash 3", Damage = 14, Windup = 0.65, Active = 0.15, Recovery = 0.7, Reach = 2.1, Arc = 120, Force = 6, Stagger = 0.6, HitPause = 0.08, Lunge = 0.6 });
            Keep(bruteMelee);
            Label(world, "Armored Brute Label", new Vector3(4.5f, 2.6f, 4.5f), "Armored Brute: poise 60, parry it", new Color(0.5f, 0.22f, 0.2f));

            // ---- training dummies: targets to cycle through, sweep and execute any time
            var wood = b.Material("Melee Dummy", new Color(0.62f, 0.45f, 0.28f));
            Dummy(b, world, "Dummy Left", new Vector3(-3.2f, 0, 9.5f), wood);
            Dummy(b, world, "Dummy Middle", new Vector3(0, 0, 10.5f), wood);
            Dummy(b, world, "Dummy Right", new Vector3(3.2f, 0, 9.5f), wood);

            Cameras(player);
            Hud(stats);

            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Melee",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(melee.AttackInput, "slash (again: combo)"),
                DemoCharacter.HelpRow.Of(melee.AttackInput, "hold: charged slash"),
                DemoCharacter.HelpRow.Of(Heavy, "thrust (stamina)"),
                DemoCharacter.HelpRow.Of(Heavy, "after 2 slashes: spin"),
                DemoCharacter.HelpRow.Of(melee.BlockInput, "block (in time: parry)"),
                DemoCharacter.HelpRow.Of(Target, "lock on / let go"),
                DemoCharacter.HelpRow.Of(NextTarget, "next target"),
                DemoCharacter.HelpRow.Of(Execute, "execute an open foe"),
                DemoCharacter.HelpRow.Words("Knight", "break its guard"),
                DemoCharacter.HelpRow.Words("Brute", "break its poise"),
                DemoCharacter.HelpRow.Of("<Keyboard>/escape", "free the cursor"));

            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Melee demo created at " + Scene + ". Press Play: break the knight's guard and the brute's poise, then execute them.");
        }

        static void Copy(MeleeAttack from, MeleeAttack to)
        {
            foreach (var f in typeof(MeleeAttack).GetFields()) f.SetValue(to, f.GetValue(from));
        }

        static StrandStats Stats(GameObject go, float health)
        {
            if (!go.TryGetComponent<StrandStats>(out var stats)) stats = go.AddComponent<StrandStats>();
            stats.Stats.Clear();
            stats.Stats.Add(new StrandStats.StatEntry("max-health", health));
            stats.Attributes.Clear();
            stats.Attributes.Add(new StrandStats.AttributeEntry("health", "max-health"));
            stats.Health = "health";
            return stats;
        }

        /// <summary>A foe: the demo character with a sword, health and a health bar, standing toward the player.</summary>
        static GameObject Foe(DemoBuilder b, GameObject? prefab, string name, Vector3 at, float health, Material steel)
        {
            var go = DemoCharacter.Character(b, name, at, new Color(0.8f, 0.4f, 0.35f), prefab);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, -4f) - at);
            var character = go.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            Stats(go, health);
            go.AddComponent<StrandHealthBar>();
            var melee = Sword(b, go, steel, false);
            melee.PlayerControlled = false;
            melee.Settings.FaceTarget = true;
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        /// <summary>
        /// A Strand Melee with one sword in the right hand (the borrowed Synty sword, else a box blade), out from the start
        /// and never put away by itself; the demo character's Animator plays its Slash, Slash 2 and Slash 3.
        /// </summary>
        static StrandMelee Sword(DemoBuilder b, GameObject owner, Material steel, bool player)
        {
            var animator = owner.GetComponentInChildren<Animator>();
            var melee = owner.AddComponent<StrandMelee>();
            var weapon = new StrandMeleeWeapon { name = "Sword", drawSeconds = 0.6f, sheatheSeconds = 0.6f, grabAt = 0.45f, releaseAt = 0.6f, hand = HumanBodyBones.RightHand };
            weapon.attacks.Add(new MeleeAttack { Name = "Slash", Damage = 10, Windup = 0.45, Active = 0.14, Recovery = 0.5, Reach = 1.9, Arc = 120, Force = 3, Stagger = 0.45 });
            var parent = animator != null ? animator.transform : owner.transform;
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
                // A box blade, its pivot at the guard (blade +Y).
                model = new GameObject();
                b.Primitive(PrimitiveType.Cube, "Blade", new Vector3(0, 0.38f, 0), new Vector3(0.03f, 0.9f, 0.09f), steel, model.transform, keepCollider: false);
            }
            foreach (var col in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            model.name = player ? "Sword" : owner.name + " Sword";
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
            return melee;
        }

        /// <summary>Where the sword sits in the right hand, from the model's bind pose (see the Destruction demo).</summary>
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

        /// <summary>A kite shield on the left forearm that rises while the guard is up.</summary>
        static void Shield(DemoBuilder b, GameObject owner, StrandMelee melee, Material paint)
        {
            var animator = owner.GetComponentInChildren<Animator>();
            var arm = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftLowerArm) : null;
            var holder = new GameObject("Kite Shield").transform;
            holder.SetParent(owner.transform, false);
            holder.localPosition = new Vector3(-0.32f, 1.15f, 0.38f);
            var board = b.Primitive(PrimitiveType.Cube, "Kite Shield Board", Vector3.zero, new Vector3(0.62f, 0.85f, 0.06f), paint, holder, keepCollider: false);
            board.transform.localRotation = Quaternion.Euler(0, -12, 0);
            if (arm != null)
            {
                // Follows the arm, but keeps the size it has here.
                holder.SetParent(arm, true);
            }
            melee.Shield = holder;
            var so = new SerializedObject(melee);
            so.FindProperty("shieldRaise").vector3Value = arm != null ? Vector3.zero : new Vector3(0.12f, 0.15f, 0.12f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A dummy with health that comes back, a health bar and a body to cut through.</summary>
        static void Dummy(DemoBuilder b, Transform parent, string name, Vector3 at, Material wood)
        {
            var dummy = new GameObject(name);
            dummy.transform.SetParent(parent, false);
            dummy.transform.localPosition = at;
            dummy.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, -4f) - at);
            var body = dummy.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0, 1, 0);
            body.height = 2;
            body.radius = 0.4f;
            b.Primitive(PrimitiveType.Cylinder, "Post", new Vector3(0, 0.55f, 0), new Vector3(0.18f, 0.55f, 0.18f), wood, dummy.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Capsule, "Body", new Vector3(0, 1.3f, 0), new Vector3(0.7f, 0.55f, 0.7f), wood, dummy.transform, keepCollider: false);
            b.Primitive(PrimitiveType.Sphere, "Head", new Vector3(0, 2.05f, 0), Vector3.one * 0.45f, wood, dummy.transform, keepCollider: false);
            var stats = Stats(dummy, 150);
            stats.Attributes[0] = new StrandStats.AttributeEntry("health", "max-health") { regen = 30, regenDelay = 2f };
            dummy.AddComponent<StrandHealthBar>();
        }

        static void Keep(Object o)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }

        static void Label(Transform parent, string name, Vector3 at, string text, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(20, 0, 0);
            var mesh = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            color.a = 1;
            mesh.color = color;
            mesh.fontSize = 48;
            mesh.characterSize = 0.045f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        /// <summary>A third-person camera the mouse turns, and a lock-on shot the Events switch to when a target is picked.</summary>
        static void Cameras(GameObject player)
        {
            var shots = new GameObject("Shots").transform;
            var third = Shot<ShotTypeThirdPerson>("Third Person Shot", shots, 40);
            third.Shot.IsMain = true;
            third.Type.thirdPerson.distance.Constant = 6.5f;
            third.Type.thirdPerson.pivotHeight = 1.2f;
            third.Type.thirdPerson.yaw = 0;
            third.Type.thirdPerson.pitch = 22;
            third.Type.thirdPerson.minPitch = -10;
            third.Type.thirdPerson.maxPitch = 60;
            var lockOn = Shot<ShotTypeLockOn>("Lock On Shot", shots, 42);
            lockOn.Type.lockOn.distance.Constant = 5.5f;
            lockOn.Type.lockOn.height = 1.6f;
            lockOn.Type.lockOn.side = 0.8f;
            lockOn.Type.lockOn.lookHeight = 0.9f;
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DemoCharacter.Background;
            camera.fieldOfView = 40;
            camera.nearClipPlane = 0.05f;
            var rotation = Quaternion.Euler(22, 0, 0);
            camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up * 1.2f + rotation * Vector3.back * 6.5f, rotation);
            var main = camera.gameObject.AddComponent<StrandMainCamera>();
            main.LockCursor = true;
        }

        static (StrandShotCamera Shot, T Type) Shot<T>(string name, Transform parent, float fov) where T : ShotType, new()
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var shot = go.AddComponent<StrandShotCamera>();
            shot.FieldOfView.Constant = fov;
            return (shot, shot.Use<T>());
        }

        /// <summary>Health and stamina at the top right, and the damage numbers.</summary>
        static void Hud(StrandStats player)
        {
            var canvas = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            Place(canvas.transform, "Health", 24, 20).gameObject.AddComponent<StrandAttributeBar>().Set(player, "health", new Color(0.95f, 0.32f, 0.36f), "Health {value}");
            Place(canvas.transform, "Stamina", 52, 16).gameObject.AddComponent<StrandAttributeBar>().Set(player, "stamina", new Color(0.35f, 0.8f, 1f), "Stamina {value}");
            new GameObject("Damage Numbers").AddComponent<StrandDamageNumbers>();
        }

        static RectTransform Place(Transform parent, string name, float top, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
            rect.sizeDelta = new Vector2(300, height);
            rect.anchoredPosition = new Vector2(-24, -top);
            return rect;
        }
    }
}
