#nullable enable
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Who plays in the demos: the project's own character prefab and its dummies, one colour per role, found by label and
    /// by name. The packages ship no model: without them each demo builds its characters from primitives.
    /// </summary>
    public static class DemoCast
    {
        const string Label = "StrandDemoCharacter";

        /// <summary>The project's character prefab (a Strand Character with the asset label StrandDemoCharacter), or null.</summary>
        public static GameObject? Prefab() =>
            AssetDatabase.FindAssets("l:" + Label + " t:GameObject").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g != null && g.GetComponent("StrandCharacter") != null);

        /// <summary>
        /// Gives a character the colour of its role (Enemy, Boss, Quest, Merchant, Companion, Healer, Civilian): the
        /// material of the project's prefab "Dummy (role)". False without one: the demo paints it its own way.
        /// </summary>
        public static bool Dress(GameObject character, string role)
        {
            if (Dummy(role) is not GameObject dummy) return false;
            var material = dummy.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
            foreach (var r in character.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
                if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            return true;
        }

        /// <summary>
        /// A training dummy: the project's prefab "Dummy (role)" standing there with the demo character's Animator.
        /// False without one: the demo builds it from primitives.
        /// </summary>
        public static bool Stand(Transform place, string role, bool collider = true)
        {
            if (Dummy(role) is not GameObject dummy || Prefab()?.GetComponentInChildren<Animator>() is not Animator model) return false;
            var made = (GameObject)PrefabUtility.InstantiatePrefab(dummy, place);
            made.name = "Mannequin";
            made.transform.localPosition = model.transform.localPosition;
            var animator = made.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = model.runtimeAnimatorController;
            animator.applyRootMotion = false;
            if (!collider) return true;
            var body = place.gameObject.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0, 0.9f, 0);
            body.height = 1.8f;
            body.radius = 0.3f;
            return true;
        }

        /// <summary>
        /// Where something held in a hand goes, from the model's bind pose (a T-pose): the middle of the fist, with the
        /// blade (+Y) out by the thumb and the fingers along +Z.
        /// </summary>
        public static (Vector3 At, Quaternion Turn) Fist(Animator animator, bool left = false)
        {
            Transform? Bone(HumanBodyBones right, HumanBodyBones mirrored) => animator.GetBoneTransform(left ? mirrored : right);
            var hand = Bone(HumanBodyBones.RightHand, HumanBodyBones.LeftHand)!;
            var middle = Bone(HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleProximal);
            var index = Bone(HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal);
            var little = Bone(HumanBodyBones.RightLittleProximal, HumanBodyBones.LeftLittleProximal);
            var thumb = Bone(HumanBodyBones.RightThumbProximal, HumanBodyBones.LeftThumbProximal);
            float size = animator.transform.lossyScale.x;
            var along = middle != null ? (middle.position - hand.position).normalized : hand.right;
            var across = index != null && little != null ? index.position - little.position
                : thumb != null ? thumb.position - hand.position : animator.transform.forward;
            var blade = Vector3.ProjectOnPlane(across, along).normalized;
            var palm = Vector3.Cross(along, blade).normalized * (left ? -1 : 1);
            var fist = (middle != null ? Vector3.Lerp(hand.position, middle.position, 0.8f) : hand.position + along * 0.08f * size) + palm * 0.03f * size;
            return (fist, Quaternion.LookRotation(along, blade));
        }

        static GameObject? Dummy(string role) =>
            AssetDatabase.FindAssets("\"Dummy " + role + "\" t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p) == "Dummy " + role)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(g => g.GetComponentInChildren<SkinnedMeshRenderer>() != null);
    }
}
