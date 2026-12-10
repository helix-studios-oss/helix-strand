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

    /// <summary>The catalog used in Unity: core nodes, Unity nodes and every <see cref="IStrandNodeProvider"/>.</summary>
    public static class StrandCatalog
    {
        static NodeCatalog? current;

        public static NodeCatalog Current => current ??= Build();

        /// <summary>Forces the catalog to be rebuilt the next time it is used.</summary>
        public static void Reset() => current = null;

        static NodeCatalog Build()
        {
            var catalog = NodeCatalog.CreateCore();
            UnityNodes.AddTo(catalog);
            foreach (var provider in FindProviders())
            {
                try { provider.AddNodes(catalog); }
                catch (Exception e) { Debug.LogException(e); }
            }
            return catalog;
        }

        static IEnumerable<IStrandNodeProvider> FindProviders()
        {
            var providers = new List<IStrandNodeProvider>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null)!; }
                foreach (var type in types)
                {
                    if (type.IsAbstract || type.IsInterface || !typeof(IStrandNodeProvider).IsAssignableFrom(type)) continue;
                    if (type.GetConstructor(Type.EmptyTypes) == null) continue;
                    providers.Add((IStrandNodeProvider)Activator.CreateInstance(type));
                }
            }
            providers.Sort((a, b) => string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName));
            return providers;
        }
    }
}
