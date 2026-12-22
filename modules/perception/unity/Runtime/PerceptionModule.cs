#nullable enable
using Strand.Catalog;
using Strand.Json;
using Strand.Modules.Save;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// The <c>perception</c> module in Unity: adds its nodes, gives guards a Unity world (lights, walls, din,
    /// camouflage, characters) and saves the evidence of objects with a Save State.
    /// </summary>
    public sealed class PerceptionModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => PerceptionNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            PerceptionService.Of(host).World = new UnityPerceptionWorld();
            StrandSaveSystem.RegisterObjectPart("evidence",
                go =>
                {
                    var h = StrandRunner.Host;
                    return h != null && PerceptionService.Of(h).TryGetEvidence(go, out var e) ? JsonValue.FromBool(e.Tampered) : null;
                },
                (go, data) =>
                {
                    if (go.GetComponent<StrandEvidence>() == null) Debug.LogWarning($"[Strand] {go.name}: the save has evidence but it has no Strand Evidence.", go);
                    else PerceptionService.Of(StrandRunner.EnsureHost()).Load(go, data.Kind == JsonKind.Bool && data.AsBool);
                });
        }
    }
}
