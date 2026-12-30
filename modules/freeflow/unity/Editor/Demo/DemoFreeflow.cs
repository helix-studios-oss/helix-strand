#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Strand.Modules.Freeflow.Demo
{
    /// <summary>
    /// The Freeflow module: one fighter against four, with two punches. It glides to the enemy you point at, counters the one
    /// that attacks, dodges and builds a combo.
    /// </summary>
    [InitializeOnLoad]
    static class DemoFreeflow
    {
        const string Id = "freeflow", Folder = DemoLayout.Root + "/Freeflow", Scene = Folder + "/Freeflow.unity";
        const string Data = "Packages/com.helixstudios.strand.freeflow/Editor/Demo/Data/freeflow.json";

        static DemoFreeflow() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Freeflow", false, 40)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "swords",
                TitleEn = "Module: Freeflow",
                TitleEs = "Módulo: Freeflow",
                SummaryEn = "A fight against four with two punches: point at an enemy and strike, and the fighter glides to it. A mark over a head warns of an attack: counter it or dodge. When they are all down, the fight starts again.",
                SummaryEs = "Una pelea contra cuatro con dos golpes: apuntá a un enemigo y golpeá, y el personaje se desliza hasta él. Una marca sobre la cabeza avisa un ataque: contraatacá o esquivá. Cuando caen todos, la pelea empieza de nuevo.",
                ControlsEn = "**WASD** moves and aims · **left mouse** strikes · **right mouse** counters · **Alt** dodges · **middle mouse** stuns · **E** takes down (when the combo is ready)",
                ControlsEs = "**WASD** mueve y apunta · **botón izquierdo** golpea · **botón derecho** contraataca · **Alt** esquiva · **botón del medio** aturde · **E** remata (cuando el combo está listo)",
                ScenePath = Scene,
                Select = "Fight",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                "freeflow.event.on-combo@1", "freeflow.fighter.combo@1", "freeflow.event.on-fight-end@1", "freeflow.fight.is@1", "freeflow.event.on-telegraph@1",
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static StrandFreeflowMove Jab => new StrandFreeflowMove("Jab", 0, 0.2f, 0.5f, 1.2f);
        static StrandFreeflowMove Cross => new StrandFreeflowMove("Cross", 0, 0.25f, 0.6f, 1.2f);

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, 14f);
            DemoCharacter.FallZone();

            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -4), new Color(0.655f, 0.545f, 0.98f), DemoCast.Prefab());
            player.tag = "Player";
            var fighter = player.AddComponent<StrandFreeflowFighter>();
            var moves = fighter.Moves;
            // Two punches do every move; a bigger set of clips would give each one its own.
            (moves.close, moves.far, moves.finishers) = (new List<StrandFreeflowMove> { Jab, Cross }, new List<StrandFreeflowMove> { Cross }, new List<StrandFreeflowMove> { Cross });
            moves.groundHits = new List<StrandFreeflowMove> { new StrandFreeflowMove("Slash 2", 0, 0.25f, 0.6f, 1.2f) };
            (moves.counter, moves.dodgeCounter, moves.stun, moves.takedown) = (Cross, Cross, Jab, Cross);
            moves.groundTakedown = moves.groundHits[0];
            moves.duck = new StrandFreeflowMove("Stun Loop", 0, 0.25f, 0.4f, 1.8f);
            var poses = fighter.Animation;
            (poses.evadeForward, poses.evadeBack, poses.evadeLeft, poses.evadeRight, poses.hitState) = ("Roll", "Roll", "Roll", "Roll", "Hit");

            var fight = new GameObject("Fight").AddComponent<StrandFreeflowDirector>();
            fight.Fight.fighter = fighter;
            fight.Turns.minDelay = 1f;
            fight.Turns.maxDelay = 2.2f;
            fight.Turns.maxAttackers = 1;
            var walks = Walks(player);
            for (int i = 0; i < 4; i++)
            {
                float a = (i - 1.5f) * 40 * Mathf.Deg2Rad;
                Enemy(b, "Enemy " + (i + 1), new Vector3(Mathf.Sin(a) * 4.5f, 0, Mathf.Cos(a) * 4.5f - 1), fight.transform, walks);
            }

            DemoCharacter.Follow(player, 6.5f, 20, 0);
            var walking = player.GetComponent<StrandCharacter>().Player as PlayerDirectional;
            var buttons = fighter.Player;
            DemoHelp.Show("Freeflow",
                HelpRow.Of(walking?.move ?? "wasd", "move, aim a strike"),
                HelpRow.Of(buttons.strike, "strike"),
                HelpRow.Of(buttons.counter, "counter (blue mark)"),
                HelpRow.Of(buttons.evade, "dodge"),
                HelpRow.Of(buttons.stun, "stun"),
                HelpRow.Of(buttons.takedown, "take down (combo of 6)"));

            DemoData.Attach(DemoData.LoadAt(Data), GameObject.Find, Folder);
            b.SaveScene(scene, Scene);
        }

        /// <summary>
        /// The character's Animator Controller for an enemy: the same states, starting in Locomotion, a walk measured as the
        /// module does (MoveX and MoveY: 1 is walking, 2.5 running).
        /// </summary>
        static RuntimeAnimatorController? Walks(GameObject character)
        {
            var animator = character.GetComponentInChildren<Animator>();
            string from = animator != null ? AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) : "", to = Folder + "/Enemy.controller";
            if (from == "" || !AssetDatabase.CopyAsset(from, to)) return null;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(to);
            var machine = controller.layers[0].stateMachine;
            foreach (var s in machine.states)
                if (s.state.name == "Locomotion") machine.defaultState = s.state;
            return controller;
        }

        /// <summary>An enemy with the body of the project's dummies, or a capsule.</summary>
        static void Enemy(DemoBuilder b, string name, Vector3 at, Transform fight, RuntimeAnimatorController? walks)
        {
            // On this layer the camera does not take it for a wall.
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(fight, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 180, 0));
            var body = go.AddComponent<CharacterController>();
            (body.height, body.radius, body.center, body.skinWidth) = (1.8f, 0.3f, new Vector3(0, 0.9f, 0), 0.02f);
            if (!DemoCast.Stand(go.transform, "Enemy", collider: false))
                b.Primitive(PrimitiveType.Capsule, "Body", new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), b.Material("Enemy", new Color(0.85f, 0.3f, 0.25f)), go.transform, keepCollider: false);
            if (go.GetComponentInChildren<Animator>() is { } animator) animator.runtimeAnimatorController = walks;
            var enemy = go.AddComponent<StrandFreeflowEnemy>();
            enemy.Movement.walkSpeed = 1.3f;
            enemy.Movement.runSpeed = 5.4f;
            enemy.Attacks.attacks = new List<StrandFreeflowMove> { new StrandFreeflowMove("Cross", 0, 0.25f, 0.6f, 0.7f) };
            enemy.Attacks.getUpSeconds = 1.6f;
            var poses = enemy.Animation;
            (poses.hitForward, poses.hitLeft, poses.hitRight, poses.headHit, poses.stunBegin) = ("Hit", "Hit", "Hit", "Hit", "Hit");
            poses.stunEnd = "Empty";
            (poses.knockDown, poses.getUp) = ("Lying", "Get Up Back");
            (poses.deathForward, poses.deathBack, poses.flyBack) = ("Lying", "Lying", "Lying");
        }
    }
}
