#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Ragdoll
{
    /// <summary>The <c>ragdoll</c> module in Unity: adds its nodes and runs the Strand Ragdolls of Strand Characters.</summary>
    public sealed class RagdollModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => RagdollNodes.AddTo(catalog);

        public void SetUp(Host host) => RagdollService.Of(host).World = new UnityRagdollWorld();
    }
}
