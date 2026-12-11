using System;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Melee
{
    /// <summary>Node ids of the melee module (spec: modules/melee/spec/melee-v0.md).</summary>
    public static class MeleeIds
    {
        public const string Attack = "melee.fighter.attack@1";
        public const string Block = "melee.fighter.block@1";
        public const string StopBlocking = "melee.fighter.stop-blocking@1";
        public const string Cancel = "melee.fighter.cancel@1";
        public const string Stagger = "melee.fighter.stagger@1";
        public const string SetPower = "melee.fighter.set-power@1";

        public const string IsAttacking = "melee.fighter.is-attacking@1";
        public const string IsBlocking = "melee.fighter.is-blocking@1";
        public const string IsStaggered = "melee.fighter.is-staggered@1";
        public const string InReach = "melee.fighter.in-reach@1";
        public const string Combo = "melee.fighter.combo@1";

        public const string OnAttack = "melee.event.on-attack@1";
        public const string OnStrike = "melee.event.on-strike@1";
        public const string OnHit = "melee.event.on-hit@1";
        public const string OnBlock = "melee.event.on-block@1";
        public const string OnParry = "melee.event.on-parry@1";
        public const string OnStagger = "melee.event.on-stagger@1";

        /// <summary>Inspector hint: an attack name of the fighter.</summary>
        public const string AttackHint = "melee-attack";
    }

    /// <summary>Adds the melee module's nodes to a catalog. Engines add the world (see <see cref="IMeleeWorld"/>).</summary>
    public static class MeleeNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- actions
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Attack, "Attack", () => new AttackStep(), Fighter(),
                    String("attack", "").WithHint(MeleeIds.AttackHint).WithDescription("The attack's name. Empty: the next attack of the combo."),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until the attack is over (its recovery too)."))
                .WithDescription("Makes a fighter attack: wind-up, strike, recovery. During an attack it queues the next one, like pressing the button again. Finishes with ok = false when it cannot attack (staggered, dead) or the attack was dropped.")
                .WithIcon("sword").WithSummary("{fighter} attacks[ with {attack}]"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Block, "Block", () => new BlockStep(), Fighter(),
                    Number("seconds", 0).WithDescription("How long to hold the guard up, then lower it. 0: until Stop blocking."))
                .WithDescription("Raises a fighter's guard: hits from the front do less damage, and hits right after raising it are parried. Finishes with ok = false when it cannot block (mid-attack, staggered, dead).")
                .WithIcon("shield").WithSummary("{fighter} blocks[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.StopBlocking, "Stop blocking", () => StopBlockingStep.Shared, Fighter())
                .WithDescription("Lowers a fighter's guard. Finishes with ok = false when it was not blocking.")
                .WithIcon("shield-off").WithSummary("{fighter} stops blocking"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Cancel, "Cancel attack", () => CancelStep.Shared, Fighter())
                .WithDescription("Stops a fighter's attack at once, and the one queued after it. Finishes with ok = false when it was not attacking.")
                .WithIcon("circle-x").WithSummary("{fighter} cancels its attack"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Stagger, "Stagger", () => StaggerStep.Shared, Fighter(),
                    Number("seconds", 0.5).WithDescription("How long it cannot attack or block."))
                .WithDescription("Staggers a fighter: its attack stops and it cannot attack or block for a while. Hits do this by themselves; use it for stuns, explosions, traps.")
                .WithIcon("orbit").WithSummary("Stagger {fighter} for {seconds} s"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.SetPower, "Set melee power", () => SetPowerStep.Shared, Fighter(),
                    Number("multiplier", 1).WithDescription("Multiplies the damage of every attack: 1 is normal, 2 is double."))
                .WithDescription("Changes how hard a fighter hits: upgrades, rage, power-ups.")
                .WithIcon("zap").WithSummary("{fighter} hits ×{multiplier}"));

            // ---- state
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsAttacking, "Is attacking", c => State(c).Attacking, Fighter())
                .WithDescription("True from an attack's wind-up to the end of its recovery.")
                .WithIcon("sword").WithSummary("{fighter} is attacking"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsBlocking, "Is blocking", c => State(c).Blocking, Fighter())
                .WithDescription("True while a fighter's guard is up.")
                .WithIcon("shield").WithSummary("{fighter} is blocking"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsStaggered, "Is staggered", c => State(c).Staggered, Fighter())
                .WithDescription("True while a fighter is staggered (hit, parried or stunned) and cannot act.")
                .WithIcon("orbit").WithSummary("{fighter} is staggered"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.InReach, "In reach", c => Service(c).InReach(c.RequireObject("fighter"), c.RequireObject("target")), Fighter(),
                    Object("target").WithDescription("What it would hit."))
                .WithDescription("True when an object is close enough and in front of a fighter for its next attack to hit it. Enemies use it to know when to swing.")
                .WithIcon("ruler").WithSummary("{target} is in reach of {fighter}"));
            catalog.Add(NodeDescriptor.ForSignal(MeleeIds.Combo, "Combo step", ParamType.Number, c => Value.FromNumber(State(c).Combo), Fighter())
                .WithDescription("The current attack's place in the combo, from 1; 0 when not attacking.")
                .WithIcon("list-ordered").WithSummary("combo step of {fighter}"));

            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnAttack, "When it attacks", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when an attack starts (its wind-up). Args: attack, combo (its place, from 1). Play the swing animation here.")
                .WithIcon("sword").WithSummary("When it attacks[ with {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnStrike, "When it strikes", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when an attack's strike begins, hit or miss. Args: attack, combo. Play the swoosh here.")
                .WithIcon("wind").WithSummary("When it strikes[ with {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnHit, "When its attack hits", AttackFilter())
                .WithDescription("Fires on a fighter's own Events for each object one of its attacks hits. Target is what it hit. Args: damage, attack, blocked, parried.")
                .WithIcon("target").WithSummary("When its attack hits[ with {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnBlock, "When it blocks")
                .WithDescription("Fires on a fighter's own Events when its guard stops a hit. Target is the attacker. Args: damage (what got through), attack.")
                .WithIcon("shield").WithSummary("When it blocks"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnParry, "When it parries")
                .WithDescription("Fires on a fighter's own Events when it parries a hit (guard raised just in time): no damage, and the attacker is staggered. Target is the attacker. Args: attack.")
                .WithIcon("shield-check").WithSummary("When it parries"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnStagger, "When it is staggered")
                .WithDescription("Fires on a fighter's own Events when it is staggered. Target is who caused it (none for the Stagger Instruction). Args: seconds. Play the hit reaction here.")
                .WithIcon("orbit").WithSummary("When it is staggered"));
            return catalog;
        }

        static ParamDescriptor Fighter() => Object("fighter").WithDescription("The fighter (an object with a Strand Melee). Self by default.");
        static ParamDescriptor AttackFilter() => String("attack", "").WithHint(MeleeIds.AttackHint).WithDescription("Only this attack. Empty: any.");

        internal static MeleeService Service(NodeContext c) => MeleeService.Of(c.Host);
        internal static FighterState State(NodeContext c) => Service(c).Fighter(c.RequireObject("fighter"));
    }

    sealed class AttackStep : Instruction
    {
        FighterState? fighter;
        int number;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            var name = ctx.Text("attack");
            number = MeleeNodes.Service(ctx).Attack(fighter.Object, name.Length == 0 ? null : name);
            if (number == 0) return Step.Fail;
            return ctx.Bool("wait") ? Tick(ctx) : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (fighter == null) return Step.Fail;
            if (fighter.Swings < number) return fighter.Queued ? Step.Running : Step.Fail;   // still queued, or dropped
            if (fighter.Swings == number && fighter.Attacking) return Step.Running;
            return Step.Next;
        }
    }

    sealed class BlockStep : Instruction
    {
        FighterState? fighter;
        double end;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            if (!MeleeNodes.Service(ctx).Block(fighter.Object)) return Step.Fail;
            double seconds = ctx.Number("seconds");
            if (seconds <= 0) return Step.Next;
            end = ctx.Host.Time + seconds;
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (fighter == null || !fighter.Blocking) return Step.Next;
            if (ctx.Host.Time + 1e-9 < end) return Step.Running;
            MeleeNodes.Service(ctx).StopBlocking(fighter.Object);
            return Step.Next;
        }
    }

    sealed class StopBlockingStep : Instruction
    {
        public static readonly StopBlockingStep Shared = new StopBlockingStep();

        protected override Step Enter(InstructionContext ctx) =>
            MeleeNodes.Service(ctx).StopBlocking(MeleeNodes.State(ctx).Object) ? Step.Next : Step.Fail;
    }

    sealed class CancelStep : Instruction
    {
        public static readonly CancelStep Shared = new CancelStep();

        protected override Step Enter(InstructionContext ctx) =>
            MeleeNodes.Service(ctx).Cancel(MeleeNodes.State(ctx).Object) ? Step.Next : Step.Fail;
    }

    sealed class StaggerStep : Instruction
    {
        public static readonly StaggerStep Shared = new StaggerStep();

        protected override Step Enter(InstructionContext ctx)
        {
            MeleeNodes.Service(ctx).Stagger(MeleeNodes.State(ctx).Object, Math.Max(0, ctx.Number("seconds")));
            return Step.Next;
        }
    }

    sealed class SetPowerStep : Instruction
    {
        public static readonly SetPowerStep Shared = new SetPowerStep();

        protected override Step Enter(InstructionContext ctx)
        {
            MeleeNodes.State(ctx).Settings.DamageMultiplier = Math.Max(0, ctx.Number("multiplier"));
            return Step.Next;
        }
    }
}
