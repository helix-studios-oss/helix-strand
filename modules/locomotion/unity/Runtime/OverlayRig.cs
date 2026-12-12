#nullable disable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Strand.Modules.Locomotion
{
    /// <summary>
    /// What the overlay layer knows of a body: its bones, how each is turned when the character stands in a T (so a
    /// direction can be given as "fingers forwards, palm down" on any rig), and a bare copy of the skeleton that nobody
    /// sees, where the overlay's clip is played to read its pose from.
    /// </summary>
    internal sealed class OverlayRig
    {
        private const int BoneCount = (int)HumanBodyBones.LastBone;

        public readonly Transform[] Bones = new Transform[BoneCount];
        public readonly Transform[] Ghost = new Transform[BoneCount];
        /// <summary>Each bone's rotation in the character's frame, standing in a T.</summary>
        public readonly Quaternion[] Rest = new Quaternion[BoneCount];
        public Transform Root { get; private set; }
        public Transform GhostRoot { get; private set; }
        /// <summary>The body against one 1.8 m tall.</summary>
        public float Size { get; private set; } = 1f;
        /// <summary>The T pose came from the avatar. Off: from how the body stood when the layer woke.</summary>
        public bool RestFromAvatar { get; private set; }

        private Animator _ghostAnimator;
        private PlayableGraph _graph;
        private AnimationClipPlayable _playable;
        private AnimationClip _clip;

        public static OverlayRig Build(Animator animator)
        {
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return null;
            var rig = new OverlayRig { Root = animator.transform };

            var ghostRoot = new GameObject(animator.gameObject.name) { hideFlags = HideFlags.HideAndDontSave };
            rig.GhostRoot = ghostRoot.transform;
            rig.GhostRoot.localScale = animator.transform.lossyScale;
            var twin = new Dictionary<Transform, Transform> { { animator.transform, rig.GhostRoot } };
            Copy(animator.transform, rig.GhostRoot, twin);

            // The T pose the avatar was made with, when it is there to be read.
            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            if (skeleton != null && skeleton.Length > 0)
            {
                var byName = new Dictionary<string, SkeletonBone>(skeleton.Length);
                for (int i = 0; i < skeleton.Length; i++) byName[skeleton[i].name] = skeleton[i];
                int found = 0;
                foreach (KeyValuePair<Transform, Transform> pair in twin)
                {
                    if (pair.Value == rig.GhostRoot || !byName.TryGetValue(pair.Value.name, out SkeletonBone bone)) continue;
                    pair.Value.localPosition = bone.position;
                    pair.Value.localRotation = bone.rotation;
                    pair.Value.localScale = bone.scale;
                    found++;
                }

                rig.RestFromAvatar = found > 10;
            }

            for (int b = 0; b < BoneCount; b++)
            {
                Transform live = animator.GetBoneTransform((HumanBodyBones)b);
                rig.Bones[b] = live;
                rig.Rest[b] = Quaternion.identity;
                if (live == null || !twin.TryGetValue(live, out Transform ghost)) continue;
                rig.Ghost[b] = ghost;
                rig.Rest[b] = Quaternion.Inverse(rig.GhostRoot.rotation) * ghost.rotation;
            }

            Transform head = rig.Ghost[(int)HumanBodyBones.Head];
            if (head != null) rig.Size = Mathf.Clamp((head.position.y - rig.GhostRoot.position.y) / 1.6f, 0.4f, 2.5f);

            rig._ghostAnimator = ghostRoot.AddComponent<Animator>();
            rig._ghostAnimator.avatar = animator.avatar;
            rig._ghostAnimator.applyRootMotion = false;
            rig._ghostAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return rig;
        }

        private static void Copy(Transform from, Transform to, Dictionary<Transform, Transform> twin)
        {
            for (int i = 0; i < from.childCount; i++)
            {
                Transform child = from.GetChild(i);
                var copy = new GameObject(child.name) { hideFlags = HideFlags.HideAndDontSave };
                copy.transform.SetParent(to, false);
                copy.transform.localPosition = child.localPosition;
                copy.transform.localRotation = child.localRotation;
                copy.transform.localScale = child.localScale;
                twin[child] = copy.transform;
                Copy(child, copy.transform, twin);
            }
        }

        public Transform Bone(HumanBodyBones bone) => Bones[(int)bone];

        /// <summary>The clip the unseen copy plays. Null: none.</summary>
        public void SetClip(AnimationClip clip)
        {
            if (clip == _clip) return;
            _clip = clip;
            if (_graph.IsValid()) _graph.Destroy();
            if (clip == null) return;
            _graph = PlayableGraph.Create("Locomotion overlay");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _playable = AnimationClipPlayable.Create(_graph, clip);
            _playable.SetApplyFootIK(false);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "Overlay", _ghostAnimator);
            output.SetSourcePlayable(_playable);
            _graph.Play();
            _graph.Evaluate(0f);
        }

        public bool HasClip => _clip != null && _graph.IsValid();

        public void Advance(float deltaTime, bool animated)
        {
            if (!HasClip) return;
            if (!animated)
            {
                _playable.SetTime(0.0);
                _graph.Evaluate(0f);
                return;
            }

            if (_clip.length > 0f && _playable.GetTime() > _clip.length) _playable.SetTime(_playable.GetTime() % _clip.length);
            _graph.Evaluate(deltaTime);
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (GhostRoot != null) Object.Destroy(GhostRoot.gameObject);
            _clip = null;
        }
    }
}
