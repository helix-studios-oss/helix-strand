#nullable enable
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>An Event of a demo: the object that holds it, its references and its document.</summary>
    public sealed class DemoEvent
    {
        public string Object = "";
        /// <summary>Scene objects by name, or assets as "@path" relative to the demo folder.</summary>
        public readonly List<string> References = new List<string>();
        public string Document = "";
    }

    /// <summary>
    /// Reads the Event documents of a demo from <c>Editor/Demos/Data/&lt;demo&gt;.json</c>
    /// (format <c>strand.demo/0</c>) and attaches them to the objects of a scene being built.
    /// </summary>
    public static class DemoData
    {
        public const string Folder = "Packages/com.helixstudios.strand/Editor/Demos/Data/";

        public static List<DemoEvent> Load(string file) => LoadAt(Folder + file);

        /// <summary>Reads a strand.demo/0 file by asset path, such as Packages/&lt;module&gt;/Editor/Demo/Data/demo.json.</summary>
        public static List<DemoEvent> LoadAt(string assetPath)
        {
            var result = new List<DemoEvent>();
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            if (asset == null)
            {
                Debug.LogWarning("[Strand] Demo data not found: " + assetPath);
                return result;
            }
            if (!(JsonModel.Parse(asset.text) is JObject root) || !(root.Get("events") is List<object?> events)) return result;
            foreach (var item in events)
            {
                if (!(item is JObject e) || !(e.Get("document") is JObject document)) continue;
                var demoEvent = new DemoEvent { Object = e.Str("object") ?? "", Document = JsonModel.Write(document) };
                if (e.Get("references") is List<object?> refs)
                    foreach (var r in refs) demoEvent.References.Add(r as string ?? "");
                result.Add(demoEvent);
            }
            return result;
        }

        /// <summary>Adds the Events whose object is accepted by <paramref name="which"/>.</summary>
        public static void Attach(IEnumerable<DemoEvent> events, Func<string, GameObject?> findObject, string demoFolder, Func<string, bool>? which = null)
        {
            foreach (var e in events)
            {
                if (which != null && !which(e.Object)) continue;
                var go = findObject(e.Object);
                if (go == null)
                {
                    Debug.LogWarning("[Strand] Demo object not found: " + e.Object);
                    continue;
                }
                var references = new UnityEngine.Object?[e.References.Count];
                for (int i = 0; i < references.Length; i++)
                {
                    string name = e.References[i];
                    references[i] = name.StartsWith("@", StringComparison.Ordinal)
                        ? AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(demoFolder + "/" + name.Substring(1))
                        : findObject(name);
                    if (references[i] == null) Debug.LogWarning($"[Strand] Demo reference not found: {name} (in {e.Object})");
                }
                DemoBuilder.AddEvent(go, e.Document, references);
            }
        }
    }
}
