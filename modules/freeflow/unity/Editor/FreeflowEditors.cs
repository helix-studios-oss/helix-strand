#nullable enable
using Strand.Modules.Character;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Freeflow.Editing
{
    /// <summary>The Strand Freeflow Fighter Inspector: its sections and, while playing, what it is doing and buttons to try each move.</summary>
    [CustomEditor(typeof(StrandFreeflowFighter))]
    [CanEditMultipleObjects]
    sealed class StrandFreeflowFighterEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Glides to the enemy pointed at and strikes on the clip's impact frame; counters, evades, stuns and takedowns. A Strand Freeflow Director holds the fight.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("reach"));
            StrandInspector.Section(serializedObject.FindProperty("combo"));
            StrandInspector.Section(serializedObject.FindProperty("counter"));
            StrandInspector.Section(serializedObject.FindProperty("evade"));
            StrandInspector.Section(serializedObject.FindProperty("perfectDodge"));
            StrandInspector.Section(serializedObject.FindProperty("damage"));
            StrandInspector.Section(serializedObject.FindProperty("moves"));
            StrandInspector.Section(serializedObject.FindProperty("animations"));
            StrandInspector.Section(serializedObject.FindProperty("player"));
            StrandInspector.Section(serializedObject.FindProperty("effects"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("glideBlockers"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var f = (StrandFreeflowFighter)target;
            if (f.FindAnimator() == null)
                EditorGUILayout.HelpBox("No Animator found: the fighter glides and strikes, but no move animates.", MessageType.Info);
            if (StrandFreeflowDirector.Active.Count == 0 && !Application.isPlaying)
                EditorGUILayout.HelpBox("Fights need a Strand Freeflow Director with enemies (GameObject > Strand > Freeflow > Fight).", MessageType.Info);
            if (Application.isPlaying) Try(f);
        }

        static void Try(StrandFreeflowFighter f)
        {
            var host = StrandRunner.Host;
            var state = f.State;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (host == null || state == null)
            {
                EditorGUILayout.LabelField("Not in a fight yet.", StrandInspector.Muted);
                return;
            }
            string target = state.Target != null && state.Target.Object is Object o && o != null ? o.name : "nobody";
            string fight = state.Fight != null ? FreeflowService.PhaseName(state.Fight.Phase) : "no fight";
            EditorGUILayout.LabelField($"{FreeflowService.PhaseName(state.Phase)}  ·  combo {state.Combo} (best {state.BestCombo})  ·  {target}  ·  fight {fight}");
            if (state.TakedownReady || state.InFreeflow)
                EditorGUILayout.LabelField((state.TakedownReady ? "Takedown ready  " : "") + (state.InFreeflow ? "Freeflow" : ""), EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField($"strikes {state.Strikes}  ·  counters {state.Counters}  ·  evades {state.Evades} ({state.PerfectDodges} perfect)  ·  stuns {state.Stuns}  ·  takedowns {state.Takedowns}  ·  hits taken {state.HitsTaken}", StrandInspector.Muted);
            var service = FreeflowService.Of(host);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Strike")) service.Press(f.gameObject, FreeflowAction.Strike);
                if (GUILayout.Button("Counter")) service.Press(f.gameObject, FreeflowAction.Counter);
                if (GUILayout.Button("Evade")) service.Press(f.gameObject, FreeflowAction.Evade);
                if (GUILayout.Button("Stun")) service.Press(f.gameObject, FreeflowAction.Stun);
                if (GUILayout.Button("Takedown")) service.Press(f.gameObject, FreeflowAction.Takedown);
            }
        }
    }

    /// <summary>The Strand Freeflow Enemy Inspector: its sections and, while playing, its state and a button to make it attack.</summary>
    [CustomEditor(typeof(StrandFreeflowEnemy))]
    [CanEditMultipleObjects]
    sealed class StrandFreeflowEnemyEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Circles the fighter, attacks on its turn with a warning over its head, staggers, gets stunned, dazed and knocked down.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("health"));
            StrandInspector.Section(serializedObject.FindProperty("movement"));
            StrandInspector.Section(serializedObject.FindProperty("attacks"));
            StrandInspector.Section(serializedObject.FindProperty("daze"));
            StrandInspector.Section(serializedObject.FindProperty("animations"));
            StrandInspector.Section(serializedObject.FindProperty("warning"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var e = (StrandFreeflowEnemy)target;
            if (e.GetComponent<CharacterController>() == null)
                EditorGUILayout.HelpBox("Without a Character Controller the enemy moves through walls and does not fall.", MessageType.Info);
            if (e.GetComponentInParent<StrandFreeflowDirector>() == null && !InSomeFight(e))
                EditorGUILayout.HelpBox("It fights once it is under a Strand Freeflow Director (or in a Director's Enemies list).", MessageType.Info);
            if (!Application.isPlaying) return;
            var host = StrandRunner.Host;
            var state = e.State;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (host == null || state == null)
            {
                EditorGUILayout.LabelField("In no fight.", StrandInspector.Muted);
                return;
            }
            string attack = state.Attack != null ? $"  ·  {state.Attack.State}" : "";
            string dazed = state.Daze.IsDazed ? "  ·  dazed" : "";
            EditorGUILayout.LabelField($"{FreeflowService.PhaseName(state.Phase)}{attack}  ·  daze {state.Daze.Value:0}/{state.Settings.DazeThreshold:0}{dazed}  ·  own health {state.OwnHealth:0}");
            if (GUILayout.Button("Attack Now")) FreeflowService.Of(host).ForceAttack(e.gameObject);
        }

        static bool InSomeFight(StrandFreeflowEnemy e)
        {
            foreach (var d in StrandFreeflowDirector.Active)
                if (d != null && d.Fight.enemies.Contains(e)) return true;
            return false;
        }
    }

    /// <summary>The Strand Freeflow Director Inspector: Fight, Turns and Camera; while playing, the fight's state.</summary>
    [CustomEditor(typeof(StrandFreeflowDirector))]
    [CanEditMultipleObjects]
    sealed class StrandFreeflowDirectorEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Holds a freeflow fight: the fighter, the enemies (its children or a list), when it starts and how the enemies take turns.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("fight"));
            StrandInspector.Section(serializedObject.FindProperty("turns"));
            StrandInspector.Section(serializedObject.FindProperty("cameraShot"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var d = (StrandFreeflowDirector)target;
            int count = d.Enemies.Count;
            var fighter = d.Fighter;
            EditorGUILayout.LabelField($"{count} {(count == 1 ? "enemy" : "enemies")}  ·  fighter: {(fighter != null ? fighter.name : "the player's (none yet)")}", StrandInspector.Muted);
            if (count == 0)
                EditorGUILayout.HelpBox("No enemies: put Strand Freeflow Enemies under this object or in the Enemies list.", MessageType.Warning);
            if (!Application.isPlaying) return;
            var host = StrandRunner.Host;
            var state = d.State;
            if (host == null || state == null) return;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"{FreeflowService.PhaseName(state.Phase)}  ·  {state.AliveCount} left  ·  enemy time ×{state.EnemyScale:0.00}");
            var service = FreeflowService.Of(host);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(state.Phase != FightPhase.Waiting))
                    if (GUILayout.Button("Begin")) service.Begin(d.gameObject);
                if (GUILayout.Button("Slow Enemies")) service.SlowEnemies(d.gameObject, 0.2, 2);
            }
        }
    }
}
