#nullable enable
using System;
using System.IO;
using Strand.Catalog;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>Strand menu items: modules, docs, Global Variables, catalog export and "GameObject > Strand". Demos: StrandDemos.</summary>
    public static class StrandMenus
    {
        [MenuItem("GameObject/Strand/Strand Event", false, 10)]
        static void CreateEventObject(MenuCommand command)
        {
            var go = new GameObject("Strand Event");
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            go.AddComponent<StrandEvent>();
            Undo.RegisterCreatedObjectUndo(go, "Create Strand Event");
            Selection.activeObject = go;
        }

        [MenuItem("Tools/Strand/Help/Guide as Markdown (Español)", false, 43)]
        static void OpenGuideEs() => OpenDoc("guide.es.md");

        [MenuItem("Tools/Strand/Help/Guide as Markdown (English)", false, 44)]
        static void OpenGuideEn() => OpenDoc("guide.md");

        [MenuItem("Tools/Strand/Help/Quick Start (Español)", false, 45)]
        static void OpenTutorialEs() => OpenDoc("tutorial.es.md");

        [MenuItem("Tools/Strand/Help/Quick Start (English)", false, 46)]
        static void OpenTutorialEn() => OpenDoc("tutorial.md");

        [MenuItem("Tools/Strand/Help/Demos and Tours (Español)", false, 47)]
        static void OpenDemosEs() => OpenDoc("demos.es.md");

        [MenuItem("Tools/Strand/Help/Demos and Tours (English)", false, 48)]
        static void OpenDemosEn() => OpenDoc("demos.md");

        [MenuItem("Tools/Strand/Help/Module Registry (Español)", false, 40)]
        static void OpenRegistryDocEs() => OpenDoc("registry.es.md");

        [MenuItem("Tools/Strand/Help/Module Registry (English)", false, 41)]
        static void OpenRegistryDoc() => OpenDoc("registry.md");

        [MenuItem("Tools/Strand/Help/Writing Modules", false, 42)]
        static void OpenAuthoringDoc() => OpenDoc("module-authoring.md");

        internal static void OpenDoc(string file)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StrandMenus).Assembly);
            string path = info != null ? Path.Combine(info.resolvedPath, "Documentation~", file) : "";
            if (File.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
            else Debug.LogWarning("[Strand] Document not found at " + path);
        }

        [MenuItem("Tools/Strand/Create Global Variables", false, 30)]
        internal static void CreateGlobals()
        {
            EnsureFolder("Assets/Resources");
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Resources/Global Variables.asset");
            var asset = ScriptableObject.CreateInstance<StrandGlobalVariables>();
            AssetDatabase.CreateAsset(asset, path);
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        [MenuItem("Tools/Strand/Export Node Catalog (JSON)…", false, 40)]
        static void ExportCatalog()
        {
            string path = EditorUtility.SaveFilePanel("Export the Strand node catalog", "", "strand-catalog.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, CatalogJson.Export(StrandCatalog.Current).ToString());
            Debug.Log("[Strand] Catalog exported to " + path);
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
