using System;
using System.Linq;
using Strand.Catalog;
using Strand.Modules.Shooter;
using Strand.Modules.Stats;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class ShooterTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => ShooterNodes.AddTo(StatsNodes.AddTo(c)));
    ShooterService Service => ShooterService.Of(w.Host);
    SimpleShooterWorld World => (SimpleShooterWorld)Service.World;
    SimpleStatsWorld Stats => (SimpleStatsWorld)StatsService.Of(w.Host).World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Sig(string type, string parameters = "{}") => "{\"signal\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    double Health(string obj) => StatsService.Of(w.Host).AttributeOf(obj, "health").Current;

    SimpleShooterWorld.Gun Pistol(GunSettings? s = null, bool player = false) =>
        World.AddGun("Pistol", new Vec3(0, 1, 0), Vec3.Forward, s ?? new GunSettings { Spread = 0, Damage = 10, FireRate = 4, Magazine = 3, Reserve = 4, ReloadSeconds = 1 }, "Hero", player);

    void Orc(double z = 10)
    {
        World.AddTarget("Orc", new Vec3(0, 1, z), 0.5);
        Stats.Add("Orc", StatSheet.WithHealth(50));
    }

    [Fact]
    public void AHitscanShotDamagesWhatItHitsAndFiresTheGunsTriggers()
    {
        Pistol();
        Orc();
        w.On("Pistol", ShooterIds.OnFire, "{}", LogSignal(Arg("ammo")));
        w.On("Pistol", ShooterIds.OnHit, "{}", LogSignal(Sig("core.args.param@1", "{\"name\":\"distance\"}")));
        w.On("Orc", StatsIds.OnDamage, "{\"kind\":\"bullet\"}", LogNode("ouch"));
        Assert.True(Service.Fire("Pistol"));
        Assert.False(Service.Fire("Pistol"));               // fire rate: 4 per second
        w.Tick(1, Dt);
        Assert.Equal(40, Health("Orc"));
        Assert.Equal(new[] { "2", "ouch", "9.5" }, w.Log);
        Assert.Equal(2, Service.Gun("Pistol").Ammo);
        Assert.True(World.Shots.Single().Hit);
        Assert.True(World.Pushes["Orc"].Z > 0);
    }

    [Fact]
    public void WallsStopShotsAndTheHolderIsNeverHit()
    {
        Pistol();
        Orc();
        World.AddTarget("Hero", new Vec3(0, 1, 0), 0.5);
        Stats.Add("Hero", StatSheet.WithHealth(50));
        World.Walls.Add((new Vec3(-2, 0, 5), new Vec3(2, 3, 6)));
        Service.Fire("Pistol");
        Assert.Equal(50, Health("Orc"));
        Assert.Equal(50, Health("Hero"));
        var shot = World.Shots.Single();
        Assert.True(shot.Hit);
        Assert.Equal(5, shot.To.Z, 6);
    }

    [Fact]
    public void AnEmptyMagazineReloadsFromTheReserve()
    {
        Pistol();
        Orc(30);
        w.On("Pistol", ShooterIds.OnReload, "{}", LogNode("reload"));
        w.On("Pistol", ShooterIds.OnEmpty, "{}", LogNode("click"));
        for (int i = 0; i < 3; i++) { Assert.True(Service.Fire("Pistol")); Run(0.3); }
        var gun = Service.Gun("Pistol");
        Assert.True(gun.Reloading);                           // auto reload after the last bullet
        Assert.False(Service.Fire("Pistol"));
        Run(1);
        Assert.False(gun.Reloading);
        Assert.Equal(3, gun.Ammo);
        Assert.Equal(1, gun.Reserve);
        for (int i = 0; i < 3; i++) { Service.Fire("Pistol"); Run(0.3); }
        Run(1.1);
        Assert.Equal(1, gun.Ammo);
        Assert.Equal(0, gun.Reserve);
        Service.Fire("Pistol");
        Run(0.3);
        Assert.False(Service.Fire("Pistol"));                // nothing left: a dry click
        Assert.Equal(new[] { "reload", "reload", "click" }, w.Log);
    }

    [Fact]
    public void PlayerGunsReadTheirButtons()
    {
        var auto = Pistol(new GunSettings { Spread = 0, FireRate = 10, Automatic = true, Magazine = 30 }, player: true);
        auto.Input = new GunInput(true, false);
        Run(0.5);
        int automatic = Service.Gun("Pistol").ShotsFired;
        Assert.InRange(automatic, 5, 6);

        var semi = World.AddGun("Rifle", new Vec3(0, 1, 0), Vec3.Forward, new GunSettings { Spread = 0, FireRate = 10, Magazine = 30 }, "Hero", true);
        semi.Input = new GunInput(true, false);
        Run(0.5);
        Assert.Equal(1, Service.Gun("Rifle").ShotsFired);   // one press, one shot
        semi.Input = GunInput.None;
        Run(Dt);
        semi.Input = new GunInput(true, false);
        Run(Dt);
        Assert.Equal(2, Service.Gun("Rifle").ShotsFired);

        semi.Input = new GunInput(false, true);
        Run(Dt);
        Assert.True(Service.Gun("Rifle").Reloading);
    }

    [Fact]
    public void FlyingBulletsFallAndBlastsHurtLessAtTheEdge()
    {
        World.AddGun("Launcher", new Vec3(0, 2, 0), Vec3.Forward,
            new GunSettings { Spread = 0, Damage = 40, ProjectileSpeed = 20, ProjectileGravity = 10, BlastRadius = 3, Magazine = 1, Kind = "explosion" }, "Hero");
        World.AddTarget("Orc", new Vec3(0, 1, 8), 0.5);
        World.AddTarget("Goblin", new Vec3(2.2, 1, 8), 0.5);
        Stats.Add("Orc", StatSheet.WithHealth(50));
        Stats.Add("Goblin", StatSheet.WithHealth(50));
        Assert.True(Service.Fire("Launcher"));
        Assert.Single(Service.Projectiles);
        Run(1);
        Assert.Empty(Service.Projectiles);
        Assert.InRange(Health("Orc"), 10, 21);                // hit (near the middle of the blast)
        Assert.InRange(Health("Goblin"), 21, 35);             // farther from the middle
        Assert.True(Health("Orc") < Health("Goblin"));
    }

    [Fact]
    public void ShotgunsShootPelletsInACone()
    {
        Pistol(new GunSettings { Spread = 10, Pellets = 8, Damage = 5, Magazine = 2 });
        Orc();
        Service.Fire("Pistol");
        Assert.Equal(8, World.Shots.Count);
        Assert.Contains(World.Shots, s => Math.Abs(s.To.X) > 0.05);
        Assert.All(World.Shots, s => Assert.True(Math.Atan2(Math.Sqrt(s.To.X * s.To.X + (s.To.Y - 1) * (s.To.Y - 1)), s.To.Z) <= 5.01 * Math.PI / 180));
    }

    [Fact]
    public void TheNodesWork()
    {
        Pistol(new GunSettings { Spread = 0, Damage = 10, FireRate = 4, Magazine = 3, Reserve = 4, ReloadSeconds = 1, AutoReload = false });
        Orc();
        World.AddTarget("Goblin", new Vec3(5, 1, 5), 0.5);
        Stats.Add("Goblin", StatSheet.WithHealth(50));
        w.OnCommand("Pistol", "go",
            Node(ShooterIds.Fire, "{\"shots\":3}") + "," +
            LogSignal(Sig(ShooterIds.Ammo)) + "," +
            Node(ShooterIds.Reload, "{}") + "," +
            LogSignal(Sig(ShooterIds.Ammo)) + "," + LogSignal(Sig(ShooterIds.Reserve)) + "," +
            Node(ShooterIds.AddAmmo, "{\"amount\":500}") + "," + LogSignal(Sig(ShooterIds.Reserve)) + "," +
            Node(ShooterIds.SetAmmo, "{\"magazine\":1}") + "," +
            Node(ShooterIds.AimAt, "{\"at\":{\"object\":\"Goblin\"}}") + "," +
            Node(ShooterIds.SetDamage, "{\"damage\":25}") + "," +
            Node(ShooterIds.Fire) + "," +
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(ShooterIds.HasAmmo) + "],\"then\":[" + LogNode("still") + "]}}," +
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(ShooterIds.IsReloading) + "],\"then\":[" + LogNode("reloading") + "]}}");
        w.Send("go");
        Run(3);
        Assert.Empty(w.Errors);
        Assert.Equal(new[] { "0", "3", "1", "120" }, w.Log);
        Assert.Equal(20, Health("Orc"));
        Assert.Equal(25, Health("Goblin"));
    }
}
