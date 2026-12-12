#nullable enable
using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strand.Modules.Mounts.Editing
{
    /// <summary>
    /// Measures the ways a rider's body takes getting on and off a mount from its clips: each clip plays on a copy of
    /// the body and where its root goes is written down from the seat (the end of getting on, the start of getting
    /// off), with the way it faces. The seated hips come from the riding pose.
    /// </summary>
    public static class RiderTrackMeasure
    {
        const int Steps = 30;

        /// <summary>
        /// Measures a Strand Rider with the clips of its Animator Controller: the states named prefix + Mount_Left,
        /// Mount_Right, Mount_Back, Dismount_… and the first clip of prefix + Move for the seated hips. Returns what it did.
        /// </summary>
        public static string Measure(StrandRider rider, StrandRiderTracks tracks)
        {
            var animator = rider.FindAnimator();
            if (animator == null) return "No Animator: nothing to play the clips on.";
            var controller = animator.runtimeAnimatorController as AnimatorController;
            if (controller == null) return "The Animator has no Animator Controller asset.";
            string prefix = rider.Animation.prefix;
            return Measure(tracks, animator.gameObject, state => ClipOf(controller, prefix + state));
        }

        /// <summary>
        /// Measures with clips from anywhere: <paramref name="clipOf"/> answers Mount_Left, Dismount_Left… and Move
        /// (the seated pose). <paramref name="body"/> is the GameObject with the Animator.
        /// </summary>
        public static string Measure(StrandRiderTracks tracks, GameObject body, Func<string, AnimationClip?> clipOf)
        {
            var copy = Object.Instantiate(body);
            copy.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var animator = copy.GetComponent<Animator>();
                Undo.RecordObject(tracks, "Measure Rider Tracks");
                tracks.Clear();
                int measured = 0;
                for (int i = 0; i < 3; i++)
                {
                    var side = (MountSide)i;
                    if (MeasureOne(tracks, copy, clipOf("Mount_" + side), side, false)) measured++;
                    if (MeasureOne(tracks, copy, clipOf("Dismount_" + side), side, true)) measured++;
                }
                var hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                var seated = clipOf("Move");
                if (hips != null && seated != null)
                {
                    copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    seated.SampleAnimation(copy, 0f);
                    tracks.SeatedHips = copy.transform.InverseTransformPoint(hips.position);
                }
                EditorUtility.SetDirty(tracks);
                var left = tracks.Track(MountSide.Left, false);
                return $"{measured} ways of getting on and off measured; seated, the hips are {tracks.SeatedHips:F2} from the root" +
                       (left != null ? $"; getting on from the left takes {left.Seconds:0.00} s." : ".");
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        static bool MeasureOne(StrandRiderTracks tracks, GameObject copy, AnimationClip? clip, MountSide side, bool dismount)
        {
            if (clip == null) return false;
            var places = new Vector3[Steps + 1];
            var facings = new float[Steps + 1];
            for (int i = 0; i <= Steps; i++)
            {
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clip.SampleAnimation(copy, clip.length * i / Steps);
                places[i] = copy.transform.position;
                facings[i] = copy.transform.eulerAngles.y;
            }
            // Getting on is told from where it ends (the seat); getting off from where it starts.
            int seat = dismount ? 0 : Steps;
            if ((places[0] - places[Steps]).magnitude < 0.3f) return false; // the clip does not move its root: nothing to follow
            var toSeat = Quaternion.Inverse(Quaternion.Euler(0f, facings[seat], 0f));
            var points = new Vector3[Steps + 1];
            var yaws = new float[Steps + 1];
            for (int i = 0; i <= Steps; i++)
            {
                points[i] = toSeat * (places[i] - places[seat]);
                yaws[i] = Mathf.DeltaAngle(facings[seat], facings[i]);
            }
            tracks.Set(side, dismount, clip.length, points, yaws);
            return true;
        }

        /// <summary>The clip of a state of a controller's first layer (in any sub-state machine); a blend tree gives its first clip.</summary>
        public static AnimationClip? ClipOf(AnimatorController controller, string state)
        {
            if (controller.layers.Length == 0) return null;
            var found = Find(controller.layers[0].stateMachine, state);
            return found != null ? First(found.motion) : null;
        }

        static AnimatorState? Find(AnimatorStateMachine machine, string name)
        {
            foreach (var s in machine.states)
                if (s.state.name == name) return s.state;
            foreach (var child in machine.stateMachines)
                if (Find(child.stateMachine, name) is AnimatorState found) return found;
            return null;
        }

        static AnimationClip? First(Motion? motion)
        {
            if (motion is AnimationClip clip) return clip;
            if (motion is BlendTree tree)
                foreach (var child in tree.children)
                    if (First(child.motion) is AnimationClip c) return c;
            return null;
        }
    }
}
