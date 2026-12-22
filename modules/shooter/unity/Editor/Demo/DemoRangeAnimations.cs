#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Strand.Modules.Character;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Strand.Modules.Shooter.Demo
{
    /// <summary>
    /// The Range's gun animations as the TPS Game Kit has them, when the project has the kit's clips (copied into Assets/Strand
    /// Third Person/TPS Kit: its armed poses, Fire Mode Idle Animation, Rifle Idle Aiming, Crouched Idle, its turns on the
    /// spot, ReloadRifle, Weapon Switch Back and Hips) and Mixamo's rifle locomotion pack ("Rifle Walk FL"...) and pistol
    /// and rifle idles (none ships with the package). A copy of the player's controller, its own base layer as it is (the
    /// kit walks unarmed and carries the gun with the arms), and over it, as the kit: "Gun Fire Arms" (the fire mode's arms)
    /// and "Gun Legs" (the fire mode's legs: strafing in 8 directions, stepping round on the spot by a float "Turn"),
    /// "Gun Right Arm" (a handgun's carry, the right arm alone) and "Gun Both Arms" (a long gun's), and "Gun Actions" (the
    /// reload and the draws); GunHands weighs them. The guns' Grips get the turn of the hand that holds them, so the
    /// Character's Kit hold carries them in the hand.
    /// </summary>
    static class DemoRangeAnimations
    {
        const string Gun = "Gun", Aim = "Aim", Turn = "Turn";

        static readonly string[] Needed =
        {
            "Pistol Idle", "Rifle Aim Idle", "Hold Pistol One Hand 2", "Hold Pistol One Hand Crouched", "Hold Rifle Two Hands 2", "Hold Rifle Crouched",
            "Fire Mode Idle Animation", "Rifle Idle Aiming", "Crouched Idle",
        };
        static readonly string[] Ways = { "F", "FL", "FR", "L", "R", "B", "BL", "BR" };

        /// <summary>Sets it all up on the player; false (and nothing changed) when a clip is missing.</summary>
        internal static bool Use(DemoBuilder b, GameObject player, GameObject? prefab, StrandGun pistol, StrandGun rifle, StrandGun shotgun, StrandGun launcher)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var name in Needed.Concat(Ways.SelectMany(w => new[] { "Rifle Walk " + w, "Rifle Run " + w, "Rifle Crouch Walk " + w })))
            {
                var clip = Clip(name);
                if (clip == null) return false;
                clips[name] = clip;
            }
            // The kit's turns on the spot, by file (their clips are named otherwise: "RightTurn", "Crouched Left Turn"...).
            foreach (var file in new[] { "Left Turn", "Right Turn", "Rifle Crouch Left Turn", "Rifle Crouch Right Turn" })
            {
                var clip = ClipIn(file);
                if (clip == null) return false;
                clips[file] = clip;
            }
            var animator = player.GetComponentInChildren<Animator>();
            var source = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (animator == null || !animator.isHuman || source == null || prefab == null) return false;

            var character = player.GetComponent<StrandCharacter>();
            var speeds = (character.Motion as MotionController)?.speeds;
            float walk = speeds?.walk.Constant ?? 2f, run = Mathf.Max(0.01f, speeds?.run.Constant ?? 4f), crouch = speeds?.crouch.Constant ?? 2f;

            // A file in the demo's folder (Sub would make a folder of that name each time).
            var path = b.Folder + "/Range Character.controller";
            AssetDatabase.DeleteAsset(path);
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path)) return false;
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            c.AddParameter(Gun, AnimatorControllerParameterType.Float);
            c.AddParameter(Aim, AnimatorControllerParameterType.Float);
            c.AddParameter(Turn, AnimatorControllerParameterType.Float);

            // The masks as the kit's: its Legs (with the hips, spine and head, so the strafe's body comes with them), Arms and Right Arm.
            var legsMask = Mask("Gun Legs", AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftLeg,
                AvatarMaskBodyPart.RightLeg, AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK);
            AvatarMask Arms(string name) => Mask(name, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers);
            var rightMask = Mask("Gun Right Arm", AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.RightHandIK);

            // Fire mode's arms: the kit's base layer plays its Fire Mode Idle Animation in fire mode, under the legs.
            var fireArms = Layer("Gun Fire Arms", Arms("Gun Fire Arms"), out var sm);
            sm.defaultState = State(sm, "Fire", clips["Fire Mode Idle Animation"]);

            // Fire mode's legs: on the spot it steps round as it turns (a turn's steps, three times as fast at 20 and over);
            // moving, the rifle pack's 8 directions, each where the character's walk and run speeds are.
            var legs = Layer("Gun Legs", legsMask, out sm);
            BlendTree Turning(string name, AnimationClip still, AnimationClip left, AnimationClip right, float slow, float fast, float fastScale, float slowScale) =>
                Spots(c, name, (left, -fast, fastScale), (left, -slow, slowScale), (still, 0f, 1f), (right, slow, slowScale), (right, fast, fastScale));
            var idle = State(sm, "Idle", Turning("Idle Turn", clips["Rifle Idle Aiming"], clips["Left Turn"], clips["Right Turn"], 5f, 20f, 3f, 1f));
            var move = State(sm, "Move", Directional(c, "Strafe", clips["Rifle Idle Aiming"], Ways.SelectMany(w => new[] { clips["Rifle Walk " + w], clips["Rifle Run " + w] }), new[] { walk, run }, run));
            var crouchIdle = State(sm, "Crouch Idle", Turning("Crouch Turn", clips["Crouched Idle"], clips["Rifle Crouch Left Turn"], clips["Rifle Crouch Right Turn"], 30f, 90f, 4f, 2f));
            var crouchMove = State(sm, "Crouch Move", Directional(c, "Crouch Strafe", clips["Crouched Idle"], Ways.Select(w => clips["Rifle Crouch Walk " + w]), new[] { crouch }, run));
            sm.defaultState = idle;
            const string crouching = "Crouching";
            bool bends = c.parameters.Any(p => p.name == crouching);
            void Go(AnimatorState from, AnimatorState to, params (AnimatorConditionMode Mode, float Value, string Parameter)[] when)
            {
                var t = from.AddTransition(to);
                t.hasExitTime = false;
                t.hasFixedDuration = true;
                t.duration = 0.25f;
                foreach (var (mode, value, parameter) in when) t.AddCondition(mode, value, parameter);
            }
            // Speed in meters a second.
            var moving = (AnimatorConditionMode.Greater, 0.15f, "Speed");
            var still = (AnimatorConditionMode.Less, 0.15f, "Speed");
            Go(idle, move, moving);
            Go(move, idle, still);
            if (bends)
            {
                var bent = (AnimatorConditionMode.If, 0f, crouching);
                var up = (AnimatorConditionMode.IfNot, 0f, crouching);
                Go(idle, crouchIdle, bent);
                Go(move, crouchMove, bent);
                Go(crouchIdle, idle, up);
                Go(crouchMove, move, up);
                Go(crouchIdle, crouchMove, moving);
                Go(crouchMove, crouchIdle, still);
            }

            // A handgun in the right hand (the kit's P226 pose), and a long gun in both (its rifles'); crouched, theirs.
            AnimatorControllerLayer Carry(string name, AvatarMask mask, AnimationClip standing, AnimationClip bentOver)
            {
                var layer = Layer(name, mask, out var carry);
                var stand = State(carry, "Hold", standing);
                carry.defaultState = stand;
                if (!bends) return layer;
                var low = State(carry, "Hold Crouched", bentOver);
                Go(stand, low, (AnimatorConditionMode.If, 0f, crouching));
                Go(low, stand, (AnimatorConditionMode.IfNot, 0f, crouching));
                return layer;
            }
            var rightArm = Carry("Gun Right Arm", rightMask, clips["Hold Pistol One Hand 2"], clips["Hold Pistol One Hand Crouched"]);
            var bothArms = Carry("Gun Both Arms", Arms("Gun Both Arms"), clips["Hold Rifle Two Hands 2"], clips["Hold Rifle Crouched"]);

            // Under the Actions, which take the whole body.
            var layers = c.layers.ToList();
            layers.InsertRange(1, new[] { fireArms, legs, rightArm, bothArms });
            if (Actions(c, () => Arms("Gun Actions"), () => Mask("Gun Draw", AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.RightFingers)) is { } found)
            {
                var (actions, draw, seconds) = found;
                layers.Insert(5, actions);
                layers.Insert(6, draw);
                pistol.DrawAnimation = "Draw Hips";
                pistol.PutAwayAnimation = "Put Away Hips";
                pistol.PutAwaySeconds = seconds["Draw Hips"];
                foreach (var g in new[] { rifle, shotgun, launcher })
                {
                    g.DrawAnimation = "Draw Back";
                    g.PutAwayAnimation = "Put Away Back";
                    g.PutAwaySeconds = seconds["Draw Back"];
                }
                // Put away after a while lowered and still, when the project has Max's clip.
                if (actions.stateMachine.states.Any(s => s.state.name == "Holster"))
                {
                    pistol.HolsterAnimation = "Holster";
                    pistol.HolsterAfter = 2.5f;
                }
            }
            c.layers = layers.ToArray();
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssetIfDirty(c);

            animator.runtimeAnimatorController = c;
            if (PrefabUtility.IsPartOfPrefabInstance(animator)) PrefabUtility.RecordPrefabInstancePropertyModifications(animator);

            // Each gun: its kind of pose, and the hand's turn on its Grip.
            pistol.Pose = 1;
            foreach (var g in new[] { rifle, shotgun, launcher }) g.Pose = 2;
            if (Measure(prefab, clips["Pistol Idle"]) is { } held)
                pistol.transform.Find("Grip").localRotation = held.InHand;
            if (Measure(prefab, clips["Rifle Aim Idle"]) is { } shouldered)
                foreach (var g in new[] { rifle, shotgun, launcher }) g.transform.Find("Grip").localRotation = shouldered.InHand;
            return true;

            AnimatorControllerLayer Layer(string name, AvatarMask mask, out AnimatorStateMachine machine)
            {
                machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(machine, c);
                // GunHands weighs it.
                return new AnimatorControllerLayer { name = name, defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override, avatarMask = mask, stateMachine = machine };
            }

            AvatarMask Mask(string name, params AvatarMaskBodyPart[] on)
            {
                var mask = new AvatarMask { name = name };
                for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                    mask.SetHumanoidBodyPartActive(part, on.Contains(part));
                AssetDatabase.AddObjectToAsset(mask, c);
                return mask;
            }
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion)
        {
            var state = sm.AddState(name);
            state.motion = motion;
            return state;
        }

        /// <summary>A 1D tree on "Turn": each clip at its threshold, played at its scale.</summary>
        static BlendTree Spots(AnimatorController c, string name, params (AnimationClip Clip, float At, float Scale)[] children)
        {
            var tree = Tree(c, name, BlendTreeType.Simple1D, "Turn");
            tree.children = children.Select(e => new ChildMotion { motion = e.Clip, threshold = e.At, timeScale = e.Scale }).ToArray();
            return tree;
        }

        /// <summary>
        /// The TPS Game Kit's hands, when the project has its clips (ReloadRifle, Weapon Switch Back and Hips; the kit
        /// reloads every gun with the first): a layer over the arms whose Reload follows the gun's reload (a bool
        /// "Reloading", its time a float "Reload", both set by GunHands) and whose Draw Back and Draw Hips play as a gun is
        /// taken (its Draw Animation). The Character's hold lets the hands follow it (see GunHands). Null without the clips.
        /// The draws are on a layer of their own over the right arm alone ("Gun Draw"), so the other hand stays as it was,
        /// each with its Put Away state: the same clip backwards, and the seconds that takes.
        /// </summary>
        static (AnimatorControllerLayer Actions, AnimatorControllerLayer Draw, Dictionary<string, float> Seconds)? Actions(AnimatorController c, Func<AvatarMask> arms, Func<AvatarMask> rightArm)
        {
            var reload = Clip("ReloadRifle");
            var fromBack = Clip("Weapon Switch Back");
            var fromHips = Clip("Weapon Switch Hips");
            if (reload == null || fromBack == null || fromHips == null) return null;
            c.AddParameter("Reloading", AnimatorControllerParameterType.Bool);
            c.AddParameter("Reload", AnimatorControllerParameterType.Float);

            var sm = new AnimatorStateMachine { name = "Gun Actions", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, c);
            var empty = sm.AddState("Empty");
            sm.defaultState = empty;
            var reloading = sm.AddState("Reload");
            reloading.motion = reload;
            reloading.timeParameter = "Reload";
            reloading.timeParameterActive = true;
            AnimatorStateTransition Go(AnimatorState from, AnimatorState to, bool on, float fade)
            {
                var t = from.AddTransition(to);
                t.hasExitTime = false;
                t.hasFixedDuration = true;
                t.duration = fade;
                t.AddCondition(on ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "Reloading");
                return t;
            }
            Go(empty, reloading, true, 0.15f);
            Go(reloading, empty, false, 0.25f);
            var drawing = new AnimatorStateMachine { name = "Gun Draw", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(drawing, c);
            drawing.defaultState = drawing.AddState("Empty");
            var seconds = new Dictionary<string, float>();
            // As fast as the kit plays them.
            // Holster (Max's Pistol Holster, cut to end as the gun is in the holster): GunHands puts it away at 0.9, and the hand comes back meanwhile.
            foreach (var (name, clip, speed, end) in new[] { ("Draw Back", fromBack, 1f, 0.85f), ("Draw Hips", fromHips, 1.3f, 0.85f), ("Holster", Clip("Pistol Holster"), 1f, 0.9f) })
            {
                if (clip == null) continue;
                bool holster = name == "Holster";
                var draw = (holster ? sm : drawing).AddState(name);
                draw.motion = clip;
                draw.speed = speed;
                var back = draw.AddExitTransition();
                back.hasExitTime = true;
                back.exitTime = end;
                back.hasFixedDuration = true;
                back.duration = holster ? 0.35f : 0.15f;
                if (holster) continue;
                // Backwards from the end (GunHands starts it there and takes it back to Empty after its seconds).
                var away = drawing.AddState(name.Replace("Draw", "Put Away"));
                away.motion = clip;
                away.speed = -speed;
                seconds[name] = clip.length / speed;
            }
            return (new AnimatorControllerLayer
            {
                name = "Gun Actions", defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override, avatarMask = arms(), stateMachine = sm,
            }, new AnimatorControllerLayer
            {
                name = "Gun Draw", defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override, avatarMask = rightArm(), stateMachine = drawing,
            }, seconds);
        }

        static BlendTree Tree(AnimatorController c, string name, BlendTreeType type, string x, string y = "")
        {
            var tree = new BlendTree { name = name, blendType = type, blendParameter = x, blendParameterY = y, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, c);
            return tree;
        }

        /// <summary>
        /// MoveX/MoveZ (velocity over <paramref name="run"/>): the idle in the middle, each moving clip along its own
        /// direction at each of the speeds <paramref name="at"/> it can be stretched to (0.65 to 1.9 times), the closest
        /// stretch where two meet.
        /// </summary>
        static BlendTree Directional(AnimatorController c, string name, AnimationClip idle, IEnumerable<AnimationClip> moving, float[] at, float run)
        {
            var tree = Tree(c, name, BlendTreeType.FreeformDirectional2D, "MoveX", "MoveZ");
            var best = new Dictionary<Vector2Int, (AnimationClip Clip, Vector2 At, float Scale)>();
            foreach (var clip in moving)
            {
                var v = new Vector2(clip.averageSpeed.x, clip.averageSpeed.z);
                if (v.magnitude < 0.1f) continue;
                foreach (float speed in at)
                {
                    float scale = speed / v.magnitude;
                    if (scale < 0.65f || scale > 1.9f) continue;
                    var p = v.normalized * speed / run;
                    var key = Vector2Int.RoundToInt(p * 20f);
                    if (best.TryGetValue(key, out var had) && Mathf.Abs(Mathf.Log(had.Scale)) <= Mathf.Abs(Mathf.Log(scale))) continue;
                    best[key] = (clip, p, scale);
                }
            }
            tree.children = best.Values.Select(e => new ChildMotion { motion = e.Clip, position = e.At, timeScale = e.Scale })
                .Prepend(new ChildMotion { motion = idle, timeScale = 1f }).ToArray();
            return tree;
        }

        /// <summary>
        /// How the clip's first frame holds a gun on the character, the gun pointing level along the right hand (wrist to
        /// the middle finger, seen from above): the hand's turn in the gun's space (a Grip's turn, which the Animation hold
        /// turns the gun by) and the left hand from the right one, in the gun's space. Null when the rig lacks the bones.
        /// </summary>
        static (Quaternion InHand, Vector3 Left)? Measure(GameObject prefab, AnimationClip pose)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var a = go.GetComponentInChildren<Animator>();
                pose.SampleAnimation(a.gameObject, 0f);
                var hand = a.GetBoneTransform(HumanBodyBones.RightHand);
                var left = a.GetBoneTransform(HumanBodyBones.LeftHand);
                var finger = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal) ?? a.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                if (hand == null || left == null || finger == null) return null;
                var along = Vector3.ProjectOnPlane(finger.position - hand.position, Vector3.up);
                if (along.sqrMagnitude < 1e-6f) return null;
                var gunTurn = Quaternion.LookRotation(along, Vector3.up);
                return (Quaternion.Inverse(gunTurn) * hand.rotation, Quaternion.Inverse(gunTurn) * (left.position - hand.position));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>The first clip in the file named <paramref name="file"/> (an FBX's take).</summary>
        static AnimationClip? ClipIn(string file) =>
            // By the file's name: a type filter would match the clips' own names.
            AssetDatabase.FindAssets(file).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => string.Equals(System.IO.Path.GetFileNameWithoutExtension(p), file, StringComparison.OrdinalIgnoreCase))
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .FirstOrDefault(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal));

        static AnimationClip? Clip(string name) =>
            AssetDatabase.FindAssets(name + " t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .FirstOrDefault(clip => string.Equals(clip.name, name, StringComparison.OrdinalIgnoreCase));
    }
}
