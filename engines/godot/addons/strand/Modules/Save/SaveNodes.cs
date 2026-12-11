#nullable enable
using Strand.Catalog;
using Strand.GodotEngine;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Save
{
    /// <summary>
    /// The <c>save</c> module for Godot: save and load slots with global variables and Save State
    /// nodes. Same node ids and parameters as in Unity.
    /// </summary>
    public sealed class SaveModule : IStrandNodeProvider
    {
        public const string OnLoaded = "save.game.on-load@1";

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction("save.game.save@1", "Save game", () => SaveGame.Shared, Slot(), Bool("globals", true))
                .WithDescription("Writes global variables and every Save State node of the scene to a slot.")
                .WithIcon("save").WithSummary("Save the game[ to slot {slot}]"));
            catalog.Add(NodeDescriptor.Instruction("save.game.load@1", "Load game", () => LoadGame.Shared, Slot())
                .WithDescription("Restores a slot into the scene. Finishes with ok = false when the slot is empty, so an Else can handle it.")
                .WithIcon("folder-open").WithSummary("Load the game[ from slot {slot}]"));
            catalog.Add(NodeDescriptor.Instruction("save.game.delete@1", "Delete save", () => DeleteGame.Shared, Slot())
                .WithDescription("Deletes the save file of a slot.")
                .WithIcon("trash-2").WithSummary("Delete the save[ in slot {slot}]"));
            catalog.Add(NodeDescriptor.ForCondition("save.game.exists@1", "Save exists", c => StrandSaveSystem.Exists(c.Integer("slot")), Slot())
                .WithDescription("True when the slot has a save file. Use it to show or hide a Continue button.")
                .WithIcon("database").WithSummary("A save exists[ in slot {slot}]"));
            catalog.Add(NodeDescriptor.Trigger(OnLoaded, "On game loaded")
                .WithDescription("Fires after a Load game Instruction restores a save, so Events can refresh what they show.")
                .WithIcon("archive-restore").WithSummary("After the game loads"));
        }

        static ParamDescriptor Slot() => Integer("slot", 1).WithDescription("Save slot number, for several save files.");
    }

    sealed class SaveGame : Instruction
    {
        public static readonly SaveGame Shared = new SaveGame();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandSaveSystem.Save(ctx.Integer("slot"), ctx.Bool("globals"));
            return Step.Next;
        }
    }

    sealed class LoadGame : Instruction
    {
        public static readonly LoadGame Shared = new LoadGame();

        protected override Step Enter(InstructionContext ctx)
        {
            if (!StrandSaveSystem.Load(ctx.Integer("slot"))) return Step.Fail;
            StrandRunner.FireAll(SaveModule.OnLoaded, _ => true, _ => RunArgs.Empty);
            return Step.Next;
        }
    }

    sealed class DeleteGame : Instruction
    {
        public static readonly DeleteGame Shared = new DeleteGame();

        protected override Step Enter(InstructionContext ctx)
        {
            StrandSaveSystem.Delete(ctx.Integer("slot"));
            return Step.Next;
        }
    }
}
