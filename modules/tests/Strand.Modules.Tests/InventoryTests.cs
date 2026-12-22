using System.Collections.Generic;
using System.Linq;
using Strand.Json;
using Strand.Modules.Inventory;
using Strand.Runtime;
using Xunit;
using static Strand.Modules.Tests.TestWorld;

namespace Strand.Modules.Tests;

public class InventoryTests
{
    readonly TestWorld world = new(InventoryNodes.AddTo);
    InventoryService Inv => InventoryService.Of(world.Host);

    public InventoryTests()
    {
        Inv.Items.Add(new ItemDefinition("potion", "Potion") { MaxStack = 5, ConsumeOnUse = true, Properties = { ["heal"] = Strand.Values.Value.FromNumber(25) } });
        Inv.Items.Add(new ItemDefinition("sword", "Sword") { MaxStack = 1 });
        Inv.Items.Add(new ItemDefinition("coin", "Coin") { MaxStack = 0 });
    }

    static string Add(string item, int amount, string bag = "null") =>
        $$$"""{"type":"inventory.item.add@1","params":{"item":"{{{item}}}","amount":{{{amount}}},"bag":{{{bag}}}}}""";

    static string Obj(string name) => $$"""{"object":"{{name}}"}""";

    [Fact]
    public void ItemsStackUpToTheirLimitAndSlotsLimitStacks()
    {
        var bag = Inv.SetUpBag("Hero", slots: 3, name: "Backpack");
        Assert.Equal(7, Inv.Add(bag, Inv.RequireItem("potion"), 7)); // 5 + 2: two slots
        Assert.Equal(new[] { 5, 2 }, bag.Stacks.Select(s => s.Amount));
        Assert.Equal(1, Inv.Add(bag, Inv.RequireItem("sword"), 2)); // one slot left, a sword per slot
        Assert.True(bag.IsFull);
        Assert.Equal(3, Inv.Add(bag, Inv.RequireItem("potion"), 9)); // only room in the potion stack
        Assert.Equal(10, bag.Count("potion"));
        Assert.Equal(11, bag.Total);
        Assert.Equal(0, bag.SpaceFor(Inv.RequireItem("potion")));
    }

    [Fact]
    public void AddFailsWhenNotEverythingFits()
    {
        Inv.SetUpBag("Hero", 1, "Pouch");
        world.OnCommand("Hero", "go", Add("sword", 2) + "," + """{"type":"core.control.else@1","params":{"then":[""" + LogNode("full") + "]}}");
        world.Send("go");
        Assert.Equal(new[] { "full" }, world.Log);
        Assert.Equal(1, Inv.BagOf("Hero").Count("sword"));
    }

    [Fact]
    public void RemoveIsAllOrNothing()
    {
        var bag = Inv.BagOf("Hero");
        Inv.Add(bag, Inv.RequireItem("coin"), 3);
        Assert.False(Inv.Remove(bag, Inv.RequireItem("coin"), 5));
        Assert.Equal(3, bag.Count("coin"));
        Assert.True(Inv.Remove(bag, Inv.RequireItem("coin"), 3));
        Assert.True(bag.IsEmpty);
    }

    [Fact]
    public void MoveTakesWhatThereIsAndWhatFits()
    {
        var chest = Inv.BagOf("Chest");
        var hero = Inv.SetUpBag("Hero", 1, "Pouch");
        Inv.Add(chest, Inv.RequireItem("potion"), 8);
        Inv.Add(chest, Inv.RequireItem("sword"), 1);
        Assert.Equal(5, Inv.Move(chest, hero, Inv.RequireItem("potion"), 8)); // one stack of 5 fits
        Assert.False(Inv.MoveAll(chest, hero)); // the pouch is full
        Assert.Equal(3, chest.Count("potion"));
        hero.GetType(); // keep analyzers quiet about unused
        var big = Inv.BagOf("Wagon");
        Assert.True(Inv.MoveAll(chest, big));
        Assert.True(chest.IsEmpty);
        Assert.Equal(1, big.Count("sword"));
    }

    [Fact]
    public void UsingConsumesAndFiresTheTriggerWithTheOwnerAsTarget()
    {
        Inv.Add(Inv.BagOf("Hero"), Inv.RequireItem("potion"), 2);
        world.On("Hero", InventoryIds.OnUsed, """{"item":"potion"}""",
            LogSignal("""{"signal":"core.args.param@1","params":{"name":"name"}}""") + "," +
            LogSignal("""{"signal":"inventory.item.count@1","params":{"item":"potion","bag":{"object":"target"}}}""") + "," +
            LogSignal("""{"signal":"inventory.item.property@1","params":{"property":"heal","item":{"signal":"core.args.param@1","params":{"name":"item"}}}}"""));
        world.On("Hero", InventoryIds.OnUsed, """{"item":"sword"}""", LogNode("wrong item"));
        world.On("Chest", InventoryIds.OnUsed, """{"item":""}""", LogNode("wrong bag"));
        world.OnCommand("Hero", "drink", """{"type":"inventory.item.use@1","params":{"item":"potion"}}""");

        world.Send("drink");
        Assert.Equal(new[] { "Potion", "1", "25" }, world.Log);
        Assert.Empty(world.Errors);
    }

