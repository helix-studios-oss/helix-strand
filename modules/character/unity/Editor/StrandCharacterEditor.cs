#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>
    /// The Strand Character Inspector: five slots (Player, Motion, Driver, Rotation, Animation), each a type
    /// picked from a searchable list with its own settings, then IK, Footsteps and Ragdoll sections. While
    /// playing it shows what the character is doing.
    /// </summary>
    [CustomEditor(typeof(StrandCharacter))]
    [CanEditMultipleObjects]
    sealed class StrandCharacterEditor : UnityEditor.Editor
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly (string Field, string Title, Type Base, string Tip)[] Slots =
        {
            ("player", "Player", typeof(CharacterPlayer), "How the player's input moves it."),
            ("motion", "Motion", typeof(CharacterMotion), "Speeds, jumps, gravity and body size."),
            ("driver", "Driver", typeof(CharacterDriver), "What moves it and collides."),
            ("rotation", "Rotation", typeof(CharacterRotation), "Where it faces."),
            ("animationType", "Animation", typeof(CharacterAnimation), "How its movement drives its model."),
        };

        readonly Dictionary<string, AdvancedDropdownState> pickers = new Dictionary<string, AdvancedDropdownState>();

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        IEnumerable<StrandCharacter> Characters => targets.OfType<StrandCharacter>();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var isPlayer = serializedObject.FindProperty("isPlayer");
            EditorGUILayout.PropertyField(isPlayer, new GUIContent("Is Player", "The player controls it with the Player slot. Off: only Instructions move it."));

            foreach (var slot in Slots) Slot(slot.Field, slot.Title, slot.Base, slot.Tip, slot.Field == "player" && !isPlayer.boolValue && !isPlayer.hasMultipleDifferentValues);

            EditorGUILayout.Space(4);
            StrandInspector.Section(serializedObject.FindProperty("lookAt"));
            StrandInspector.Section(serializedObject.FindProperty("aim"));
            StrandInspector.Section(serializedObject.FindProperty("feetIK"));
            StrandInspector.Section(serializedObject.FindProperty("lean"));
            StrandInspector.Section(serializedObject.FindProperty("footsteps"));
            Ragdoll();
            Actions();
            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed && Application.isPlaying) foreach (var c in Characters) c.RefreshActions();

            Hints();
            Status();
        }

        void Slot(string field, string title, Type baseType, string tip, bool dimmed)
        {
            var prop = serializedObject.FindProperty(field);
            var type = StrandInspector.ManagedType(prop);
            var info = type != null ? StrandTypeAttribute.Of(type) : null;
            string header = title + (info != null ? "  ·  " + info.Title : prop.hasMultipleDifferentValues ? "  ·  —" : "");
            if (!StrandInspector.SectionHeader(header, StrandIcons.Get(info?.Icon ?? "circle-dot"), prop)) return;
            if (!pickers.TryGetValue(field, out var state)) pickers[field] = state = new AdvancedDropdownState();
            EditorGUI.indentLevel++;
            if (dimmed) EditorGUILayout.LabelField("Is Player is off: only Instructions move it.", StrandInspector.Muted);
            StrandInspector.TypePicker(new GUIContent("Type", tip), prop, baseType, state, t => Picked(field, t));
            StrandInspector.Description(prop);
            if (type != null) StrandInspector.Fields(prop);
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        /// <summary>Follow-ups of a pick: a driver adds its components; Tank player and Tank rotation go together.</summary>
        void Picked(string field, Type type)
        {
            foreach (var c in Characters)
            {
                if (field == "driver")
                {
                    Undo.RegisterFullObjectHierarchyUndo(c.gameObject, "Change Driver");
                    c.Driver.Setup(c, c.Movement);
                }
                else if (field == "player")
                {
                    if (type == typeof(PlayerTank) && c.Rotation is RotationMovement) Swap(c, "rotation", typeof(RotationTank));
                    else if (type != typeof(PlayerTank) && c.Rotation is RotationTank) Swap(c, "rotation", typeof(RotationMovement));
                }
            }
            serializedObject.Update();
        }

        static void Swap(StrandCharacter c, string field, Type type) => StrandInspector.SetType(new SerializedObject(c), field, type);

        void Ragdoll()
        {
            var prop = serializedObject.FindProperty("ragdoll");
            var enabled = prop.FindPropertyRelative("enabled");
            if (!StrandInspector.SectionHeader("Ragdoll", StrandIcons.Get("bone"), prop, enabled)) return;
            StrandInspector.SectionBody(prop, enabled);
            if (targets.Length != 1) return;
            var c = (StrandCharacter)target;
            int parts = c.GetComponentsInChildren<Rigidbody>(true).Count(rb => rb.gameObject != c.gameObject);
            var animator = c.Animation.FindAnimator(c) ?? c.GetComponentInChildren<Animator>();
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField(parts > 0
                ? $"{parts} body parts. Start ragdoll makes them fall limp; Recover from ragdoll stands it up."
                : "No ragdoll yet: build one from a humanoid model, or use Unity's Ragdoll Wizard.", StrandInspector.Muted);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(EditorGUI.indentLevel * 15f);
                using (new EditorGUI.DisabledScope(Application.isPlaying || animator == null || !animator.isHuman))
                    if (GUILayout.Button(new GUIContent(parts > 0 ? "Rebuild From Humanoid" : "Build From Humanoid", "Adds colliders, rigidbodies and joints to the model's humanoid bones.")))
                        RagdollBuilder.Build(c, animator!);
                using (new EditorGUI.DisabledScope(Application.isPlaying || parts == 0))
                    if (GUILayout.Button("Remove")) RagdollBuilder.Remove(c);
            }
            if (animator == null || !animator.isHuman)
                EditorGUILayout.LabelField("Building needs a humanoid model (an Animator with a Humanoid avatar) under the character.", StrandInspector.Muted);
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        readonly AdvancedDropdownState actionPicker = new AdvancedDropdownState();

        void Actions()
        {
            var prop = serializedObject.FindProperty("actions");
            if (!StrandInspector.SectionHeader("Actions", StrandIcons.Get("zap"), prop)) return;
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField("Dodge, roll, slide, gestures, stances: the player does them with their buttons, Instructions with Do action.", StrandInspector.Muted);
            EditorGUILayout.PropertyField(prop.FindPropertyRelative("sets"), new GUIContent("Action Sets", "Reusable sets (Assets > Create > Strand > Character Action Set)."), true);
            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Own Actions", EditorStyles.boldLabel);
            ActionListGUI.Draw(prop.FindPropertyRelative("own"), actionPicker);
            StrandInspector.Section(prop.FindPropertyRelative("idle"));
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        void Hints()
        {
            if (targets.Length != 1) return;
            var c = (StrandCharacter)target;
            if (c.Driver is DriverCharacterController && c.TryGetComponent<CharacterController>(out var controller) &&
                Mathf.Abs(controller.center.y - controller.height / 2f) > 0.05f)
            {
                EditorGUILayout.HelpBox("The Character Controller's center should be half its height above the feet, so the object's position is at its feet.", MessageType.Warning);
                if (GUILayout.Button("Fix the Character Controller"))
                {
                    Undo.RecordObject(controller, "Fix Character Controller");
                    controller.height = (float)c.Movement.Height;
                    controller.center = new Vector3(0, controller.height / 2f, 0);
                }
            }
            var animator = c.Animation.FindAnimator(c);
            if (c.Animation is AnimationAnimator && animator == null)
                EditorGUILayout.HelpBox("No Animator on the character or its children: the Animation slot has nothing to drive.", MessageType.Info);
            if (c.LookAt.enabled || c.FeetIK.enabled || c.Aim.enabled)
            {
                if (animator == null || !animator.isHuman)
                    EditorGUILayout.HelpBox("IK needs a humanoid model: an Animator with a Humanoid avatar under the character.", MessageType.Warning);
                else if (animator.runtimeAnimatorController is UnityEditor.Animations.AnimatorController ac && ac.layers.Length > 0 && !ac.layers.Any(l => l.iKPass))
                {
                    EditorGUILayout.HelpBox("IK only runs on Animator layers with IK Pass on.", MessageType.Warning);
                    if (GUILayout.Button("Turn On IK Pass On The Base Layer"))
                    {
                        Undo.RecordObject(ac, "Turn On IK Pass");
                        var layers = ac.layers;
                        layers[0].iKPass = true;
                        ac.layers = layers;
                        EditorUtility.SetDirty(ac);
                    }
                }
            }
            if (Application.isPlaying)
            {
#if STRAND_AI
                if (c.Driver is DriverNavMeshAgent && c.TryGetComponent<UnityEngine.AI.NavMeshAgent>(out var agent) && agent.enabled && !agent.isOnNavMesh)
                    EditorGUILayout.HelpBox("The NavMesh Agent is not on a NavMesh: bake one (AI Navigation package, NavMesh Surface) under the character.", MessageType.Warning);
#endif
            }
        }

        void Status()
        {
            if (!Application.isPlaying || targets.Length != 1) return;
            var state = ((StrandCharacter)target).State;
            if (state == null)
            {
                EditorGUILayout.HelpBox("Not moving yet.", MessageType.None);
                return;
            }
            string text = (state.Ragdoll ? "Limp (ragdoll)" : state.Grounded ? "On the ground" : state.IsFalling ? "Falling" : "In the air") +
                          $"   speed {state.HorizontalSpeed:0.0} m/s" +
                          (state.Prone ? ", prone" : state.Crouching ? ", crouching" : state.Sprinting ? ", running" : state.Strolling ? ", strolling" : "") +
                          (state.Action != null ? $"\nDoing {state.Action.Id} ({state.Action.Time:0.00} / {state.Action.Spec.Duration:0.00} s){(state.Invulnerable ? ", invulnerable" : "")}" : "") +
                          (state.Player ? "\nThe player controls it" : "\nInstructions control it") +
                          (state.Walk != null ? ", walking somewhere" : "") +
                          (state.Controller != null && !state.Ragdoll ? $"\nMoved by {state.Controller.GetType().Name}" : "");
            EditorGUILayout.HelpBox(text, MessageType.Info);
        }
    }
}
