using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Modules.Stats;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Shooter
{
    /// <summary>The state of one gun: its settings, ammo, cooldown and reload.</summary>
    public sealed class GunState
    {
        internal GunState(object obj, GunSettings settings)
        {
            Object = obj;
            Settings = settings;
            Ammo = settings.Magazine <= 0 ? 0 : settings.StartAmmo < 0 ? settings.Magazine : Math.Min(settings.StartAmmo, settings.Magazine);
            Reserve = Math.Max(0, settings.Reserve);
            Bloom = Math.Max(0, settings.Spread);
        }

        public object Object { get; }

        /// <summary>This gun's own copy of its settings (Instructions may change it).</summary>
        public GunSettings Settings { get; }

        /// <summary>Bullets in the magazine.</summary>
        public int Ammo { get; internal set; }

        /// <summary>Spare bullets.</summary>
        public int Reserve { get; internal set; }

        /// <summary>Game time it can shoot again.</summary>
        public double NextShot { get; internal set; }

        /// <summary>Game time its reload ends; NaN when not reloading.</summary>
        public double ReloadEnd { get; internal set; } = double.NaN;

        public bool Reloading => !double.IsNaN(ReloadEnd);

        /// <summary>Game time its reload (or jam clearing) started.</summary>
        public double ReloadStart { get; internal set; }

        /// <summary>A shot jammed it: the trigger only clicks until a reload clears it.</summary>
        public bool Jammed { get; internal set; }

        /// <summary>Its reload is clearing a jam (no bullets go in).</summary>
        public bool Clearing { get; internal set; }

        /// <summary>How charged its next shot is, 0 to 1 (guns with Charge Seconds, while the trigger is held).</summary>
        public double Charge { get; internal set; }

        internal bool QuickTried;

        /// <summary>What it aims at instead of where its muzzle points (enemies, turrets); null: the muzzle.</summary>
        public object? AimAt { get; internal set; }

        public int ShotsFired { get; internal set; }

        /// <summary>Game time of its last shot; negative before the first.</summary>
        public double LastShot { get; internal set; } = -1;

        /// <summary>The spread with bloom, before aiming: it grows with each shot and shrinks back.</summary>
        public double Bloom { get; internal set; }

        /// <summary>True while its holder aims it (the player's aim button).</summary>
        public bool Aiming { get; internal set; }

        /// <summary>
        /// How much its holder's motion widens the spread now: 1 standing, up to Move Spread running and Air Spread in
        /// the air. Engines that know the holder set it every tick.
        /// </summary>
        public double SpreadScale { get; set; } = 1;

        /// <summary>The spread its next shot has, in degrees: bloom, tighter while aiming (by its sight), wider on the move.</summary>
        public double CurrentSpread => Bloom * (Aiming ? Math.Max(0, Sight is { Spread: >= 0 } sight ? sight.Spread : Settings.AimSpread) : 1) * Math.Max(0, SpreadScale);

        /// <summary>Which of its Sights it aims with now.</summary>
        public int SightIndex { get; internal set; }

        /// <summary>The sight it aims with now; null for a gun without Sights.</summary>
        public GunSight? Sight => Settings.Sights.Count == 0 ? null : Settings.Sights[Math.Max(0, Math.Min(SightIndex, Settings.Sights.Count - 1))];

        /// <summary>How fast its barrels spin, 0 to 1 (guns with Spin Up): it shoots once they are at 1.</summary>
        public double Spin { get; internal set; }

        /// <summary>True while it keeps firing: a stream, a held trigger, a Toggle gun switched on (show its flame or beam).</summary>
        public bool Firing { get; internal set; }

        /// <summary>A Toggle gun switched on, or a trigger an Instruction holds (Hold the trigger).</summary>
        public bool TriggerOn => Latched || Held;

        /// <summary>Leaning out round cover: -1 left, 1 right, 0 upright (the player's lean buttons, or the Lean Instruction).</summary>
        public double Lean { get; set; }

        internal bool SpinWanted, Held, Latched, RawFire, SightHeld;

        /// <summary>Shots left in the burst it is firing.</summary>
        public int BurstLeft { get; internal set; }

        /// <summary>True when the next shot has a bullet: in the magazine, or in the reserve for guns without one.</summary>
        public bool HasRound => Settings.Magazine > 0 ? Ammo > 0 : Settings.InfiniteReserve || Reserve > 0;

        internal bool FireHeld;
        internal bool ReloadHeld;
    }

    /// <summary>Where the spare bullets of guns with an Ammo Item are (the Inventory module: the holder's bag).</summary>
    public interface IAmmoSource
    {
        /// <summary>How many of the item the holder has.</summary>
        int Count(object holder, string item);

        /// <summary>Takes up to <paramref name="amount"/>; returns how many it took.</summary>
        int Take(object holder, string item, int amount);

        /// <summary>Gives up to <paramref name="amount"/>; returns how many fit.</summary>
        int Give(object holder, string item, int amount);
    }

    /// <summary>A bullet in flight.</summary>
    public sealed class Projectile
    {
        internal Projectile(int id, GunState gun, object? holder, Vec3 position, Vec3 velocity)
        {
            Id = id;
            Gun = gun;
            Holder = holder;
            Position = position;
            Velocity = velocity;
        }

        public int Id { get; }
        public GunState Gun { get; }
        public object? Holder { get; }
        public Vec3 Position { get; internal set; }
        public Vec3 Velocity { get; internal set; }
        public double Travelled { get; internal set; }
        /// <summary>Seconds since it was fired.</summary>
        public double Age { get; internal set; }
        /// <summary>What it turns toward (a gun with Homing); null: it flies straight.</summary>
        public object? Target { get; internal set; }
        internal int PierceLeft;
        internal List<object>? Pierced;
        /// <summary>Its damage scale (a charged shot's power).</summary>
        public double Power { get; internal set; } = 1;
    }

    /// <summary>
    /// The guns of one Host. Fires and reloads them, moves flying bullets, reads the player's buttons for
    /// player guns, deals damage through the Stats module and fires the gun's Triggers on its own Events.
    /// Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class ShooterService
    {
        readonly Host host;
        readonly Dictionary<object, GunState> guns = new Dictionary<object, GunState>();
        readonly List<GunState> order = new List<GunState>();
        readonly List<Projectile> projectiles = new List<Projectile>();
        readonly List<object> buffer = new List<object>(), reached = new List<object>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();
        readonly Random random = new Random(7);
        int nextProjectile = 1;

        ShooterService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static ShooterService Of(Host host) => host.Service(h => new ShooterService(h));

        /// <summary>A gun shot once (every pellet). Engines add the view's recoil, HUDs and effects here.</summary>
        public event Action<GunState>? Fired;

        /// <summary>One of a gun's bullets hit something (once per pellet; blasts once per object they reach).</summary>
        public event Action<GunState, ShotHit>? Hit;

        /// <summary>A bullet landed: once per bullet, hit or not on something with health; a blast once, where it went off.</summary>
        public event Action<GunState, ShotHit>? Landed;

        /// <summary>A gun started to reload. Engines play its sound and its holder's animation here.</summary>
        public event Action<GunState>? ReloadStarted;

        /// <summary>The trigger of an empty gun was pulled.</summary>
        public event Action<GunState>? DryFired;

        /// <summary>A shot jammed the gun.</summary>
        public event Action<GunState>? Jammed;

        /// <summary>Reload pressed again mid-reload: true when it was in time (the reload ended), false when it fumbled.</summary>
        public event Action<GunState, bool>? QuickReloaded;

        /// <summary>A gun went to another of its sights.</summary>
        public event Action<GunState>? SightChanged;

        /// <summary>The wind changed (<see cref="Wind"/>).</summary>
        public event Action? WindChanged;

        Vec3 wind;

        /// <summary>The wind: its push on flying bullets, in m/s² (scaled by each gun's Wind Influence). Zero: still air.</summary>
        public Vec3 Wind
        {
            get => wind;
            set
            {
                if (value == wind) return;
                wind = value;
                WindChanged?.Invoke();
            }
        }

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleShooterWorld"/>.</summary>
        public IShooterWorld World { get; set; } = new SimpleShooterWorld();

        /// <summary>Where guns with an Ammo Item keep their spare bullets; null: each gun keeps its own (Reserve).</summary>
        public IAmmoSource? AmmoSource { get; set; }

        public IReadOnlyList<GunState> Guns => order;
        public IReadOnlyList<Projectile> Projectiles => projectiles;

        /// <summary>The state of a gun. Fails with a clear error when the object is not one.</summary>
        public GunState Gun(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (guns.TryGetValue(obj, out var gun)) return gun;
            if (!World.IsGun(obj)) throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} is not a gun. Add a Strand Gun to it.");
            gun = new GunState(obj, World.SettingsOf(obj).Clone());
            guns.Add(obj, gun);
            order.Add(gun);
            return gun;
        }

        public bool TryGetGun(object obj, out GunState gun) => guns.TryGetValue(obj, out gun!);

        /// <summary>The object an Event belongs to (its Self).</summary>
        public object? OwnerOf(EventInstance ev)
        {
            if (!ownerOf.TryGetValue(ev, out var box))
            {
                box = new[] { host.ResolveObject(ev, RunArgs.Empty, null) };
                ownerOf.Add(ev, box);
            }
            return box[0];
        }

        // ---- shooting

        /// <summary>
        /// Shoots once (every pellet) if the gun is ready: not reloading, past its fire-rate wait, with a
        /// bullet. An empty gun fires When it is empty and reloads by itself when it can. Returns whether it shot.
        /// </summary>
        public bool Fire(object obj)
        {
            var gun = Gun(obj);
            var s = gun.Settings;
            double now = host.Time;
            // A reload shell by shell stops for a shot once there is one in.
            if (gun.Reloading && !gun.Clearing && s.ReloadAmount > 0 && gun.Ammo > 0) gun.ReloadEnd = double.NaN;
            // Barrels that must spin up first: asking to shoot spins them (see OnTicked), between shots too.
            if (s.SpinUp > 0) gun.SpinWanted = true;
            if (gun.Reloading || now + 1e-9 < gun.NextShot) return false;
            if (s.SpinUp > 0 && gun.Spin < 1) return false;
            SyncReserve(gun);
            if (gun.Jammed)
            {
                gun.NextShot = now + 0.25;
                DryFired?.Invoke(gun);
                if (s.AutoReload) Reload(obj);
                return false;
            }
            if (!gun.HasRound)
            {
                gun.NextShot = now + 0.25;
                FireOwn(gun, ShooterIds.OnEmpty, null, Args());
                DryFired?.Invoke(gun);
                if (s.AutoReload) Reload(obj);
                return false;
            }
            if (!World.TryAim(obj, out var origin, out var direction)) return false;
            if (gun.AimAt != null && World.TryGetAimPoint(gun.AimAt, out var point) && (point - origin).Length > 1e-6)
                direction = (point - origin).Normalized;
            direction = direction.Normalized;
            if (direction == Vec3.Zero) direction = Vec3.Forward;

            double power = s.ChargeSeconds > 0 ? s.ChargeMin + (1 - s.ChargeMin) * Math.Max(0, Math.Min(1, gun.Charge)) : 1;
            gun.Charge = 0;
            if (s.Magazine > 0) gun.Ammo--;
            else if (!s.InfiniteReserve) TakeReserve(gun, 1);
            gun.NextShot = now + 1 / Math.Max(0.01, s.FireRate);
            gun.ShotsFired++;
            gun.LastShot = now;
            double spread = gun.CurrentSpread;
            gun.Bloom = Math.Min(Math.Max(s.Spread, s.MaxSpread), gun.Bloom + Math.Max(0, s.SpreadPerShot));
            World.ShowFire(obj);
            FireOwn(gun, ShooterIds.OnFire, null, Args(("ammo", Value.FromNumber(gun.Ammo))));
            Fired?.Invoke(gun);

            var holder = World.HolderOf(obj);
            gun.Firing = true;
            if (s.Stream) Pour(gun, holder, origin, direction, power);
            else
            {
                // A homing bullet turns toward what the gun aims at, else what is under its aim now.
                object? target = null;
                if (s.Homing > 0 && s.ProjectileSpeed > 0)
                {
                    target = gun.AimAt;
                    if (target == null && World.Cast(obj, origin, origin + direction * Math.Max(1, s.Range), out var under) && under.Object != null && HasHealth(under.Object))
                        target = under.Object;
                }
                int pellets = Math.Max(1, s.Pellets);
                for (int i = 0; i < pellets; i++)
                {
                    var d = Spread(direction, spread);
                    if (s.ProjectileSpeed <= 0) Ray(gun, holder, origin, d, power);
                    else
                    {
                        var p = new Projectile(nextProjectile++, gun, holder, origin, d * (s.ProjectileSpeed * power))
                        {
                            Power = power,
                            Target = target,
                            PierceLeft = Math.Max(0, s.Pierce),
                        };
                        projectiles.Add(p);
                        World.ShowProjectile(p.Id, obj, p.Position, p.Velocity, false);
                    }
                }
            }
            if (s.JamChance > 0 && random.NextDouble() < s.JamChance)
            {
                gun.Jammed = true;
                Jammed?.Invoke(gun);
                FireOwn(gun, ShooterIds.OnJam, null, Args());
            }
            else if (s.Magazine > 0 && gun.Ammo == 0 && s.AutoReload) Reload(obj);
            return true;
        }

        /// <summary>A hitscan bullet: it lands on the first thing in its way, or goes through things with health (Pierce).</summary>
        void Ray(GunState gun, object? holder, Vec3 origin, Vec3 d, double power)
        {
            var s = gun.Settings;
            var end = origin + d * Math.Max(0, s.Range);
            var from = origin;
            int pierce = Math.Max(0, s.Pierce);
            List<object>? through = null;
            for (int guard = 0; guard < 16; guard++)
            {
                if (!World.Cast(gun.Object, from, end, out var hit))
                {
                    World.ShowShot(gun.Object, origin, end, through != null);
                    return;
                }
                // A second collider of something it already went through.
                if (hit.Object != null && through != null && through.Contains(hit.Object))
                {
                    from = hit.Point + d * 0.05;
                    continue;
                }
                Impact(gun, holder, hit, d, power);
                if (pierce <= 0 || hit.Object == null || !HasHealth(hit.Object))
                {
                    World.ShowShot(gun.Object, origin, hit.Point, true);
                    return;
                }
                pierce--;
                (through ??= new List<object>()).Add(hit.Object);
                from = hit.Point + d * 0.05;
            }
        }

        /// <summary>A stream: everything with health in the Spread cone out to Range, that no wall hides, takes the shot.</summary>
        void Pour(GunState gun, object? holder, Vec3 origin, Vec3 direction, double power)
        {
            var s = gun.Settings;
            double cos = Math.Cos(Math.Max(1, s.Spread) * Math.PI / 360);
            var source = holder ?? gun.Object;
            double damage = s.Damage * power;
            reached.Clear();
            foreach (var h in World.Overlap(origin, Math.Max(0, s.Range)))
                if (h.Object != null && !Equals(h.Object, holder) && !Equals(h.Object, gun.Object) && HasHealth(h.Object)) reached.Add(h.Object);
            foreach (var obj in reached)
            {
                if (!World.TryGetAimPoint(obj, out var point)) continue;
                var to = point - origin;
                double distance = to.Length;
                if (distance > s.Range || (distance > 0.3 && Vec3.Dot(to * (1 / distance), direction) < cos)) continue;
                // Hidden behind something without health (a wall).
                if (World.Cast(gun.Object, origin, point, out var block) && !Equals(block.Object, obj) && (block.Object == null || !HasHealth(block.Object))) continue;
                if (damage > 0) StatsService.Of(host).Damage(obj, damage, s.Kind, source);
                if (s.Force > 0) World.Push(obj, point, direction * s.Force);
                var hit = new ShotHit(obj, point, -direction, distance, block.Object != null && Equals(block.Object, obj) ? block.Surface : "");
                Hit?.Invoke(gun, hit);
                FireOwn(gun, ShooterIds.OnHit, obj, Args(("damage", Value.FromNumber(damage)), ("distance", Value.FromNumber(distance)),
                    ("point", point.ToValue()), ("surface", Value.FromText(hit.Surface))));
            }
        }

        bool HasHealth(object obj) => StatsService.Of(host).TryGetBlock(obj, out _);

        /// <summary>
        /// Where a flying bullet fired now would go (the gun's speed, its charge, gravity, drag and wind; not its spread or
        /// homing): points a step of time apart from the muzzle until it lands, its Fuse ends or it passes Range. A hitscan gun:
        /// the muzzle and where its bullet lands. False when it cannot aim. <paramref name="landing"/> is where it lands, if it does.
        /// </summary>
        public bool Trajectory(object obj, List<Vec3> points, out ShotHit? landing, double step = 0.04, int maxPoints = 120)
        {
            var gun = Gun(obj);
            var s = gun.Settings;
            points.Clear();
            landing = null;
            if (!World.TryAim(obj, out var origin, out var direction)) return false;
            if (gun.AimAt != null && World.TryGetAimPoint(gun.AimAt, out var at) && (at - origin).Length > 1e-6) direction = (at - origin).Normalized;
            direction = direction.Normalized;
            points.Add(origin);
            if (s.ProjectileSpeed <= 0)
            {
                var end = origin + direction * Math.Max(0, s.Range);
                if (World.Cast(obj, origin, end, out var hit)) { landing = hit; end = hit.Point; }
                points.Add(end);
                return true;
            }
            double power = s.ChargeSeconds > 0 ? s.ChargeMin + (1 - s.ChargeMin) * Math.Max(0, Math.Min(1, gun.Charge)) : 1;
            var position = origin;
            var velocity = direction * (s.ProjectileSpeed * power);
            double travelled = 0, age = 0;
            for (int i = 0; i < maxPoints; i++)
            {
                age += step;
                velocity += Vec3.Up * (-s.ProjectileGravity * step) + wind * (s.WindInfluence * step);
                if (s.ProjectileDrag > 0) velocity = velocity * Math.Max(0, 1 - s.ProjectileDrag * step);
                var next = position + velocity * step;
                if (World.Cast(obj, position, next, out var hit))
                {
                    points.Add(hit.Point);
                    landing = hit;
                    return true;
                }
                travelled += (next - position).Length;
                position = next;
                points.Add(position);
                if (travelled >= s.Range || (s.Fuse > 0 && age >= s.Fuse)) break;
            }
            return true;
        }

        // ---- sights

        /// <summary>Aims with the sight of that index (wrapping round). False for a gun without Sights.</summary>
        public bool SetSight(object obj, int index)
        {
            var gun = Gun(obj);
            int n = gun.Settings.Sights.Count;
            if (n == 0) return false;
            index = ((index % n) + n) % n;
            if (index == gun.SightIndex) return true;
            gun.SightIndex = index;
            SightChanged?.Invoke(gun);
            FireOwn(gun, ShooterIds.OnSight, null, Args(("sight", Value.FromText(gun.Sight!.Name))));
            return true;
        }

        /// <summary>Aims with the sight of that name (any case). False when the gun has no such sight.</summary>
        public bool SetSight(object obj, string name)
        {
            var gun = Gun(obj);
            for (int i = 0; i < gun.Settings.Sights.Count; i++)
                if (string.Equals(gun.Settings.Sights[i].Name, name, StringComparison.OrdinalIgnoreCase)) return SetSight(obj, i);
            return false;
        }

        /// <summary>Goes to its next sight (the sight button). False for a gun with fewer than two.</summary>
        public bool NextSight(object obj)
        {
            var gun = Gun(obj);
            return gun.Settings.Sights.Count > 1 && SetSight(obj, gun.SightIndex + 1);
        }

        /// <summary>
        /// Holds the trigger down or lets it go, as a player would: an automatic gun keeps shooting, a stream keeps pouring,
        /// barrels spin up; on a Toggle gun it switches it on or off. For guns no player fires (turrets, enemies).
        /// </summary>
        public void HoldTrigger(object obj, bool on)
        {
            var gun = Gun(obj);
            if (gun.Settings.Toggle) gun.Latched = on;
            else gun.Held = on;
        }

        /// <summary>Starts a reload. False when it is reloading, full, has no magazine or has no spare bullets.</summary>
        public bool Reload(object obj)
        {
            var gun = Gun(obj);
            var s = gun.Settings;
            SyncReserve(gun);
            if (gun.Jammed && !gun.Reloading)
            {
                // Clearing a jam: a reload that puts no bullets in.
                gun.Clearing = true;
                gun.QuickTried = true;
                gun.ReloadStart = host.Time;
                gun.ReloadEnd = host.Time + Math.Max(0, s.UnjamSeconds);
                ReloadStarted?.Invoke(gun);
                if (s.UnjamSeconds <= 0) FinishReload(gun);
                return true;
            }
            if (s.Magazine <= 0 || gun.Reloading || gun.Ammo >= s.Magazine || (!s.InfiniteReserve && gun.Reserve <= 0)) return false;
            gun.QuickTried = false;
            gun.ReloadStart = host.Time;
            gun.ReloadEnd = host.Time + Math.Max(0, s.ReloadSeconds);
            FireOwn(gun, ShooterIds.OnReload, null, Args(("seconds", Value.FromNumber(Math.Max(0, s.ReloadSeconds)))));
            ReloadStarted?.Invoke(gun);
            if (s.ReloadSeconds <= 0) FinishReload(gun);
            return true;
        }

        /// <summary>Stops a reload; what it already put in stays (a reload shell by shell keeps its shells). False when it wasn't reloading.</summary>
        public bool StopReload(object obj)
        {
            var gun = Gun(obj);
            if (!gun.Reloading) return false;
            gun.ReloadEnd = double.NaN;
            gun.Clearing = false;
            return true;
        }

        /// <summary>
        /// Reload pressed again mid-reload: within the gun's Quick Reload window the reload ends now; outside it, it
        /// takes Quick Reload Penalty seconds more. Once per reload; not for reloads shell by shell. True when in time.
        /// </summary>
        public bool QuickReload(object obj)
        {
            var gun = Gun(obj);
            var s = gun.Settings;
            if (!gun.Reloading || gun.Clearing || gun.QuickTried || s.ReloadAmount > 0 || s.QuickReloadTo <= s.QuickReloadFrom) return false;
            gun.QuickTried = true;
            double t = (host.Time - gun.ReloadStart) / Math.Max(1e-6, gun.ReloadEnd - gun.ReloadStart);
            bool inTime = t >= s.QuickReloadFrom && t <= s.QuickReloadTo;
            if (inTime) FinishReload(gun);
            else gun.ReloadEnd += Math.Max(0, s.QuickReloadPenalty);
            QuickReloaded?.Invoke(gun, inTime);
            return inTime;
        }

        void FinishReload(GunState gun)
        {
            var s = gun.Settings;
            gun.ReloadEnd = double.NaN;
            if (gun.Clearing)
            {
                gun.Clearing = false;
                gun.Jammed = false;
                return;
            }
            SyncReserve(gun);
            int need = Math.Max(0, s.Magazine - gun.Ammo);
            if (s.ReloadAmount > 0) need = Math.Min(need, s.ReloadAmount);
            int take = s.InfiniteReserve ? need : TakeReserve(gun, need);
            gun.Ammo += take;
            // Shell by shell: the next one, while there is room and a spare.
            if (s.ReloadAmount > 0 && take > 0 && gun.Ammo < s.Magazine && (s.InfiniteReserve || gun.Reserve > 0)) Reload(gun.Object);
        }

        bool UsesItem(GunState gun, out object holder)
        {
            holder = null!;
            if (AmmoSource == null || string.IsNullOrEmpty(gun.Settings.AmmoItem) || gun.Settings.InfiniteReserve) return false;
            var h = World.HolderOf(gun.Object);
            if (h == null) return false;
            holder = h;
            return true;
        }

        /// <summary>A gun with an Ammo Item: its Reserve is what its holder has of it.</summary>
        void SyncReserve(GunState gun)
        {
            if (UsesItem(gun, out var holder)) gun.Reserve = Math.Max(0, AmmoSource!.Count(holder, gun.Settings.AmmoItem));
        }

        int TakeReserve(GunState gun, int amount)
        {
            if (amount <= 0) return 0;
            if (UsesItem(gun, out var holder))
            {
                int took = AmmoSource!.Take(holder, gun.Settings.AmmoItem, amount);
                SyncReserve(gun);
                return took;
            }
            int t = Math.Min(amount, gun.Reserve);
            gun.Reserve -= t;
            return t;
        }

        /// <summary>Adds spare bullets, up to the gun's maximum. Returns how many it took.</summary>
        public int AddAmmo(object obj, int amount)
        {
            var gun = Gun(obj);
            if (UsesItem(gun, out var holder))
            {
                int gave = AmmoSource!.Give(holder, gun.Settings.AmmoItem, Math.Max(0, amount));
                SyncReserve(gun);
                return gave;
            }
            int before = gun.Reserve;
            long sum = (long)gun.Reserve + Math.Max(0, amount);
            gun.Reserve = (int)Math.Min(gun.Settings.MaxReserve >= 0 ? gun.Settings.MaxReserve : int.MaxValue, sum);
            gun.Reserve = Math.Max(gun.Reserve, before);
            return gun.Reserve - before;
        }

        /// <summary>Sets the bullets in the magazine (kept within it) and the spare bullets; a negative value keeps the current one.</summary>
        public void SetAmmo(object obj, int magazine, int reserve)
        {
            var gun = Gun(obj);
            if (magazine >= 0) gun.Ammo = gun.Settings.Magazine > 0 ? Math.Min(magazine, gun.Settings.Magazine) : 0;
            if (reserve < 0) return;
            if (UsesItem(gun, out var holder))
            {
                SyncReserve(gun);
                if (reserve > gun.Reserve) AmmoSource!.Give(holder, gun.Settings.AmmoItem, reserve - gun.Reserve);
                else AmmoSource!.Take(holder, gun.Settings.AmmoItem, gun.Reserve - reserve);
                SyncReserve(gun);
            }
            else gun.Reserve = reserve;
        }

        /// <summary>Makes a gun aim at an object instead of where its muzzle points; null aims with the muzzle again.</summary>
        public void AimAt(object obj, object? target) => Gun(obj).AimAt = target;

        Vec3 Spread(Vec3 direction, double degrees)
        {
            if (degrees <= 0) return direction;
            // A random direction in a cone of the given whole angle.
            double max = degrees * Math.PI / 360;
            double angle = Math.Sqrt(random.NextDouble()) * max;
            double around = random.NextDouble() * 2 * Math.PI;
            var side = Math.Abs(direction.Y) > 0.99 ? new Vec3(1, 0, 0) : Cross(direction, Vec3.Up).Normalized;
            var up = Cross(side, direction).Normalized;
            var offset = side * Math.Cos(around) + up * Math.Sin(around);
            return (direction * Math.Cos(angle) + offset * Math.Sin(angle)).Normalized;
        }

        static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        void Impact(GunState gun, object? holder, ShotHit hit, Vec3 direction, double power = 1)
        {
            var s = gun.Settings;
            double damage = s.Damage * power;
            var source = holder ?? gun.Object;
            double dealt = 0;
            if (s.BlastRadius > 0)
            {
                foreach (var h in World.Overlap(hit.Point, s.BlastRadius))
                {
                    if (h.Object == null) continue;
                    double factor = 1 - 0.5 * Math.Min(1, h.Distance / s.BlastRadius);
                    double amount = damage * factor;
                    StatsService.Of(host).Damage(h.Object, amount, s.Kind, source);
                    if (Equals(h.Object, hit.Object)) dealt = amount;
                    var away = (h.Point - hit.Point).Normalized;
                    World.Push(h.Object, h.Point, (away == Vec3.Zero ? Vec3.Up : away) * s.Force * factor);
                    Hit?.Invoke(gun, h);
                }
            }
            else if (hit.Object != null)
            {
                dealt = damage;
                StatsService.Of(host).Damage(hit.Object, damage, s.Kind, source);
                World.Push(hit.Object, hit.Point, direction * s.Force);
            }
            World.ShowImpact(gun.Object, hit, s.BlastRadius);
            Landed?.Invoke(gun, hit);
            if (s.BlastRadius <= 0) Hit?.Invoke(gun, hit);
            FireOwn(gun, ShooterIds.OnHit, hit.Object, Args(("damage", Value.FromNumber(dealt)), ("distance", Value.FromNumber(hit.Distance)),
                ("point", hit.Point.ToValue()), ("surface", Value.FromText(hit.Surface))));
        }

        // ---- tick

        void OnTicked(double dt)
        {
            double step = Math.Max(0, Math.Min(0.1, dt));
            double now = host.Time + 1e-9;

            foreach (var gun in order)
            {
                if (gun.Reloading && gun.ReloadEnd <= now) FinishReload(gun);
                else SyncReserve(gun);
                // Bloom shrinks back once it stops shooting for a moment.
                if (now - gun.LastShot > 0.08)
                    gun.Bloom = Math.Max(Math.Max(0, gun.Settings.Spread), gun.Bloom - Math.Max(0, gun.Settings.SpreadRecovery) * step);
                // Barrels spin up while something asks it to shoot (the last tick), and down again after.
                if (gun.Settings.SpinUp > 0)
                    gun.Spin = Math.Max(0, Math.Min(1, gun.Spin + (gun.SpinWanted ? 1 : -1) * step / gun.Settings.SpinUp));
                else gun.Spin = 1;
                gun.SpinWanted = false;
                gun.Firing = gun.LastShot >= 0 && now - gun.LastShot <= 1.5 / Math.Max(0.01, gun.Settings.FireRate) + 0.02;
            }

            // The player's buttons.
            buffer.Clear();
            buffer.AddRange(World.PlayerGuns);
            foreach (var obj in buffer)
            {
                if (!World.IsPresent(obj) || !World.TryReadInput(obj, out var input)) continue;
                var gun = Gun(obj);
                bool reloadPressed = input.Reload && !gun.ReloadHeld;
                gun.ReloadHeld = input.Reload;
                gun.Aiming = input.Aim;
                gun.Lean = Math.Max(-1, Math.Min(1, input.Lean));
                if (input.Sight && !gun.SightHeld) NextSight(obj);
                gun.SightHeld = input.Sight;
                // A Toggle gun: each press switches it on or off.
                if (gun.Settings.Toggle && input.Fire && !gun.RawFire) gun.Latched = !gun.Latched;
                gun.RawFire = input.Fire;
                if (reloadPressed)
                {
                    gun.BurstLeft = 0;
                    gun.Charge = 0;
                    if (gun.Reloading) QuickReload(obj);
                    else Reload(obj);
                }
                Pull(obj, gun, input.Fire && !gun.Settings.Toggle || gun.TriggerOn, step);
            }
            // Triggers Instructions hold (turrets, enemies).
            foreach (var gun in order)
                if ((gun.Held || gun.Latched) && !buffer.Contains(gun.Object) && World.IsPresent(gun.Object)) Pull(gun.Object, gun, true, step);

            // Flying bullets.
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                var s = p.Gun.Settings;
                p.Age += step;
                var velocity = p.Velocity + Vec3.Up * (-s.ProjectileGravity * step) + wind * (s.WindInfluence * step);
                if (s.ProjectileDrag > 0) velocity = velocity * Math.Max(0, 1 - s.ProjectileDrag * step);
                if (s.Homing > 0 && p.Target != null && World.IsPresent(p.Target) && World.TryGetAimPoint(p.Target, out var aim))
                    velocity = Turn(velocity, aim - p.Position, s.Homing * step);
                var next = p.Position + velocity * step;
                bool done = false;
                if (World.Cast(p.Gun.Object, p.Position, next, out var hit) && !(hit.Object != null && p.Pierced != null && p.Pierced.Contains(hit.Object)))
                {
                    Impact(p.Gun, p.Holder, hit, velocity.Normalized, p.Power);
                    if (p.PierceLeft > 0 && hit.Object != null && HasHealth(hit.Object))
                    {
                        // Through it: on from the other side of where it went in.
                        p.PierceLeft--;
                        (p.Pierced ??= new List<object>()).Add(hit.Object);
                        p.Travelled += hit.Distance;
                        p.Position = hit.Point + velocity.Normalized * 0.05;
                        p.Velocity = velocity;
                        World.ShowProjectile(p.Id, p.Gun.Object, p.Position, p.Velocity, false);
                    }
                    else
                    {
                        World.ShowProjectile(p.Id, p.Gun.Object, hit.Point, velocity, true);
                        done = true;
                    }
                }
                else
                {
                    p.Travelled += (next - p.Position).Length;
                    p.Position = next;
                    p.Velocity = velocity;
                    bool fused = s.Fuse > 0 && p.Age >= s.Fuse;
                    // A fuse that runs out goes off in the air.
                    if (fused && s.BlastRadius > 0) Impact(p.Gun, p.Holder, new ShotHit(null, p.Position, Vec3.Up, 0), velocity.Normalized, p.Power);
                    if (fused || p.Travelled >= s.Range) { World.ShowProjectile(p.Id, p.Gun.Object, p.Position, p.Velocity, true); done = true; }
                    else World.ShowProjectile(p.Id, p.Gun.Object, p.Position, p.Velocity, false);
                }
                if (done) projectiles.RemoveAt(i--);
            }
        }

        /// <summary>The trigger this tick: held or not, it shoots as the gun's kind does (single, burst, automatic, charge).</summary>
        void Pull(object obj, GunState gun, bool fire, double step)
        {
            bool pressed = fire && !gun.FireHeld;
            bool released = !fire && gun.FireHeld;
            gun.FireHeld = fire;
            var s = gun.Settings;
            if (s.ChargeSeconds > 0)
            {
                // Held: it charges (with a round in, not reloading); let go: it fires with that charge.
                if (fire && gun.HasRound && !gun.Reloading && !gun.Jammed)
                    gun.Charge = Math.Min(1, gun.Charge + step / s.ChargeSeconds);
                else if (released && gun.Charge > 0) Fire(obj);
                else if (pressed) Fire(obj); // empty or jammed: the click (and its reload)
            }
            else if (s.Burst > 1)
            {
                // A pull starts a burst; the rest of it fires at the fire rate whether the trigger is held or not.
                if (pressed && gun.BurstLeft == 0) gun.BurstLeft = s.Burst;
                if (gun.BurstLeft > 0)
                {
                    if (Fire(obj)) gun.BurstLeft--;
                    else if (!gun.HasRound || gun.Reloading) gun.BurstLeft = 0;
                }
            }
            else if (pressed || (fire && (s.Automatic || s.Stream || s.SpinUp > 0 || s.Toggle) && gun.HasRound)) Fire(obj);
            // A Toggle gun that ran dry switches off.
            if (s.Toggle && gun.Latched && !gun.HasRound && !gun.Reloading) gun.Latched = false;
        }

        /// <summary>A velocity turned toward a direction by at most <paramref name="degrees"/>, keeping its speed.</summary>
        static Vec3 Turn(Vec3 velocity, Vec3 toward, double degrees)
        {
            double speed = velocity.Length;
            if (speed < 1e-9 || toward.Length < 1e-9) return velocity;
            var a = velocity * (1 / speed);
            var b = toward.Normalized;
            double cos = Math.Max(-1, Math.Min(1, Vec3.Dot(a, b)));
            double max = degrees * Math.PI / 180;
            if (Math.Acos(cos) <= max) return b * speed;
            var side = (b - a * cos).Normalized;
            if (side == Vec3.Zero) return velocity;
            return (a * Math.Cos(max) + side * Math.Sin(max)) * speed;
        }

        // ---- triggers

        static Dictionary<string, Value> Args(params (string Key, Value Value)[] items)
        {
            var d = new Dictionary<string, Value>();
            foreach (var (k, v) in items) d[k] = v;
            return d;
        }

        void FireOwn(GunState gun, string trigger, object? target, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), gun.Object), _ => new RunArgs(null, target, args));
        }
    }
}
