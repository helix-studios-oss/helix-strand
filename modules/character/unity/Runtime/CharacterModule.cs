#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Character
{
    /// <summary>
    /// The <c>character</c> module in Unity: adds its nodes and moves every Strand Character with its
    /// Character Controller, reading the player's input with the Input module's bindings.
    /// </summary>
    public sealed class CharacterModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => CharacterNodes.AddTo(catalog);

        public void SetUp(Host host) => CharacterService.Of(host).World = new UnityCharacterWorld();
    }
}
