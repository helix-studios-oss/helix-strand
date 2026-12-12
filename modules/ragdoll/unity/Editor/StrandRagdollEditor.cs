#nullable enable
using Strand.Modules.Character;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Ragdoll.Editing
{
    /// <summary>
    /// The Strand Ragdoll Inspector: Body, Reactions, On The Ground and Get Up sections; while playing, the mode and
    /// buttons to try a swing, a knock-down, a get-up and a limp arm.
    /// </summary>
    [CustomEditor(typeof(StrandRagdoll))]
    [CanEditMultipleObjects]
    sealed class StrandRagdollEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("Hits swing a limb or knock the body down; the fallen body gets up by itself. Runs the Strand Character's ragdoll.", StrandInspector.Muted);
            EditorGUILayout.Space(2);
            StrandInspector.Section(serializedObject.FindProperty("body"));
            StrandInspector.Section(serializedObject.FindProperty("reactions"));
            StrandInspector.Section(serializedObject.FindProperty("ground"));
            StrandInspector.Section(serializedObject.FindProperty("getUp"));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var r = (StrandRagdoll)target;
            Hints(r);
            if (Application.isPlaying) Try(r);
        }

        static void Hints(StrandRagdoll r)
        {
            var animator = r.FindAnimator();
            if (animator == null || !animator.isHuman)
                EditorGUILayout.HelpBox("The ragdoll is built on a humanoid: an Animator with a Humanoid avatar under the character.", MessageType.Warning);
            else if (animator.transform == r.transform && r.Body.followBody)
                EditorGUILayout.HelpBox("The Animator is on the character itself, so the character cannot follow the fallen body: put the model on a child.", MessageType.Info);
        }

        static void Try(StrandRagdoll r)
        {
            var host = StrandRunner.Host;
            if (host == null) return;
            var service = RagdollService.Of(host);
            var state = r.State;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Playing", EditorStyles.boldLabel);
            if (state == null)
            {
                EditorGUILayout.LabelField(r.BodyCount == 0 ? "No bodies: see the Body section." : "Not running yet.", StrandInspector.Muted);
                return;
            }
            string extra = state.GettingUp > 0 ? $"  ·  getting up {state.GettingUp:0.0} s" : state.Machine.StayDown ? "  ·  stays down" : "";
            EditorGUILayout.LabelField($"{RagdollStateMachine.Name(state.Mode)}{extra}  ·  {r.BodyCount} bodies  ·  {(r.FaceUp ? "face up" : "face down")}");
            var go = r.gameObject;
            var back = -r.transform.forward + Vector3.up * 0.2f;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Swing")) service.Hit(go, StrandCharacter.P(back * (r.Reactions.partialImpulse + 20f)));
                if (GUILayout.Button("Knock Down")) service.Hit(go, StrandCharacter.P(back * (r.Reactions.fullImpulse + 60f)));
                if (GUILayout.Button("Fall")) service.Fall(go);
                if (GUILayout.Button("Get Up")) service.GetUp(go);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Limp Left Arm")) service.Limp(go, RagdollChain.LeftArm);
                if (GUILayout.Button("Limp Upper Body")) service.Limp(go, RagdollChain.UpperBody);
                if (GUILayout.Button("Stop Limp")) service.Unlimp(go);
            }
        }
    }
}
