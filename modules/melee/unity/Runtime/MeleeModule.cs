#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Melee
{
    /// <summary>The <c>melee</c> module in Unity: adds its nodes and runs every Strand Melee with Unity physics.</summary>
    public sealed class MeleeModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => MeleeNodes.AddTo(catalog);

        public void SetUp(Host host) => MeleeService.Of(host).World = new UnityMeleeWorld();
    }
}
