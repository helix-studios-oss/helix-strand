using System;
using System.Collections.Generic;

namespace Strand.Modules.Shooter
{
    /// <summary>How a gun shoots. Engines fill it from their gun component.</summary>
    [Serializable]
    public sealed class GunSettings
    {
        /// <summary>Damage of each bullet (each pellet for shotguns), before the target's defense.</summary>
        public double Damage = 10;

        /// <summary>Shots per second.</summary>
        public double FireRate = 6;

        /// <summary>Holding the trigger keeps shooting. Off: one shot per press.</summary>
        public bool Automatic = false;

        /// <summary>Bullets per magazine. 0: no magazine (never reloads, uses the reserve directly).</summary>
        public int Magazine = 12;

        /// <summary>Bullets in the magazine at the start. Negative: a full magazine.</summary>
        public int StartAmmo = -1;

        /// <summary>Spare bullets at the start, for reloading.</summary>
        public int Reserve = 48;

        /// <summary>Most spare bullets it can carry. Negative: no limit.</summary>
        public int MaxReserve = 120;

        /// <summary>Unlimited spare bullets (reloads never run out).</summary>
        public bool InfiniteReserve = false;

        public double ReloadSeconds = 1.2;

        /// <summary>Reloads by itself when the trigger is pulled with an empty magazine.</summary>
        public bool AutoReload = true;

        /// <summary>Cone of random spread, in degrees (the whole angle).</summary>
        public double Spread = 1;

        /// <summary>Bullets per shot: more than 1 is a shotgun.</summary>
        public int Pellets = 1;

        /// <summary>How far bullets go, in meters.</summary>
        public double Range = 100;

        /// <summary>Bullet speed in meters per second. 0: hits at once (hitscan).</summary>
        public double ProjectileSpeed = 0;

        /// <summary>Gravity on bullets that fly (grenades, arrows), in m/s².</summary>
        public double ProjectileGravity = 0;

        /// <summary>Radius of an explosion where a flying bullet lands. 0: none. Damage falls off to half at the edge.</summary>
        public double BlastRadius = 0;

        /// <summary>Push on what it hits (physics objects), as an impulse.</summary>
        public double Force = 2;

        /// <summary>The kind of damage it deals (When it is damaged can filter by it).</summary>
        public string Kind = "bullet";

        public GunSettings Clone() => (GunSettings)MemberwiseClone();
    }

    /// <summary>What a shot or a blast hit.</summary>
    public readonly struct ShotHit
    {
        public ShotHit(object? obj, Vec3 point, Vec3 normal, double distance)
        {
            Object = obj;
            Point = point;
            Normal = normal;
            Distance = distance;
        }

        /// <summary>What it hit (the object that takes damage: the one with stats, if any). Null for the world (walls, floors).</summary>
        public object? Object { get; }

        public Vec3 Point { get; }
        public Vec3 Normal { get; }
        public double Distance { get; }
    }

    /// <summary>The player's buttons for one gun this tick.</summary>
    public readonly struct GunInput
    {
        public GunInput(bool fire, bool reload) { Fire = fire; Reload = reload; }

        public bool Fire { get; }
        public bool Reload { get; }

        public static readonly GunInput None = new GunInput(false, false);
    }

    /// <summary>What the Shooter module needs from an engine.</summary>
    public interface IShooterWorld
    {
        /// <summary>True for objects that are guns (Unity: they have a Strand Gun).</summary>
        bool IsGun(object obj);

        /// <summary>The guns the player fires with buttons right now (their input is read every tick).</summary>
        IEnumerable<object> PlayerGuns { get; }

        GunSettings SettingsOf(object gun);

        /// <summary>Who holds a gun: the source of its damage and what its shots go through.</summary>
        object? HolderOf(object gun);

        /// <summary>False once a gun is destroyed or inactive.</summary>
        bool IsPresent(object obj);

