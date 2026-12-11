#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// The <c>traversal</c> module in Unity: adds its nodes and lets Strand Characters climb Strand
    /// Climbables, hang from Strand Ledges and ride Strand Zip Lines.
    /// </summary>
    public sealed class TraversalModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => TraversalNodes.AddTo(catalog);

        public void SetUp(Host host) => TraversalService.Of(host).World = new UnityTraversalWorld();
    }
}
