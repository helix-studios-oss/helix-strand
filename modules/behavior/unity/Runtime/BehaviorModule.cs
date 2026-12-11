#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Behavior
{
    /// <summary>
    /// The <c>behavior</c> module in Unity: adds its nodes and gives agents a Unity world (transforms,
    /// physics for sight lines, the NavMesh or a Character Controller to walk).
    /// </summary>
    public sealed class BehaviorModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => BehaviorNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            var service = BehaviorService.Of(host);
            service.World = new UnityBehaviorWorld();
            service.Random = new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
        }
    }
}
