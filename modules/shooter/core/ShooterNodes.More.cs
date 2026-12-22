using System;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Shooter
{
    public static partial class ShooterNodes
    {
        /// <summary>Sights, held triggers, lean and wind.</summary>
        static void AddMore(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.SetSight, "Switch sight", () => new SetSightStep(), Gun(),
                    String("sight", "").WithDescription("The name of one of the gun's Sights. Empty: the next one, as the sight button does."))
                .WithDescription("Makes a gun aim with another of its sights: a scope, down the sights, an arc for grenades. Finishes with ok = false when the gun has no such sight.")
                .WithIcon("scan").WithSummary("{gun} switches sight[ to {sight}]"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.HoldTrigger, "Hold the trigger", () => new HoldTriggerStep(), Gun(),
                    Bool("on", true).WithLabel("Held").WithDescription("Held down, or let go."))
                .WithDescription("Holds a gun's trigger down until another one lets it go, as a player would: an automatic gun keeps shooting, a stream keeps pouring, barrels spin up, and a Toggle gun (a flashlight) switches on. For turrets and enemies.")
                .WithIcon("mouse-pointer-2").WithSummary("Trigger of {gun} held: {on}"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.Lean, "Lean", () => new LeanStep(), Gun(),
                    Number("amount", 1).WithDescription("-1 out to the left, 1 out to the right, 0 upright."))
                .WithDescription("Makes the holder of a gun lean out round cover, or stand up straight again. The player's lean buttons set it for their own gun.")
                .WithIcon("move-horizontal").WithSummary("{gun} leans {amount}"));
            catalog.Add(NodeDescriptor.Instruction(ShooterIds.SetWind, "Set wind", () => new SetWindStep(),
                    Vector3("direction", 1, 0, 0).WithDescription("Where the wind blows to."),
                    Number("strength", 3).WithDescription("How hard it pushes flying bullets, in m/s². 0: still air."))
                .WithDescription("Changes the wind, which pushes flying bullets (grenades, arrows) by each gun's Wind Influence. Hitscan bullets fly straight.")
                .WithIcon("wind").WithSummary("Wind {strength} toward {direction}"));

            catalog.Add(NodeDescriptor.ForCondition(ShooterIds.IsAiming, "Is aiming", c => State(c).Aiming, Gun())
                .WithDescription("True while the player holds a gun's aim button.")
                .WithIcon("crosshair").WithSummary("{gun} is aiming"));
            catalog.Add(NodeDescriptor.ForCondition(ShooterIds.IsJammed, "Is jammed", c => State(c).Jammed, Gun())
                .WithDescription("True while a gun is jammed: its trigger only clicks until a reload clears it.")
                .WithIcon("triangle-alert").WithSummary("{gun} is jammed"));
            catalog.Add(NodeDescriptor.ForSignal(ShooterIds.Sight, "Sight", ParamType.String, c => Value.FromText(State(c).Sight?.Name ?? ""), Gun())
                .WithDescription("The name of the sight a gun aims with now. Empty for a gun without Sights.")
                .WithIcon("scan").WithSummary("sight of {gun}"));
            catalog.Add(NodeDescriptor.ForSignal(ShooterIds.WindSpeed, "Wind strength", ParamType.Number, c => Value.FromNumber(Service(c).Wind.Length))
                .WithDescription("How hard the wind blows now, in m/s².")
                .WithIcon("wind").WithSummary("wind strength"));

            catalog.Add(NodeDescriptor.Trigger(ShooterIds.OnSight, "When it changes sight")
                .WithDescription("Fires on a gun's own Events when it goes to another of its sights. Args: sight (its name).")
                .WithIcon("scan").WithSummary("When it changes sight"));
            catalog.Add(NodeDescriptor.Trigger(ShooterIds.OnJam, "When it jams")
                .WithDescription("Fires on a gun's own Events when a shot jams it (its Jam Chance).")
                .WithIcon("triangle-alert").WithSummary("When it jams"));
        }
    }

    sealed class SetSightStep : Instruction
    {

        protected override Step Enter(InstructionContext ctx)
        {
            var gun = ShooterNodes.State(ctx);
            var service = ShooterNodes.Service(ctx);
            string name = ctx.Text("sight");
            bool ok = string.IsNullOrWhiteSpace(name) ? service.NextSight(gun.Object) : service.SetSight(gun.Object, name.Trim());
            return ok ? Step.Next : Step.Fail;
        }
    }

    sealed class HoldTriggerStep : Instruction
    {

        protected override Step Enter(InstructionContext ctx)
        {
            var gun = ShooterNodes.State(ctx);
            ShooterNodes.Service(ctx).HoldTrigger(gun.Object, ctx.Bool("on"));
            return Step.Next;
        }
    }

    sealed class LeanStep : Instruction
    {

        protected override Step Enter(InstructionContext ctx)
        {
            ShooterNodes.State(ctx).Lean = Math.Max(-1, Math.Min(1, ctx.Number("amount")));
            return Step.Next;
        }
    }

    sealed class SetWindStep : Instruction
    {

        protected override Step Enter(InstructionContext ctx)
        {
            var v = ctx.Vector("direction");
            var direction = new Vec3(v.Count > 0 ? v[0] : 0, v.Count > 1 ? v[1] : 0, v.Count > 2 ? v[2] : 0).Normalized;
            ShooterNodes.Service(ctx).Wind = direction * Math.Max(0, ctx.Number("strength"));
            return Step.Next;
        }
    }
}