        /// <summary>Where shots start and where they go: the muzzle and the aim (for the player, where the camera looks).</summary>
        bool TryAim(object gun, out Vec3 origin, out Vec3 direction);

        /// <summary>A point to aim at on an object (its middle).</summary>
        bool TryGetAimPoint(object obj, out Vec3 point);

        /// <summary>The first thing a gun's bullet meets between two points, never its holder; false when nothing is in the way.</summary>
        bool Cast(object gun, Vec3 from, Vec3 to, out ShotHit hit);

        /// <summary>Objects within a radius, for blasts.</summary>
        IEnumerable<ShotHit> Overlap(Vec3 center, double radius);

        /// <summary>The player's buttons for a gun the player holds; false for guns only Instructions fire.</summary>
        bool TryReadInput(object gun, out GunInput input);

        /// <summary>Pushes a physics object (impulse at a point).</summary>
        void Push(object obj, Vec3 point, Vec3 impulse);

        /// <summary>A shot left the muzzle and went to <paramref name="to"/> (hitscan): tracers, muzzle flashes.</summary>
        void ShowShot(object gun, Vec3 from, Vec3 to, bool hit);

        /// <summary>A flying bullet moved (show it there) or, with <paramref name="gone"/>, ended.</summary>
        void ShowProjectile(int id, object gun, Vec3 position, Vec3 velocity, bool gone);
    }

    /// <summary>
    /// A world for headless hosts (tests, the MCP simulator): guns at points aiming in a direction,
    /// targets as spheres, walls as boxes.
    /// </summary>
    public sealed class SimpleShooterWorld : IShooterWorld
    {
        public sealed class Gun
        {
            public GunSettings Settings = new GunSettings();
            public object? Holder;
            public Vec3 Position;
            public Vec3 Direction = Vec3.Forward;
            public bool Player;
            public GunInput Input = GunInput.None;
            public bool Present = true;
        }

        public sealed class Target
        {
            public Vec3 Center;
            public double Radius = 0.5;
            public bool Present = true;
        }

        public Dictionary<object, Gun> Guns { get; } = new Dictionary<object, Gun>();
        public Dictionary<object, Target> Targets { get; } = new Dictionary<object, Target>();

        /// <summary>Solid boxes (min, max) that stop bullets.</summary>
        public List<(Vec3 Min, Vec3 Max)> Walls { get; } = new List<(Vec3, Vec3)>();

        /// <summary>Shots shown, for tests: from, to, hit.</summary>
        public List<(Vec3 From, Vec3 To, bool Hit)> Shots { get; } = new List<(Vec3, Vec3, bool)>();

        public Dictionary<object, Vec3> Pushes { get; } = new Dictionary<object, Vec3>();

        public Gun AddGun(object obj, Vec3 position, Vec3 direction, GunSettings? settings = null, object? holder = null, bool player = false)
        {
            var gun = new Gun { Settings = settings ?? new GunSettings(), Holder = holder, Position = position, Direction = direction.Normalized, Player = player };
            Guns[obj] = gun;
            return gun;
        }

        public Target AddTarget(object obj, Vec3 center, double radius = 0.5)
        {
            var t = new Target { Center = center, Radius = radius };
            Targets[obj] = t;
            return t;
        }

        public bool IsGun(object obj) => Guns.ContainsKey(obj);

        public IEnumerable<object> PlayerGuns
        {
            get { foreach (var (obj, g) in Guns) if (g.Player && g.Present) yield return obj; }
        }
        public GunSettings SettingsOf(object gun) => Guns[gun].Settings;
        public object? HolderOf(object gun) => Guns.TryGetValue(gun, out var g) ? g.Holder : null;

        public bool IsPresent(object obj) =>
            Guns.TryGetValue(obj, out var g) ? g.Present : !Targets.TryGetValue(obj, out var t) || t.Present;

        public bool TryAim(object gun, out Vec3 origin, out Vec3 direction)
        {
            var g = Guns[gun];
            origin = g.Position;
            direction = g.Direction;
            return true;
        }

