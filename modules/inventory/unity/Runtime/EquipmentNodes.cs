#nullable enable
using Strand.Catalog;
using Strand.Runtime;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Inventory
{
    /// <summary>Nodes for Strand Equipment: put items on and take them off, and react when that happens.</summary>
    public static class EquipmentNodes
    {
        public const string PutOn = "inventory.equip.put-on@1";
        public const string TakeOff = "inventory.equip.take-off@1";
        public const string IsWorn = "inventory.equip.is-worn@1";
        public const string Worn = "inventory.equip.worn@1";
        public const string OnChange = "inventory.equip.on-change@1";

        public static void AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(PutOn, "Put on", () => new Act(c =>
                    {
                        var equipment = EquipmentOf(c);
                        return equipment != null && AssetOf(c) is StrandItem asset && equipment.Equip(asset);
                    }),
                    Item(), Character())
                .WithDescription("Puts an item on in its Equip Slot (its model shows on the body), taking off what was there. ok = false when the character has no such slot or its bag lacks the item.")
                .WithIcon("shield-check").WithSummary("{character} puts on {item}"));
            catalog.Add(NodeDescriptor.Instruction(TakeOff, "Take off", () => new Act(c =>
                    {
                        var equipment = EquipmentOf(c);
                        if (equipment == null) return false;
                        string what = c.Text("what");
                        foreach (var slot in equipment.Slots)
                            if (slot.worn != null && (string.Equals(slot.name, what, System.StringComparison.OrdinalIgnoreCase) || slot.worn.Id == what))
                                return equipment.Unequip(slot.name);
                        return false;
                    }),
                    String("what", null).WithDescription("A slot's name (head, hip) or the worn item's id."), Character())
                .WithDescription("Takes off what a slot wears; the item stays in the bag. ok = false when nothing was worn there.")
                .WithIcon("shield-off").WithSummary("{character} takes off {what}"));
            catalog.Add(NodeDescriptor.ForCondition(IsWorn, "Is wearing", c => EquipmentOf(c)?.Wears(c.Text("item")) == true, Item(), Character())
                .WithDescription("True while the character wears the item in one of its Strand Equipment slots.")
                .WithIcon("shield-check").WithSummary("{character} wears {item}"));
            catalog.Add(NodeDescriptor.ForSignal(Worn, "Worn in slot", ParamType.String, c => Strand.Values.Value.FromText(EquipmentOf(c)?.Worn(c.Text("slot"))?.Id ?? ""),
                    String("slot", null).WithDescription("The slot's name: head, hip, back."), Character())
                .WithDescription("The id of the item a slot wears, or an empty text.")
                .WithIcon("shield").WithSummary("item worn on {slot} of {character}"));
            catalog.Add(NodeDescriptor.Trigger(OnChange, "When equipment changes",
                    String("item", "").WithHint(InventoryIds.ItemHint).WithDescription("The item's id, or a kind of items. Empty means any."), Character(),
                    Enum("change", "any", "any", "on", "off").WithOptionLabel("any", "on or off").WithOptionLabel("on", "put on").WithOptionLabel("off", "taken off"))
                .WithDescription("Fires when a character puts an item on or takes it off (also when the item leaves its bag). Target is the character; Args: item, name, slot, worn (true when put on).")
                .WithIcon("shield").WithSummary("When {item} is {change} by {character}"));
        }

        static ParamDescriptor Item() => String("item", null).WithHint(InventoryIds.ItemHint).WithDescription("The item's id.");
        static ParamDescriptor Character() => Object("character").WithLabel("Character").WithDescription("The object with a Strand Equipment.");

        static StrandEquipment? EquipmentOf(NodeContext c) =>
            c.RequireObject("character") is GameObject go && go != null ? go.GetComponentInParent<StrandEquipment>() : null;

        static object? AssetOf(NodeContext c) => InventoryService.Of(c.Host).RequireItem(c.Text("item")).Source;

        sealed class Act : Instruction
        {
            readonly System.Func<InstructionContext, bool> run;
            public Act(System.Func<InstructionContext, bool> run) { this.run = run; }
            protected override Step Enter(InstructionContext ctx) => run(ctx) ? Step.Next : Step.Fail;
        }
    }
}
