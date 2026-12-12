#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>GameObject > Strand > Character: ready-made characters with a capsule body, set up in the Inspector.</summary>
    static class CharacterMenus
    {
        const string Root = "GameObject/Strand/Character/";

        [MenuItem(Root + "Player", false, 20)]
        static void Player(MenuCommand command)
        {
            var c = Create("Player", command.context as GameObject, true);
            if (GameObject.FindWithTag("Player") == null) c.gameObject.tag = "Player";
        }

        [MenuItem(Root + "Player (Point & Click)", false, 21)]
        static void PointClickPlayer(MenuCommand command)
        {
            var c = Create("Player", command.context as GameObject, true);
            c.Use<PlayerPointClick>();
            if (GameObject.FindWithTag("Player") == null) c.gameObject.tag = "Player";
        }

        [MenuItem(Root + "Non-Player Character", false, 22)]
        static void Npc(MenuCommand command) => Create("Character", command.context as GameObject, false);

        /// <summary>A character with a capsule body, standing on the ground in front of the Scene view camera.</summary>
        public static StrandCharacter Create(string name, GameObject? parent, bool player)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            if (parent != null) GameObjectUtility.SetParentAndAlign(go, parent);
            else go.transform.position = Ground();
            var c = Undo.AddComponent<StrandCharacter>(go);
            c.PlayerControlled = player;
            c.Use<AnimationNone>();

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            float height = (float)c.Movement.Height, radius = (float)c.Movement.Radius;
            body.transform.localPosition = new Vector3(0, height / 2f, 0);
            body.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Front";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(go.transform, false);
            nose.transform.localPosition = new Vector3(0, height * 0.8f, radius);
            nose.transform.localScale = new Vector3(radius * 0.6f, radius * 0.3f, radius * 0.4f);

            Selection.activeGameObject = go;
            return c;
        }

        static Vector3 Ground()
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null) return Vector3.zero;
            var pivot = view.pivot;
            return Physics.Raycast(pivot + Vector3.up * 50f, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : new Vector3(pivot.x, 0, pivot.z);
        }
    }
}
