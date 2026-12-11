using System;
using System.Linq;
using Strand.Json;
using Strand.Modules.Stats;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class StatsTests
{
    readonly TestWorld w = new(StatsNodes.AddTo);
    StatsService Service => StatsService.Of(w.Host);
    SimpleStatsWorld World => (SimpleStatsWorld)Service.World;

    static string Node(string type, string parameters = "{}") => "{\"type\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Sig(string type, string parameters = "{}") => "{\"signal\":\"" + type + "\",\"params\":" + parameters + "}";
    static string Arg(string name) => "{\"signal\":\"core.args.param@1\",\"params\":{\"name\":\"" + name + "\"}}";

    StatSheet Knight()
    {
        var sheet = StatSheet.WithHealth(100);
        sheet.Stats.Add(new StatDefinition("attack", 10));
        sheet.Stats.Add(new StatDefinition("defense", 0));
        sheet.Stats.Add(new StatDefinition("max-stamina", 50));
        sheet.Attributes.Add(new AttributeDefinition("stamina", "max-stamina", start: 1, regen: 10, regenDelay: 1));
        return World.Add("Knight", sheet);
    }

    [Fact]
    public void StatsAddFlatModifiersThenMultiplyByPercent()
    {
        Knight();
        Assert.Equal(10, Service.StatOf("Knight", "attack").Value);
        Service.AddModifier("Knight", "attack", "sword", 5, 0, 0);
        Service.AddModifier("Knight", "attack", "rage", 0, 50, 2);
        Assert.Equal(22.5, Service.StatOf("Knight", "attack").Value, 6);
        Service.AddModifier("Knight", "attack", "sword", 10, 0, 0); // same name replaces
        Assert.Equal(30, Service.StatOf("Knight", "attack").Value, 6);
        w.Tick(21, 0.1);                                              // rage ran out
        Assert.Equal(20, Service.StatOf("Knight", "attack").Value, 6);
        Assert.Equal(1, Service.RemoveModifier("Knight", "sword"));
        Assert.Equal(10, Service.StatOf("Knight", "attack").Value, 6);
    }

    [Fact]
    public void DamageUsesDefenseFiresTriggersAndDeathOnce()
    {
        Knight();
        w.On("Knight", StatsIds.OnDamage, "{}", LogSignal(Arg("amount")) + "," + LogSignal(Arg("kind")));
        w.On("Knight", StatsIds.OnChange, "{\"attribute\":\"health\"}", LogSignal(Arg("value")));
        w.On("Knight", StatsIds.OnEmpty, "{}", LogNode("dead"));
        w.On("Knight", StatsIds.OnDamage, "{\"kind\":\"fire\"}", LogNode("burnt"));
        Service.SetBase("Knight", "defense", 100);
        Assert.Equal(25, Service.Damage("Knight", 50, "hit", "Orc"), 6);
        w.Tick();
        Assert.Equal(new[] { "25", "hit", "75" }, w.Log);
        w.Log.Clear();
        Service.Damage("Knight", 1000, "fire", "Dragon");
        Service.Damage("Knight", 10, "hit", "Dragon");                 // already dead: no second death
        w.Tick();
        Assert.Equal(new[] { "500", "fire", "burnt", "0", "dead", "5", "hit" }, w.Log);
        Assert.True(Service.IsDead("Knight"));
        Assert.Empty(w.Errors);
    }

    [Fact]
    public void ObjectsWithoutStatsOnlyGetTheDamageTrigger()
    {
        w.On("Crate", StatsIds.OnDamage, "{}", LogNode("crack"));
        Assert.Equal(0, Service.Damage("Crate", 10, "hit", null));
        w.Tick();
        Assert.Equal(new[] { "crack" }, w.Log);
        var e = Assert.Throws<Strand.Runtime.StrandException>(() => Service.AttributeOf("Crate", "health"));
        Assert.Contains("has no stats", e.Message);
    }

    [Fact]
    public void AttributesStayBetweenZeroAndTheirMaximumAndRegenerateAfterADelay()
    {
        Knight();
        Assert.Equal(-50, Service.Change("Knight", "health", -50));
        Assert.Equal(50, Service.AttributeOf("Knight", "health").Current);
        Service.Change("Knight", "health", 500);
        Assert.Equal(100, Service.AttributeOf("Knight", "health").Current);
        Service.SetBase("Knight", "max-health", 80);                   // the maximum drops below the value
        Assert.Equal(80, Service.AttributeOf("Knight", "health").Current);

        Service.Change("Knight", "stamina", -30);
        w.Tick(5, 0.1);                                                // still in the delay
        Assert.Equal(20, Service.AttributeOf("Knight", "stamina").Current, 6);
        w.Tick(15, 0.1);                                               // 1 s of regen at 10/s
        Assert.InRange(Service.AttributeOf("Knight", "stamina").Current, 29, 31.01);
        w.Tick(50, 0.1);
        Assert.Equal(50, Service.AttributeOf("Knight", "stamina").Current, 6);
    }

    [Fact]
    public void EffectsPulseEverySecondChangeStatsAndEnd()
    {
        Knight();
        w.On("Knight", StatsIds.OnEffectStart, "{}", LogSignal(Arg("effect")));
        w.On("Knight", StatsIds.OnEffectEnd, "{\"effect\":\"poison\"}", LogNode("cured"));
        Service.AddEffect("Knight", "poison", 3, "attack", 0, -50, "health", -5, "Spider");
        Assert.Equal(5, Service.StatOf("Knight", "attack").Value, 6);
        w.Tick(10, 0.1);
        Assert.Equal(95, Service.AttributeOf("Knight", "health").Current, 6);
        Service.AddEffect("Knight", "poison", 3, "attack", 0, -50, "health", -5, "Spider"); // renewed: no second start
        w.Tick(35, 0.1);
        Assert.Equal(80, Service.AttributeOf("Knight", "health").Current, 6);
        Assert.False(Service.HasEffect("Knight", "poison"));
        Assert.Equal(10, Service.StatOf("Knight", "attack").Value, 6);
        Assert.Equal(new[] { "poison", "cured" }, w.Log);
    }

    [Fact]
    public void TheNodesWork()
    {
        Knight();
        w.OnCommand("Knight", "go",
            Node(StatsIds.Deal, "{\"amount\":30,\"kind\":\"hit\"}") + "," +
            LogSignal(Sig(StatsIds.AttributeValue)) + "," +
            LogSignal(Sig(StatsIds.AttributePercent)) + "," +
            Node(StatsIds.Change, "{\"attribute\":\"stamina\",\"amount\":-80,\"needsEnough\":true}") + "," +
            LogSignal(Sig(StatsIds.AttributeValue, "{\"attribute\":\"stamina\"}")) + "," +
            Node(StatsIds.AddModifier, "{\"stat\":\"max-health\",\"id\":\"ring\",\"flat\":20}") + "," +
            Node(StatsIds.Fill) + "," +
            LogSignal(Sig(StatsIds.AttributeMax)) + "," +
            LogSignal(Sig(StatsIds.AttributeValue)) + "," +
            Node(StatsIds.AddEffect, "{\"effect\":\"haste\",\"seconds\":0}") + "," +
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(StatsIds.HasEffect, "{\"effect\":\"haste\"}") + "],\"then\":[" + LogNode("hasted") + "]}}," +
            Node(StatsIds.Set, "{\"value\":0}") + "," +
            "{\"type\":\"core.control.if@1\",\"params\":{\"conditions\":[" + Node(StatsIds.IsDead) + "],\"then\":[" + LogNode("dead") + "]}}");
        w.Send("go");
        w.Tick();
        Assert.Empty(w.Errors);
        Assert.Equal(new[] { "70", "70", "50", "120", "120", "hasted", "dead" }, w.Log);
    }

    [Fact]
    public void SavingKeepsBasesValuesLastingModifiersAndEffects()
    {
        Knight();
        Service.SetBase("Knight", "attack", 14);
        Service.AddModifier("Knight", "max-health", "ring", 20, 0, 0);
        Service.Change("Knight", "health", -40);
        Service.AddEffect("Knight", "burning", 4, "", 0, 0, "health", -2);
        var saved = Service.Write(Service.Block("Knight"));
        var text = saved.ToString();

        var other = new TestWorld(StatsNodes.AddTo);
        var service = StatsService.Of(other.Host);
        ((SimpleStatsWorld)service.World).Add("Knight", Knight());
        service.Read(service.Block("Knight"), JsonValue.Parse(text));
        Assert.Equal(14, service.StatOf("Knight", "attack").Value);
        Assert.Equal(120, service.Block("Knight").MaxOf(service.AttributeOf("Knight", "health")));
        Assert.Equal(60, service.AttributeOf("Knight", "health").Current);
        Assert.True(service.HasEffect("Knight", "burning"));
        other.Tick(15, 0.1);
        Assert.Equal(58, service.AttributeOf("Knight", "health").Current);
    }
}
