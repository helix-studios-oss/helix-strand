#nullable enable
using Strand.Catalog;
using Strand.Modules.Save;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// The <c>stats</c> module in Unity: adds its nodes, reads each object's Strand Stats and saves stats
    /// of objects with a Save State.
    /// </summary>
    public sealed class StatsModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => StatsNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            StatsService.Of(host).World = new UnityStatsWorld();
            StrandSaveSystem.RegisterObjectPart("stats",
                go =>
                {
                    var h = StrandRunner.Host;
                    if (h == null) return null;
                    var service = StatsService.Of(h);
                    return service.TryGetBlock(go, out var block) ? service.Write(block) : null;
                },
                (go, data) =>
                {
                    var service = StatsService.Of(StrandRunner.EnsureHost());
                    if (service.TryGetBlock(go, out var block)) service.Read(block, data);
                    else Debug.LogWarning($"[Strand] {go.name}: the save has stats but it has no Strand Stats.", go);
                });
        }
    }
}
