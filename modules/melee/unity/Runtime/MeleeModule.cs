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

        public void SetUp(Host host)
        {
            var melee = MeleeService.Of(host);
            melee.World = new UnityMeleeWorld();
            melee.Happened += (defender, what, attacker) =>
            {
                var m = UnityMeleeWorld.MeleeOf(defender);
                if (m == null) return;
                m.ShowDefense(what);
                if (what != MeleeEventKind.Blocked && what != MeleeEventKind.Parried && what != MeleeEventKind.GuardBroken) return;
                var at = m.transform.position + UnityEngine.Vector3.up * 1.2f + m.transform.forward * 0.4f;
                m.ShowGuard(what, at, m.transform.forward);
            };
            melee.Struck += s => UnityMeleeWorld.MeleeOf(s.Attacker)?.ShowStrike(
                new UnityEngine.Vector3((float)s.Point.X, (float)s.Point.Y, (float)s.Point.Z),
                new UnityEngine.Vector3((float)s.Direction.X, (float)s.Direction.Y, (float)s.Direction.Z));
        }
    }
}
