using System;
using Strand.Catalog;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Inventory
{
    public static partial class InventoryIds
    {
        // Copies, bags, sockets, cooldowns, hotbar
        public const string SetValue = "inventory.copy.set-value@1";
        public const string CopyValue = "inventory.copy.value@1";
        public const string Sort = "inventory.bag.sort@1";
        public const string Expand = "inventory.bag.expand@1";
        public const string CanAdd = "inventory.bag.can-add@1";
        public const string Weight = "inventory.bag.weight@1";
        public const string IsKind = "inventory.item.is-kind@1";
        public const string Price = "inventory.item.price@1";
        public const string Attach = "inventory.socket.attach@1";
        public const string Detach = "inventory.socket.detach@1";
        public const string CanAttach = "inventory.socket.can-attach@1";
        public const string OnAttach = "inventory.socket.on-attach@1";
        public const string OnDetach = "inventory.socket.on-detach@1";
        public const string StartCooldown = "inventory.cooldown.start@1";
        public const string ClearCooldown = "inventory.cooldown.clear@1";
        public const string IsCooling = "inventory.cooldown.is-cooling@1";
        public const string CooldownLeft = "inventory.cooldown.left@1";
        public const string SetHotbar = "inventory.hotbar.set@1";
        public const string UseHotbar = "inventory.hotbar.use@1";

        // Money and shops
        public const string ChangeWealth = "inventory.wealth.change@1";
        public const string MoveWealth = "inventory.wealth.move@1";
        public const string HasWealth = "inventory.wealth.has@1";
        public const string Wealth = "inventory.wealth.amount@1";
        public const string WealthText = "inventory.wealth.text@1";
        public const string OnWealth = "inventory.wealth.on-change@1";
        public const string Buy = "inventory.shop.buy@1";
        public const string Sell = "inventory.shop.sell@1";
        public const string CanBuy = "inventory.shop.can-buy@1";
        public const string CanSell = "inventory.shop.can-sell@1";
        public const string ShopPrice = "inventory.shop.price@1";
        public const string OnBuy = "inventory.shop.on-buy@1";
        public const string OnSell = "inventory.shop.on-sell@1";

        // Crafting
        public const string Craft = "inventory.craft.make@1";
        public const string Dismantle = "inventory.craft.dismantle@1";
        public const string CanCraft = "inventory.craft.can-make@1";
        public const string CanDismantle = "inventory.craft.can-dismantle@1";
        public const string OnCraft = "inventory.craft.on-craft@1";
        public const string OnDismantle = "inventory.craft.on-dismantle@1";

        // Windows
        public const string OpenTransfer = "inventory.ui.open-transfer@1";
        public const string OpenShop = "inventory.ui.open-shop@1";
        public const string OpenCrafting = "inventory.ui.open-crafting@1";

        /// <summary>The hint of recipe id parameters.</summary>
        public const string RecipeHint = "recipe";
        /// <summary>The hint of currency id parameters.</summary>
        public const string CurrencyHint = "currency";
    }

    public static partial class InventoryNodes
    {
        static void AddMore(NodeCatalog catalog)
        {
            // ---- copies
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.SetValue, "Set item value", Act(SetCopyValue),
                    Item(), Bag("bag"), String("property", null).WithDescription("The value's name: durability, charges, owner."),
                    Any("value", JsonValue.FromNumber(0)), Enum("mode", "set", "set", "add").WithOptionLabel("set", "to").WithOptionLabel("add", "plus"))
                .WithDescription("Gives one copy of an item a value of its own: a sword's durability, a lamp's oil. It acts on the bag's first copy that has values (else its first stack) and finishes with ok = false when the bag has none. With \"plus\", adds to a number (a negative value takes away).")
                .WithIcon("pencil").WithSummary("Set {property} of {item} in {bag} {mode} {value}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.CopyValue, "Item value", ParamType.Any,
                    c =>
                    {
                        var service = Service(c);
                        var stack = service.StackOf(BagOf(c, "bag"), ItemOf(c));
                        return stack != null ? service.ValueOf(stack, c.Text("property")) : service.PropertyOf(ItemOf(c), c.Text("property"));
                    },
                    Item(), Bag("bag"), String("property", null).WithDescription("The value's name."))
                .WithDescription("A value of the copy a bag holds: its own value (Set item value), else the item's property. Numbers add what its sockets hold under the same name.")
                .WithIcon("tag").WithSummary("{property} of the {item} in {bag}"));

            // ---- bags
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Sort, "Sort bag", Act(c => Service(c).Sort(BagOf(c, "bag"), c.Enum("by"))),
                    Bag("bag"), Enum("by", "name", "name", "kind", "price", "amount", "weight"))
                .WithDescription("Merges part-filled stacks and orders the items. A grid bag is packed again, the biggest items first; ok = false when they could not be packed (nothing moves then).")
                .WithIcon("list-ordered").WithSummary("Sort {bag} by {by}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Expand, "Expand bag", Act(c =>
                    {
                        int n = (int)c.Integer("amount");
                        var bag = BagOf(c, "bag");
                        return c.Enum("what") switch
                        {
                            "columns" => Service(c).Expand(bag, n, 0, 0),
                            "rows" => Service(c).Expand(bag, 0, n, 0),
                            _ => Service(c).Expand(bag, 0, 0, n),
                        };
                    }),
                    Bag("bag"), Integer("amount", 1).WithDescription("How many to add; negative makes it smaller."), Enum("what", "slots", "slots", "rows", "columns"))
                .WithDescription("Makes a bag bigger, like a backpack upgrade: a list bag gets slots, a grid bag rows or columns. Finishes with ok = false when making it smaller would leave items without room.")
                .WithIcon("scaling").WithSummary("Add {amount} {what} to {bag}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.CanAdd, "Has room for", c => BagOf(c, "bag").SpaceFor(ItemOf(c)) >= Positive(c, "amount"), Item(), Amount(), Bag("bag"))
                .WithDescription("True when this many of an item fit in a bag: room in its stacks, free slots or cells, and weight.")
                .WithIcon("package-check").WithSummary("{bag} has room for {amount} {item}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Weight, "Bag weight", ParamType.Number, c =>
                    {
                        var bag = BagOf(c, "bag");
                        return Value.FromNumber(c.Enum("which") switch
                        {
                            "max" => bag.MaxWeight,
                            "free" => bag.MaxWeight > 0 ? Math.Max(0, bag.MaxWeight - bag.Weight) : 0,
                            _ => bag.Weight,
                        });
                    },
                    Bag("bag"), Enum("which", "current", "current", "max", "free"))
                .WithDescription("How heavy a bag's items are, its Max Weight, or the weight it can still take (0 when it has no limit).")
                .WithIcon("weight").WithSummary("{which} weight of {bag}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.IsKind, "Item is a kind of", c => Service(c).IsKindOf(ItemOf(c), c.Text("kind")), Item(),
                    String("kind", null).WithHint(InventoryIds.ItemHint).WithDescription("An item that others name as their Parent: weapon, potion."))
                .WithDescription("True when the item is this item or a kind of it (its Parent, or its Parent's Parent).")
                .WithIcon("git-branch").WithSummary("{item} is a kind of {kind}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Price, "Item price", ParamType.Number, c => Value.FromNumber(ItemOf(c).Price), Item())
                .WithDescription("What one of an item is worth, before a shop's rates.")
                .WithIcon("coins").WithSummary("price of {item}"));

            // ---- sockets
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Attach, "Attach to socket", Act(c => Service(c).Attach(BagOf(c, "bag"), ItemOf(c), GemOf(c))),
                    Item(), Gem(), Bag("bag"))
                .WithDescription("Puts one gem (rune, scope) from the bag into a free socket of an item there. Its number values add to the item's. Finishes with ok = false when there is no gem, no free socket or the socket does not take it.")
                .WithIcon("gem").WithSummary("Attach {gem} to {item} in {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Detach, "Take out of socket", Act(c => Service(c).Detach(BagOf(c, "bag"), ItemOf(c), c.Text("gem"))),
                    Item(), String("gem", "").WithHint(InventoryIds.ItemHint).WithDescription("The socketed item to take out. Empty: the last one."), Bag("bag"))
                .WithDescription("Takes a socketed item out of an item and back into the bag. Finishes with ok = false when there is none or no room.")
                .WithIcon("gem").WithSummary("Take [{gem} ]out of {item} in {bag}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.CanAttach, "Can attach", c =>
                    {
                        var bag = BagOf(c, "bag");
                        var gem = GemOf(c);
                        if (bag.Count(gem) < 1) return false;
                        foreach (var s in bag.Stacks) if (s.Item.Id == c.Text("item") && Service(c).CanAttach(s, gem)) return true;
                        return false;
                    },
                    Item(), Gem(), Bag("bag"))
                .WithDescription("True when the bag holds the gem and an item with a free socket that takes it.")
                .WithIcon("gem").WithSummary("{gem} can go in {item} in {bag}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnAttach, "When attached to a socket", TriggerItem(), Bag("bag"))
                .WithDescription("Fires when something is put in an item's socket. Target is the bag's owner; Args: item, name, gem.")
                .WithIcon("gem").WithSummary("When something is attached to {item} in {bag}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnDetach, "When taken out of a socket", TriggerItem(), Bag("bag"))
                .WithDescription("Fires when something is taken out of an item's socket. Target is the bag's owner; Args: item, name, gem.")
                .WithIcon("gem").WithSummary("When something is taken out of {item} in {bag}"));

            // ---- cooldowns
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.StartCooldown, "Start item cooldown", Act(c =>
                    {
                        var item = ItemOf(c);
                        double seconds = c.Number("seconds");
                        Service(c).StartCooldown(BagOf(c, "bag"), item, seconds < 0 ? item.Cooldown : seconds);
                        return true;
                    }),
                    Item(), Bag("bag"), Number("seconds", -1).WithDescription("How long. Negative: the item's own Cooldown."))
                .WithDescription("Makes an item (and every item in its cooldown group) wait before it can be used again from this bag. Using an item with a Cooldown starts it by itself.")
                .WithIcon("timer").WithSummary("Start the cooldown of {item} in {bag}[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.ClearCooldown, "Clear item cooldown", Act(c =>
                    {
                        string id = c.Text("item");
                        Service(c).ClearCooldowns(BagOf(c, "bag"), id.Length == 0 ? null : ItemOf(c));
                        return true;
                    }),
                    TriggerItem().WithDescription("The item's id. Empty: every cooldown of the bag."), Bag("bag"))
                .WithDescription("Ends a cooldown so the item can be used at once.")
                .WithIcon("timer").WithSummary("Clear the cooldown of [{item} in ]{bag}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.IsCooling, "Item is cooling down", c => Service(c).CooldownLeft(BagOf(c, "bag"), ItemOf(c)) > 0, Item(), Bag("bag"))
                .WithDescription("True while an item waits before it can be used again from this bag.")
                .WithIcon("timer").WithSummary("{item} in {bag} is cooling down"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.CooldownLeft, "Cooldown left", ParamType.Number, c => Value.FromNumber(Service(c).CooldownLeft(BagOf(c, "bag"), ItemOf(c))), Item(), Bag("bag"))
                .WithDescription("Seconds left before an item can be used again; 0 when it is ready.")
                .WithIcon("timer").WithSummary("cooldown left of {item} in {bag}"));

            // ---- hotbar
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.SetHotbar, "Put on hotbar", Act(c =>
                    {
                        Service(c).SetHotbar(BagOf(c, "bag"), (int)c.Integer("slot") - 1, c.Text("item"));
                        return true;
                    }),
                    TriggerItem().WithDescription("The item's id. Empty clears the slot."), Integer("slot", 1).WithDescription("The slot, 1 first."), Bag("bag"))
                .WithDescription("Puts an item on a slot of a bag's hotbar (a Strand Hotbar shows it; its key uses it). An item sits on one slot at most.")
                .WithIcon("layout-list").WithSummary("Put [{item} ]on hotbar slot {slot} of {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.UseHotbar, "Use hotbar slot", Act(c => Service(c).UseHotbar(BagOf(c, "bag"), (int)c.Integer("slot") - 1)),
                    Integer("slot", 1).WithDescription("The slot, 1 first."), Bag("bag"))
                .WithDescription("Uses the item on a hotbar slot, like pressing its key. Finishes with ok = false when the slot is empty, the bag has none or it is cooling down.")
                .WithIcon("layout-list").WithSummary("Use hotbar slot {slot} of {bag}"));

            // ---- money
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.ChangeWealth, "Change money", Act(c =>
                    {
                        var bag = BagOf(c, "bag");
                        if (c.Enum("mode") == "set") { Service(c).SetWealth(bag, c.Text("currency"), c.Number("amount")); return true; }
                        return Service(c).ChangeWealth(bag, c.Text("currency"), c.Number("amount"));
                    }),
                    Bag("bag"), Number("amount", 10).WithDescription("How much. Negative spends."), Currency(),
                    Enum("mode", "add", "add", "set").WithOptionLabel("add", "add").WithOptionLabel("set", "set to"))
                .WithDescription("Gives or takes money (gold, credits). Spending more than the bag has changes nothing and finishes with ok = false, so an Else can say \"Not enough gold\".")
                .WithIcon("coins").WithSummary("{mode} {amount} {currency} [to ]{bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.MoveWealth, "Move money", Act(c =>
                    {
                        var service = Service(c);
                        var from = BagOf(c, "from");
                        double amount = c.Number("amount");
                        double want = amount < 0 ? service.WealthOf(from, c.Text("currency")) : amount;
                        return service.MoveWealth(from, BagOf(c, "to"), c.Text("currency"), want) >= want - 1e-9;
                    }),
                    Number("amount", -1).WithDescription("How much. Negative: all of it."), Currency(), Bag("from").WithLabel("From"), Bag("to").WithLabel("To"))
                .WithDescription("Moves money from one bag to another (loot a purse, pay a toll). Moves what there is; ok = false when that is less than asked.")
                .WithIcon("coins").WithSummary("Move {amount} {currency} from {from} to {to}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.HasWealth, "Has money", c => Service(c).WealthOf(BagOf(c, "bag"), c.Text("currency")) + 1e-9 >= c.Number("amount"),
                    Bag("bag"), Number("amount", 10), Currency())
                .WithDescription("True when a bag carries at least this much money.")
                .WithIcon("coins").WithSummary("{bag} has {amount} {currency}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Wealth, "Money", ParamType.Number, c => Value.FromNumber(Service(c).WealthOf(BagOf(c, "bag"), c.Text("currency"))), Bag("bag"), Currency())
                .WithDescription("How much money a bag carries, in the currency's smallest coin.")
                .WithIcon("coins").WithSummary("{currency} of {bag}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.WealthText, "Money as text", ParamType.String, c =>
                    {
                        var service = Service(c);
                        return Value.FromText(service.Format(c.Text("currency"), service.WealthOf(BagOf(c, "bag"), c.Text("currency"))));
                    },
                    Bag("bag"), Currency())
                .WithDescription("A bag's money written with its currency's coins: \"1g 20s 5c\".")
                .WithIcon("coins").WithSummary("{currency} of {bag} as text"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnWealth, "When money changes", Currency().WithDescription("The currency's id. Empty means any."), Bag("bag"))
                .WithDescription("Fires when a bag's money goes up or down. Target is the bag's owner; Args: currency, amount (now), change.")
                .WithIcon("coins").WithSummary("When {currency} of {bag} changes"));

            // ---- shops
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Buy, "Buy item", Act(c => Service(c).Buy(BagOf(c, "shop"), BagOf(c, "client"), ItemOf(c), Positive(c, "amount"))),
                    Item(), Amount(), Shop(), Client())
                .WithDescription("Buys items from a shop: the client pays the shop's price and gets them. All or nothing: ok = false when the shop lacks them, or the client lacks money or room.")
                .WithIcon("shopping-cart").WithSummary("{client} buys {amount} {item} from {shop}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Sell, "Sell item", Act(c => Service(c).Sell(BagOf(c, "shop"), BagOf(c, "client"), ItemOf(c), Positive(c, "amount"))),
                    Item(), Amount(), Shop(), Client())
                .WithDescription("Sells items to a shop for its price. All or nothing: ok = false when the client lacks them, or the shop does not buy them or cannot pay.")
                .WithIcon("coins").WithSummary("{client} sells {amount} {item} to {shop}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.CanBuy, "Can buy", c => Service(c).Buy(BagOf(c, "shop"), BagOf(c, "client"), ItemOf(c), Positive(c, "amount"), dryRun: true),
                    Item(), Amount(), Shop(), Client())
                .WithDescription("True when the client could buy this now: the shop has them and the client has the money and room.")
                .WithIcon("shopping-cart").WithSummary("{client} can buy {amount} {item} from {shop}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.CanSell, "Can sell", c => Service(c).Sell(BagOf(c, "shop"), BagOf(c, "client"), ItemOf(c), Positive(c, "amount"), dryRun: true),
                    Item(), Amount(), Shop(), Client())
                .WithDescription("True when the client could sell this now.")
                .WithIcon("coins").WithSummary("{client} can sell {amount} {item} to {shop}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.ShopPrice, "Shop price", ParamType.Number, c =>
                    {
                        var shop = BagOf(c, "shop");
                        var item = ItemOf(c);
                        return Value.FromNumber(c.Enum("side") == "sell" ? Service(c).SellPrice(shop, item) : Service(c).BuyPrice(shop, item));
                    },
                    Item(), Shop(), Enum("side", "buy", "buy", "sell").WithOptionLabel("buy", "to buy").WithOptionLabel("sell", "to sell"))
                .WithDescription("What a shop charges for one item, or pays for one.")
                .WithIcon("coins").WithSummary("price of {item} at {shop} {side}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnBuy, "When an item is bought", TriggerItem(), Shop())
                .WithDescription("Fires when someone buys from a shop. Target is the client; Args: item, name, amount, price (paid in all).")
                .WithIcon("shopping-cart").WithSummary("When {item} is bought from {shop}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnSell, "When an item is sold", TriggerItem(), Shop())
                .WithDescription("Fires when someone sells to a shop. Target is the client; Args: item, name, amount, price (paid in all).")
                .WithIcon("coins").WithSummary("When {item} is sold to {shop}"));

            // ---- crafting
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Craft, "Craft", Act(c => Service(c).Craft(BagOf(c, "bag"), RecipeOf(c), Positive(c, "amount"))),
                    Recipe(), Integer("amount", 1).WithDescription("How many times."), Bag("bag"))
                .WithDescription("Makes a recipe from the bag's items: takes the ingredients, puts in the results. All or nothing: ok = false when an ingredient is missing or the results do not fit.")
                .WithIcon("hammer").WithSummary("Craft {recipe}[ ×{amount}] in {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Dismantle, "Dismantle", Act(c => Service(c).Dismantle(BagOf(c, "bag"), ItemOf(c), Positive(c, "amount"))),
                    Item(), Amount(), Bag("bag"))
                .WithDescription("Breaks items into their parts (an item's Dismantle list); what was in their sockets comes back too. ok = false when the bag lacks them or the parts do not fit.")
                .WithIcon("wrench").WithSummary("Dismantle {amount} {item} in {bag}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.CanCraft, "Can craft", c => Service(c).Craft(BagOf(c, "bag"), RecipeOf(c), Positive(c, "amount"), dryRun: true),
                    Recipe(), Integer("amount", 1), Bag("bag"))
                .WithDescription("True when the bag has the ingredients and room for the results.")
                .WithIcon("hammer").WithSummary("{bag} can craft {recipe}[ ×{amount}]"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.CanDismantle, "Can dismantle", c => Service(c).Dismantle(BagOf(c, "bag"), ItemOf(c), Positive(c, "amount"), dryRun: true),
                    Item(), Amount(), Bag("bag"))
                .WithDescription("True when the bag holds the items, they break into something and the parts fit.")
                .WithIcon("wrench").WithSummary("{bag} can dismantle {amount} {item}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnCraft, "When crafted", String("recipe", "").WithHint(InventoryIds.RecipeHint).WithDescription("The recipe's id. Empty means any."), Bag("bag"))
                .WithDescription("Fires when a recipe is made. Target is the bag's owner; Args: recipe, name, item (its first result), amount (times).")
                .WithIcon("hammer").WithSummary("When {recipe} is crafted in {bag}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnDismantle, "When dismantled", TriggerItem(), Bag("bag"))
                .WithDescription("Fires when items are dismantled. Target is the bag's owner; Args: item, name, amount.")
                .WithIcon("wrench").WithSummary("When {item} is dismantled in {bag}"));

            // ---- windows
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.OpenTransfer, "Open two bags", () => new OpenWindow(WindowMode.Transfer),
                    Bag("bag").WithLabel("Bag"), Bag("other").WithLabel("Other bag").WithDescription("The chest, bank or stash shown beside the bag."), String("title", ""), Wait())
                .WithDescription("Shows two bags side by side (a chest, a bank, a stash). Clicking an item moves it across; dragging puts it where it drops.")
                .WithIcon("archive-restore").WithSummary("Open {bag} beside {other}[ titled {title}][ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.OpenShop, "Open shop", () => new OpenWindow(WindowMode.Shop),
                    Shop(), Client(), String("title", ""), Wait())
                .WithDescription("Shows a shop's stock beside the client's bag, with prices and money. Clicking the shop's items buys them; clicking the client's sells them.")
                .WithIcon("store").WithSummary("Open the shop {shop} for {client}[ titled {title}][ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.OpenCrafting, "Open crafting", () => new OpenWindow(WindowMode.Craft),
                    Bag("bag"), String("station", "").WithDescription("Lists only the recipes made here (anvil, alchemy). Empty: every recipe."), String("title", ""), Wait())
                .WithDescription("Shows the recipes of a station, what each needs and what the bag has, with a button to make them. Items with parts are dismantled from their menu.")
                .WithIcon("hammer").WithSummary("Open crafting[ at {station}] for {bag}[ titled {title}][ {mode}]"));
        }

        static bool SetCopyValue(InstructionContext c)
        {
            var service = Service(c);
            var bag = BagOf(c, "bag");
            var stack = service.StackOf(bag, ItemOf(c));
            if (stack == null) return false;
            string name = c.Text("property");
            var v = c.Any("value");
            if (c.Enum("mode") == "add")
            {
                var now = stack.Properties.TryGetValue(name, out var own) ? own : service.PropertyOf(stack.Item, name);
                double before = now.Kind == ValueKind.Number ? now.AsNumber : 0;
                v = Value.FromNumber(before + (v.Kind == ValueKind.Number ? v.AsNumber : 0));
            }
            service.SetValue(bag, stack, name, v);
            return true;
        }

        static Func<Instruction> Act(Func<InstructionContext, bool> run)
        {
            var shared = new Simple(run);
            return () => shared;
        }

        static ParamDescriptor Gem() => String("gem", null).WithHint(InventoryIds.ItemHint).WithDescription("The item that goes in the socket.");
        static ParamDescriptor Currency() => String("currency", "").WithHint(InventoryIds.CurrencyHint).WithDescription("The currency's id. Empty: the game's first currency.");
        static ParamDescriptor Recipe() => String("recipe", null).WithHint(InventoryIds.RecipeHint).WithDescription("The recipe's id.");
        static ParamDescriptor Shop() => Object("shop").WithLabel("Shop").WithDescription("The object whose bag is the shop's stock (a Strand Shop sets its prices).");
        static ParamDescriptor Client() => Object("client").WithLabel("Client").WithDescription("Who buys and sells: the player.");
        static ParamDescriptor Wait() => Enum("mode", "continue", "continue", "wait").WithOptionLabel("continue", "and go on").WithOptionLabel("wait", "and wait until it closes");

        internal static ItemDefinition GemOf(NodeContext c) => Service(c).RequireItem(c.Text("gem"));
        internal static RecipeDefinition RecipeOf(NodeContext c) => Service(c).RequireRecipe(c.Text("recipe"));
    }

    /// <summary>An Instruction that does one thing at once: ok when it returns true.</summary>
    sealed class Simple : Instruction
    {
        readonly Func<InstructionContext, bool> run;

        public Simple(Func<InstructionContext, bool> run) { this.run = run; }

        protected override Step Enter(InstructionContext ctx) => run(ctx) ? Step.Next : Step.Fail;
    }
}
