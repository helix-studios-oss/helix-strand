#nullable enable
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Helpers for assets Strand loads from Resources folders while playing (Global Variables, and
    /// module definitions such as items and quests).
    /// </summary>
    public static class StrandResourceAssets
    {
        /// <summary>True when the asset path is inside a folder named Resources.</summary>
        public static bool IsInResources(string path) => ("/" + path.Replace('\\', '/')).Contains("/Resources/");

        /// <summary>Moves an asset into Assets/Resources/&lt;subfolder&gt; and pings it.</summary>
        public static void MoveToResources(Object asset, string subfolder)
        {
            string from = AssetDatabase.GetAssetPath(asset);
            string folder = EnsureFolder(subfolder);
            string to = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + System.IO.Path.GetFileName(from));
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[Strand] Could not move " + from + ": " + error);
            else EditorGUIUtility.PingObject(asset);
        }

        /// <summary>Asks where to save a new asset (starting in Assets/Resources/&lt;subfolder&gt;) and creates it. Null when cancelled.</summary>
        public static T? Create<T>(string subfolder, string defaultName, string message) where T : ScriptableObject
        {
            string folder = EnsureFolder(subfolder);
            string path = EditorUtility.SaveFilePanelInProject("New " + defaultName, defaultName, "asset", message, folder);
            if (string.IsNullOrEmpty(path)) return null;
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Makes Assets/Resources/&lt;subfolder&gt; if needed and returns its path.</summary>
        public static string EnsureFolder(string subfolder)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (string.IsNullOrEmpty(subfolder)) return "Assets/Resources";
            string folder = "Assets/Resources/" + subfolder;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Resources", subfolder);
            return folder;
        }
    }
}
