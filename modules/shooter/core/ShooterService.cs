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

        /// <summary>What it aims at instead of where its muzzle points (enemies, turrets); null: the muzzle.</summary>
        public object? AimAt { get; internal set; }

        public int ShotsFired { get; internal set; }

        /// <summary>True when the next shot has a bullet: in the magazine, or in the reserve for guns without one.</summary>
        public bool HasRound => Settings.Magazine > 0 ? Ammo > 0 : Settings.InfiniteReserve || Reserve > 0;

        internal bool FireHeld;
        internal bool ReloadHeld;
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
        readonly List<object> buffer = new List<object>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();
        readonly Random random = new Random(7);
        int nextProjectile = 1;

        ShooterService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static ShooterService Of(Host host) => host.Service(h => new ShooterService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleShooterWorld"/>.</summary>
        public IShooterWorld World { get; set; } = new SimpleShooterWorld();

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
            if (gun.Reloading || now + 1e-9 < gun.NextShot) return false;
            if (!gun.HasRound)
            {
                gun.NextShot = now + 0.25;
                FireOwn(gun, ShooterIds.OnEmpty, null, Args());
                if (s.AutoReload) Reload(obj);
                return false;
            }
            if (!World.TryAim(obj, out var origin, out var direction)) return false;
            if (gun.AimAt != null && World.TryGetAimPoint(gun.AimAt, out var point) && (point - origin).Length > 1e-6)
                direction = (point - origin).Normalized;
            direction = direction.Normalized;
            if (direction == Vec3.Zero) direction = Vec3.Forward;

            if (s.Magazine > 0) gun.Ammo--;
            else if (!s.InfiniteReserve) gun.Reserve--;
            gun.NextShot = now + 1 / Math.Max(0.01, s.FireRate);
            gun.ShotsFired++;
            FireOwn(gun, ShooterIds.OnFire, null, Args(("ammo", Value.FromNumber(gun.Ammo))));

            var holder = World.HolderOf(obj);
            int pellets = Math.Max(1, s.Pellets);
            for (int i = 0; i < pellets; i++)
            {
                var d = Spread(direction, s.Spread);
                if (s.ProjectileSpeed <= 0)
                {
                    var end = origin + d * Math.Max(0, s.Range);
                    if (World.Cast(obj, origin, end, out var hit))
                    {
                        World.ShowShot(obj, origin, hit.Point, true);
                        Impact(gun, holder, hit, d);
                    }
                    else World.ShowShot(obj, origin, end, false);
                }
                else
                {
                    var p = new Projectile(nextProjectile++, gun, holder, origin, d * s.ProjectileSpeed);
                    projectiles.Add(p);
                    World.ShowProjectile(p.Id, obj, p.Position, p.Velocity, false);
                }
            }
            if (s.Magazine > 0 && gun.Ammo == 0 && s.AutoReload) Reload(obj);
            return true;
        }

        /// <summary>Starts a reload. False when it is reloading, full, has no magazine or has no spare bullets.</summary>
        public bool Reload(object obj)
        {
            var gun = Gun(obj);
            var s = gun.Settings;
            if (s.Magazine <= 0 || gun.Reloading || gun.Ammo >= s.Magazine || (!s.InfiniteReserve && gun.Reserve <= 0)) return false;
            gun.ReloadEnd = host.Time + Math.Max(0, s.ReloadSeconds);
            FireOwn(gun, ShooterIds.OnReload, null, Args(("seconds", Value.FromNumber(Math.Max(0, s.ReloadSeconds)))));
            if (s.ReloadSeconds <= 0) FinishReload(gun);
            return true;
        }

        void FinishReload(GunState gun)
        {
            var s = gun.Settings;
            gun.ReloadEnd = double.NaN;
            int need = Math.Max(0, s.Magazine - gun.Ammo);
            int take = s.InfiniteReserve ? need : Math.Min(need, gun.Reserve);
            gun.Ammo += take;
            if (!s.InfiniteReserve) gun.Reserve -= take;
        }

        /// <summary>Adds spare bullets, up to the gun's maximum. Returns how many it took.</summary>
        public int AddAmmo(object obj, int amount)
        {
            var gun = Gun(obj);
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
            if (reserve >= 0) gun.Reserve = reserve;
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

        void Impact(GunState gun, object? holder, ShotHit hit, Vec3 direction)
        {
            var s = gun.Settings;
            var source = holder ?? gun.Object;
            double dealt = 0;
            if (s.BlastRadius > 0)
            {
                foreach (var h in World.Overlap(hit.Point, s.BlastRadius))
                {
                    if (h.Object == null) continue;
                    double factor = 1 - 0.5 * Math.Min(1, h.Distance / s.BlastRadius);
                    double amount = s.Damage * factor;
                    StatsService.Of(host).Damage(h.Object, amount, s.Kind, source);
                    if (Equals(h.Object, hit.Object)) dealt = amount;
                    var away = (h.Point - hit.Point).Normalized;
                    World.Push(h.Object, h.Point, (away == Vec3.Zero ? Vec3.Up : away) * s.Force * factor);
                }
            }
            else if (hit.Object != null)
            {
                dealt = s.Damage;
                StatsService.Of(host).Damage(hit.Object, s.Damage, s.Kind, source);
                World.Push(hit.Object, hit.Point, direction * s.Force);
            }
            FireOwn(gun, ShooterIds.OnHit, hit.Object, Args(("damage", Value.FromNumber(dealt)), ("distance", Value.FromNumber(hit.Distance)),
                ("point", hit.Point.ToValue())));
        }

        // ---- tick

        void OnTicked(double dt)
        {
            double step = Math.Max(0, Math.Min(0.1, dt));
            double now = host.Time + 1e-9;

            foreach (var gun in order)
                if (gun.Reloading && gun.ReloadEnd <= now) FinishReload(gun);

            // The player's buttons.
            buffer.Clear();
            buffer.AddRange(World.PlayerGuns);
            foreach (var obj in buffer)
            {
                if (!World.IsPresent(obj) || !World.TryReadInput(obj, out var input)) continue;
                var gun = Gun(obj);
                bool pressed = input.Fire && !gun.FireHeld;
                bool reloadPressed = input.Reload && !gun.ReloadHeld;
                gun.FireHeld = input.Fire;
                gun.ReloadHeld = input.Reload;
                if (reloadPressed) Reload(obj);
                if (pressed || (input.Fire && gun.Settings.Automatic && gun.HasRound)) Fire(obj);
            }

            // Flying bullets.
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                var s = p.Gun.Settings;
                var velocity = p.Velocity + Vec3.Up * (-s.ProjectileGravity * step);
                var next = p.Position + velocity * step;
                bool done = false;
                if (World.Cast(p.Gun.Object, p.Position, next, out var hit))
                {
                    World.ShowProjectile(p.Id, p.Gun.Object, hit.Point, velocity, true);
                    Impact(p.Gun, p.Holder, hit, velocity.Normalized);
                    done = true;
                }
                else
                {
                    p.Travelled += (next - p.Position).Length;
                    p.Position = next;
                    p.Velocity = velocity;
                    if (p.Travelled >= s.Range) { World.ShowProjectile(p.Id, p.Gun.Object, p.Position, p.Velocity, true); done = true; }
                    else World.ShowProjectile(p.Id, p.Gun.Object, p.Position, p.Velocity, false);
                }
                if (done) projectiles.RemoveAt(i--);
            }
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
