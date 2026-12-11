#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Shooter
{
    /// <summary>The <c>shooter</c> module in Unity: adds its nodes and fires every Strand Gun with Unity physics.</summary>
    public sealed class ShooterModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => ShooterNodes.AddTo(catalog);

        public void SetUp(Host host) => ShooterService.Of(host).World = new UnityShooterWorld();
    }
}