    [Fact]
    public void AddedAndRemovedTriggersFilterByItemAndBag()
    {
        world.On("Hero", InventoryIds.OnAdded, """{"item":""}""",
            LogSignal("""{"signal":"core.text.concat@1","params":{"parts":["+",{"signal":"core.args.param@1","params":{"name":"amount"}}," ",{"signal":"core.args.param@1","params":{"name":"item"}}]}}"""));
        world.On("Hero", InventoryIds.OnRemoved, """{"item":"coin"}""", LogNode("coin out"));
        world.On("Shop", InventoryIds.OnAdded, """{"item":"coin","bag":{"object":"Hero"}}""", LogNode("shop saw hero's coins"));
        world.OnCommand("Hero", "go",
            Add("coin", 4) + "," + Add("potion", 1) + "," +
            """{"type":"inventory.item.move@1","params":{"item":"coin","amount":3,"from":null,"to":{"object":"Shop"}}}""");
        world.Send("go");
        Assert.Equal(new[] { "+4 coin", "shop saw hero's coins", "+1 potion", "coin out" }, world.Log);
        Assert.Equal(3, Inv.BagOf("Shop").Count("coin"));
    }

    [Fact]
    public void HasConditionChecksTheAmount()
    {
        world.OnCommand("Hero", "check",
            """{"type":"core.control.if@1","params":{"conditions":[{"type":"inventory.item.has@1","params":{"item":"coin","amount":3}}],"then":[""" + LogNode("rich") + "]}}," +
            """{"type":"core.control.else@1","params":{"then":[""" + LogNode("poor") + "]}}");
        Inv.Add(Inv.BagOf("Hero"), Inv.RequireItem("coin"), 2);
        world.Send("check");
        Inv.Add(Inv.BagOf("Hero"), Inv.RequireItem("coin"), 1);
        world.Send("check");
        Assert.Equal(new[] { "poor", "rich" }, world.Log);
    }

    [Fact]
    public void UnknownItemsEndTheRunWithAClearError()
    {
        world.OnCommand("Hero", "go", Add("dragon", 1));
        world.Send("go");
        Assert.Equal(new[] { "There is no item with the id 'dragon'" }, world.Errors);

        Inv.CreateUnknownItems = true;
        world.Send("go");
        Assert.Equal(1, Inv.BagOf("Hero").Count("dragon"));
    }

    [Fact]
    public void NegativeAmountsAreErrors()
    {
        world.OnCommand("Hero", "go", Add("coin", -1));
        world.Send("go");
        Assert.Contains("cannot be negative", world.Errors.Single());
    }

    [Fact]
    public void SavedBagsReadBackWithoutFiringTriggers()
    {
        var bag = Inv.BagOf("Hero");
        Inv.Add(bag, Inv.RequireItem("potion"), 7);
        Inv.Add(bag, Inv.RequireItem("sword"), 1);
        var saved = InventoryService.Write(bag);
        string json = saved["items"]!.ToString();
        Assert.NotNull(saved["wealth"]);
        Assert.NotNull(saved["hotbar"]);
        Assert.Equal("""[{"item":"potion","amount":5},{"item":"potion","amount":2},{"item":"sword","amount":1}]""", json);

        world.On("Hero", InventoryIds.OnAdded, """{"item":""}""", LogNode("added"));
        Inv.Clear(bag);
        var changed = new List<Bag>();
        Inv.Changed += changed.Add;
        var unknown = Inv.Read(bag, JsonValue.Parse("""[{"item":"potion","amount":7},{"item":"ghost","amount":1}]"""));
        Assert.Equal(new[] { "ghost" }, unknown);
        Assert.Equal(7, bag.Count("potion"));
        Assert.Empty(world.Log);
        Assert.Single(changed);
    }

    sealed class FakeView : IInventoryView
    {
        public readonly List<string> Calls = new();
        public void OpenWith(Bag bag, Bag? other, WindowMode mode, string title) => Open(bag, title);
        public void Open(Bag bag, string title) => Calls.Add("open " + title);
        public void Close() => Calls.Add("close");
    }

    [Fact]
    public void WindowOpensTogglesAndWaitsUntilClosed()
    {
        var view = new FakeView();
        Inv.View = view;
        Inv.SetUpBag("Chest", 0, "Old chest");
        world.OnCommand("Hero", "toggle", """{"type":"inventory.ui.toggle@1","params":{}}""");
        world.OnCommand("Hero", "loot", """{"type":"inventory.ui.open@1","params":{"bag":{"object":"Chest"},"mode":"wait"}},""" + LogNode("closed"));

        world.Send("toggle");
        Assert.True(Inv.IsOpen);
        world.Send("toggle");
        Assert.False(Inv.IsOpen);

        world.Send("loot");
        world.Tick(3);
        Assert.Empty(world.Log);
        Inv.NotifyClosed(); // the player closed it
        world.Tick();
        Assert.Equal(new[] { "closed" }, world.Log);
        Assert.Equal(new[] { "open Hero", "close", "open Old chest" }, view.Calls);
    }
}
