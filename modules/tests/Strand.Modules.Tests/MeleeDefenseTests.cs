using System;
using System.Collections.Generic;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Melee;
using Strand.Modules.Stats;
using Xunit;
using static Strand.Modules.Tests.TestWorld;
using MVec = Strand.Modules.Melee.Vec3;
using CVec = Strand.Modules.Character.Vec3;

namespace Strand.Modules.Tests;

/// <summary>Melee 0.2: weapons, parry presses, perfect dodges, counters, slow motion and Character actions (spec melee-v0 §10-14).</summary>
public class MeleeDefenseTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => MeleeNodes.AddTo(CharacterNodes.AddTo(StatsNodes.AddTo(c))));
    MeleeService Service => MeleeService.Of(w.Host);
    CharacterService Characters => CharacterService.Of(w.Host);
    SimpleMeleeWorld World => (SimpleMeleeWorld)Service.World;
    SimpleCharacterWorld CharacterWorld => (SimpleCharacterWorld)Characters.World;
    SimpleStatsWorld Stats => (SimpleStatsWorld)StatsService.Of(w.Host).World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    double Health(string obj) => StatsService.Of(w.Host).AttributeOf(obj, "health").Current;

    static MeleeSettings Armed() => new MeleeSettings
    {
        Weapons =
        {
            new MeleeWeapon { Name = "Sword" },
            new MeleeWeapon { Name = "Axe", Attacks = { new MeleeAttack { Name = "Chop", Damage = 25, Windup = 0.2 } } },
        },
    };

    SimpleMeleeWorld.Body Knight(MeleeSettings? s = null, bool player = false)
    {
        var body = World.AddFighter("Knight", new MVec(0, 1, 0), MVec.Forward, s, player);
        Stats.Add("Knight", StatSheet.WithHealth(100));
        return body;
    }

    /// <summary>An enemy fighter 1.2 m in front of the knight, facing it.</summary>
    SimpleMeleeWorld.Body Orc(MeleeSettings? s = null, double health = 100)
    {
        var body = World.AddFighter("Orc", new MVec(0, 1, 1.2), new MVec(0, 0, -1), s);
        Stats.Add("Orc", StatSheet.WithHealth(health));
        return body;
    }

    void Dummy(string name, MVec at)
    {
        World.AddTarget(name, at);
        Stats.Add(name, StatSheet.WithHealth(100));
    }

    [Fact]
    public void AnAttackDrawsThePutAwayWeaponFirstAndItGoesBackAfterAWhile()
    {
        Knight(Armed());
        Dummy("Dummy", new MVec(0, 1, 1.2));
        w.On("Knight", MeleeIds.OnDraw, "{}", LogSignal(Arg("weapon")));
        w.On("Knight", MeleeIds.OnSheathe, "{\"weapon\":\"Sword\"}", LogNode("away"));
        var f = Service.Fighter("Knight");
        Assert.False(f.Drawn);
        Assert.False(f.InHand);
        Assert.Equal("Sword", f.WeaponName);

        Assert.Equal(1, Service.Attack("Knight"));          // drawing first, the attack waits
        Assert.Equal(MeleePhase.Draw, f.Phase);
        Assert.True(f.InHand);                              // grabbed at once (Grab At 0)
        Assert.True(f.Queued);
        Run(0.3);
        Assert.True(f.Drawn);
        Assert.True(f.Attacking);
        Run(0.6);
        Assert.Equal(90, Health("Dummy"));

        // Nothing for 1.8 s and no other fighter near: it goes back; it leaves the hand at 55 % of the 0.55 s.
        Run(1.9);
        Assert.Equal(MeleePhase.Sheathe, f.Phase);
        Assert.False(f.Drawn);
        Assert.True(f.InHand);
        Run(0.3);
        Assert.False(f.InHand);
        Run(0.4);
        Assert.Equal(MeleePhase.Idle, f.Phase);
        Assert.Equal(new[] { "Sword", "away" }, w.Log);
        Assert.Equal(new[] { true, false }, World.Weapons.Select(x => x.InHand));
    }

    [Fact]
    public void WithAnotherFighterNearTheWeaponStaysOutLonger()
    {
        var s = Armed();
        s.StartDrawn = true;
        Knight(s);
        var orc = Orc();
        orc.Position = new MVec(0, 1, 5);
        var f = Service.Fighter("Knight");
        Run(3);
        Assert.True(f.Drawn);                               // the orc is 5 m away: 6 s
        Run(3.2);
        Assert.Equal(MeleePhase.Sheathe, f.Phase);
    }

    [Fact]
    public void SwitchingWeaponsPutsTheOneInHandAwayFirstAndChangesTheCombo()
    {
        var s = Armed();
        s.StartDrawn = true;
        Knight(s);
        Dummy("Dummy", new MVec(0, 1, 1.2));
        w.On("Knight", MeleeIds.OnSwitchWeapon, "{\"weapon\":\"Axe\"}", LogSignal(Arg("previous")));
        var f = Service.Fighter("Knight");
        Assert.ThrowsAny<Exception>(() => Service.Attack("Knight", "Chop"));

        Assert.True(Service.SwitchWeapon("Knight"));
        Assert.Equal(MeleePhase.Sheathe, f.Phase);
        Assert.Equal("Sword", f.WeaponName);
        Run(0.6);
        Assert.Equal("Axe", f.WeaponName);                  // switched once it was away, now drawing
        Assert.Equal(MeleePhase.Draw, f.Phase);
        Run(0.3);
        Assert.True(f.Drawn);
        Assert.Equal(new[] { "Sword" }, w.Log);
        Assert.Equal(1, Service.Attack("Knight"));
        Assert.Equal("Chop", f.Current!.Name);
        Run(1);
        Assert.Equal(75, Health("Dummy"));
        Assert.Equal(new[] { (0, false), (1, true) }, World.Weapons.Select(x => (x.Weapon, x.InHand)));

        // The Instructions: switch by name and wait, then put it away and wait.
        w.OnCommand("Knight", "go",
            Node(MeleeIds.SwitchWeapon, "{\"weapon\":\"Sword\"}") + "," + LogNode("sword out") + "," +
            Node(MeleeIds.Sheathe) + "," + LogNode("away"));
        w.Send("go");
        Run(0.5);
        Assert.Equal(new[] { "Sword" }, w.Log);
        Run(0.5);
        Assert.Equal(new[] { "Sword", "sword out" }, w.Log);
        Run(0.7);
        Assert.Equal(new[] { "Sword", "sword out", "away" }, w.Log);
        Assert.False(f.Drawn);
    }

    [Fact]
    public void AParryPressCatchesAHitInItsWindowOrLeavesTheFighterOpen()
    {
        Knight();
        Orc(new MeleeSettings { Attacks = new List<MeleeAttack> { new MeleeAttack { Windup = 0.5 } } });
        w.On("Knight", MeleeIds.OnParry, "{}", LogNode("parry"));
        var k = Service.Fighter("Knight");
        var happened = new List<string>();
        Service.Happened += (defender, what, attacker) => happened.Add($"{defender} {what} {attacker}");

        // Too early: the window closes before the strike, the guard drops and the knight is open for a moment.
        Service.Attack("Orc");
        Assert.True(Service.Parry("Knight"));
        Assert.True(k.Blocking);
        Run(0.25);
        Assert.False(k.Blocking);
        Assert.Equal(0, Service.Attack("Knight"));          // lowering the guard
        Run(0.4);
        Assert.Equal(90, Health("Knight"));
        Run(0.6);
        Assert.Equal(1, Service.Attack("Knight"));
        Run(1.5);

        // In time: no damage, the orc is staggered, the guard drops and a counter is ready.
        Service.Attack("Orc");
        Run(0.4);
        Assert.True(Service.Parry("Knight"));
        Run(0.15);
        Assert.Equal(new[] { "parry" }, w.Log);
        Assert.Equal(new[] { "Knight Parried Orc" }, happened);
        Assert.Equal(90, Health("Knight"));
        Assert.False(k.Blocking);
        Assert.True(Service.Fighter("Orc").Staggered);
        Assert.True(k.CounterReady);
        Assert.Equal("Orc", k.CounterTarget);
    }

    [Fact]
    public void ACounterHitsHarderGoesThroughAGuardAndStaggersLonger()
    {
        Knight();
        Orc();
        w.On("Knight", MeleeIds.OnCounter, "{}", LogSignal(Arg("attack")));
        w.On("Knight", MeleeIds.OnHit, "{}", LogSignal(Arg("counter")));
        Service.Attack("Orc");
        Service.Block("Knight");
        Run(0.2);                                           // parried
        Service.StopBlocking("Knight");
        Run(1.2);                                           // the orc's stagger is over, the counter window not
        var k = Service.Fighter("Knight");
        Assert.False(k.CounterReady);                       // 1.1 s window, gone

        Service.Attack("Orc");
        Service.Block("Knight");
        Run(0.2);
        Service.StopBlocking("Knight");
        Run(1);
        Assert.True(k.CounterReady);
        Service.Block("Orc");                               // a counter cannot be blocked or parried
        Assert.Equal(1, Service.Counter("Knight"));
        Assert.True(k.Counter);
        Assert.False(k.CounterReady);
        Run(0.3);
        Assert.Equal(80, Health("Orc"));                    // 10 × 2, through the guard
        Assert.True(Service.Fighter("Orc").Staggered);
        Assert.Equal(new[] { "Slash", "true" }, w.Log);
        Assert.Equal(0, Service.Counter("Knight"));         // no counter ready: nothing
    }

    [Fact]
    public void AnUnblockableAttackGoesThroughTheGuard()
    {
        Knight();
        var s = new MeleeSettings();
        s.Attacks[0].Unblockable = true;
        Orc(s);
        Service.Block("Knight");
        Run(0.5);
        Service.Attack("Orc");
        Run(0.3);
        Assert.Equal(90, Health("Knight"));
        Assert.True(Service.Fighter("Knight").Staggered);
    }

    /// <summary>A hero that is both a character (with a dodge) and a fighter, at the knight's place.</summary>
    void Hero()
    {
        var c = new CharacterSettings();
        c.Actions.Add(new ActionSpec { Id = "dodge", Kind = ActionKind.Dodge, Distance = 3, Duration = 0.5, InvulnerableFrom = 0.02, InvulnerableTo = 0.35 });
        c.Actions.Add(new ActionSpec { Id = "step", Kind = ActionKind.Dodge, Distance = 1, Duration = 0.3 });
        CharacterWorld.Add("Hero", CVec.Zero, c, player: true);
        World.AddFighter("Hero", new MVec(0, 1, 0), MVec.Forward);
        Stats.Add("Hero", StatSheet.WithHealth(100));
    }

    [Fact]
    public void ADodgeJustBeforeTheStrikeIsPerfectSlowsTheAttackerAndReadiesACounter()
    {
        Hero();
        var orc = World.AddFighter("Orc", new MVec(0, 1, 1.2), new MVec(0, 0, -1), new MeleeSettings { Attacks = new List<MeleeAttack> { new MeleeAttack { Windup = 0.4 } } });
        Stats.Add("Orc", StatSheet.WithHealth(100));
        w.On("Hero", MeleeIds.OnPerfectDodge, "{}", LogSignal(Arg("attack")));
        w.On("Hero", MeleeIds.OnEvade, "{}", LogNode("evaded"));
        Run(0.2);                                           // on the ground

        // Too early: not perfect, and the window is over when the strike comes.
        Service.Attack("Orc");
        Characters.Press("Hero", "dodge");
        Run(1.5);
        Assert.Empty(w.Log);
        Assert.Equal(90, Health("Hero"));
        Run(0.5);

        // 0.2 s before the strike: perfect. The attack it caught misses.
        Service.Attack("Orc");
        Run(0.2);
        Characters.Press("Hero", "dodge");
        Assert.Equal(new[] { "Slash", "evaded" }, w.Log);
        var o = Service.Fighter("Orc");
        Assert.True(o.Slowed);
        Assert.Equal(0.15, World.Slow["Orc"], 6);
        Assert.True(Service.Fighter("Hero").CounterReady);
        Run(0.2);
        Assert.Equal(MeleePhase.Windup, o.Phase);           // its wind-up crawls: 0.2 s at × 0.15
        Run(1.0);
        Assert.False(o.Slowed);                             // 1.1 s of slow motion
        Assert.Equal(1, World.Slow["Orc"]);
        Assert.True(o.Attacking);
        Assert.Equal(90, Health("Hero"));                   // the strike went by
        Assert.Equal(new[] { "Slash", "evaded" }, w.Log);

        // A dodge with no invulnerable window is never perfect.
        Run(2);
        w.Log.Clear();
        Service.Attack("Orc");
        Run(0.2);
        Characters.Press("Hero", "step");
        Assert.Empty(w.Log);
    }

    [Fact]
    public void SlowingAFighterSlowsItsCharacterToo()
    {
        Hero();
        var hero = CharacterWorld.Bodies["Hero"];
        Run(0.2);
        hero.Input = new CharacterInput(new CVec(0, 0, 1), false, false, false);
        Run(1);
        double normal = hero.Position.Z;
        w.OnCommand("Hero", "slow", Node(MeleeIds.Slow, "{\"scale\":0.25,\"seconds\":5}"));
        w.Send("slow");
        Run(0.05);
        double start = hero.Position.Z;
        Run(1);
        Assert.Equal(0.25, Characters.Character("Hero").TimeScale, 6);
        Assert.InRange(hero.Position.Z - start, normal * 0.15, normal * 0.35);
    }

    [Fact]
    public void ActionSetsRunMeleeActionsThroughTheCharacter()
    {
        var c = new CharacterSettings();
        c.Actions.Add(new ActionSpec { Id = "block", Kind = ActionKind.Module, Handler = MeleeService.Handler, Command = "block", Hold = true, NeedsGround = false });
        c.Actions.Add(new ActionSpec { Id = "weapon", Kind = ActionKind.Module, Handler = MeleeService.Handler, Command = "draw", Toggle = true, NeedsGround = false });
        c.Actions.Add(new ActionSpec { Id = "next", Kind = ActionKind.Module, Handler = MeleeService.Handler, Command = "switch", NeedsGround = false, Cooldown = 0.5 });
        CharacterWorld.Add("Hero", CVec.Zero, c, player: true);
        CharacterWorld.Add("Villager", new CVec(5, 0, 0), new CharacterSettings { Actions = { c.Actions[0] } });
        World.AddFighter("Hero", new MVec(0, 1, 0), MVec.Forward, Armed());
        Stats.Add("Hero", StatSheet.WithHealth(100));
        w.On("Hero", CharacterIds.OnActionStart, "{}", LogSignal(Arg("action")));
        var f = Service.Fighter("Hero");
        var state = Characters.Character("Hero");

        Assert.NotNull(Characters.Press("Hero", "block"));
        Assert.True(f.Blocking);                            // drawn at once to block
        Assert.True(f.Drawn);
        Assert.True(state.IsDoing("block"));
        Characters.Release("Hero", "block");
        Assert.False(f.Blocking);
        Assert.False(state.IsDoing("block"));

        Assert.NotNull(Characters.Press("Hero", "weapon")); // out: the toggle puts it away
        Assert.Equal(MeleePhase.Sheathe, f.Phase);
        Run(0.7);
        Assert.NotNull(Characters.Press("Hero", "weapon"));
        Assert.Equal(MeleePhase.Draw, f.Phase);
        Assert.True(state.IsDoing("weapon"));
        Run(0.4);
        Assert.NotNull(Characters.Press("Hero", "next"));
        Assert.Null(Characters.Press("Hero", "next"));      // its cooldown
        Run(1);
        Assert.Equal("Axe", f.WeaponName);

        // Not a fighter: the press is refused and nothing fires.
        Assert.Null(Characters.Press("Villager", "block"));
        Assert.Equal(new[] { "block", "weapon", "weapon", "next" }, w.Log);
    }
}
