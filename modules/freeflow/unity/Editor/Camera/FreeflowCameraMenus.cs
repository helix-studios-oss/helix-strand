#nullable enable
using Strand.Modules.Camera;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Freeflow.Editing
{
    /// <summary>"GameObject > Strand > Freeflow > Fight Shot": a Shot Camera of the Fight type, given to the selected Director.</summary>
    static class FreeflowCameraMenus
    {
        [MenuItem("GameObject/Strand/Freeflow/Fight Shot", false, 42)]
        static void FightShot(MenuCommand c)
        {
            var parent = c.context as GameObject;
            var go = new GameObject("Fight Shot");
            if (parent != null) go.transform.SetParent(parent.transform, false);
            var shot = go.AddComponent<StrandShotCamera>();
            shot.Use<ShotTypeFight>();
            Undo.RegisterCreatedObjectUndo(go, "Create Fight Shot");
            var director = parent != null ? parent.GetComponentInParent<StrandFreeflowDirector>() : null;
            if (director != null)
            {
                Undo.RecordObject(director, "Use Fight Shot");
                director.Camera.fightShot = go;
                EditorUtility.SetDirty(director);
            }
            Selection.activeGameObject = go;
        }
    }
}
