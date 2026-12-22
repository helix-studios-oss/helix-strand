#nullable enable
using Strand.Catalog;
using Strand.Modules.Shooter;
using Strand.Runtime;
using Strand.Unity;
using ShotVec = Strand.Modules.Shooter.Vec3;

namespace Strand.Modules.Destruction
{
    /// <summary>
    /// With the Shooter module installed: bullets and blasts wound the limbs of Strand Dismembers and damage Strand
    /// Destructibles. Blasts reach every limb near them, with less damage at the edge.
    /// </summary>
    public sealed class DestructionFromShots : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host)
        {
            var shooter = ShooterService.Of(host);
            var destruction = DestructionService.Of(host);
            shooter.Hit += (gun, hit) =>
            {
                if (hit.Object == null) return;
                var s = gun.Settings;
                bool blast = s.BlastRadius > 0;
                var point = V(hit.Point);
                double share = blast ? 1 - 0.5 * System.Math.Min(1, hit.Distance / s.BlastRadius) : 1;
                Vec3 direction;
                if (blast) direction = V(hit.Normal);
                else if (destruction.World.TryGetPosition(gun.Object, out var from) && (point - from).Length > 1e-4) direction = (point - from).Normalized;
                else direction = V(hit.Normal) * -1;
                var holder = shooter.World.HolderOf(gun.Object);
                destruction.Hit(hit.Object, point, direction, s.Damage * share, s.Force * share, blast, holder ?? gun.Object);
            };
        }

        static Vec3 V(ShotVec v) => new Vec3(v.X, v.Y, v.Z);
    }
}
