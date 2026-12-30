#nullable enable
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Where the demos live: one folder per module, with its scene on top and its assets (materials, prefabs, Global
    /// Variables) under it.
    /// <code>
    /// Assets/Strand Modules/
    ///   Character/   Character.unity, Materials
    ///   Quests/      Quests.unity, Materials, Resources
    /// </code>
    /// </summary>
    public static class DemoLayout
    {
        public const string Root = "Assets/Strand Modules";

        /// <summary>
        /// Moves the module demos made by earlier previews into the current layout. Moving keeps each asset's GUID, so
        /// scenes and prefabs keep their references. Only the old parent folder is deleted, once empty: when both the old
        /// and the new path exist, the old one stays and a warning names it.
        /// </summary>
        internal static void MoveOldLayout()
        {
            var moved = new List<string>();
            Move("Assets/Strand Demos", Root, moved);
            Move(Root + "/1 Basics", Root + "/Basics", moved);
            Move(Root + "/Scenes/1 Basics.unity", Root + "/Basics/Basics.unity", moved);
            foreach (var parent in new[] { Root + "/Modules", Root + "/By Module" })
            {
                if (!AssetDatabase.IsValidFolder(parent)) continue;
                foreach (var folder in AssetDatabase.GetSubFolders(parent)) Move(folder, Root + folder.Substring(parent.Length), moved);
                // The scenes of the modules were next to their folders, not in them.
                foreach (var scene in Directory.GetFiles(parent, "*.unity"))
                {
                    string name = Path.GetFileNameWithoutExtension(scene);
                    Move($"{parent}/{name}.unity", $"{Root}/{name}/{name}.unity", moved);
                }
                if (AssetDatabase.FindAssets("", new[] { parent }).Length == 0) AssetDatabase.DeleteAsset(parent);
            }
            if (moved.Count > 0) Debug.Log("[Strand] Demo files moved to the new layout:\n" + string.Join("\n", moved));
        }

        static void Move(string from, string to, List<string> moved)
        {
            if (!Exists(from)) return;
            if (Exists(to))
            {
                Debug.LogWarning($"[Strand] {from} is from an earlier Strand preview and is no longer used: {to} replaces it. Delete it when you no longer need it.");
                return;
            }
            StrandMenus.EnsureFolder(to.Substring(0, to.LastIndexOf('/')));
            string error = AssetDatabase.MoveAsset(from, to);
            if (string.IsNullOrEmpty(error)) moved.Add($"{from} → {to}");
            else Debug.LogWarning($"[Strand] Could not move {from} to {to}: {error}");
        }

        static bool Exists(string path) => AssetDatabase.IsValidFolder(path) || AssetDatabase.LoadMainAssetAtPath(path) != null;
    }
}
