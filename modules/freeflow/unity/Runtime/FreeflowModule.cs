#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Freeflow
{
    /// <summary>The <c>freeflow</c> module in Unity: adds its nodes and runs the fights of Strand Freeflow Directors.</summary>
    public sealed class FreeflowModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => FreeflowNodes.AddTo(catalog);

        public void SetUp(Host host) => FreeflowService.Of(host).World = new UnityFreeflowWorld();
    }
}
