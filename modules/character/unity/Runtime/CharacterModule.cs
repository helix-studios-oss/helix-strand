#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// The <c>character</c> module in Unity: adds its nodes, moves every Strand Character through its slots,
    /// sends jumps, landings and footsteps to its Animation and Footsteps, and tells every module who the
    /// player is (<see cref="StrandPlayer"/>).
    /// </summary>
    public sealed class CharacterModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog)
        {
            CharacterNodes.AddTo(catalog);
            CharacterProps.AddTo(catalog);
        }

        public void SetUp(Host host)
        {
            var service = CharacterService.Of(host);
            service.World = new UnityCharacterWorld();
            service.Happened += (state, e) =>
            {
                var go = UnityCharacterWorld.GameObjectOf(state.Object);
                if (go != null && go.TryGetComponent<StrandCharacter>(out var c)) c.OnCharacterEvent(state, e);
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterPlayer() => StrandPlayer.Resolver = Player;

        /// <summary>The first enabled character the player controls.</summary>
        public static GameObject? Player()
        {
            foreach (var c in StrandCharacter.Active)
                if (c != null && c.PlayerControlled) return c.gameObject;
            return null;
        }
    }
}
