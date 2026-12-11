using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Strand.Stage.Modules;

namespace Strand.Stage
{
    /// <summary>
    /// A module of nodes for Stage worlds: it adds its nodes to the catalog and prepares each new
    /// world (services, per-frame work on <see cref="Runtime.Host.Ticked"/>).
    /// </summary>
    public interface IStageModule
    {
        void AddNodes(NodeCatalog catalog);
        void SetUp(StageWorld world);
    }

    /// <summary>The catalog of Stage worlds: core nodes, <c>stage</c> nodes and modules.</summary>
    public static class StageCatalog
    {
        public const string Engine = "stage";
        public const string Package = "strand-stage";
        public const string Version = "0.1.0-preview.1";

        /// <summary>Tween, Input, Audio and Save, with the same node ids and parameters as in Unity and Godot.</summary>
        public static IReadOnlyList<IStageModule> BuiltInModules() => new IStageModule[]
        {
            new TweenModule(), new InputModule(), new AudioModule(), new SaveModule(),
        };

        public static NodeCatalog Create(IEnumerable<IStageModule>? modules = null)
        {
            var catalog = NodeCatalog.CreateCore();
            StageNodes.AddTo(catalog);
            foreach (var module in modules ?? BuiltInModules()) module.AddNodes(catalog);
            return catalog;
        }

        /// <summary>The catalog as JSON (strand.catalog/0), for editors, the MCP server and agents.</summary>
        public static string ExportJson(NodeCatalog? catalog = null)
        {
            var json = CatalogJson.Export(catalog ?? Create());
            var props = new List<KeyValuePair<string, JsonValue>>
            {
                new KeyValuePair<string, JsonValue>("format", JsonValue.FromString("strand.catalog/0")),
                new KeyValuePair<string, JsonValue>("engine", JsonValue.FromString(Engine)),
                new KeyValuePair<string, JsonValue>("package", JsonValue.FromString(Package)),
                new KeyValuePair<string, JsonValue>("version", JsonValue.FromString(Version)),
            };
            foreach (var p in json.Properties)
                if (p.Key != "format" && p.Key != "engine" && p.Key != "package" && p.Key != "version") props.Add(p);
            return JsonValue.FromObject(props).ToString() + "\n";
        }
    }
}
