#nullable enable
using System;
using System.Collections.Generic;
using Strand.Json;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>A module manifest (<c>strand-module.json</c>, format <c>strand.module/0</c>) or a registry entry.</summary>
    public sealed class StrandModuleInfo
    {
        public string Id = "";
        public string Name = "";
        public string Version = "";
        public string Summary = "";
        public string Description = "";
        public string Icon = "package";
        public string Color = "#A78BFA";
        public string Category = "";
        public string License = "";
        public string Repository = "";
        public string Docs = "";
        public string Status = "available";
        public bool BuiltIn;
        public bool Verified;
        public List<string> Authors = new List<string>();
        public List<string> Tags = new List<string>();
        /// <summary>Other modules it needs: module id to minimum version.</summary>
        public List<KeyValuePair<string, string>> Dependencies = new List<KeyValuePair<string, string>>();
        /// <summary>Unity install data: package name and git URL, for registry entries.</summary>
        public string UnityPackage = "";
        public string UnityGitUrl = "";
        public string MinStrand = "";
        /// <summary>Where the manifest was found, for installed modules.</summary>
        public string Path = "";

        public static StrandModuleInfo FromJson(JsonValue json, string path = "")
        {
            var m = new StrandModuleInfo
            {
                Id = json.GetString("id") ?? "",
                Name = json.GetString("name") ?? json.GetString("id") ?? "",
                Version = json.GetString("version") ?? "",
                Summary = json.GetString("summary") ?? "",
                Description = json.GetString("description") ?? "",
                Icon = json.GetString("icon") ?? "package",
                Color = json.GetString("color") ?? "#A78BFA",
                Category = json.GetString("category") ?? "",
                License = json.GetString("license") ?? "",
                Repository = json.GetString("repository") ?? "",
                Docs = json.GetString("docs") ?? "",
                Status = json.GetString("status") ?? "available",
                BuiltIn = json.GetBool("builtIn", false),
                Verified = json.GetBool("verified", false),
                Path = path,
            };
            if (json.TryGet("authors", out var authors)) foreach (var a in authors.Items) if (a.Kind == JsonKind.String) m.Authors.Add(a.AsString);
            if (json.TryGet("tags", out var tags)) foreach (var t in tags.Items) if (t.Kind == JsonKind.String) m.Tags.Add(t.AsString);
            if (json.TryGet("dependencies", out var dependencies))
                foreach (var d in dependencies.Properties)
                    m.Dependencies.Add(new KeyValuePair<string, string>(d.Key, d.Value.Kind == JsonKind.String ? d.Value.AsString : ""));
            if (json.TryGet("engines", out var engines) && engines.TryGet("unity", out var unity))
            {
                m.UnityPackage = unity.GetString("package") ?? "";
                m.UnityGitUrl = unity.GetString("git") ?? "";
                m.MinStrand = unity.GetString("minStrand") ?? "";
            }
            return m;
        }
    }

    /// <summary>The installed Strand modules: every <c>strand-module.json</c> in the project and its packages.</summary>
    public static class StrandModules
    {
        public const string ManifestName = "strand-module.json";

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static List<StrandModuleInfo>? installed;

        public static IReadOnlyList<StrandModuleInfo> Installed => installed ??= Scan();

        public static void Refresh() => installed = null;

        public static StrandModuleInfo? Find(string id)
        {
            foreach (var m in Installed) if (m.Id == id) return m;
            return null;
        }

        static List<StrandModuleInfo> Scan()
        {
            var list = new List<StrandModuleInfo>();
            var seen = new HashSet<string>();
            foreach (var guid in AssetDatabase.FindAssets("strand-module"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("/" + ManifestName, StringComparison.Ordinal)) continue;
                var text = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                if (text == null) continue;
                try
                {
                    var m = StrandModuleInfo.FromJson(JsonValue.Parse(text.text), path);
                    if (m.Id.Length > 0 && seen.Add(m.Id)) list.Add(m);
                }
                catch (Exception e) { Debug.LogWarning($"[Strand] Could not read {path}: {e.Message}"); }
            }
            list.Sort((a, b) =>
            {
                int order(StrandModuleInfo m) => m.Id == "core" ? 0 : m.Id == "unity" ? 1 : m.BuiltIn ? 2 : 3;
                int c = order(a).CompareTo(order(b));
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            });
            return list;
        }
    }

    /// <summary>Refreshes the module list when assets change (a module installed or removed).</summary>
    internal sealed class StrandModulesPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var list in new[] { imported, deleted, moved })
                foreach (var path in list)
                    if (path.EndsWith(StrandModules.ManifestName, StringComparison.Ordinal) || path.Contains("/StrandIcons/"))
                    {
                        StrandModules.Refresh();
                        StrandIcons.ClearCache();
                        return;
                    }
        }
    }
}
