#nullable enable
using Strand.Modules.Character;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Freeflow.Editing
{
    /// <summary>
    /// "GameObject > Strand > Freeflow": a ready-made fight (a Director with three enemies around it) and single
    /// enemies; "Add Freeflow Fighter" adds the fighter to the selected Strand Characters.
    /// </summary>
    static class FreeflowMenus
    {
        const string Root = "GameObject/Strand/Freeflow/";

        [MenuItem(Root + "Fight", false, 40)]
        static void Fight(MenuCommand c)
        {
            var go = new GameObject("Fight");
            GameObjectUtility.SetParentAndAlign(go, c.context as GameObject);
            if (c.context == null) go.transform.position = PivotOnGround();
            go.AddComponent<StrandFreeflowDirector>();
            for (int i = 0; i < 3; i++)
            {
                float a = (i - 1) * 50f * Mathf.Deg2Rad;
                var enemy = MakeEnemy($"Enemy {i + 1}", go.transform);
                enemy.transform.localPosition = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3.5f;
                enemy.transform.localRotation = Quaternion.LookRotation(-enemy.transform.localPosition, Vector3.up);
            }
            Undo.RegisterCreatedObjectUndo(go, "Create Freeflow Fight");
            Selection.activeGameObject = go;
        }

        [MenuItem(Root + "Enemy", false, 41)]
        static void Enemy(MenuCommand c)
        {
            var parent = c.context as GameObject;
            var go = MakeEnemy("Enemy", parent != null ? parent.transform : null);
            if (parent == null) go.transform.position = PivotOnGround();
            Undo.RegisterCreatedObjectUndo(go, "Create Freeflow Enemy");
            Selection.activeGameObject = go;
        }

        /// <summary>A capsule with a Character Controller and a Strand Freeflow Enemy (swap the capsule for a model with an Animator).</summary>
        static GameObject MakeEnemy(string name, Transform? parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            go.AddComponent<StrandFreeflowEnemy>();
            return go;
        }

        [MenuItem("GameObject/Strand/Character/Add Freeflow Fighter", false, 31)]
        static void AddFighter()
        {
            foreach (var go in Selection.gameObjects)
                if (go.GetComponent<StrandCharacter>() != null && go.GetComponent<StrandFreeflowFighter>() == null)
                    Undo.AddComponent<StrandFreeflowFighter>(go);
        }

        [MenuItem("GameObject/Strand/Character/Add Freeflow Fighter", true)]
        static bool CanAddFighter()
        {
            foreach (var go in Selection.gameObjects)
                if (go.GetComponent<StrandCharacter>() != null && go.GetComponent<StrandFreeflowFighter>() == null) return true;
            return false;
        }

        static Vector3 PivotOnGround()
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null) return Vector3.zero;
            var pivot = view.pivot;
            return Physics.Raycast(pivot + Vector3.up * 50f, Vector3.down, out var hit, 200f) ? hit.point : new Vector3(pivot.x, 0f, pivot.z);
        }
    }
}
