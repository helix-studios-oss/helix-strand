#nullable enable
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Melee.Editing
{
    /// <summary>
    /// The Strand Melee Inspector, in sections: Attacks, Defense, Weapons, Player, Hits, Animation and Simple Visuals;
    /// while playing, what the fighter is doing and buttons to try it.
    /// </summary>
    [CustomEditor(typeof(StrandMelee))]
    [CanEditMultipleObjects]
    sealed class StrandMeleeEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly (string Field, string Label, string Tip)[] AttackFields =
        {
            ("Attacks", "Attacks", "The combo: pressing attack again during an attack goes on to the next one, and after the last back to the first. Weapons with their own combo replace it."),
            ("ComboWindow", "Combo Window", "Seconds after an attack ends in which the next press still continues the combo."),
            ("DamageMultiplier", "Damage Multiplier", "Multiplies the damage of every attack (upgrades, power-ups)."),
            ("Kind", "Damage Kind", "The kind of damage it deals (When it is damaged can filter by it)."),
            ("InputBuffer", "Input Buffer", "Seconds before the current attack can go on in which a press queues the next. 0: any press during an attack."),
            ("TargetRadius", "Target Radius", "Meters within which it picks targets (Select target, the target button)."),
            ("FaceTarget", "Face Target", "It turns toward its target (or the nearest foe in reach) when an attack starts."),
        };

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly (string Field, string Label, string Tip)[] DefenseFields =
        {
            ("BlockReduction", "Block Reduction %", "Percent of a blocked hit's damage the guard stops (100: all)."),
            ("BlockArc", "Block Arc", "The angle in front of the fighter its guard covers, in degrees."),
            ("ParryWindow", "Parry Window", "Seconds after raising the guard in which a hit is parried: no damage, the attacker is staggered and a counter is ready."),
            ("ParryStagger", "Parry Stagger", "Seconds an attacker that gets parried is staggered."),
            ("ParryRecovery", "Parry Recovery", "Seconds a Parry press that catches nothing leaves the fighter unable to attack or block."),
            ("PerfectDodgeBefore", "Perfect Dodge Before", "A dodge or roll (a Character action with an invulnerable window) that starts this many seconds before an attack aimed at it strikes is perfect."),
            ("PerfectDodgeAfter", "Perfect Dodge After", "…or this many seconds after the strike began."),
            ("PerfectDodgeCooldown", "Perfect Dodge Cooldown", "Seconds after a perfect dodge before another can be perfect."),
            ("SlowScale", "Slow Scale", "How fast the attacker's time runs after a perfect dodge (0.15: about a seventh)."),
            ("SlowSeconds", "Slow Seconds", "How long the attacker stays slowed, in game time."),
            ("CounterWindow", "Counter Window", "Seconds after a parry or a perfect dodge in which the next attack is a counter."),
            ("CounterMultiplier", "Counter Multiplier", "A counter's damage is multiplied by this; it cannot be blocked."),
            ("CounterStagger", "Counter Stagger", "A counter staggers at least this many seconds."),
            ("Poise", "Poise", "Hits wear it down (each attack's Poise Damage) and it is staggered only when it breaks: heavy armor. 0: every hit staggers."),
            ("PoiseRecovery", "Poise Recovery", "Poise it gets back each second, after Poise Delay seconds without being hit."),
            ("PoiseDelay", "Poise Delay", "Seconds without being hit before its poise comes back."),
            ("Guard", "Guard", "Blocked hits wear it down (each attack's Guard Damage) and at 0 it breaks: the fighter is staggered. 0: it never breaks (a shield's own Guard wins)."),
            ("GuardRecovery", "Guard Recovery", "Guard it gets back each second, after Guard Delay seconds without blocking a hit."),
            ("GuardDelay", "Guard Delay", "Seconds without blocking a hit before its guard comes back."),
            ("GuardBreakStagger", "Guard Break Stagger", "Seconds a fighter whose guard breaks is staggered."),
            ("HeavyForce", "Heavy Force", "A hit pushing at least this hard is heavy: it plays the Hit Heavy reaction."),
            ("Shields", "Shields", "Shields (or a weapon's guard) it blocks with: the highest Priority one that fits the weapon in hand replaces the numbers above."),
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Swords and fists: combos, guards, parries, perfect dodges, counters and weapons. Damage goes through Strand Stats.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            var settings = serializedObject.FindProperty("settings");
            CoreSection("Attacks", "swords", settings, AttackFields);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("skills"), new GUIContent("Skills", "Skill assets (Create > Strand > Melee > Skill) added after the Attacks."), true);
            EditorGUI.indentLevel--;
            CoreSection("Defense", "shield", settings, DefenseFields);
            StrandInspector.Section(serializedObject.FindProperty("weapons"));
            if (StrandInspector.SectionHeader("Player", StrandIcons.Get("gamepad-2"), serializedObject.FindProperty("playerControlled")))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("playerControlled"));
                using (new EditorGUI.DisabledScope(!serializedObject.FindProperty("playerControlled").boolValue))
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("attackInput"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("blockInput"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("drawInput"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("switchInput"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("heavyInput"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("targetInput"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("nextTargetInput"));
                }
                EditorGUILayout.LabelField("Parry, Counter, Draw and Switch Weapon also come as actions for Character Action Sets (Defense and Weapon sets).", StrandInspector.Muted);
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }
            if (StrandInspector.SectionHeader("Hits", StrandIcons.Get("target"), serializedObject.FindProperty("hitLayers")))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("hitLayers"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("hitTag"));
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }
            StrandInspector.Section(serializedObject.FindProperty("feedback"));
            StrandInspector.Section(serializedObject.FindProperty("animations"));
            if (StrandInspector.SectionHeader("Simple Visuals", StrandIcons.Get("wand"), serializedObject.FindProperty("weapon")))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField("For prototypes without animations: a pivot that swings and a shield that rises.", StrandInspector.Muted);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("weapon"), new GUIContent("Swing Pivot"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("swingAngle"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("shield"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("shieldRaise"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("targetMarker"));
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var melee = (StrandMelee)target;
            Hints(melee);
            if (Application.isPlaying) Playing(melee);
        }

        /// <summary>A section over fields of the Melee module's own settings (which carry no attributes of their own).</summary>
        static void CoreSection(string title, string icon, SerializedProperty settings, (string Field, string Label, string Tip)[] fields)
        {
            var first = settings.FindPropertyRelative(fields[0].Field == "Attacks" ? "ComboWindow" : fields[0].Field);
            if (!StrandInspector.SectionHeader(title, StrandIcons.Get(icon), first)) return;
            EditorGUI.indentLevel++;
            foreach (var (field, label, tip) in fields)
            {
                var p = settings.FindPropertyRelative(field);
                if (p != null) EditorGUILayout.PropertyField(p, new GUIContent(label, tip), true);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        static void Hints(StrandMelee melee)
        {
            if (melee.Settings.Attacks.Count == 0)
                EditorGUILayout.HelpBox("Add at least one attack.", MessageType.Warning);
            if (melee.GetComponentInParent<Strand.Modules.Stats.StrandStats>() == null)
                EditorGUILayout.HelpBox("No Strand Stats here: this fighter has no health, so hits do not hurt it.", MessageType.None);
            if (melee.Weapons.weapons.Count > 0)
            {
                var animator = melee.FindAnimator();
                foreach (var w in melee.Weapons.weapons)
                    if (w.model != null && w.handSocket == null && (animator == null || !animator.isHuman))
                    {
                        EditorGUILayout.HelpBox($"{w.name}: without a humanoid Animator, set its Hand Socket.", MessageType.Warning);
                        break;
                    }
            }
        }

        static void Playing(StrandMelee melee)
        {
            var host = StrandRunner.Host;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (host == null || !MeleeService.Of(host).TryGetFighter(melee.gameObject, out var state))
            {
                EditorGUILayout.LabelField("Has not fought yet.", StrandInspector.Muted);
                return;
            }
            string what = state.Phase switch
            {
                MeleePhase.Windup => $"Winding up {state.Current?.Name}",
                MeleePhase.Active => $"Striking with {state.Current?.Name}",
                MeleePhase.Recovery => $"Recovering from {state.Current?.Name}",
                MeleePhase.Stagger => "Staggered",
                MeleePhase.Draw => $"Drawing the {state.WeaponName}",
                MeleePhase.Sheathe => $"Putting the {state.WeaponName} away",
                MeleePhase.Charge => $"Charging {state.ChargingAttack?.Name} ({state.ChargeProgress:P0})",
                MeleePhase.Execute => $"Executing {(state.Executing is Object o ? o.name : "")}",
                _ => "Ready",
            };
            string text = what + (state.Attacking ? $" (combo {state.Combo}{(state.Counter ? ", counter" : "")})" : "") +
                          (state.Blocking ? state.Parrying ? ", parrying" : ", blocking" : "") +
                          (state.Queued ? ", next attack queued" : "") +
                          (state.CurrentWeapon != null ? $"\n{state.WeaponName} {(state.Drawn ? "out" : "away")}" : "") +
                          (state.CounterReady ? ", counter ready" : "") +
                          (state.Slowed ? $", slowed ×{state.TimeScale:0.##}" : "") +
                          (state.Target is Object t ? $"\nTarget: {t.name}" : "") +
                          (state.Settings.Poise > 0 ? $"\nPoise {state.Poise:0}/{state.Settings.Poise:0}" : "") +
                          (state.MaxGuard > 0 ? $"\nGuard {state.Guard:0}/{state.MaxGuard:0}{(state.Shield != null ? $" ({state.Shield.Name})" : "")}" : "") +
                          $"\n{state.Swings} attacks";
            EditorGUILayout.HelpBox(text, MessageType.Info);
            var service = MeleeService.Of(host);
            var go = melee.gameObject;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Attack")) service.Attack(go);
                if (GUILayout.Button("Parry")) service.Parry(go);
                if (GUILayout.Button(state.Blocking ? "Lower Guard" : "Block")) { if (state.Blocking) service.StopBlocking(go); else service.Block(go); }
                if (GUILayout.Button(state.Target == null ? "Target" : "Next Target")) service.SelectTarget(go, state.Target == null ? "nearest" : "next");
            }
            if (state.Settings.Weapons.Count > 0)
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(state.Drawn ? "Put Away" : "Draw")) { if (state.Drawn) service.Sheathe(go); else service.Draw(go); }
                    if (GUILayout.Button("Switch Weapon")) service.SwitchWeapon(go);
                    if (GUILayout.Button("Slow 1 s")) service.Slow(go, 0.2, 1);
                }
        }
    }
}
