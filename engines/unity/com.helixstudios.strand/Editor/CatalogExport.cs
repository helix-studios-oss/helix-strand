#nullable enable
using System;
using System.IO;
using Strand.Catalog;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// After every script reload, writes the project's node catalog (core, Unity and every module)
    /// to Library/Strand/catalog.json, so tools such as the Strand MCP server see the nodes this
    /// project really has. The file is only rewritten when its content changes.
    /// </summary>
    [InitializeOnLoad]
    static class CatalogExport
    {
        /// <summary>Path of the exported catalog, relative to the project folder.</summary>
        public const string RelativeFile = "Library/Strand/catalog.json";

        static CatalogExport()
        {
            EditorApplication.delayCall += Write;
        }

        static void Write()
        {
            try
            {
                string file = System.IO.Path.GetFullPath(RelativeFile);
                string json = CatalogJson.Export(StrandCatalog.Current).ToString();
                if (File.Exists(file) && File.ReadAllText(file) == json) return;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
                File.WriteAllText(file, json);
            }
            catch (IOException e)
            {
                Debug.LogWarning("[Strand] Could not write " + RelativeFile + ": " + e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                Debug.LogWarning("[Strand] Could not write " + RelativeFile + ": " + e.Message);
            }
        }
    }
}
