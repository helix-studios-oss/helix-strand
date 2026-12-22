#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Character
{
    /// <summary>
    /// Props held on a bone (a sword in the hand, a hat on the head) and clothes that bend with the body:
    /// a skinned mesh made for the same skeleton, whose bones are matched by name.
    /// </summary>
    public static class CharacterProps
    {
        public const string Attach = "character.prop.attach@1";
        public const string Remove = "character.prop.remove@1";
        public const string Wear = "character.clothes.wear@1";
        public const string TakeOff = "character.clothes.take-off@1";

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] Bones = { "right-hand", "left-hand", "head", "chest", "spine", "hips", "right-foot", "left-foot", "root" };

        public static void AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(Attach, "Attach prop", () => new Run(AttachProp),
                    Object("character").WithDescription("The character. Self by default."),
                    Asset("prefab").WithHint("prefab"), Enum("bone", "right-hand", Bones).WithOptionLabel("right-hand", "right hand").WithOptionLabel("left-hand", "left hand")
                        .WithOptionLabel("right-foot", "right foot").WithOptionLabel("left-foot", "left foot").WithOptionLabel("root", "whole body"),
                    Vector3("offset").WithDescription("Meters from the bone, in its own directions."),
                    Vector3("rotation").WithDescription("Degrees, turned from the bone."),
                    Enum("scope", "local", "global", "local"),
                    String("save-as").WithHint("variable-name").WithDescription("A variable that keeps the prop, to change it later."))
                .WithDescription("Puts a copy of a prefab on a bone of a humanoid character, so it moves with it: a sword in the hand, a hat, a backpack. Non-humanoid characters get it on their body.")
                .WithIcon("hand-grab").WithSummary("Attach {prefab} to {bone} of {character}"));
            catalog.Add(NodeDescriptor.Instruction(Remove, "Remove prop", () => new Run(c => Take(c, clothes: false)),
                    Object("character").WithDescription("The character. Self by default."),
                    Asset("prefab").WithHint("prefab").WithDescription("Leave empty to remove every prop."))
                .WithDescription("Removes the props made from a prefab (or all of them) from a character.")
                .WithIcon("hand").WithSummary("Remove[ {prefab}] props of {character}"));
            catalog.Add(NodeDescriptor.Instruction(Wear, "Wear", () => new Run(WearClothes),
                    Object("character").WithDescription("The character. Self by default."),
                    Asset("prefab").WithHint("prefab").WithDescription("Clothes: a prefab with a Skinned Mesh Renderer rigged to a skeleton with the same bone names."))
                .WithDescription("Dresses a character in clothes that bend with its body: armor, a jacket, a helmet made for the same rig. Wearing the same prefab twice does nothing.")
                .WithIcon("person-standing").WithSummary("{character} wears {prefab}"));
            catalog.Add(NodeDescriptor.Instruction(TakeOff, "Take off", () => new Run(c => Take(c, clothes: true)),
                    Object("character").WithDescription("The character. Self by default."),
                    Asset("prefab").WithHint("prefab").WithDescription("Leave empty to take off all the clothes put on with Wear."))
                .WithDescription("Takes clothes put on with Wear off a character.")
                .WithIcon("person-standing").WithSummary("{character} takes off[ {prefab}]"));
        }

        /// <summary>A bone of the character's humanoid rig, or null when it has none.</summary>
        public static Transform? Bone(GameObject character, string bone)
        {
            var animator = character.GetComponentInChildren<Animator>();
            if (bone == "root" || animator == null || !animator.isHuman) return null;
            var id = bone switch
            {
                "left-hand" => HumanBodyBones.LeftHand,
                "head" => HumanBodyBones.Head,
                "chest" => HumanBodyBones.Chest,
                "spine" => HumanBodyBones.Spine,
                "hips" => HumanBodyBones.Hips,
                "right-foot" => HumanBodyBones.RightFoot,
                "left-foot" => HumanBodyBones.LeftFoot,
                _ => HumanBodyBones.RightHand,
            };
            return animator.GetBoneTransform(id);
        }

        static void AttachProp(InstructionContext c)
        {
            var character = Targets.GameObject(c, "character");
            var prefab = Targets.Asset<GameObject>(c, "prefab") ?? throw new StrandException(ErrorCodes.InvalidValue, "Attach prop: choose a prefab");
            var parent = Bone(character, c.Enum("bone")) ?? character.transform;
            var prop = UnityEngine.Object.Instantiate(prefab, parent, false);
            var o = c.Vector("offset");
            var r = c.Vector("rotation");
            // Rigs exported in centimeters scale their bones: keep the prop's own size, and the offset in meters.
            var s = parent.lossyScale;
            UnityEngine.Vector3 Meters(UnityEngine.Vector3 v) => new UnityEngine.Vector3(v.x / NonZero(s.x), v.y / NonZero(s.y), v.z / NonZero(s.z));
            prop.transform.localPosition = Meters(new UnityEngine.Vector3((float)o[0], (float)o[1], (float)o[2]));
            prop.transform.localRotation = Quaternion.Euler((float)r[0], (float)r[1], (float)r[2]);
            prop.transform.localScale = Meters(prefab.transform.localScale);
            // Its colliders and bodies would push the character that holds it.
            foreach (var col in prop.GetComponentsInChildren<Collider>()) col.enabled = false;
            foreach (var body in prop.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
            prop.AddComponent<StrandCharacterProp>().prefab = prefab;
            string saveAs = c.Text("save-as");
            if (saveAs.Length > 0)
            {
                var scope = Variables.ParseScope(c.Enum("scope"));
                var value = c.Host.ObjectValue(prop);
                if (c.Host.Variables.TryGet(scope, saveAs, out var old, c.Event.LocalScope) && !old.IsNull && old.TypeName != value.TypeName)
                    c.Host.Variables.Remove(scope, saveAs, c.Event.LocalScope);
                c.Host.Variables.Set(scope, saveAs, value, c.Event.LocalScope);
            }
        }

        static float NonZero(float v) => Mathf.Abs(v) < 1e-4f ? 1f : v;

        static void WearClothes(InstructionContext c)
        {
            var character = Targets.GameObject(c, "character");
            var prefab = Targets.Asset<GameObject>(c, "prefab") ?? throw new StrandException(ErrorCodes.InvalidValue, "Wear: choose a prefab");
            foreach (var worn in character.GetComponentsInChildren<StrandCharacterProp>())
                if (worn.clothes && worn.prefab == prefab) return;
            var animator = character.GetComponentInChildren<Animator>();
            var body = animator != null ? animator.transform : character.transform;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>())
                if (t.GetComponent<StrandCharacterProp>() == null && !bones.ContainsKey(t.name)) bones[t.name] = t;

            var clothes = UnityEngine.Object.Instantiate(prefab, body, false);
            foreach (var a in clothes.GetComponentsInChildren<Animator>()) a.enabled = false;
            int missing = 0;
            foreach (var skin in clothes.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mapped = skin.bones;
                for (int i = 0; i < mapped.Length; i++)
                {
                    if (mapped[i] == null) continue;
                    if (bones.TryGetValue(mapped[i].name, out var match)) mapped[i] = match;
                    else missing++;
                }
                skin.bones = mapped;
                if (skin.rootBone != null && bones.TryGetValue(skin.rootBone.name, out var root)) skin.rootBone = root;
                skin.updateWhenOffscreen = true;
            }
            if (missing > 0)
                Debug.LogWarning($"[Strand] Wear: {missing} bones of {prefab.name} are not in {character.name}'s skeleton; those parts won't bend.", character);
            var marker = clothes.AddComponent<StrandCharacterProp>();
            marker.prefab = prefab;
            marker.clothes = true;
        }

        static void Take(InstructionContext c, bool clothes)
        {
            var character = Targets.GameObject(c, "character");
            var prefab = Targets.Asset<GameObject>(c, "prefab");
            foreach (var p in character.GetComponentsInChildren<StrandCharacterProp>(true))
                if (p.clothes == clothes && (prefab == null || p.prefab == prefab)) UnityEngine.Object.Destroy(p.gameObject);
        }

        sealed class Run : Instruction
        {
            readonly System.Action<InstructionContext> act;
            public Run(System.Action<InstructionContext> act) => this.act = act;

            protected override Step Enter(InstructionContext ctx)
            {
                act(ctx);
                return Step.Next;
            }
        }
    }
}
