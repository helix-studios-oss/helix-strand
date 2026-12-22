using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Inventory
{
    /// <summary>Node ids of the inventory module (spec: modules/inventory/spec/inventory-v0.md).</summary>
    public static partial class InventoryIds
    {
        public const string Add = "inventory.item.add@1";
        public const string Remove = "inventory.item.remove@1";
        public const string Use = "inventory.item.use@1";
        public const string Move = "inventory.item.move@1";
        public const string MoveAll = "inventory.bag.move-all@1";
        public const string Clear = "inventory.bag.clear@1";
        public const string Open = "inventory.ui.open@1";
        public const string Close = "inventory.ui.close@1";
        public const string Toggle = "inventory.ui.toggle@1";

        public const string Has = "inventory.item.has@1";
        public const string IsFull = "inventory.bag.is-full@1";
        public const string IsEmpty = "inventory.bag.is-empty@1";
        public const string IsOpen = "inventory.ui.is-open@1";

        public const string Count = "inventory.item.count@1";
        public const string Total = "inventory.bag.total@1";
        public const string Name = "inventory.item.name@1";
        public const string Property = "inventory.item.property@1";

        public const string OnAdded = "inventory.item.on-added@1";
        public const string OnRemoved = "inventory.item.on-removed@1";
        public const string OnUsed = "inventory.item.on-used@1";

        /// <summary>The hint of item id parameters: engines show an item picker.</summary>
        public const string ItemHint = "item";
    }

    /// <summary>Adds the inventory nodes to a catalog. Engines call it from their node provider.</summary>
    public static partial class InventoryNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Instructions
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Add, "Add item", () => AddItem.Shared, Item(), Amount(), Bag("bag"))
                .WithDescription("Puts items in a bag. When they do not all fit, adds what fits and finishes with ok = false.")
                .WithIcon("package-plus").WithSummary("Add {amount} {item} to {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Remove, "Remove item", () => RemoveItem.Shared, Item(), Amount(), Bag("bag"))
                .WithDescription("Takes items out of a bag. When the bag holds fewer, removes nothing and finishes with ok = false, so an Else can handle it.")
                .WithIcon("package-minus").WithSummary("Remove {amount} {item} from {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Use, "Use item", () => UseItem.Shared, Item(), Bag("bag"))
                .WithDescription("Uses an item the bag holds: fires \"When an item is used\" (Target is the bag's owner) and takes one away if the item is consumed on use. Finishes with ok = false when the bag has none.")
                .WithIcon("hand").WithSummary("Use {item} from {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Move, "Move item", () => MoveItem.Shared, Item(), Amount(), Bag("from").WithLabel("From"), Bag("to").WithLabel("To"))
                .WithDescription("Moves items from one bag to another (a chest to the player, the player to a shop). Moves what there is and what fits; finishes with ok = false when that is fewer than asked.")
                .WithIcon("arrow-right-left").WithSummary("Move {amount} {item} from {from} to {to}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.MoveAll, "Take everything", () => MoveAll.Shared, Bag("from").WithLabel("From"), Bag("to").WithLabel("To"))
                .WithDescription("Moves every item that fits from one bag to another, like looting a chest. Finishes with ok = false when something stays behind.")
                .WithIcon("archive-restore").WithSummary("Move everything from {from} to {to}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Clear, "Empty bag", () => ClearBag.Shared, Bag("bag"))
                .WithDescription("Removes every item from a bag.")
                .WithIcon("package-x").WithSummary("Empty {bag}"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Open, "Open inventory", () => new OpenWindow(), Bag("bag"), String("title", ""),
                    Enum("mode", "continue", "continue", "wait").WithOptionLabel("continue", "and go on").WithOptionLabel("wait", "and wait until it closes"))
                .WithDescription("Shows the inventory window with a bag's items. The player clicks an item to use it. With \"wait until it closes\", the list goes on only when the window closes.")
                .WithIcon("backpack").WithSummary("Open the inventory of {bag}[ titled {title}][ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Close, "Close inventory", () => CloseWindow.Shared)
                .WithDescription("Hides the inventory window.")
                .WithIcon("x").WithSummary("Close the inventory"));
            catalog.Add(NodeDescriptor.Instruction(InventoryIds.Toggle, "Show or hide inventory", () => ToggleWindow.Shared, Bag("bag"), String("title", ""))
                .WithDescription("Opens the inventory window when it is closed and closes it when it is open. Bind it to a key.")
                .WithIcon("backpack").WithSummary("Show or hide the inventory of {bag}[ titled {title}]"));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.Has, "Has item", c => Service(c).BagOf(c.RequireObject("bag")).Count(ItemOf(c)) >= Positive(c, "amount"), Item(), Amount(), Bag("bag"))
                .WithDescription("True when a bag holds at least this many of an item.")
                .WithIcon("package-check").WithSummary("{bag} has {amount} {item}"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.IsFull, "Bag is full", c => Service(c).BagOf(c.RequireObject("bag")).IsFull, Bag("bag"))
                .WithDescription("True when every slot of a bag holds a stack. A bag without a slot limit is never full.")
                .WithIcon("package")
                .WithSummary("{bag} is full"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.IsEmpty, "Bag is empty", c => Service(c).BagOf(c.RequireObject("bag")).IsEmpty, Bag("bag"))
                .WithDescription("True when a bag holds nothing.")
                .WithIcon("package-open").WithSummary("{bag} is empty"));
            catalog.Add(NodeDescriptor.ForCondition(InventoryIds.IsOpen, "Inventory is open", c => Service(c).IsOpen)
                .WithDescription("True while the inventory window is shown. Use it to pause player controls.")
                .WithIcon("backpack").WithSummary("The inventory is open"));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Count, "Item count", ParamType.Number,
                    c => Value.FromNumber(Service(c).BagOf(c.RequireObject("bag")).Count(ItemOf(c))), Item(), Bag("bag"))
                .WithDescription("How many of an item a bag holds.")
                .WithIcon("hash").WithSummary("number of {item} in {bag}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Total, "Items in bag", ParamType.Number,
                    c => Value.FromNumber(Service(c).BagOf(c.RequireObject("bag")).Total), Bag("bag"))
                .WithDescription("How many items a bag holds in total.")
                .WithIcon("hash").WithSummary("number of items in {bag}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Name, "Item name", ParamType.String, c => Value.FromText(ItemOf(c).Name), Item())
                .WithDescription("The display name of an item.")
                .WithIcon("type").WithSummary("name of {item}"));
            catalog.Add(NodeDescriptor.ForSignal(InventoryIds.Property, "Item property", ParamType.Any,
                    c => Service(c).PropertyOf(ItemOf(c), c.Text("property")),
                    String("property", null).WithDescription("A property of the item asset, such as price or heal."), Item())
                .WithDescription("A property of an item (a number or a text), or of the item it is a kind of; nothing when neither has it.")
                .WithIcon("tag").WithSummary("{property} of {item}"));

            // Triggers
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnAdded, "When an item is added", TriggerItem(), Bag("bag"))
                .WithDescription("Fires when items go into a bag. Target is the bag's owner; Args: item (id), name, amount.")
                .WithIcon("package-plus").WithSummary("When {item} is added to {bag}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnRemoved, "When an item is removed", TriggerItem(), Bag("bag"))
                .WithDescription("Fires when items leave a bag. Target is the bag's owner; Args: item (id), name, amount.")
                .WithIcon("package-minus").WithSummary("When {item} is removed from {bag}"));
            catalog.Add(NodeDescriptor.Trigger(InventoryIds.OnUsed, "When an item is used", TriggerItem(), Bag("bag"))
                .WithDescription("Fires when an item is used, from an Instruction or the inventory window. Put what the item does here. Target is the bag's owner; Args: item (id), name.")
                .WithIcon("hand").WithSummary("When {item} is used from {bag}"));
            AddMore(catalog);
            return catalog;
        }

        static ParamDescriptor Item() => String("item", null).WithHint(InventoryIds.ItemHint).WithDescription("The item's id.");
        static ParamDescriptor TriggerItem() => String("item", "").WithHint(InventoryIds.ItemHint).WithDescription("The item's id. Empty means any item.");
        static ParamDescriptor Amount() => Integer("amount", 1).WithDescription("How many.");
        static ParamDescriptor Bag(string name) => Object(name).WithDescription("The object that carries the bag. Objects without a Strand Inventory get an empty bag.");

        internal static InventoryService Service(NodeContext c) => InventoryService.Of(c.Host);
        internal static ItemDefinition ItemOf(NodeContext c) => Service(c).RequireItem(c.Text("item"));
        internal static Bag BagOf(NodeContext c, string param) => Service(c).BagOf(c.RequireObject(param));

        internal static int Positive(NodeContext c, string param)
        {
            long n = c.Integer(param);
            if (n < 0) throw new StrandException(ErrorCodes.InvalidValue, $"{c.Node.Descriptor.Title}: {param} cannot be negative ({n})");
            return (int)System.Math.Min(int.MaxValue, n);
        }
    }

    sealed class AddItem : Instruction
    {
        public static readonly AddItem Shared = new AddItem();

        protected override Step Enter(InstructionContext ctx)
        {
            int amount = InventoryNodes.Positive(ctx, "amount");
            var service = InventoryNodes.Service(ctx);
            int added = service.Add(InventoryNodes.BagOf(ctx, "bag"), InventoryNodes.ItemOf(ctx), amount);
            return added == amount ? Step.Next : Step.Fail;
        }
    }

    sealed class RemoveItem : Instruction
    {
        public static readonly RemoveItem Shared = new RemoveItem();

        protected override Step Enter(InstructionContext ctx)
        {
            int amount = InventoryNodes.Positive(ctx, "amount");
            var service = InventoryNodes.Service(ctx);
            return service.Remove(InventoryNodes.BagOf(ctx, "bag"), InventoryNodes.ItemOf(ctx), amount) ? Step.Next : Step.Fail;
        }
    }

    sealed class UseItem : Instruction
    {
        public static readonly UseItem Shared = new UseItem();

        protected override Step Enter(InstructionContext ctx) =>
            InventoryNodes.Service(ctx).Use(InventoryNodes.BagOf(ctx, "bag"), InventoryNodes.ItemOf(ctx)) ? Step.Next : Step.Fail;
    }

    sealed class MoveItem : Instruction
    {
        public static readonly MoveItem Shared = new MoveItem();

        protected override Step Enter(InstructionContext ctx)
        {
            int amount = InventoryNodes.Positive(ctx, "amount");
            var service = InventoryNodes.Service(ctx);
            int moved = service.Move(InventoryNodes.BagOf(ctx, "from"), InventoryNodes.BagOf(ctx, "to"), InventoryNodes.ItemOf(ctx), amount);
            return moved == amount ? Step.Next : Step.Fail;
        }
    }

    sealed class MoveAll : Instruction
    {
        public static readonly MoveAll Shared = new MoveAll();

        protected override Step Enter(InstructionContext ctx) =>
            InventoryNodes.Service(ctx).MoveAll(InventoryNodes.BagOf(ctx, "from"), InventoryNodes.BagOf(ctx, "to")) ? Step.Next : Step.Fail;
    }

    sealed class ClearBag : Instruction
    {
        public static readonly ClearBag Shared = new ClearBag();

        protected override Step Enter(InstructionContext ctx)
        {
            InventoryNodes.Service(ctx).Clear(InventoryNodes.BagOf(ctx, "bag"));
            return Step.Next;
        }
    }

    sealed class OpenWindow : Instruction
    {
        readonly WindowMode mode;
        Bag? bag;

        public OpenWindow(WindowMode mode = WindowMode.Bag) { this.mode = mode; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = InventoryNodes.Service(ctx);
            switch (mode)
            {
                case WindowMode.Transfer:
                    bag = InventoryNodes.BagOf(ctx, "bag");
                    service.OpenWith(bag, InventoryNodes.BagOf(ctx, "other"), mode, ctx.Text("title"));
                    break;
                case WindowMode.Shop:
                    bag = InventoryNodes.BagOf(ctx, "client");
                    service.OpenWith(bag, InventoryNodes.BagOf(ctx, "shop"), mode, ctx.Text("title"));
                    break;
                case WindowMode.Craft:
                    bag = InventoryNodes.BagOf(ctx, "bag");
                    service.OpenWith(bag, null, mode, ctx.Text("title"), ctx.Text("station"));
                    break;
                default:
                    bag = InventoryNodes.BagOf(ctx, "bag");
                    service.Open(bag, ctx.Text("title"));
                    break;
            }
            return ctx.Enum("mode") == "wait" ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) =>
            InventoryNodes.Service(ctx).OpenBag == bag ? Step.Running : Step.Next;
    }

    sealed class CloseWindow : Instruction
    {
        public static readonly CloseWindow Shared = new CloseWindow();

        protected override Step Enter(InstructionContext ctx)
        {
            InventoryNodes.Service(ctx).Close();
            return Step.Next;
        }
    }

    sealed class ToggleWindow : Instruction
    {
        public static readonly ToggleWindow Shared = new ToggleWindow();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = InventoryNodes.Service(ctx);
            if (service.IsOpen) service.Close();
            else service.Open(InventoryNodes.BagOf(ctx, "bag"), ctx.Text("title"));
            return Step.Next;
        }
    }
}
