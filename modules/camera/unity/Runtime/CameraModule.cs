#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// The <c>camera</c> module in Unity: adds its nodes and lets the Strand Camera Brain show Strand Shots.
    /// </summary>
    public sealed class CameraModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => CameraNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            var service = CameraService.Of(host);
            service.World = new UnityCameraWorld(service);
        }
    }
}
