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
        readonly ShotEffects effects = new ShotEffects();
        Material? tracerMaterial;

        /// <summary>Another module's say on a player's trigger (the Character's, raising a gun held low first): false, the shot waits.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static Func<StrandGun, bool>? Ready;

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
            if (TryTarget(g, out var target))
            {
                var d = target - muzzle.position;
                if (d.sqrMagnitude > 1e-6f) direction = P(d.normalized);
            }
            return true;
        }

        // Per gun: where its stick last aimed (Mouse and Side aims), and where the pointer was then.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandGun, (Vector3 Direction, Vector2 Pointer)> sticks = new Dictionary<StrandGun, (Vector3, Vector2)>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly RaycastHit[] aimHits = new RaycastHit[32];

        /// <summary>
        /// The point a player gun aims at: what the middle of the screen shows (Camera), what is under the mouse cursor or
        /// along the right stick on the ground plane (Mouse: top-down), or on the upright plane across the view (Side: a
        /// side view). False for Muzzle aim, guns no player fires, or without a camera.
        /// </summary>
        public static bool TryTarget(StrandGun g, out Vector3 target)
        {
            target = default;
            var cam = Camera.main;
            if (g == null || !g.PlayerControlled || g.Aim == GunAim.Muzzle || cam == null) return false;
            var muzzle = g.Muzzle;
            var holder = g.Holder;
            float range = (float)Math.Max(1, g.Settings.Range);
            if (g.Aim == GunAim.Camera)
            {
                var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                target = Nearest(ray, range + 50f, g.HitLayers, holder, out var hit) ? hit.point : ray.GetPoint(range);
                return true;
            }
            bool side = g.Aim == GunAim.Side;
            // The ground at the muzzle's height (top-down), or the upright plane through the muzzle across the view.
            var across = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            var plane = side && across.sqrMagnitude > 1e-6f ? new Plane(across.normalized, muzzle.position) : new Plane(Vector3.up, muzzle.position);
            var pointer = InputBinding.PointerPosition();
            var stick = string.IsNullOrEmpty(g.StickInput) ? Vector2.zero : InputBinding.Vector(g.StickInput);
            if (stick.sqrMagnitude > 0.09f)
            {
                var flat = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);
                var dir = side ? (cam.transform.right * stick.x + Vector3.up * stick.y).normalized : flat * new Vector3(stick.x, 0f, stick.y).normalized;
                sticks[g] = (dir, pointer);
            }
            // The stick's aim holds until the mouse moves.
            if (sticks.TryGetValue(g, out var held))
            {
                if ((pointer - held.Pointer).sqrMagnitude < 4f)
                {
                    target = muzzle.position + held.Direction * Mathf.Min(range, 12f);
                    return true;
                }
                sticks.Remove(g);
            }
            var cursor = cam.ScreenPointToRay(pointer);
            // Something with health under the cursor: its middle.
            if (Nearest(cursor, 500f, g.HitLayers, holder, out var under) && under.collider.GetComponentInParent<StrandStats>() is { } stats)
            {
                target = AimPointOf(stats.gameObject);
                return true;
            }
            target = plane.Raycast(cursor, out float enter) ? cursor.GetPoint(enter) : muzzle.position + muzzle.forward;
            return true;
        }

        static bool Nearest(Ray ray, float distance, LayerMask mask, GameObject? ignore, out RaycastHit best)
        {
            int n = Physics.RaycastNonAlloc(ray, aimHits, distance, mask, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (IsPartOf(aimHits[i].collider, ignore) || aimHits[i].distance >= bestDistance) continue;
                best = aimHits[i];
                bestDistance = aimHits[i].distance;
            }
            return !float.IsPositiveInfinity(bestDistance);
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

        internal static Vector3 AimPointOf(GameObject go)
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
            hit = new ShotHit(Owner(best.collider), P(best.point), P(best.normal), best.distance, StrandSurfaceType.NameOf(best.collider));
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
                    seen[owner] = new ShotHit(owner, P(closest), P((closest - c).normalized), distance, StrandSurfaceType.NameOf(overlaps[i]));
            }
            return seen.Values;
        }

        /// <summary>The player's guns whose trigger has been held, and let through, since it went down.</summary>
        readonly HashSet<StrandGun> pressed = new HashSet<StrandGun>();

        public bool TryReadInput(object gun, out GunInput input)
        {
            var g = GunOf(gun);
            if (g == null || !g.PlayerControlled) { input = GunInput.None; return false; }
            bool fire = !string.IsNullOrEmpty(g.FireInput) && InputBinding.IsHeld(g.FireInput);
            if (!fire) pressed.Remove(g);
            else if (Ready != null && !Ready(g))
            {
                // Not ready yet (coming up from low): the trigger waits, and still counts as a press once it is.
                // A press already let through stays held, so a semi-automatic or toggle gun doesn't take it as a new press
                // once it is back up; a gun that fires while held pauses.
                var s = g.Settings;
                fire = pressed.Contains(g) && (s.Toggle || !(s.Automatic || s.Stream || s.SpinUp > 0));
            }
            else pressed.Add(g);
            static bool Held(string binding) => !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);
            input = new GunInput(fire, Held(g.ReloadInput), Held(g.AimInput), Held(g.SightInput),
                (Held(g.LeanRightInput) ? 1 : 0) - (Held(g.LeanLeftInput) ? 1 : 0));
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

        public void ShowFire(object gun)
        {
            var g = GunOf(gun);
            if (g != null) effects.Flash(g);
        }

        public void ShowImpact(object gun, ShotHit hit, double blastRadius) =>
            effects.Impact(GunOf(gun), V(hit.Point), V(hit.Normal), GameObjectOf(hit.Object), (float)blastRadius, hit.Surface);

        /// <summary>Every frame: the built-in fire of streams that pour (Stream guns with damage and no Stream Object of their own).</summary>
        public void Streams(ShooterService shooter, double dt)
        {
            foreach (var gun in shooter.Guns)
            {
                var s = gun.Settings;
                if (!gun.Firing || !s.Stream || s.Damage <= 0 || !(GunOf(gun.Object) is StrandGun g) || g.StreamObject != null || !g.isActiveAndEnabled) continue;
                effects.Flame(g, s, (float)dt);
            }
        }

        /// <summary>A reload started: its sounds, and the slide closing at its end.</summary>
        public void ShowReload(GunState gun)
        {
            var g = GunOf(gun.Object);
            if (g == null) return;
            float seconds = (float)(gun.ReloadEnd - gun.ReloadStart);
            if (gun.Clearing) effects.Unjam(g, seconds);
            else effects.Reload(g, seconds);
        }

        /// <summary>A shot jammed it.</summary>
        public void ShowJam(GunState gun)
        {
            var g = GunOf(gun.Object);
            if (g != null) effects.Jam(g);
        }

        /// <summary>Reload pressed again mid-reload, in time or not.</summary>
        public void ShowQuickReload(GunState gun, bool inTime)
        {
            var g = GunOf(gun.Object);
            if (g != null) effects.Quick(g, inTime);
        }

        /// <summary>The click of an empty gun.</summary>
        public void ShowEmpty(GunState gun)
        {
            var g = GunOf(gun.Object);
            if (g != null) effects.Empty(g);
        }

        /// <summary>The sounds and slides that wait their moment; every frame.</summary>
        public void Tick() => effects.Tick();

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