        public bool TryGetAimPoint(object obj, out Vec3 point)
        {
            if (Targets.TryGetValue(obj, out var t)) { point = t.Center; return true; }
            if (Guns.TryGetValue(obj, out var g)) { point = g.Position; return true; }
            point = Vec3.Zero;
            return false;
        }

        public bool Cast(object gun, Vec3 from, Vec3 to, out ShotHit hit)
        {
            var ignore = HolderOf(gun);
            var d = to - from;
            double length = d.Length;
            hit = default;
            if (length < 1e-9) return false;
            var dir = d * (1 / length);
            double best = length;
            bool found = false;
            foreach (var (obj, t) in Targets)
            {
                if (!t.Present || Equals(obj, ignore)) continue;
                // Ray against sphere.
                var oc = from - t.Center;
                double b = Vec3.Dot(oc, dir);
                double c = Vec3.Dot(oc, oc) - t.Radius * t.Radius;
                double disc = b * b - c;
                if (disc < 0) continue;
                double s = -b - Math.Sqrt(disc);
                if (s < 0) s = -b + Math.Sqrt(disc);
                if (s < 0 || s > best) continue;
                best = s;
                var p = from + dir * s;
                hit = new ShotHit(obj, p, (p - t.Center).Normalized, s);
                found = true;
            }
            foreach (var (min, max) in Walls)
            {
                if (!RayBox(from, dir, min, max, out double s, out var normal) || s > best) continue;
                best = s;
                hit = new ShotHit(null, from + dir * s, normal, s);
                found = true;
            }
            return found;
        }

        static bool RayBox(Vec3 o, Vec3 d, Vec3 min, Vec3 max, out double t, out Vec3 normal)
        {
            double tmin = 0, tmax = double.PositiveInfinity;
            normal = Vec3.Zero;
            var axisNormal = Vec3.Zero;
            for (int axis = 0; axis < 3; axis++)
            {
                double oa = axis == 0 ? o.X : axis == 1 ? o.Y : o.Z;
                double da = axis == 0 ? d.X : axis == 1 ? d.Y : d.Z;
                double lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
                double hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
                if (Math.Abs(da) < 1e-12)
                {
                    if (oa < lo || oa > hi) { t = 0; return false; }
                    continue;
                }
                double t1 = (lo - oa) / da, t2 = (hi - oa) / da;
                double sign = -1;
                if (t1 > t2) { (t1, t2) = (t2, t1); sign = 1; }
                if (t1 > tmin)
                {
                    tmin = t1;
                    axisNormal = axis == 0 ? new Vec3(sign, 0, 0) : axis == 1 ? new Vec3(0, sign, 0) : new Vec3(0, 0, sign);
                }
                tmax = Math.Min(tmax, t2);
                if (tmin > tmax) { t = 0; return false; }
            }
            t = tmin;
            normal = axisNormal;
            return true;
        }

        public IEnumerable<ShotHit> Overlap(Vec3 center, double radius)
        {
            foreach (var (obj, t) in Targets)
            {
                if (!t.Present) continue;
                double d = Math.Max(0, Vec3.Distance(center, t.Center) - t.Radius);
                if (d <= radius) yield return new ShotHit(obj, t.Center, (t.Center - center).Normalized, d);
            }
        }

        public bool TryReadInput(object gun, out GunInput input)
        {
            var g = Guns[gun];
            input = g.Input;
            return g.Player;
        }

        public void Push(object obj, Vec3 point, Vec3 impulse) =>
            Pushes[obj] = (Pushes.TryGetValue(obj, out var p) ? p : Vec3.Zero) + impulse;

        public void ShowShot(object gun, Vec3 from, Vec3 to, bool hit) => Shots.Add((from, to, hit));

        public void ShowProjectile(int id, object gun, Vec3 position, Vec3 velocity, bool gone) { }
    }
}
