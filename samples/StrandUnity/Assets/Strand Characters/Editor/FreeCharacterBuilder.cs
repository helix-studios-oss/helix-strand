using System.IO;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Character.Editing;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Makes the character of the demos from the wooden mannequin and the free clips: its Animator Controller, with one state
/// per clip, and its prefab, which the demo builders find by its label (see DemoCast).
/// </summary>
public static class FreeCharacterBuilder
{
    const string Root = "Assets/Strand Characters/", Controller = Root + "Free Character.controller", Prefab = Root + "Strand Character.prefab";
    const float Walk = 0.98f, Run = 5.4f, Side = 1.31f, Back = 1.46f, CrouchWalk = 0.76f;   // how fast each clip moves its feet, in m/s
    const float Skin = 0.02f;   // a Character Controller stands this far over the floor, so its model goes this far down
    const float Ankle = 0.147f;   // the height of the mannequin's Foot bone

    [MenuItem("Tools/Strand/Samples/Build the Free Character")]
    public static void Build()
    {
        var controller = BuildController();
        var mannequin = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Wooden Mannequin/Wooden Mannequin.prefab");
        mannequin.GetComponent<Animator>().runtimeAnimatorController = controller;
        PrefabUtility.SavePrefabAsset(mannequin);
        var root = new GameObject("Strand Character") { tag = "Player" };
        try
        {
            var capsule = root.AddComponent<CharacterController>();
            (capsule.height, capsule.radius, capsule.center, capsule.stepOffset, capsule.skinWidth) = (1.8f, 0.3f, new Vector3(0, 0.9f, 0), 0.3f, Skin);
            var character = root.AddComponent<StrandCharacter>();
            var motion = character.Use<MotionController>();
            (motion.speeds.walk, motion.speeds.run, motion.speeds.crouch) = (new(2.2f), new(Run), new(1.2f));
            (motion.speeds.acceleration, motion.speeds.deceleration) = (new(18f), new(24f));
            motion.body.radius = new(0.3f);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(mannequin, root.transform);
            model.transform.localPosition = Vector3.down * Skin;
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            character.Use<AnimationAnimator>().animator = animator;
            character.FeetIK.footOffset = Ankle;
            RagdollBuilder.Build(character, animator);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            AssetDatabase.SetLabels(prefab, new[] { "StrandDemoCharacter" });
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
    }

    static AnimationClip Clip(string name) =>
        AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Root}Animations/Free/STR_Free_{name}.anim") ?? throw new FileNotFoundException(name);

