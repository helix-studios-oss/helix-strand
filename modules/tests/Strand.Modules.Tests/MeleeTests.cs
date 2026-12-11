using System;
using System.Collections.Generic;
using System.Linq;
using Strand.Modules.Melee;
using Strand.Runtime;
using Strand.Modules.Stats;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class MeleeTests
{
    const double Dt = 1.0 / 60;
    readonly TestWorld w = new(c => MeleeNodes.AddTo(StatsNodes.AddTo(c)));
    MeleeService Service => MeleeService.Of(w.Host);
    SimpleMeleeWorld World => (SimpleMeleeWorld)Service.World;
    SimpleStatsWorld Stats => (SimpleStatsWorld)StatsService.Of(w.Host).World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Sig(string type, string parameters = "{}") => "{\"signal\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";
    static string If(string condition, string then) => "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + condition + "],\"then\":[" + then + "]}}";

    void Run(double seconds) => w.Tick((int)Math.Round(seconds / Dt), Dt);

    double Health(string obj) => StatsService.Of(w.Host).AttributeOf(obj, "health").Current;

    SimpleMeleeWorld.Body Knight(MeleeSettings? s = null, bool player = false)
    {
        var body = World.AddFighter("Knight", new Vec3(0, 1, 0), Vec3.Forward, s, player);
        Stats.Add("Knight", StatSheet.WithHealth(100));
        return body;
    }

    /// <summary>An enemy fighter 1.2 m in front of the knight, facing it.</summary>
    SimpleMeleeWorld.Body Orc(MeleeSettings? s = null, double health = 100)
    {
        var body = World.AddFighter("Orc", new Vec3(0, 1, 1.2), new Vec3(0, 0, -1), s);
        Stats.Add("Orc", StatSheet.WithHealth(health));
        return body;
    }

    void Dummy(string name, Vec3 at)
    {
        World.AddTarget(name, at);
        Stats.Add(name, StatSheet.WithHealth(100));
    }

    [Fact]
    public void ACombosHitsOncePerSwingAndGoesOn()
    {
        Knight();
        Dummy("Dummy", new Vec3(0, 1, 1.2));
        w.On("Knight", MeleeIds.OnAttack, "{}", LogSignal(Arg("combo")));
        w.On("Knight", MeleeIds.OnHit, "{}", LogSignal(Arg("damage")));
        w.On("Dummy", StatsIds.OnDamage, "{\"kind\":\"melee\"}", LogNode("ouch"));
        Assert.Equal(1, Service.Attack("Knight"));
        Assert.Equal(MeleePhase.Windup, Service.Fighter("Knight").Phase);
        Run(0.1);
        Assert.Equal(100, Health("Dummy"));                  // still winding up
        Run(0.1);
        Assert.Equal(90, Health("Dummy"));                   // the strike hits once, though it lasts several ticks
        Assert.Equal(2, Service.Attack("Knight"));           // pressed during the strike: queued
        Assert.True(Service.Fighter("Knight").Queued);
        Run(1);
        Assert.Equal(78, Health("Dummy"));
        Assert.Equal(new[] { "1", "ouch", "10", "2", "ouch", "12" }, w.Log);
        Assert.True(World.Pushes["Dummy"].Z > 0);
        Assert.Equal(MeleePhase.Idle, Service.Fighter("Knight").Phase);

        Service.Attack("Knight");                            // within the combo window: the finisher
        Assert.Equal(3, Service.Fighter("Knight").Combo);
        Run(2);
        Service.Attack("Knight");                            // long after: the combo starts again
        Assert.Equal(1, Service.Fighter("Knight").Combo);
    }

    [Fact]
    public void AttacksOnlyReachWhatIsCloseAndInFront()
    {
        Knight();
        Dummy("Behind", new Vec3(0, 1, -1.2));
        Dummy("Far", new Vec3(0, 1, 3));
        Dummy("Side", new Vec3(1.3, 1, 0.6));
        Dummy("Front", new Vec3(0.3, 1, 1));
        Assert.True(Service.InReach("Knight", "Front"));
        Assert.False(Service.InReach("Knight", "Behind"));
        Assert.False(Service.InReach("Knight", "Far"));
        Assert.False(Service.InReach("Knight", "Side"));    // 65° to the side: outside the 100° arc
        Service.Attack("Knight");
        Run(1);
        Assert.Equal(90, Health("Front"));
        Assert.Equal(100, Health("Behind"));
        Assert.Equal(100, Health("Far"));
        Assert.Equal(100, Health("Side"));
    }

    [Fact]
    public void GuardsBlockFromTheFrontAndParryWhenRaisedJustInTime()
    {
        Knight();
        var orc = Orc();
        w.On("Orc", MeleeIds.OnBlock, "{}", LogSignal(Arg("damage")));
        w.On("Orc", MeleeIds.OnParry, "{}", LogNode("parry"));
        w.On("Knight", MeleeIds.OnStagger, "{}", LogSignal(Arg("seconds")));
        w.On("Knight", MeleeIds.OnHit, "{}", LogSignal(Arg("parried")));

        // Blocked: the guard went up long before the hit.
        Assert.True(Service.Block("Orc"));
        Run(0.5);
        Service.Attack("Knight");
        Run(1);
        Assert.Equal(98, Health("Orc"));                     // 80% stopped
        Assert.True(Service.Fighter("Orc").Blocking);

        // Parried: the guard went up 0.1 s before the strike.
        Service.StopBlocking("Orc");
        Run(1);
        Service.Attack("Knight");
        Run(0.05);
        Service.Block("Orc");
        Run(0.2);
        Assert.Equal(98, Health("Orc"));
        Assert.True(Service.Fighter("Knight").Staggered);
        Assert.Equal(0, Service.Attack("Knight"));           // staggered fighters cannot attack

        // From behind the guard does nothing.
        Run(1.2);
        orc.Forward = Vec3.Forward;
        Service.Attack("Knight");
        Run(0.3);
        Assert.Equal(88, Health("Orc"));
        Assert.True(Service.Fighter("Orc").Staggered);
        Assert.False(Service.Fighter("Orc").Blocking);
        Assert.Equal(new[] { "false", "2", "true", "parry", "1", "false" }, w.Log.Select(l => l.ToLowerInvariant()));
    }

    [Fact]
    public void HitsStaggerFightersAndInterruptTheirAttacks()
    {
        Knight();
        Orc(new MeleeSettings { Attacks = new List<MeleeAttack> { new MeleeAttack { Name = "Slam", Windup = 0.5, Damage = 30 } } });
        w.On("Orc", MeleeIds.OnStrike, "{}", LogNode("slam"));
        w.On("Orc", MeleeIds.OnStagger, "{}", LogNode("ow"));
        Service.Attack("Orc", "slam");
        Service.Attack("Knight");
        Run(1);
        Assert.Equal(100, Health("Knight"));                 // the slam never landed
        Assert.Equal(90, Health("Orc"));
        Assert.Equal(new[] { "ow" }, w.Log);
        Assert.Equal(MeleePhase.Idle, Service.Fighter("Orc").Phase);
        Assert.Equal(2, Service.Attack("Orc"));
        Assert.Throws<StrandException>(() => Service.Attack("Orc", "Kick"));
    }

    [Fact]
    public void PlayerFightersReadTheirButtons()
    {
        var knight = Knight(player: true);
        knight.Input = new MeleeInput(true, false);
        Run(Dt);
        var f = Service.Fighter("Knight");
        Assert.True(f.Attacking);
        Run(0.4);
        Assert.Equal(1, f.Swings);                           // holding is one press
        knight.Input = MeleeInput.None;
        Run(Dt);
        knight.Input = new MeleeInput(true, false);
        Run(Dt);
        Assert.Equal(2, f.Swings);                           // pressed in the recovery: the next attack at once
        Assert.Equal(2, f.Combo);

        knight.Input = new MeleeInput(false, true);
        Run(0.1);
        Assert.False(f.Blocking);                            // not during the wind-up or the strike
        Run(0.3);
        Assert.True(f.Blocking);                             // the recovery gives way to the guard
        knight.Input = MeleeInput.None;
        Run(Dt);
        Assert.False(f.Blocking);
    }

    [Fact]
    public void TheDeadDoNotFightAndAreNotHitAgain()
    {
        Knight();
        Orc(health: 10);
        w.On("Knight", MeleeIds.OnHit, "{}", LogNode("hit"));
        Service.Attack("Knight");
        Run(1);
        Assert.Equal(0, Health("Orc"));
        Assert.Equal(0, Service.Attack("Orc"));
        Assert.False(Service.Block("Orc"));
        Service.Attack("Knight");
        Run(1);
        Assert.Equal(new[] { "hit" }, w.Log);
    }

    [Fact]
    public void TheNodesWork()
    {
        Knight();
        Dummy("Dummy", new Vec3(0, 1, 1.2));
        w.OnCommand("Knight", "go",
            Node(MeleeIds.Attack, "{\"wait\":false}") + "," +
            LogSignal(Sig(MeleeIds.Combo)) + "," +
            Node(MeleeIds.Attack) + "," +
            Node(MeleeIds.Attack, "{\"attack\":\"Finisher\"}") + "," +
            If(Node(MeleeIds.IsAttacking), LogNode("busy")) + "," +
            Node(MeleeIds.SetPower, "{\"multiplier\":2}") + "," +
            Node(MeleeIds.Attack) + "," +
            If(Node(MeleeIds.InReach, "{\"target\":{\"object\":\"Dummy\"}}"), LogNode("reach")) + "," +
            Node(MeleeIds.Block, "{\"seconds\":0.3}") + "," +
            If(Node(MeleeIds.IsBlocking), LogNode("still blocking")) + "," +
            Node(MeleeIds.Stagger, "{\"seconds\":0.2}") + "," +
            If(Node(MeleeIds.IsStaggered), LogNode("stunned")));
        w.Send("go");
        Run(5);
        Assert.Empty(w.Errors);
        Assert.Equal(new[] { "1", "reach", "stunned" }, w.Log);
        Assert.Equal(100 - 10 - 12 - 20 - 20, Health("Dummy"));
    }
}
