#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Locomotion
{
    /// <summary>
    /// The <c>locomotion</c> module in Unity: adds its nodes and gives Strand Characters with a Strand
    /// Locomotion their gaits, rotation modes, aiming and overlays.
    /// </summary>
    public sealed class LocomotionModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => LocomotionNodes.AddTo(catalog);

        public void SetUp(Host host) => LocomotionService.Of(host).World = new UnityLocomotionWorld();
    }
}