    static AnimatorController BuildController()
    {
        // Emptied and filled again, so that whoever uses it keeps its reference.
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller) ?? AnimatorController.CreateAnimatorControllerAtPath(Controller);
        while (c.layers.Length > 0) c.RemoveLayer(0);
        while (c.parameters.Length > 0) c.RemoveParameter(0);
        foreach (var old in AssetDatabase.LoadAllAssetsAtPath(Controller).Where(o => o != c && o != null)) Object.DestroyImmediate(old, true);
        foreach (var f in new[] { "Speed", "MoveX", "MoveZ", "VerticalSpeed", "MoveY" }) c.AddParameter(f, AnimatorControllerParameterType.Float);
        c.AddParameter(new AnimatorControllerParameter { name = "ActionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        foreach (var b in new[] { "Grounded", "Crouching", "Sit", "RD_Riding" }) c.AddParameter(b, AnimatorControllerParameterType.Bool);
        c.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        c.AddLayer("Base Layer");
        c.AddLayer("Actions");
        var layers = c.layers;
        layers[1].defaultWeight = 1f;
        foreach (var layer in layers) layer.iKPass = true;
        c.layers = layers;

        var on = c.layers[0].stateMachine;
        var move = Tree(c, "Move", Run, "MoveZ", (Clip("Idle"), 0, 0), (Clip("Walk"), 0, Walk), (Clip("Run"), 0, Run), (Clip("Walk_Back"), 0, -Back), (Clip("Walk_Left"), -Side, 0), (Clip("Walk_Right"), Side, 0));
        on.defaultState = move;
        var crouch = Tree(c, "Crouch", Run, "MoveZ", (Clip("Crouch_Idle"), 0, 0), (Clip("Crouch_Walk"), 0, CrouchWalk), (Clip("Crouch_Walk"), 0, -CrouchWalk), (Clip("Crouch_Walk"), CrouchWalk, 0), (Clip("Crouch_Walk"), -CrouchWalk, 0));
        // The walk of the Freeflow module's enemies: 1 is walking, 2.5 running.
        Tree(c, "Locomotion", 1f, "MoveY", (Clip("Idle"), 0, 0), (Clip("Walk"), 0, 1), (Clip("Run"), 0, 2.5f), (Clip("Walk_Back"), 0, -1), (Clip("Walk_Left"), -1, 0), (Clip("Walk_Right"), 1, 0));
        var jump = State(on, "Jump", "Jump");
        var fall = State(on, "Fall", "Fall");
        var land = State(on, "Land", "Land");
        var sit = State(on, "Sit", "Sit");
        // The Mounts module's names: a hop on and off, and the seat.
        var ride = State(on, "RD_Move", "Ride");
        foreach (var side in new[] { "Left", "Right", "Back" })
        {
            Go(State(on, "RD_Mount_" + side, "Jump"), ride, 0.3f, 0.5f);
            Go(State(on, "RD_Dismount_" + side, "Jump"), move, 0.3f, 0.5f);
        }
        foreach (var from in new[] { move, crouch, land })
        {
            Go(from, jump, 0.1f).AddCondition(AnimatorConditionMode.If, 0, "Jump");
            var falls = Go(from, fall, 0.25f);
            falls.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            falls.AddCondition(AnimatorConditionMode.Less, -2, "VerticalSpeed");
        }
        Go(move, crouch, 0.25f).AddCondition(AnimatorConditionMode.If, 0, "Crouching");
        Go(crouch, move, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0, "Crouching");
        Go(move, sit, 0.4f).AddCondition(AnimatorConditionMode.If, 0, "Sit");
        Go(sit, move, 0.4f).AddCondition(AnimatorConditionMode.IfNot, 0, "Sit");
        Go(ride, move, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0, "RD_Riding");
        Go(jump, fall, 0.2f, 0.85f);
        Go(jump, land, 0.1f, 0.5f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        Go(fall, land, 0.1f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        Go(land, move, 0.2f, 0.3f).AddCondition(AnimatorConditionMode.Greater, 0.3f, "Speed");
        Go(land, move, 0.3f, 0.75f);

        // What a module plays by name, over the whole body; Empty leaves the body to the walk.
        var actions = c.layers[1].stateMachine;
        var empty = actions.AddState("Empty");
        actions.defaultState = empty;
        foreach (var (state, clip) in new[] { ("Roll", "Roll"), ("Pick Up", "Pick_Up"), ("Wave", "Wave"), ("Slash", "Slash_1"), ("Slash 2", "Slash_2"), ("Slash 3", "Slash_3"),
            ("Hit React", "Hit"), ("Hit", "Hit"), ("Jab", "Jab"), ("Cross", "Cross"), ("Get Up Back", "Get_Up_Back"), ("Get Up Belly", "Get_Up_Belly"), ("Climb Up", "Climb_Up"), ("Vault", "Vault") })
        {
            var plays = State(actions, state, clip);
            (plays.speedParameterActive, plays.speedParameter) = (true, "ActionSpeed");
            Go(plays, empty, 0.2f, 0.85f);
        }
        // These hold until a module plays another one.
        State(actions, "Hang", "Hang");
        State(actions, "Stun Loop", "Crouch_Idle");
        State(actions, "Lying", "Get_Up_Back").speed = 0f;
        EditorUtility.SetDirty(c);
        return c;
    }

    static AnimatorState State(AnimatorStateMachine on, string name, string clip)
    {
        var s = on.AddState(name);
        (s.motion, s.iKOnFeet) = (Clip(clip), true);
        return s;
    }

    // Each clip goes at the speed it was made for, so the feet do not slide: MoveX and MoveZ are 1 at the run speed.
    static AnimatorState Tree(AnimatorController c, string name, float one, string y, params (Motion Clip, float X, float Z)[] clips)
    {
        var s = c.CreateBlendTreeInController(name, out var tree, 0);
        (tree.blendType, tree.blendParameter, tree.blendParameterY) = (BlendTreeType.FreeformDirectional2D, "MoveX", y);
        foreach (var (clip, x, z) in clips) tree.AddChild(clip, new Vector2(x, z) / one);
        s.iKOnFeet = true;
        return s;
    }

    static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float seconds, float exit = -1f)
    {
        var t = from.AddTransition(to);
        (t.hasFixedDuration, t.duration, t.hasExitTime, t.exitTime) = (true, seconds, exit >= 0f, Mathf.Max(exit, 0f));
        return t;
    }
}
