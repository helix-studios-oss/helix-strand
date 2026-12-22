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

        /// <summary>Shots per trigger pull, fired at the fire rate (a burst rifle). 0 or 1: no burst.</summary>
        public int Burst = 0;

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

        /// <summary>
        /// Bullets each reload puts in. 0: it fills the magazine. 1 loads a shotgun shell by shell: it keeps loading
        /// until full, and pulling the trigger with a shell in stops the reload to shoot.
        /// </summary>
        public int ReloadAmount = 0;

        /// <summary>
        /// An item the spare bullets are (Inventory module): the holder's bag holds them, guns with the same item share
        /// them, and picking more up refills them. Empty: the gun keeps its own Reserve.
        /// </summary>
        public string AmmoItem = "";

        /// <summary>
        /// The inventory item this gun is. Where its holder has a Strand Equipment slot for it, it can only take the gun
        /// while it wears the item, and the worn one hides while the gun is in its hands.
        /// </summary>
        public string Item = "";

        /// <summary>Chance (0 to 1) that a shot jams it: then the trigger only clicks until a reload clears it.</summary>
        public double JamChance = 0;

        /// <summary>Seconds a reload takes to clear a jam (no bullets go in).</summary>
        public double UnjamSeconds = 0.8;

        /// <summary>
        /// Quick reload: reload pressed again while reloading, between these points of it (0 to 1), ends it at once;
        /// pressed outside them, it fumbles (Quick Reload Penalty seconds more). Once per reload. Both 0: off.
        /// </summary>
        public double QuickReloadFrom = 0, QuickReloadTo = 0;

        /// <summary>Seconds a fumbled quick reload adds.</summary>
        public double QuickReloadPenalty = 0.6;

        /// <summary>Seconds of holding the trigger to charge a shot fully; it fires when let go. 0: no charge.</summary>
        public double ChargeSeconds = 0;

        /// <summary>A shot's power uncharged (0 to 1): projectile speed and damage grow from it to full at full charge.</summary>
        public double ChargeMin = 0.3;

        /// <summary>Reloads by itself when the trigger is pulled with an empty magazine.</summary>
        public bool AutoReload = true;

        /// <summary>Cone of random spread, in degrees (the whole angle).</summary>
        public double Spread = 1;

        /// <summary>Degrees the spread grows with each shot (bloom), up to Max Spread. 0: it never grows.</summary>
        public double SpreadPerShot = 0;

        /// <summary>The widest the spread grows with shooting, in degrees.</summary>
        public double MaxSpread = 6;

        /// <summary>Degrees per second the spread shrinks back to Spread once it stops shooting.</summary>
        public double SpreadRecovery = 10;

        /// <summary>The spread is multiplied by this while aiming (1: aiming doesn't help).</summary>
        public double AimSpread = 0.5;

        /// <summary>The spread is multiplied by this while its holder runs (in between while it walks; 1: moving doesn't hurt).</summary>
        public double MoveSpread = 1;

        /// <summary>The spread is multiplied by this while its holder is in the air (1: jumping doesn't hurt).</summary>
        public double AirSpread = 1;

        /// <summary>Degrees the holder's view kicks up with each shot (engines with a camera module apply it).</summary>
        public double Recoil = 0;

        /// <summary>Degrees the view kicks sideways at most, left or right at random.</summary>
        public double RecoilSide = 0;

        /// <summary>Seconds the view takes to come back from a kick.</summary>
        public double RecoilRecover = 0.15;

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

        /// <summary>
        /// A stream (a flamethrower, a beam): each shot reaches everything in its Spread cone out to Range that nothing
        /// solid hides, instead of firing bullets. Use it with Automatic; with Damage 0 it only lights things up (a flashlight).
        /// </summary>
        public bool Stream = false;

        /// <summary>Seconds of holding the trigger before it shoots (a minigun's barrels spin up); they spin down as fast. 0: none.</summary>
        public double SpinUp = 0;

        /// <summary>A press starts it firing and the next press stops it (a flashlight), instead of holding the trigger.</summary>
        public bool Toggle = false;

        /// <summary>Things with health each bullet goes through before it stops. Walls and floors always stop it.</summary>
        public int Pierce = 0;

        /// <summary>The share of their speed flying bullets lose each second to the air. 0: none.</summary>
        public double ProjectileDrag = 0;

        /// <summary>How much the wind pushes flying bullets: 1 fully, 0 not at all.</summary>
        public double WindInfluence = 1;

        /// <summary>
        /// Degrees a second a flying bullet turns toward its target (a homing rocket, a tracking dart): what the gun aims at,
        /// else what was under its aim when it fired. 0: it flies straight.
        /// </summary>
        public double Homing = 0;

        /// <summary>Seconds a flying bullet lasts before it goes off where it is (with a Blast Radius) or vanishes. 0: until Range.</summary>
        public double Fuse = 0;

        /// <summary>The sights it aims with, the first to start; the sight button goes to the next. Empty: one plain sight.</summary>
        public List<GunSight> Sights = new List<GunSight>();

        public GunSettings Clone()
        {
            var copy = (GunSettings)MemberwiseClone();
            copy.Sights = new List<GunSight>(Sights);
            return copy;
        }
    }

    /// <summary>One way to aim a gun: a shoulder view, down the sights, through a scope, along an arc.</summary>
    [Serializable]
    public sealed class GunSight
    {
        public string Name = "Sight";

        /// <summary>The spread is multiplied by this while aiming with it, in place of the gun's Aim Spread. Negative: the gun's Aim Spread.</summary>
        public double Spread = -1;

        /// <summary>Field of view while aiming with it, in degrees (engines with a camera module). 0: the camera's own aim.</summary>
        public double Zoom = 0;

        /// <summary>Third person: meters from the camera's target while aiming with it. Negative: the camera's own aim.</summary>
        public double Distance = -1;

        /// <summary>First person: the gun comes up to the eye with its Sight point in the middle of the view (aim down sights).</summary>
        public bool DownSight = false;

        /// <summary>Through a scope: a dark ring round the view and no crosshair while aiming; the gun hides.</summary>
        public bool Scope = false;

        /// <summary>A laser from the muzzle to where shots go, while aiming.</summary>
        public bool Laser = false;

        /// <summary>The arc its flying bullets will take and where they land, while aiming (grenades).</summary>
        public bool Trajectory = false;

        /// <summary>The crosshair in the middle of the screen.</summary>
        public bool Crosshair = true;
    }

    /// <summary>What a shot or a blast hit.</summary>
    public readonly struct ShotHit
    {
        public ShotHit(object? obj, Vec3 point, Vec3 normal, double distance, string surface = "")
        {
            Object = obj;
            Point = point;
            Normal = normal;
            Distance = distance;
            surface_ = surface;
        }

        readonly string? surface_;

        /// <summary>What it hit is made of ("metal", "wood"): engines name it from the hit's surface. Empty when not known.</summary>
        public string Surface => surface_ ?? "";

        /// <summary>What it hit (the object that takes damage: the one with stats, if any). Null for the world (walls, floors).</summary>
        public object? Object { get; }

        public Vec3 Point { get; }
        public Vec3 Normal { get; }
        public double Distance { get; }
    }

    /// <summary>The player's buttons for one gun this tick.</summary>
    public readonly struct GunInput
    {
        public GunInput(bool fire, bool reload, bool aim = false, bool sight = false, double lean = 0)
        {
            Fire = fire;
            Reload = reload;
            Aim = aim;
            Sight = sight;
            Lean = lean;
        }

        /// <summary>Held to go to the next sight (a press switches once).</summary>
        public bool Sight { get; }

        /// <summary>Leaning out round cover: -1 left, 1 right, 0 upright.</summary>
        public double Lean { get; }

        public bool Fire { get; }
        public bool Reload { get; }

        /// <summary>Held to aim: tighter spread (and, with a camera module, a closer view).</summary>
        public bool Aim { get; }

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

        /// <summary>The gun fired once (every pellet): muzzle flashes.</summary>
        void ShowFire(object gun);

        /// <summary>A bullet landed (marks, sparks); <paramref name="blastRadius"/> above 0 is an explosion.</summary>
        void ShowImpact(object gun, ShotHit hit, double blastRadius);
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

        public void ShowFire(object gun) { }

        public void ShowImpact(object gun, ShotHit hit, double blastRadius) { }
    }
}
