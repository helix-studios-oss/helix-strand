#nullable enable
using UnityEditor;
using UnityEngine;
using Strand.Unity;

namespace Strand.Modules.Camera.Editing
{
    /// <summary>
    /// "GameObject > Strand > Camera": a Main Camera and a ready-made Shot Camera of each type. A new shot is the
    /// main one when the scene has none, and the scene's camera gets a Strand Main Camera when it lacks one.
    /// </summary>
    static class CameraMenus
    {
        const string Root = "GameObject/Strand/Camera/";

        [MenuItem(Root + "Main Camera", false, 20)]
        static void MainCamera() => Selection.activeGameObject = AddMainCamera().gameObject;

        [MenuItem(Root + "Third Person Shot", false, 31)]
        static void ThirdPerson(MenuCommand c) => CreateShot<ShotTypeThirdPerson>(c.context as GameObject);

        [MenuItem(Root + "First Person Shot", false, 32)]
        static void FirstPerson(MenuCommand c) => CreateShot<ShotTypeFirstPerson>(c.context as GameObject);

        [MenuItem(Root + "Follow Target Shot", false, 33)]
        static void Follow(MenuCommand c) => CreateShot<ShotTypeFollow>(c.context as GameObject);

        [MenuItem(Root + "Fixed Position Shot", false, 34)]
        static void Fixed(MenuCommand c) => CreateShot<ShotTypeFixed>(c.context as GameObject);

        [MenuItem(Root + "Lock On Shot", false, 35)]
        static void LockOn(MenuCommand c) => CreateShot<ShotTypeLockOn>(c.context as GameObject);

        [MenuItem(Root + "Follow Track Shot", false, 36)]
        static void Track(MenuCommand c) => CreateShot<ShotTypeTrack>(c.context as GameObject);

        [MenuItem(Root + "Group Shot", false, 37)]
        static void Group(MenuCommand c) => CreateShot<ShotTypeGroup>(c.context as GameObject);

        [MenuItem(Root + "Anchor Peek Shot", false, 38)]
        static void Anchor(MenuCommand c) => CreateShot<ShotTypeAnchor>(c.context as GameObject);

        [MenuItem(Root + "Animation Shot", false, 39)]
        static void Animation(MenuCommand c) => CreateShot<ShotTypeAnimation>(c.context as GameObject);

        [MenuItem(Root + "Camera Zone", false, 50)]
        static void Zone(MenuCommand c)
        {
            var go = new GameObject("Camera Zone");
            GameObjectUtility.SetParentAndAlign(go, c.context as GameObject);
            if (c.context == null) go.transform.position = PivotOnGround();
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(6, 3, 6);
            box.center = new Vector3(0, 1.5f, 0);
            go.AddComponent<StrandCameraZone>();
            Undo.RegisterCreatedObjectUndo(go, "Create Camera Zone");
            Selection.activeGameObject = go;
        }

        /// <summary>The scene's Strand Main Camera: added to the Main Camera (or a new camera) when there is none.</summary>
        internal static StrandMainCamera AddMainCamera()
        {
#if UNITY_2022_2_OR_NEWER
            var existing = Object.FindAnyObjectByType<StrandMainCamera>();
#else
            var existing = Object.FindObjectOfType<StrandMainCamera>();
#endif
            if (existing != null) return existing;
            var cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                Undo.RegisterCreatedObjectUndo(go, "Create Main Camera");
                cam = go.AddComponent<UnityEngine.Camera>();
                go.AddComponent<AudioListener>();
            }
            return Undo.AddComponent<StrandMainCamera>(cam.gameObject);
        }

        /// <summary>A new Shot Camera of type <typeparamref name="T"/>, ready to use.</summary>
        internal static StrandShotCamera CreateShot<T>(GameObject? parent) where T : ShotType, new() => CreateShot(typeof(T), parent);

        /// <summary>A new Shot Camera of a <see cref="ShotType"/> class, ready to use.</summary>
        internal static StrandShotCamera CreateShot(System.Type type, GameObject? parent)
        {
            var info = StrandTypeAttribute.Of(type);
            var go = new GameObject(info.Title + " Shot");
            GameObjectUtility.SetParentAndAlign(go, parent);
            Undo.RegisterCreatedObjectUndo(go, "Create " + info.Title + " Shot");
            var shot = go.AddComponent<StrandShotCamera>();
            shot.Type = (ShotType)System.Activator.CreateInstance(type);
            if (parent == null)
            {
                var view = SceneView.lastActiveSceneView;
                if (view != null && shot.Type.StandsAtObject) go.transform.SetPositionAndRotation(view.camera.transform.position, view.camera.transform.rotation);
                else go.transform.position = PivotOnGround();
            }
            if (type == typeof(ShotTypeTrack) || type == typeof(ShotTypeAnimation))
            {
                var start = go.transform.position + Vector3.up * 2f;
                for (int i = 0; i < 3; i++)
                {
                    var point = new GameObject("Point " + (i + 1));
                    point.transform.SetParent(go.transform, false);
                    point.transform.position = start + new Vector3(i * 4f, 0, 0);
                }
            }
            bool hasMain = false;
            foreach (var other in StrandShotCamera.Active) if (other != null && other != shot && other.IsMain) hasMain = true;
#if UNITY_6000_7_OR_NEWER
            if (!hasMain) foreach (var other in Object.FindObjectsByType<StrandShotCamera>()) if (other != shot && other.IsMain) hasMain = true;
#elif UNITY_2022_2_OR_NEWER
            if (!hasMain) foreach (var other in Object.FindObjectsByType<StrandShotCamera>(FindObjectsSortMode.None)) if (other != shot && other.IsMain) hasMain = true;
#else
            if (!hasMain) foreach (var other in Object.FindObjectsOfType<StrandShotCamera>()) if (other != shot && other.IsMain) hasMain = true;
#endif
            shot.IsMain = !hasMain;
            AddMainCamera();
            Selection.activeGameObject = go;
            return shot;
        }

        static Vector3 PivotOnGround()
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null) return Vector3.zero;
            var p = view.pivot;
            return new Vector3(p.x, 0, p.z);
        }
    }
}
