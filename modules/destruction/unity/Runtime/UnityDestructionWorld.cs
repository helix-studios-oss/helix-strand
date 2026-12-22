#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Stats;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Destruction
{
    /// <summary>The <c>destruction</c> module in Unity: adds its nodes and runs Strand Dismembers and Strand Destructibles.</summary>
    public sealed class DestructionModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => DestructionNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            DestructionService.Of(host).World = new UnityDestructionWorld(host);
            host.Ticked += _ => DestructionEffects.Tick();
        }
    }

    /// <summary>The Destruction module's world in Unity: Strand Dismember characters, Strand Destructible objects, physics.</summary>
    public sealed class UnityDestructionWorld : IDestructionWorld
    {
        readonly Host host;

        public UnityDestructionWorld(Host host) => this.host = host;

        public static Vector3 V(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        public static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);

        static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        static StrandDismember? Dismember(object? obj)
        {
            var go = GameObjectOf(obj);
            var d = go != null ? go.GetComponentInParent<StrandDismember>() : null;
            return d != null && d.isActiveAndEnabled ? d : null;
        }

        static StrandDestructible? Destructible(object? obj)
        {
            var go = GameObjectOf(obj);
            var d = go != null ? go.GetComponentInParent<StrandDestructible>() : null;
            return d != null && d.isActiveAndEnabled ? d : null;
        }

        public object? BodyOf(object obj) => Dismember(obj)?.gameObject;
        public object? DestructibleOf(object obj) => Destructible(obj)?.gameObject;
        public DismemberRules RulesOf(object body) => Dismember(body)?.Rules() ?? new DismemberRules { When = SeverWhen.Never };
        public DestructibleRules RulesOfDestructible(object destructible) => Destructible(destructible)?.Rules() ?? new DestructibleRules();

        public bool TryGetPosition(object obj, out Vec3 position)
        {
            var go = GameObjectOf(obj);
            position = go != null ? P(go.transform.position) : Vec3.Zero;
            return go != null;
        }

        public Limb? LimbAt(object body, Vec3 point, Limbs among, bool sweep) => Dismember(body)?.Cutter?.LimbAt(V(point), among, sweep);

        public bool Sever(object body, Limb root, Limbs cut, Vec3 direction, double force) =>
            Dismember(body)?.Cutter?.Sever(root, cut, V(direction), (float)force) == true;

        public void Mend(object body) => Dismember(body)?.Cutter?.Mend();

        public void Shatter(object destructible, Vec3? point, Vec3 direction, double force, Vec3? slice)
        {
            var d = Destructible(destructible);
            if (d == null) return;
            var middle = d.Middle();
            d.Shatter(point is Vec3 p ? V(p) : middle, V(direction), (float)force, slice is Vec3 n ? V(n) : (Vector3?)null);
            if (d.Explosion.enabled) Explode(d, middle);
        }

        public bool Chip(object destructible, Vec3? point, Vec3 direction, double force, double left)
        {
            var d = Destructible(destructible);
            return d == null || d.Chip(point is Vec3 p ? V(p) : d.Middle(), V(direction), (float)force, (float)left);
        }

        public void Rebuild(object destructible) => Destructible(destructible)?.Rebuild();

        /// <summary>
        /// The blast of an explosive: health damage (Strand Stats), damage to destructibles and limbs (half at the edge), and
        /// a push on every loose Rigidbody it reaches. Explosives it breaks blow up too.
        /// </summary>
        void Explode(StrandDestructible d, Vector3 center)
        {
            var e = d.Explosion;
            if (e.effect != null) Object.Destroy(Object.Instantiate(e.effect, center, Quaternion.identity), 10f);
            else DestructionEffects.Blast(center, e.radius);
            var nearest = new Dictionary<GameObject, (Vector3 Point, float Distance)>();
            var loose = new HashSet<Rigidbody>();
            foreach (var c in Physics.OverlapSphere(center, e.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(d.transform)) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) loose.Add(c.attachedRigidbody);
                var owner = Owner(c);
                if (owner == null) continue;
                bool exact = c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider m && m.convex);
                var point = exact ? c.ClosestPoint(center) : c.bounds.ClosestPoint(center);
                float distance = Vector3.Distance(point, center);
                if (!nearest.TryGetValue(owner, out var known) || distance < known.Distance) nearest[owner] = (point, distance);
            }
            var stats = StatsService.Of(host);
            var service = DestructionService.Of(host);
            foreach (var pair in nearest)
            {
                var (point, distance) = pair.Value;
                float share = 1f - 0.5f * Mathf.Min(1f, distance / e.radius);
                var away = point - center;
                away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.up;
                if (pair.Key == null) continue;
                if (pair.Key.TryGetComponent<StrandStats>(out _)) stats.Damage(pair.Key, e.damage * share, "explosion", d.gameObject);
                service.Hit(pair.Key, P(point), P(away), e.damage * share, e.force * share, true, d.gameObject);
            }
            foreach (var body in loose)
                if (body != null && !body.isKinematic) body.AddExplosionForce(e.force, center, e.radius, 0.6f, ForceMode.VelocityChange);
        }

        /// <summary>What a blast hurts through a collider: the Strand Stats, Destructible or Dismember above it.</summary>
        static GameObject? Owner(Collider c)
        {
            var stats = c.GetComponentInParent<StrandStats>();
            if (stats != null) return stats.gameObject;
            var destructible = c.GetComponentInParent<StrandDestructible>();
            if (destructible != null) return destructible.gameObject;
            var body = c.GetComponentInParent<StrandDismember>();
            return body != null ? body.gameObject : null;
        }
    }
}
