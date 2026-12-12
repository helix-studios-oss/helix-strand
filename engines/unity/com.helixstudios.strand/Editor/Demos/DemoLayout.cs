#nullable enable
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Where the demos live. Every scene is in one Scenes folder; each demo keeps its assets
    /// (audio, materials, prefabs, Global Variables) in a numbered folder next to it:
    /// <code>
    /// Assets/Strand Demos/
    ///   1 Basics/         Audio, Materials, Resources
    ///   2 Intermediate/   Audio, Resources
    ///   3 Advanced/       Audio, Materials, Prefabs, Resources
    ///   Scenes/           1 Basics, 2 Intermediate - Trivia Rush, 3 Advanced - Nebula Run
    /// </code>
    /// </summary>
    public static class DemoLayout
    {
        public const string Root = "Assets/Strand Demos";
        public const string Scenes = Root + "/Scenes";

        /// <summary>Paths used by earlier previews and where they go now, in order: folders first, then the files inside them.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly (string From, string To)[] Moves =
        {
            ("Assets/Strand Demo", Root + "/1 Basics"),
            (Root + "/Basics", Root + "/1 Basics"),
            (Root + "/Intermediate", Root + "/2 Intermediate"),
            (Root + "/Advanced", Root + "/3 Advanced"),
            (Root + "/1 Basics/Strand Basic Demo.unity", Scenes + "/1 Basics.unity"),
            (Root + "/1 Basics/Strand Basics.unity", Scenes + "/1 Basics.unity"),
            (Root + "/2 Intermediate/Strand Trivia.unity", Scenes + "/2 Intermediate - Trivia Rush.unity"),
            (Root + "/3 Advanced/Strand Nebula Run.unity", Scenes + "/3 Advanced - Nebula Run.unity"),
            (Root + "/1 Basics/Resources/Strand Demo Globals.asset", Root + "/1 Basics/Resources/Basics Globals.asset"),
            (Root + "/2 Intermediate/Resources/Trivia Globals.asset", Root + "/2 Intermediate/Resources/Trivia Rush Globals.asset"),
            (Root + "/3 Advanced/Resources/Shooter Globals.asset", Root + "/3 Advanced/Resources/Nebula Run Globals.asset"),
        };

        /// <summary>
        /// Moves demo assets made by earlier previews into the current layout. Moving keeps each
        /// asset's GUID, so scenes and prefabs keep their references. Nothing is deleted: when
        /// both the old and the new path exist, the old one stays and a warning names it.
        /// </summary>
        internal static void MoveOldLayout()
        {
            var moved = new List<string>();
            foreach (var (from, to) in Moves)
            {
                if (!Exists(from)) continue;
                if (Exists(to))
                {
                    Debug.LogWarning($"[Strand] {from} is from an earlier Strand preview and is no longer used: {to} replaces it. Delete it when you no longer need it.");
                    continue;
                }
                StrandMenus.EnsureFolder(to.Substring(0, to.LastIndexOf('/')));
                string error = AssetDatabase.MoveAsset(from, to);
                if (string.IsNullOrEmpty(error)) moved.Add($"{from} → {to}");
                else Debug.LogWarning($"[Strand] Could not move {from} to {to}: {error}");
            }
            if (moved.Count > 0) Debug.Log("[Strand] Demo files moved to the new layout:\n" + string.Join("\n", moved));
        }

        static bool Exists(string path) => AssetDatabase.IsValidFolder(path) || AssetDatabase.LoadMainAssetAtPath(path) != null;
    }
}
