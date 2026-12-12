#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Interaction
{
    /// <summary>
    /// The <c>interaction</c> module in Unity: adds its nodes and lets Strand Characters with a Strand Interactor
    /// use Strand Interactives.
    /// </summary>
    public sealed class InteractionModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => InteractionNodes.AddTo(catalog);

        public void SetUp(Host host) => InteractionService.Of(host).World = new UnityInteractionWorld();
    }
}
