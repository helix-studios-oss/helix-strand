#nullable enable
using Strand.Modules.Character;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Ragdoll.Editing
{
    /// <summary>Component > Strand > Ragdoll is enough on a character; this adds it to the selected Strand Characters at once.</summary>
    static class RagdollMenus
    {
        [MenuItem("GameObject/Strand/Character/Add Ragdoll", false, 30)]
        static void Add()
        {
            foreach (var go in Selection.gameObjects)
                if (go.GetComponent<StrandCharacter>() != null && go.GetComponent<StrandRagdoll>() == null)
                    Undo.AddComponent<StrandRagdoll>(go);
        }

        [MenuItem("GameObject/Strand/Character/Add Ragdoll", true)]
        static bool CanAdd()
        {
            foreach (var go in Selection.gameObjects)
                if (go.GetComponent<StrandCharacter>() != null && go.GetComponent<StrandRagdoll>() == null) return true;
            return false;
        }
    }
}
