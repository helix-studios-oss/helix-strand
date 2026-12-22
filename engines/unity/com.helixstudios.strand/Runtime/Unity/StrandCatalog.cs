#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// Adds nodes to the Unity catalog. Implement it in any assembly (with a public parameterless
    /// constructor) and Strand finds it automatically.
    /// </summary>
    public interface IStrandNodeProvider
    {
        void AddNodes(NodeCatalog catalog);
    }

    /// <summary>
    /// A node provider that also prepares each new Host, for modules with per-Host state: an
    /// inventory connects its item assets and its window there. Called when Play mode starts.
    /// </summary>
    public interface IStrandHostSetup
    {
        void SetUp(Runtime.Host host);
    }

    /// <summary>The catalog used in Unity: core nodes, Unity nodes and every <see cref="IStrandNodeProvider"/>.</summary>
    public static class StrandCatalog
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static NodeCatalog? current;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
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
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        static NodeCatalog Build()
        {
            var catalog = NodeCatalog.CreateCore();
            // The Unity preview exposes the data extension alongside the portable core.
            global::Strand.Nodes.DataNodes.AddTo(catalog);
            UnityNodes.AddTo(catalog);
            var found = new List<IStrandHostSetup>();
            foreach (var provider in FindProviders())
            {
                try { provider.AddNodes(catalog); }
                catch (Exception e) { Debug.LogException(e); }
                if (provider is IStrandHostSetup setup) found.Add(setup);
            }
            setups = found;
            return catalog;
        }

        static IEnumerable<IStrandNodeProvider> FindProviders()
        {
            var providers = new List<IStrandNodeProvider>();
            foreach (var type in CandidateTypes())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(IStrandNodeProvider).IsAssignableFrom(type)) continue;
                if (type.GetConstructor(Type.EmptyTypes) == null) continue;
                providers.Add((IStrandNodeProvider)Activator.CreateInstance(type));
            }
            providers.Sort((a, b) => string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName));
            return providers;
        }

        static IEnumerable<Type> CandidateTypes()
        {
#if UNITY_EDITOR
            // The Editor keeps an index of types; scanning AppDomain assemblies there can touch unloaded ones.
            return UnityEditor.TypeCache.GetTypesDerivedFrom<IStrandNodeProvider>();
#else
            var types = new List<Type>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { types.AddRange(assembly.GetTypes()); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types.AddRange(Array.FindAll(e.Types, t => t != null)!); }
            }
            return types;
#endif
        }
    }
}
