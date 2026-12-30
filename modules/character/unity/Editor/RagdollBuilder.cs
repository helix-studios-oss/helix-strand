#nullable enable
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>
    /// Builds a ragdoll on a humanoid model: colliders, rigidbodies and joints on the hips, spine, head, arms
    /// and legs, sized from the bones. Everything is undoable.
    /// </summary>
    public static class RagdollBuilder
    {
        const float TotalMass = 70f;

        sealed class Part
        {
            public Part(HumanBodyBones bone, HumanBodyBones? parent, HumanBodyBones? end, float mass, float thickness)
            {
                Bone = bone;
                Parent = parent;
                End = end;
                Mass = mass;
                Thickness = thickness;
            }

            public HumanBodyBones Bone { get; }
            public HumanBodyBones? Parent { get; }

            /// <summary>The bone where a limb ends (its length).</summary>
            public HumanBodyBones? End { get; }

            public float Mass { get; }

            /// <summary>Radius of a limb as a fraction of its length.</summary>
            public float Thickness { get; }
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Part[] Parts =
        {
            new Part(HumanBodyBones.Hips, null, null, 0.16f, 0),
            new Part(HumanBodyBones.Spine, HumanBodyBones.Hips, null, 0.22f, 0),
            new Part(HumanBodyBones.Head, HumanBodyBones.Spine, null, 0.08f, 0),
            new Part(HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, HumanBodyBones.LeftLowerLeg, 0.1f, 0.2f),
            new Part(HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, HumanBodyBones.RightLowerLeg, 0.1f, 0.2f),
            new Part(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, 0.06f, 0.15f),
            new Part(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, 0.06f, 0.15f),
            new Part(HumanBodyBones.LeftUpperArm, HumanBodyBones.Spine, HumanBodyBones.LeftLowerArm, 0.04f, 0.18f),
            new Part(HumanBodyBones.RightUpperArm, HumanBodyBones.Spine, HumanBodyBones.RightLowerArm, 0.04f, 0.18f),
            new Part(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.03f, 0.15f),
            new Part(HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.03f, 0.15f),
        };

        public static void Build(StrandCharacter character, Animator animator)
        {
            if (!animator.isHuman) return;
            Undo.SetCurrentGroupName("Build Ragdoll");
            int group = Undo.GetCurrentGroup();
            Remove(character, false);

            var bones = new Dictionary<HumanBodyBones, Transform>();
            foreach (var p in Parts)
            {
                var t = animator.GetBoneTransform(p.Bone);
                if (t != null) bones[p.Bone] = t;
            }
            if (!bones.ContainsKey(HumanBodyBones.Hips)) return;
            var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            float massSum = Parts.Where(p => bones.ContainsKey(p.Bone)).Sum(p => p.Mass);

            var bodies = new Dictionary<HumanBodyBones, Rigidbody>();
            foreach (var p in Parts)
            {
                if (!bones.TryGetValue(p.Bone, out var bone)) continue;
                if (p.Bone == HumanBodyBones.Hips) Box(bone, Points(bones, HumanBodyBones.Spine, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg));
                else if (p.Bone == HumanBodyBones.Spine)
                {
                    var top = new List<Vector3>();
                    if (chest != null) top.Add(chest.position);
                    if (bones.TryGetValue(HumanBodyBones.Head, out var head)) top.Add(Vector3.Lerp(bone.position, head.position, 0.85f));
                    top.AddRange(Points(bones, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm));
                    Box(bone, top);
                }
                else if (p.Bone == HumanBodyBones.Head) Head(bone, bones.TryGetValue(HumanBodyBones.Spine, out var spine) ? spine : null);
                else
                {
                    var end = p.End != null ? animator.GetBoneTransform(p.End.Value) : null;
                    Capsule(bone, end, p.Thickness);
                }
                var rb = Undo.AddComponent<Rigidbody>(bone.gameObject);
                rb.mass = TotalMass * p.Mass / massSum;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                bodies[p.Bone] = rb;
            }
            foreach (var p in Parts)
            {
                if (p.Parent == null || !bodies.TryGetValue(p.Bone, out var rb) || !bodies.TryGetValue(p.Parent.Value, out var parent)) continue;
                var joint = Undo.AddComponent<CharacterJoint>(rb.gameObject);
                joint.connectedBody = parent;
                joint.enablePreprocessing = false;
                bool knee = p.Bone == HumanBodyBones.LeftLowerLeg || p.Bone == HumanBodyBones.RightLowerLeg;
                bool elbow = p.Bone == HumanBodyBones.LeftLowerArm || p.Bone == HumanBodyBones.RightLowerArm;
                joint.lowTwistLimit = new SoftJointLimit { limit = knee ? -90f : elbow ? -100f : -20f };
                joint.highTwistLimit = new SoftJointLimit { limit = knee || elbow ? 0f : 20f };
                joint.swing1Limit = new SoftJointLimit { limit = knee || elbow ? 5f : p.Bone == HumanBodyBones.Head ? 30f : 40f };
                joint.swing2Limit = new SoftJointLimit { limit = knee || elbow ? 5f : 30f };
            }
            Undo.CollapseUndoOperations(group);
            EditorUtility.SetDirty(character);
        }

        public static void Remove(StrandCharacter character, bool own = true)
        {
            if (own) Undo.SetCurrentGroupName("Remove Ragdoll");
            foreach (var j in character.GetComponentsInChildren<CharacterJoint>(true)) Undo.DestroyObjectImmediate(j);
            foreach (var rb in character.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb.gameObject == character.gameObject) continue;
                foreach (var col in rb.GetComponents<Collider>()) Undo.DestroyObjectImmediate(col);
                Undo.DestroyObjectImmediate(rb);
            }
        }

        static IEnumerable<Vector3> Points(Dictionary<HumanBodyBones, Transform> bones, params HumanBodyBones[] which)
        {
            foreach (var b in which)
                if (bones.TryGetValue(b, out var t)) yield return t.position;
        }

        /// <summary>A box around the bone and the given world points, a little wider than they are.</summary>
        static void Box(Transform bone, IEnumerable<Vector3> points)
        {
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(bone.InverseTransformPoint(p));
            var size = bounds.size;
            float depth = Mathf.Max(size.x, size.y, size.z) * 0.45f;
            for (int i = 0; i < 3; i++) if (size[i] < depth) size[i] = depth;
            var box = Undo.AddComponent<BoxCollider>(bone.gameObject);
            box.center = bounds.center;
            box.size = size;
        }

        static void Head(Transform head, Transform? spine)
        {
            float world = spine != null ? Mathf.Clamp(Vector3.Distance(head.position, spine.position) * 0.28f, 0.08f, 0.2f) : 0.11f;
            float scale = Mathf.Max(1e-4f, head.lossyScale.x);
            var sphere = Undo.AddComponent<SphereCollider>(head.gameObject);
            sphere.radius = world / scale;
            sphere.center = head.InverseTransformDirection(Vector3.up) * (world * 0.8f / scale);
        }

        static void Capsule(Transform bone, Transform? end, float thickness)
        {
            var local = end != null ? bone.InverseTransformPoint(end.position) : Vector3.up * 0.3f;
            int axis = 0;
            for (int i = 1; i < 3; i++) if (Mathf.Abs(local[i]) > Mathf.Abs(local[axis])) axis = i;
            float length = Mathf.Abs(local[axis]);
            var capsule = Undo.AddComponent<CapsuleCollider>(bone.gameObject);
            capsule.direction = axis;
            capsule.center = local * 0.5f;
            capsule.radius = Mathf.Max(0.01f, length * thickness);
            capsule.height = length + capsule.radius;
        }
    }
}
