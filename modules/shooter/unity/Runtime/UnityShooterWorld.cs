#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Modules.Stats;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// Guns in Unity: Strand Gun components, physics raycasts and overlaps, Rigidbody pushes, and simple
    /// visuals (tracer lines, bullets in flight).
    /// </summary>
    public sealed class UnityShooterWorld : IShooterWorld
    {
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] overlaps = new Collider[64];
        readonly Dictionary<int, GameObject> bullets = new Dictionary<int, GameObject>();
        Material? tracerMaterial;

        static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        static StrandGun? GunOf(object? obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.TryGetComponent<StrandGun>(out var g) ? g : null;
        }

        StrandGun Require(object obj) => GunOf(obj) ?? throw new InvalidOperationException("not a gun");

        static Vector3 V(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);

        public bool IsGun(object obj) => GunOf(obj) != null;

        public IEnumerable<object> PlayerGuns
        {
            get
            {
                foreach (var g in StrandGun.Active)
                    if (g != null && g.PlayerControlled && g.isActiveAndEnabled) yield return g.gameObject;
            }
        }

        public GunSettings SettingsOf(object gun) => Require(gun).Settings;

        public object? HolderOf(object gun) => GunOf(gun)?.Holder;

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        /// <summary>The object a collider belongs to for damage: the nearest Strand Stats, else its Rigidbody, else itself.</summary>
        static GameObject Owner(Collider c)
        {
            var stats = c.GetComponentInParent<StrandStats>();
            if (stats != null) return stats.gameObject;
            return c.attachedRigidbody != null ? c.attachedRigidbody.gameObject : c.gameObject;
        }

        static bool IsPartOf(Collider c, GameObject? holder) => holder != null && c.transform.IsChildOf(holder.transform);

        public bool TryAim(object gun, out Vec3 origin, out Vec3 direction)
        {
            var g = Require(gun);
            var muzzle = g.Muzzle;
            origin = P(muzzle.position);
            direction = P(muzzle.forward);
            if (!g.PlayerControlled || g.Aim == GunAim.Muzzle) return true;
            var cam = Camera.main;
            if (cam == null) return true;
            var holder = g.Holder;
            float range = (float)Math.Max(1, g.Settings.Range);
            Vector3 target;
            if (g.Aim == GunAim.Camera)
            {
                var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                target = FirstHit(ray, range + 50f, g.HitLayers, holder, out var hit) ? hit.point : ray.GetPoint(range);
            }
            else
            {
                var ray = cam.ScreenPointToRay(InputBinding.PointerPosition());
                if (FirstHit(ray, 500f, g.HitLayers, holder, out var hit) && hit.collider.GetComponentInParent<StrandStats>() is { } stats)
                    target = AimPointOf(stats.gameObject);
                else
                {
                    // The point under the cursor at the muzzle's height.
                    var plane = new Plane(Vector3.up, muzzle.position);
                    target = plane.Raycast(ray, out float enter) ? ray.GetPoint(enter) : muzzle.position + muzzle.forward;
                }
            }
            var d = target - muzzle.position;
            if (d.sqrMagnitude > 1e-6f) direction = P(d.normalized);
            return true;
        }

        bool FirstHit(Ray ray, float distance, LayerMask mask, GameObject? ignore, out RaycastHit best)
        {
            int n = Physics.RaycastNonAlloc(ray, hits, distance, mask, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (IsPartOf(hits[i].collider, ignore) || hits[i].distance >= bestDistance) continue;
                best = hits[i];
                bestDistance = hits[i].distance;
            }
            return !float.IsPositiveInfinity(bestDistance);
        }

        static Vector3 AimPointOf(GameObject go)
        {
            if (go.TryGetComponent<CharacterController>(out var cc)) return go.transform.TransformPoint(cc.center);
            var collider = go.GetComponentInChildren<Collider>();
            if (collider != null) return collider.bounds.center;
            var renderer = go.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.center : go.transform.position;
        }

        public bool TryGetAimPoint(object obj, out Vec3 point)
        {
            var go = GameObjectOf(obj);
            point = go != null ? P(AimPointOf(go)) : Vec3.Zero;
            return go != null;
        }

        public bool Cast(object gun, Vec3 from, Vec3 to, out ShotHit hit)
        {
            var a = V(from);
            var d = V(to) - a;
            float length = d.magnitude;
            hit = default;
            if (length < 1e-5f) return false;
            var g = GunOf(gun);
            var mask = g != null ? g.HitLayers : (LayerMask)Physics.DefaultRaycastLayers;
            if (!FirstHit(new Ray(a, d / length), length, mask, g != null ? g.Holder : null, out var best)) return false;
            hit = new ShotHit(Owner(best.collider), P(best.point), P(best.normal), best.distance);
            return true;
        }

        public IEnumerable<ShotHit> Overlap(Vec3 center, double radius)
        {
            var c = V(center);
            int n = Physics.OverlapSphereNonAlloc(c, (float)radius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var seen = new Dictionary<GameObject, ShotHit>();
            for (int i = 0; i < n; i++)
            {
                var owner = Owner(overlaps[i]);
                var closest = overlaps[i] is MeshCollider { convex: false } ? overlaps[i].bounds.ClosestPoint(c) : overlaps[i].ClosestPoint(c);
                double distance = Vector3.Distance(closest, c);
                if (!seen.TryGetValue(owner, out var known) || distance < known.Distance)
                    seen[owner] = new ShotHit(owner, P(closest), P((closest - c).normalized), distance);
            }
            return seen.Values;
        }

        public bool TryReadInput(object gun, out GunInput input)
        {
            var g = GunOf(gun);
            if (g == null || !g.PlayerControlled) { input = GunInput.None; return false; }
            input = new GunInput(!string.IsNullOrEmpty(g.FireInput) && InputBinding.IsHeld(g.FireInput),
                !string.IsNullOrEmpty(g.ReloadInput) && InputBinding.IsHeld(g.ReloadInput));
            return true;
        }

        public void Push(object obj, Vec3 point, Vec3 impulse)
        {
            var go = GameObjectOf(obj);
            if (go == null) return;
            var body = go.GetComponentInParent<Rigidbody>();
            if (body != null && !body.isKinematic) body.AddForceAtPosition(V(impulse), V(point), ForceMode.Impulse);
        }

        public void ShowShot(object gun, Vec3 from, Vec3 to, bool hit)
        {
            var g = GunOf(gun);
            if (g == null || !g.Tracers) return;
            var line = new GameObject("Tracer").AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, V(from));
            line.SetPosition(1, V(to));
            line.startWidth = 0.04f;
            line.endWidth = 0.015f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.sharedMaterial = TracerMaterial();
            line.startColor = g.TracerColor;
            line.endColor = new Color(g.TracerColor.r, g.TracerColor.g, g.TracerColor.b, 0.2f);
            UnityEngine.Object.Destroy(line.gameObject, 0.05f);
        }

        Material TracerMaterial()
        {
            if (tracerMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                tracerMaterial = new Material(shader);
            }
            return tracerMaterial;
        }

        public void ShowProjectile(int id, object gun, Vec3 position, Vec3 velocity, bool gone)
        {
            if (gone)
            {
                if (bullets.TryGetValue(id, out var old))
                {
                    if (old != null) UnityEngine.Object.Destroy(old);
                    bullets.Remove(id);
                }
                return;
            }
            if (!bullets.TryGetValue(id, out var bullet) || bullet == null)
            {
                var g = GunOf(gun);
                if (g != null && g.ProjectilePrefab != null) bullet = UnityEngine.Object.Instantiate(g.ProjectilePrefab);
                else
                {
                    bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bullet.transform.localScale = Vector3.one * 0.15f;
                    if (bullet.TryGetComponent<Collider>(out var collider)) UnityEngine.Object.Destroy(collider);
                }
                bullet.name = "Bullet";
                bullets[id] = bullet;
            }
            bullet.transform.position = V(position);
            if (velocity.Length > 1e-6) bullet.transform.rotation = Quaternion.LookRotation(V(velocity));
        }
    }
}
