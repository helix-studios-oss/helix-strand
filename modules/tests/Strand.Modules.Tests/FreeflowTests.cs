using System;
using System.Linq;
using Strand.Modules.Character;
using Strand.Modules.Freeflow;
using Strand.Modules.Stats;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

/// <summary>The Freeflow module (spec freeflow-v0).</summary>
public class FreeflowTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => FreeflowNodes.AddTo(StatsNodes.AddTo(CharacterNodes.AddTo(c))));
    FreeflowService Service => FreeflowService.Of(w.Host);
    CharacterService Chars => CharacterService.Of(w.Host);
    SimpleCharacterWorld Bodies => (SimpleCharacterWorld)Chars.World;
    SimpleFreeflowWorld World => (SimpleFreeflowWorld)Service.World;
    SimpleStatsWorld Stats => (SimpleStatsWorld)StatsService.Of(w.Host).World;

    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    /// <summary>The hero at the origin facing +Z, a fight, and enemies facing the hero.</summary>
    FreeflowFight Arena(FreeflowSettings? settings = null, FreeflowFightSettings? fight = null, CharacterSettings? character = null, params Vec3[] enemies)
    {
        Service.Random = new Random(7);
        World.Characters = Bodies;
        Bodies.Add("Hero", Vec3.Zero, character ?? new CharacterSettings(), player: true);
        World.AddFighter("Hero", Vec3.Zero, settings);
        Stats.Add("Hero", StatSheet.WithHealth(100));
        var names = new object[enemies.Length];
        for (int i = 0; i < enemies.Length; i++)
        {
            names[i] = "Thug" + (i + 1);
            var body = World.AddEnemy(names[i], enemies[i]);
            body.Forward = (Vec3.Zero - enemies[i]).Flat.Normalized;
        }
        var f = World.AddFight("Fight", "Hero", names);
        f.Settings = fight ?? new FreeflowFightSettings { FirstDelay = 100 };
        Run(Dt);
        return Service.Fight("Fight");
    }

    FreeflowEnemy Thug(int i = 1) => Service.Enemy("Thug" + i)!;
    FreeflowFighter Hero => Service.Fighter("Hero");
    Vec3 HeroAt => Bodies.Bodies["Hero"].Position;

    [Fact]
    public void ABlowPlansItsClipSoTheImpactMeetsTheArrival()
    {
        var s = new FreeflowSettings();
        var near = StrikePlanner.Plan(new StrikeWindow(0.4, 0.6, 0.9, speed: 1), 0.05, 1, 1, false, s);
        Assert.Equal(0.1, near.Lead, 6);           // the least lead: part of the windup is skipped
        Assert.Equal(0.5, near.ClipStart, 6);
        Assert.Equal(0, near.Delay, 6);
        var far = StrikePlanner.Plan(new StrikeWindow(0.4, 0.6, 0.9, speed: 1), 0.5, 1, 1, false, s);
        Assert.Equal(0.5, far.Lead, 6);            // a long glide: a short run first, then the whole windup
        Assert.Equal(0.3, far.Delay, 6);
        Assert.Equal(0.4, far.ClipStart, 6);
        Assert.Equal(0, StrikePlanner.TravelTime(1.2, s));
        Assert.Equal(s.MaxTravel, StrikePlanner.TravelTime(s.MaxStrikeRange, s), 6);
    }

    [Fact]
    public void TheComboSpeedsUpChargesTheTakedownAndBreaks()
    {
        var m = new ComboMeter(new FreeflowSettings { TakedownCombo = 3, FreeflowCombo = 4, HeavyEvery = 5 });
        Assert.Equal(ComboEvents.None, m.Register(HitKind.Strike, 0));
        m.Register(HitKind.Strike, 0.5);
        Assert.Equal(ComboEvents.TakedownReady, m.Register(HitKind.Strike, 1));
        Assert.Equal(ComboEvents.FreeflowStarted, m.Register(HitKind.Strike, 1.5));
        Assert.True(m.HeavyNext);
        Assert.True(m.Boost > 1);
        m.Break(false);
        Assert.Equal(0, m.Combo);
        Assert.True(m.TakedownReady);              // a miss keeps a charged takedown
        m.Break(true);
        Assert.False(m.TakedownReady);             // a hit taken loses it
        m.Register(HitKind.Strike, 10);
        m.Tick(12);
        Assert.Equal(0, m.Combo);                  // too slow
    }

    [Fact]
    public void ADazeBreaksAndTheNextOneSoonAfterIsShorter()
    {
        var meter = new DazeMeter(new FreeflowEnemySettings { DazeThreshold = 50, DazeSeconds = 4, RepeatFactor = 0.5 });
        Assert.Equal(StaggerLevel.Light, meter.Apply(20, 8, 0).Level);
        var hit = meter.Apply(40, 8, 0.1);
        Assert.True(hit.Broke);
        Assert.Equal(4, meter.DazedLeft(0.1), 6);
        meter.Tick(4.2, 0.1);
        Assert.False(meter.IsDazed);
        Assert.Equal(StaggerLevel.Heavy, meter.Apply(10, 30, 4.3).Level);
        meter.Break(5);
        Assert.Equal(2, meter.DazedLeft(5), 6);
    }

    [Fact]
    public void AStrikeGlidesToTheEnemyAndLandsOnItsImpactFrame()
    {
        var fight = Arena(enemies: new Vec3(0, 0, 4));
        Assert.Equal(FightPhase.Fighting, fight.Phase);
        w.On("Hero", FreeflowIds.OnHit, "{\"kind\":\"any\"}", LogSignal(Arg("kind")));
        Service.Press("Hero", FreeflowAction.Strike);
        Run(Dt);
        Assert.Equal(FighterPhase.Striking, Hero.Phase);
        Assert.True(Hero.Gliding);
        Assert.True(Chars.Character("Hero").Controller != null);
        Run(0.3);
        Assert.Equal(3, HeroAt.Z, 1);              // stops a meter in front of it
        Assert.Equal(new[] { "strike" }, w.Log.ToArray());
        Assert.Equal(EnemyPhase.HitStun, Thug().Phase);
        Assert.Equal(66, Thug().OwnHealth, 6);
        Assert.Equal(1, Hero.Combo);
        Assert.Contains("Flying Kick", World.Bodies["Hero"].Played);   // far away: a far move
        Run(1);
        Assert.Equal(FighterPhase.Free, Hero.Phase);
        Assert.Null(Chars.Character("Hero").Controller);
    }

    [Fact]
    public void ThreeBlowsWinTheFightAndAMissBreaksTheCombo()
    {
        var fight = Arena(enemies: new Vec3(0, 0, 2));
        w.On("Fight", FreeflowIds.OnFightEnd, "{}", LogSignal(Arg("won")));
        for (int i = 0; i < 3; i++)
        {
            Service.Press("Hero", FreeflowAction.Strike);
            Run(0.6);
        }
        Assert.Equal(EnemyPhase.Dead, Thug().Phase);
        Assert.Equal(FightPhase.Won, fight.Phase);
        Assert.Equal(new[] { "true" }, w.Log.ToArray());
        Assert.Equal(3, Hero.BestCombo);
        Service.Press("Hero", FreeflowAction.Strike);   // nobody left: a blow at the air
        Run(0.6);
        Assert.Equal(1, Hero.Whiffs);
        Assert.Equal(0, Hero.Combo);
    }

    [Fact]
    public void EnemiesCircleAndTakeTurnsToAttack()
    {
        var fight = Arena(fight: new FreeflowFightSettings { FirstDelay = 0.3, MaxAttackers = 2 },
            enemies: new[] { new Vec3(4, 0, 0), new Vec3(-4, 0, 0), new Vec3(0, 0, 4), new Vec3(0, 0, -4) });
        w.On("Thug1", FreeflowIds.OnTelegraph, "{}", LogNode("1"));
        w.On("Thug2", FreeflowIds.OnTelegraph, "{}", LogNode("2"));
        w.On("Thug3", FreeflowIds.OnTelegraph, "{}", LogNode("3"));
        w.On("Thug4", FreeflowIds.OnTelegraph, "{}", LogNode("4"));
        Run(0.2);
        Assert.Empty(w.Log);
        Run(0.2);
        int warned = fight.Enemies.Count(e => e.IsTelegraphing);
        Assert.InRange(warned, 1, 2);
        Assert.Equal(warned, w.Log.Count);
        // Circling ones keep to the ring; nobody else starts while a warning is on.
        Run(0.1);
        Assert.Equal(warned, w.Log.Count);
    }

    [Fact]
    public void ACounterDucksUnderTheBlowAndKnocksTheAttackerDown()
    {
        Arena(enemies: new Vec3(0, 0, 2.5));
        w.On("Hero", FreeflowIds.OnCounter, "{}", LogNode("counter"));
        w.On("Thug1", FreeflowIds.OnKnockedDown, "{}", LogNode("down"));
        Service.Press("Hero", FreeflowAction.Counter);
        Run(0.2);
        Assert.Equal(FighterPhase.Free, Hero.Phase); // nothing to counter: nothing happens
        Assert.True(Service.ForceAttack("Thug1"));
        Assert.True(Thug().IsTelegraphing);
        Run(Dt);
        Service.Press("Hero", FreeflowAction.Counter);
        Run(Dt);
        Assert.Equal(FighterPhase.Countering, Hero.Phase);
        Assert.True(Hero.Invulnerable);
        Assert.False(Thug().IsTelegraphing);
        Run(0.6);
        Assert.Equal(new[] { "counter", "down" }, w.Log.ToArray());
        Assert.Equal(EnemyPhase.KnockedDown, Thug().Phase);
        Assert.Equal(100, StatsService.Of(w.Host).StatOf("Hero", "max-health").Value);
        Assert.False(StatsService.Of(w.Host).IsDead("Hero"));
        Assert.Equal(0, Hero.HitsTaken);
    }

    [Fact]
    public void AnEnemyBlowThatIsNotAnsweredHurtsTheHero()
    {
        Arena(enemies: new Vec3(0, 0, 1.5));
        Service.Press("Hero", FreeflowAction.Strike);
        Run(0.5);
        Assert.Equal(1, Hero.Combo);
        Run(0.6);
        Assert.True(Service.ForceAttack("Thug1"));
        w.On("Hero", FreeflowIds.OnHurt, "{}", LogSignal(Arg("damage")));
        Run(0.9);
        Assert.Equal(new[] { "10" }, w.Log.ToArray());
        Assert.Equal(1, Hero.HitsTaken);
        Assert.Equal(0, Hero.Combo);
        Assert.Contains("Hit", World.Bodies["Hero"].Played);
    }

    [Fact]
    public void AnEvadeVaultsOverTheEnemyInTheWayAndCannotBeHit()
    {
        Arena(enemies: new Vec3(0, 0, 2));
        w.On("Hero", FreeflowIds.OnEvade, "{}", LogSignal(Arg("vault")));
        Bodies.Bodies["Hero"].Input = new CharacterInput(Vec3.Forward, false, false, false);
        Service.Press("Hero", FreeflowAction.Evade);
        Run(Dt);
        Bodies.Bodies["Hero"].Input = CharacterInput.None;
        Assert.Equal(FighterPhase.Evading, Hero.Phase);
        Assert.True(Hero.Invulnerable);
        Run(0.25);
        Assert.True(HeroAt.Y > 0.5);               // over the enemy
        Run(0.3);
        Assert.True(HeroAt.Z > 3.2, $"lands behind it ({HeroAt.Z})");
        Assert.Equal(0, HeroAt.Y, 3);
        Assert.Equal(new[] { "true" }, w.Log.ToArray());
    }

    [Fact]
    public void APerfectDodgeSlowsTheEnemiesAndTheNextStrikeIsADodgeCounter()
    {
        var fight = Arena(enemies: new Vec3(0, 0, 1.5));
        w.On("Hero", FreeflowIds.OnEvade, "{}", LogSignal(Arg("perfect")));
        w.On("Hero", FreeflowIds.OnCounter, "{}", LogSignal(Arg("dodge")));
        w.On("Hero", FreeflowIds.OnHit, "{\"kind\":\"heavy\"}", LogNode("heavy"));
        Assert.True(Service.ForceAttack("Thug1"));
        Run(Dt);
        Assert.Equal(EnemyPhase.Attacking, Thug().Phase);
        double impact = Thug().TimeToImpact;
        Run(impact - 0.12);
        Service.Press("Hero", FreeflowAction.Evade);
        Run(Dt);
        Assert.Equal(1, Hero.PerfectDodges);
        Run(Dt);
        Assert.True(fight.EnemyScale < 0.2);
        Run(0.6);
        Assert.Equal(0, Hero.HitsTaken);
        Service.Press("Hero", FreeflowAction.Strike);
        Run(1);
        Assert.Equal(new[] { "true", "true", "heavy" }, w.Log.ToArray());
        Assert.Equal(EnemyPhase.KnockedDown, Thug().Phase);
        Run(1);
        Assert.Equal(1, fight.EnemyScale, 6);
    }

    [Fact]
    public void AStunOpensABeatdownOfFasterBlows()
    {
        Arena(enemies: new Vec3(0, 0, 2));
        Service.Press("Hero", FreeflowAction.Stun);
        Run(0.6);
        Assert.Equal(EnemyPhase.Stunned, Thug().Phase);
        w.On("Hero", FreeflowIds.OnHit, "{}", LogSignal(Arg("beatdown")));
        Service.Press("Hero", FreeflowAction.Strike);
        Run(0.2);
        Assert.Equal(new[] { "true" }, w.Log.ToArray());
        Assert.Equal(1.3 * 1.7, World.Bodies["Hero"].Speed, 3);
        Assert.Equal(EnemyPhase.Stunned, Thug().Phase);
    }

    [Fact]
    public void TheChargedTakedownAndTheGroundTakedownFinishEnemies()
    {
        var fight = Arena(new FreeflowSettings { TakedownCombo = 2, HeavyEvery = 0 }, enemies: new[] { new Vec3(0, 0, 2), new Vec3(3, 0, 0) });
        w.On("Hero", FreeflowIds.OnCombo, "{\"event\":\"takedown-ready\"}", LogNode("ready"));
        Service.Press("Hero", FreeflowAction.Strike);
        Run(0.6);
        Service.Press("Hero", FreeflowAction.Strike);
        Run(0.6);
        Assert.True(Hero.TakedownReady);
        Assert.Equal(new[] { "ready" }, w.Log.ToArray());
        Service.Press("Hero", FreeflowAction.Takedown);
        Run(Dt);
        Assert.Equal(FighterPhase.Takedown, Hero.Phase);
        Run(1.5);
        Assert.Equal(EnemyPhase.Dead, Thug(1).Phase);
        Assert.False(Hero.TakedownReady);

        // A counter knocks the other one down; standing beside it, a takedown finishes it on the ground.
        Assert.True(Service.ForceAttack("Thug2"));
        for (int i = 0; i < 120 && Vec3.FlatDistance(HeroAt, Thug(2).Position) > 3; i++) Run(Dt);
        Service.Press("Hero", FreeflowAction.Counter);
        Run(0.8);
        Assert.Equal(EnemyPhase.KnockedDown, Thug(2).Phase);
        Chars.Teleport("Hero", Thug(2).GroundPoint.WithY(0) + new Vec3(0, 0, 1), Vec3.Forward);
        Run(Dt);
        Assert.Same(Thug(2), Hero.GroundCandidate);
        Service.Press("Hero", FreeflowAction.Takedown);
        Run(2);
        Assert.Equal(EnemyPhase.Dead, Thug(2).Phase);
        Assert.Equal(FightPhase.Won, fight.Phase);
    }

    [Fact]
    public void ActionSetsPressFreeflowButtonsEvenMidGlide()
    {
        var c = new CharacterSettings();
        c.Actions.Add(new ActionSpec { Id = "strike", Kind = ActionKind.Module, Handler = FreeflowService.Handler, Command = "strike", NeedsGround = false });
        var fight = Arena(character: c, enemies: new Vec3(0, 0, 4));
        Assert.NotNull(Chars.Press("Hero", "strike"));
        Run(Dt);
        Assert.True(Hero.Gliding);
        Assert.NotNull(Chars.Press("Hero", "strike"));   // held by Freeflow, its own action still starts
        Run(1.2);
        Assert.Equal(2, Hero.Strikes);
        Assert.Equal(2, Hero.BestCombo);
    }

    [Fact]
    public void NodesDriveTheFightAndReadItsState()
    {
        var fight = Arena(fight: new FreeflowFightSettings { StartRadius = 1, FirstDelay = 100 }, enemies: new Vec3(0, 0, 3));
        Assert.Equal(FightPhase.Waiting, fight.Phase);
        w.OnCommand("Fight", "go",
            "{\"type\":\"freeflow.fight.begin@1\",\"params\":{}}," +
            "{\"type\":\"freeflow.fighter.press@1\",\"params\":{\"fighter\":{\"object\":\"Hero\"},\"action\":\"strike\"}}," +
            "{\"type\":\"core.control.wait-seconds@1\",\"params\":{\"seconds\":0.6}}," +
            LogSignal("{\"signal\":\"freeflow.fighter.combo@1\",\"params\":{\"fighter\":{\"object\":\"Hero\"}}}") + "," +
            LogSignal("{\"signal\":\"freeflow.fight.enemies-left@1\",\"params\":{}}"));
        w.Send("go");
        Run(1);
        Assert.Empty(w.Errors);
        Assert.Equal(FightPhase.Fighting, fight.Phase);
        Assert.Equal(new[] { "1", "1" }, w.Log.ToArray());
    }
}
