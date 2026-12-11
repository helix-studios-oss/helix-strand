#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;

namespace Strand.GodotEngine
{
    /// <summary>
    /// Adds nodes to the Godot catalog. Implement it in any class with a public parameterless
    /// constructor and Strand finds it automatically.
    /// </summary>
    public interface IStrandNodeProvider
    {
        void AddNodes(NodeCatalog catalog);
    }

    /// <summary>
    /// A node provider that also prepares each new Host, for modules with per-Host state (tweens,
    /// sounds, input). Called when the game starts, before any Event loads.
    /// </summary>
    public interface IStrandHostSetup
    {
        void SetUp(Runtime.Host host);
    }

    /// <summary>The catalog used in Godot: core nodes, Godot nodes and every <see cref="IStrandNodeProvider"/>.</summary>
    public static class StrandCatalog
    {
        public const string Engine = "godot";
        public const string Package = "strand-godot";
        public const string Version = "0.1.0-preview.1";

        static NodeCatalog? current;
        static List<IStrandHostSetup>? setups;

        public static NodeCatalog Current => current ??= Build();

        /// <summary>Forces the catalog to be rebuilt the next time it is used.</summary>
        public static void Reset()
        {
            current = null;
            setups = null;
        }

        /// <summary>Lets every module prepare a new Host (<see cref="IStrandHostSetup"/>).</summary>
        public static void SetUp(Runtime.Host host)
        {
            if (current == null || setups == null) current = Build();
            foreach (var setup in setups!)
            {
                try { setup.SetUp(host); }
                catch (Exception e) { GD.PushError($"[Strand] {setup.GetType().Name}: {e}"); }
            }
        }

        /// <summary>The catalog as JSON (strand.catalog/0), for editors, the MCP server and agents.</summary>
        public static string ExportJson()
        {
            var json = CatalogJson.Export(Current);
            var props = new List<KeyValuePair<string, Json.JsonValue>>
            {
                new KeyValuePair<string, Json.JsonValue>("format", Json.JsonValue.FromString("strand.catalog/0")),
                new KeyValuePair<string, Json.JsonValue>("engine", Json.JsonValue.FromString(Engine)),
                new KeyValuePair<string, Json.JsonValue>("package", Json.JsonValue.FromString(Package)),
                new KeyValuePair<string, Json.JsonValue>("version", Json.JsonValue.FromString(Version)),
            };
            foreach (var p in json.Properties)
                if (p.Key != "format" && p.Key != "engine" && p.Key != "package" && p.Key != "version") props.Add(p);
            return Json.JsonValue.FromObject(props).ToString() + "\n";
        }

        static NodeCatalog Build()
        {
            var catalog = NodeCatalog.CreateCore();
            GodotNodes.AddTo(catalog);
            var found = new List<IStrandHostSetup>();
            foreach (var provider in FindProviders())
            {
                try { provider.AddNodes(catalog); }
                catch (Exception e) { GD.PushError($"[Strand] {provider.GetType().Name}: {e}"); }
                if (provider is IStrandHostSetup setup) found.Add(setup);
            }
            setups = found;
            return catalog;
        }

        static IEnumerable<IStrandNodeProvider> FindProviders()
        {
            var providers = new List<IStrandNodeProvider>();
            var seen = new HashSet<Type>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || !References(assembly)) continue;
                Type?[] types;
                try { types = assembly.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types; }
                foreach (var type in types)
                {
                    if (type == null || type.IsAbstract || type.IsInterface || !typeof(IStrandNodeProvider).IsAssignableFrom(type)) continue;
                    if (type.GetConstructor(Type.EmptyTypes) == null || !seen.Add(type)) continue;
                    providers.Add((IStrandNodeProvider)Activator.CreateInstance(type)!);
                }
            }
            providers.Sort((a, b) => string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName));
            return providers;
        }

        /// <summary>Only the assembly with Strand in it, and those that reference it, can have providers.</summary>
        static bool References(System.Reflection.Assembly assembly)
        {
            var strand = typeof(IStrandNodeProvider).Assembly;
            if (assembly == strand) return true;
            string name = strand.GetName().Name ?? "";
            foreach (var reference in assembly.GetReferencedAssemblies())
                if (reference.Name == name) return true;
            return false;
        }
    }
}
