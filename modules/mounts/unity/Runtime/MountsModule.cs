#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Mounts
{
    /// <summary>The <c>mounts</c> module in Unity: adds its nodes and drives Strand Mounts and their Strand Riders.</summary>
    public sealed class MountsModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => MountsNodes.AddTo(catalog);

        public void SetUp(Host host) => MountsService.Of(host).World = new UnityMountsWorld();
    }
}
