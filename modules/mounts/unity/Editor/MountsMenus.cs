#nullable enable
using Strand.Modules.Character;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Mounts.Editing
{
    /// <summary>
    /// "GameObject > Strand > Mounts > Mount": a stand-in mount (a body, a saddle, stirrups and reins) to swap for a
    /// model with an Animator; "Add Rider" makes the selected Strand Characters riders.
    /// </summary>
    static class MountsMenus
    {
        [MenuItem("GameObject/Strand/Mounts/Mount", false, 50)]
        static void Mount(MenuCommand c)
        {
            var go = new GameObject("Mount");
            GameObjectUtility.SetParentAndAlign(go, c.context as GameObject);
            if (c.context == null) go.transform.position = PivotOnGround();
            var trunk = go.AddComponent<BoxCollider>();
            trunk.center = new Vector3(0f, 1.15f, 0.3f);
            trunk.size = new Vector3(0.6f, 0.95f, 2.1f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.15f, 0.3f);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.6f, 1.05f, 0.7f);
            var seat = Child("Seat", go.transform, new Vector3(0f, 1.55f, 0.5f), Quaternion.identity);
            var mount = go.AddComponent<StrandMount>();
            mount.Seat.seat = seat;
            mount.Seat.leftFoot = Child("Stirrup L", seat, new Vector3(-0.34f, -0.67f, -0.03f), Quaternion.LookRotation(new Vector3(-0.18f, -0.1f, 1f)));
            mount.Seat.rightFoot = Child("Stirrup R", seat, new Vector3(0.34f, -0.67f, -0.03f), Quaternion.LookRotation(new Vector3(0.18f, -0.1f, 1f)));
            mount.Seat.leftKnee = Child("Knee L", seat, new Vector3(-0.55f, -0.15f, 0.54f), Quaternion.identity);
            mount.Seat.rightKnee = Child("Knee R", seat, new Vector3(0.55f, -0.15f, 0.54f), Quaternion.identity);
            mount.Seat.leftHand = Child("Rein L", seat, new Vector3(-0.12f, 0.25f, 0.45f), Quaternion.identity);
            mount.Seat.rightHand = Child("Rein R", seat, new Vector3(0.12f, 0.25f, 0.45f), Quaternion.identity);
            Undo.RegisterCreatedObjectUndo(go, "Create Mount");
            Selection.activeGameObject = go;
        }

        static Transform Child(string name, Transform parent, Vector3 local, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            t.localRotation = rotation;
            return t;
        }

        [MenuItem("GameObject/Strand/Character/Add Rider", false, 32)]
        static void AddRider()
        {
            foreach (var go in Selection.gameObjects)
                if (go.GetComponent<StrandCharacter>() != null && go.GetComponent<StrandRider>() == null)
                    Undo.AddComponent<StrandRider>(go);
        }

        [MenuItem("GameObject/Strand/Character/Add Rider", true)]
        static bool CanAddRider()
        {
            foreach (var go in Selection.gameObjects)
                if (go.GetComponent<StrandCharacter>() != null && go.GetComponent<StrandRider>() == null) return true;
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
