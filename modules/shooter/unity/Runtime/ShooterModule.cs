#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;

namespace Strand.Modules.Shooter
{
    /// <summary>The <c>shooter</c> module in Unity: adds its nodes and fires every Strand Gun with Unity physics.</summary>
    public sealed class ShooterModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog)
        {
            ShooterNodes.AddTo(catalog);
            ShooterUnityNodes.AddTo(catalog);
        }

        public void SetUp(Host host)
        {
            var world = new UnityShooterWorld();
            var shooter = ShooterService.Of(host);
            shooter.World = world;
            shooter.ReloadStarted += world.ShowReload;
            shooter.DryFired += world.ShowEmpty;
            shooter.Jammed += world.ShowJam;
            shooter.QuickReloaded += world.ShowQuickReload;
            host.Ticked += dt =>
            {
                world.Tick();
                world.Streams(shooter, dt);
            };
        }
    }
}
