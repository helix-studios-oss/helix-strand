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
        public const string Parry = "melee.fighter.parry@1";
        public const string Draw = "melee.fighter.draw@1";
        public const string Sheathe = "melee.fighter.sheathe@1";
        public const string SwitchWeapon = "melee.fighter.switch-weapon@1";
        public const string Slow = "melee.fighter.slow@1";
        public const string ChargeAttack = "melee.fighter.charge-attack@1";
        public const string SelectTarget = "melee.fighter.select-target@1";
        public const string Execute = "melee.fighter.execute@1";

        public const string IsAttacking = "melee.fighter.is-attacking@1";
        public const string IsBlocking = "melee.fighter.is-blocking@1";
        public const string IsStaggered = "melee.fighter.is-staggered@1";
        public const string InReach = "melee.fighter.in-reach@1";
        public const string Combo = "melee.fighter.combo@1";
        public const string IsDrawn = "melee.fighter.is-drawn@1";
        public const string CanCounter = "melee.fighter.can-counter@1";
        public const string Weapon = "melee.fighter.weapon@1";
        public const string IsCharging = "melee.fighter.is-charging@1";
        public const string ChargeProgress = "melee.fighter.charge-progress@1";
        public const string HasTarget = "melee.fighter.has-target@1";
        public const string IsTarget = "melee.fighter.is-target@1";
        public const string Poise = "melee.fighter.poise@1";
        public const string Guard = "melee.fighter.guard@1";
        public const string IsOpen = "melee.fighter.is-open@1";

        public const string OnAttack = "melee.event.on-attack@1";
        public const string OnStrike = "melee.event.on-strike@1";
        public const string OnHit = "melee.event.on-hit@1";
        public const string OnBlock = "melee.event.on-block@1";
        public const string OnParry = "melee.event.on-parry@1";
        public const string OnStagger = "melee.event.on-stagger@1";
        public const string OnDraw = "melee.event.on-draw@1";
        public const string OnSheathe = "melee.event.on-sheathe@1";
        public const string OnSwitchWeapon = "melee.event.on-switch-weapon@1";
        public const string OnEvade = "melee.event.on-evade@1";
        public const string OnPerfectDodge = "melee.event.on-perfect-dodge@1";
        public const string OnCounter = "melee.event.on-counter@1";
        public const string OnAttackEnd = "melee.event.on-attack-end@1";
        public const string OnCharge = "melee.event.on-charge@1";
        public const string OnHurt = "melee.event.on-hurt@1";
        public const string OnPoiseBreak = "melee.event.on-poise-break@1";
        public const string OnGuardBreak = "melee.event.on-guard-break@1";
        public const string OnTargetChange = "melee.event.on-target-change@1";
        public const string OnExecute = "melee.event.on-execute@1";

        /// <summary>Inspector hint: an attack name of the fighter.</summary>
        public const string AttackHint = "melee-attack";

        /// <summary>Inspector hint: a weapon name of the fighter.</summary>
        public const string WeaponHint = "melee-weapon";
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
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Parry, "Parry", () => ParryStep.Shared, Fighter())
                .WithDescription("Raises a fighter's guard for its parry window only: a hit inside it is parried (no damage, the attacker is staggered, a counter is ready). When nothing comes the guard drops and the fighter is open for a moment. Finishes with ok = false when it cannot block now.")
                .WithIcon("shield-check").WithSummary("{fighter} parries"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Draw, "Draw weapon", () => new DrawStep(), Fighter(),
                    String("weapon", "").WithHint(MeleeIds.WeaponHint).WithDescription("The weapon's name. Empty: the one in use."),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until it is out."))
                .WithDescription("Takes a fighter's weapon out (another weapon: puts the one in hand away first). Finishes with ok = false without weapons, while attacking, staggered or dead, or when it is interrupted.")
                .WithIcon("sword").WithSummary("{fighter} draws[ {weapon}]"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Sheathe, "Put weapon away", () => new SheatheStep(), Fighter(),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until it is away."))
                .WithDescription("Puts a fighter's weapon back in its holster. Finishes with ok = false without weapons, while attacking, staggered or dead, or when it is interrupted.")
                .WithIcon("sword").WithSummary("{fighter} puts its weapon away"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.SwitchWeapon, "Switch weapon", () => new SwitchWeaponStep(), Fighter(),
                    String("weapon", "").WithHint(MeleeIds.WeaponHint).WithDescription("The weapon's name. Empty: the next one."),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until the new weapon is out."))
                .WithDescription("Changes a fighter's weapon and its combo: the one in hand goes away, then the new one comes out. Finishes with ok = false without weapons, while attacking, staggered or dead, or when it is interrupted.")
                .WithIcon("repeat").WithSummary("{fighter} switches to[ {weapon}][ the next weapon]"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Slow, "Slow fighter", () => SlowStep.Shared, Fighter(),
                    Number("scale", 0.2).WithDescription("How fast its time runs: 0.2 is a fifth, 1 is normal."),
                    Number("seconds", 1).WithDescription("For how long, in game time. 0: back to normal now."))
                .WithDescription("Slows a fighter's time: its attacks, and its character's movement and animation. Perfect dodges do this to the attacker by themselves.")
                .WithIcon("hourglass").WithSummary("Slow {fighter} to ×{scale} for {seconds} s"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.ChargeAttack, "Charged attack", () => new ChargeAttackStep(), Fighter(),
                    String("input", "").WithDescription("Whose charged attack: empty is the attack button's, heavy the second button's (an attack's Input)."),
                    Number("seconds", 0).WithLabel("Hold").WithDescription("How long to hold it. 0: until it is full. Less than its Charge: the tapped attack instead."),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until the attack is over."))
                .WithDescription("Holds an attack button for a fighter: it charges, then lets go. Held for the attack's Charge seconds, the charged attack goes; let go before, the tapped one. Finishes with ok = false when no charged attack fits (busy, staggered, its condition fails).")
                .WithIcon("gauge").WithSummary("{fighter} charges[ its {input}] attack"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.SelectTarget, "Select target", () => SelectTargetStep.Shared, Fighter(),
                    Enum("mode", "nearest", "nearest", "next", "previous", "direction", "object", "clear").WithDescription("nearest: the closest foe; next / previous: the one to its right / left; direction: the one most in front; object: Target; clear: none."),
                    Object("target").WithDescription("For object: the one to lock on."))
                .WithDescription("Locks a fighter on a foe (fighters and objects with stats within its target radius): it faces it as each attack starts, and lunges at it. A camera can frame it from When its target changes. Finishes with ok = false when there is none.")
                .WithIcon("crosshair").WithSummary("{fighter} targets the {mode}"));
            catalog.Add(NodeDescriptor.Instruction(MeleeIds.Execute, "Execute", () => new ExecuteStep(), Fighter(),
                    Object("target").WithDescription("Who it executes or grabs. Empty: its target when open, else the nearest open foe close by."),
                    Number("damage", 100).WithDescription("Damage when the blow lands. 0: a grab (no damage)."),
                    Number("seconds", 1.4).WithDescription("How long both are held in it."),
                    Number("hitAt", 0.8).WithLabel("Hit at").WithDescription("Seconds in when the damage lands."),
                    Number("distance", 1.1).WithDescription("Meters in front of the fighter the target is put."),
                    Number("throw", 0).WithDescription("How hard the target is thrown at the blow (a grab and throw). 0: not."),
                    Bool("needsOpening", true).WithLabel("Needs an opening").WithDescription("Only when the target is open: staggered (a parry, a broken guard or poise), or not a fighter."),
                    Bool("wait", true).WithLabel("Wait for it").WithDescription("Waits until it is over."))
                .WithDescription("An execution or a grab: the fighter takes hold of a target in front of it, both play their parts (the Animator states Execute and Executed), the damage lands and the target can be thrown. Finishes with ok = false when it cannot now (busy, too far, no opening).")
                .WithIcon("skull").WithSummary("{fighter} executes {target}"));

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
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsDrawn, "Is weapon out", c => State(c).Drawn, Fighter())
                .WithDescription("True while a fighter's weapon is out and ready (always for fighters without weapons).")
                .WithIcon("sword").WithSummary("{fighter} has its weapon out"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.CanCounter, "Can counter", c => State(c).CounterReady, Fighter())
                .WithDescription("True right after a parry or a perfect dodge, while the fighter's next attack would be a counter.")
                .WithIcon("swords").WithSummary("{fighter} can counter"));
            catalog.Add(NodeDescriptor.ForSignal(MeleeIds.Weapon, "Weapon", ParamType.String, c => Value.FromText(State(c).WeaponName), Fighter())
                .WithDescription("The name of the weapon a fighter uses (out or away); empty for fighters without weapons.")
                .WithIcon("sword").WithSummary("weapon of {fighter}"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsCharging, "Is charging", c => State(c).Charging, Fighter())
                .WithDescription("True while a fighter holds an attack button for a charged attack.")
                .WithIcon("gauge").WithSummary("{fighter} is charging"));
            catalog.Add(NodeDescriptor.ForSignal(MeleeIds.ChargeProgress, "Charge", ParamType.Number, c => Value.FromNumber(State(c).ChargeProgress), Fighter())
                .WithDescription("How full a fighter's charge is, 0 to 1; 0 when not charging.")
                .WithIcon("gauge").WithSummary("charge of {fighter}"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.HasTarget, "Has target", c => State(c).Target != null, Fighter())
                .WithDescription("True while a fighter is locked on a foe.")
                .WithIcon("crosshair").WithSummary("{fighter} has a target"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsTarget, "Is its target", c => Equals(State(c).Target, c.ResolveObject("target")), Fighter(),
                    Object("target").WithDescription("The object to check."))
                .WithDescription("True when a fighter is locked on this object.")
                .WithIcon("crosshair").WithSummary("{target} is the target of {fighter}"));
            catalog.Add(NodeDescriptor.ForSignal(MeleeIds.Poise, "Poise", ParamType.Number, c => Value.FromNumber(State(c).Poise), Fighter())
                .WithDescription("A fighter's poise left: hits wear it down and it is staggered only when it breaks. 0 for fighters without poise.")
                .WithIcon("shield").WithSummary("poise of {fighter}"));
            catalog.Add(NodeDescriptor.ForSignal(MeleeIds.Guard, "Guard", ParamType.Number, c => Value.FromNumber(State(c).Guard), Fighter())
                .WithDescription("A fighter's guard left: blocked hits wear it down and at 0 it breaks. 0 for fighters whose guard never breaks.")
                .WithIcon("shield").WithSummary("guard of {fighter}"));
            catalog.Add(NodeDescriptor.ForCondition(MeleeIds.IsOpen, "Is open", c => Service(c).IsOpen(c.RequireObject("target")), Object("target").WithDescription("The fighter (or object) to check."))
                .WithDescription("True when an object is open to an execution: a staggered fighter (parried, its guard or poise broken), or something with stats that is not a fighter.")
                .WithIcon("skull").WithSummary("{target} is open"));

            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnAttack, "When it attacks", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when an attack starts (its wind-up). Args: attack, combo (its place, from 1), counter. Play the swing animation here.")
                .WithIcon("sword").WithSummary("When it attacks[ with {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnStrike, "When it strikes", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when an attack's strike begins, hit or miss. Args: attack, combo. Play the swoosh here.")
                .WithIcon("wind").WithSummary("When it strikes[ with {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnHit, "When its attack hits", AttackFilter())
                .WithDescription("Fires on a fighter's own Events for each object one of its attacks hits. Target is what it hit. Args: damage, attack, blocked, parried, counter.")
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
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnDraw, "When it draws", WeaponFilter())
                .WithDescription("Fires on a fighter's own Events when it starts taking a weapon out. Args: weapon. Play the draw sound here.")
                .WithIcon("sword").WithSummary("When it draws[ {weapon}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnSheathe, "When it puts its weapon away", WeaponFilter())
                .WithDescription("Fires on a fighter's own Events when it starts putting a weapon away. Args: weapon.")
                .WithIcon("sword").WithSummary("When it puts away[ {weapon}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnSwitchWeapon, "When it switches weapon", WeaponFilter())
                .WithDescription("Fires on a fighter's own Events when the weapon it uses changes (before the new one comes out). Args: weapon (the new one), previous.")
                .WithIcon("repeat").WithSummary("When it switches to[ {weapon}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnEvade, "When it evades")
                .WithDescription("Fires on the Events of a character that a melee attack missed because it was dodging or rolling (inside the action's invulnerable window, or caught by a perfect dodge). Target is the attacker. Args: attack, perfect.")
                .WithIcon("wind").WithSummary("When it evades"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnPerfectDodge, "When it dodges perfectly")
                .WithDescription("Fires on the Events of a character whose dodge or roll started just before an attack aimed at it struck: that attack misses, the attacker slows down and, for a fighter, the next attack is a counter. Target is the attacker. Args: attack.")
                .WithIcon("sparkles").WithSummary("When it dodges perfectly"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnCounter, "When it counters", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when it starts a counter (the first attack after a parry or a perfect dodge): more damage, cannot be blocked. Target is who it parried or dodged. Args: attack.")
                .WithIcon("swords").WithSummary("When it counters[ with {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnAttackEnd, "When its attack ends", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when an attack is over: its recovery ended, the next attack followed it, or a block, a dodge or a stagger cut it short. Args: attack, interrupted.")
                .WithIcon("circle-check").WithSummary("When its attack ends[ ({attack})]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnCharge, "When it starts charging", AttackFilter())
                .WithDescription("Fires on a fighter's own Events when it starts holding a button for a charged attack. Args: attack (the charged one), seconds (how long it takes).")
                .WithIcon("gauge").WithSummary("When it charges[ {attack}]"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnHurt, "When it is hit")
                .WithDescription("Fires on the Events of anything a melee attack hits for damage (not blocked). Target is the attacker. Args: side (front, back, left, right), heavy, damage, attack, staggered. Pick the hit reaction from the side here.")
                .WithIcon("heart-crack").WithSummary("When it is hit"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnPoiseBreak, "When its poise breaks")
                .WithDescription("Fires on a fighter's own Events when hits wear its poise down to 0 and it is staggered. Target is the attacker. Args: attack.")
                .WithIcon("shield").WithSummary("When its poise breaks"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnGuardBreak, "When its guard breaks")
                .WithDescription("Fires on a fighter's own Events when blocked hits wear its guard down to 0: it is staggered and cannot block for its shield's cooldown. Target is the attacker. Args: seconds.")
                .WithIcon("shield-off").WithSummary("When its guard breaks"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnTargetChange, "When its target changes")
                .WithDescription("Fires on a fighter's own Events when it locks on a foe or lets go. Target is the new target (none when it let go). Args: locked. Point a lock-on camera here.")
                .WithIcon("crosshair").WithSummary("When its target changes"));
            catalog.Add(NodeDescriptor.Trigger(MeleeIds.OnExecute, "When it executes")
                .WithDescription("Fires on a fighter's own Events when an execution or a grab starts. Target is who it holds. Args: damage, seconds.")
                .WithIcon("skull").WithSummary("When it executes"));
            return catalog;
        }

        static ParamDescriptor Fighter() => Object("fighter").WithDescription("The fighter (an object with a Strand Melee). Self by default.");
        static ParamDescriptor AttackFilter() => String("attack", "").WithHint(MeleeIds.AttackHint).WithDescription("Only this attack. Empty: any.");
        static ParamDescriptor WeaponFilter() => String("weapon", "").WithHint(MeleeIds.WeaponHint).WithDescription("Only this weapon. Empty: any.");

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

namespace Strand.Modules.Melee
{
    sealed class ParryStep : Instruction
    {
        public static readonly ParryStep Shared = new ParryStep();

        protected override Step Enter(InstructionContext ctx) =>
            MeleeNodes.Service(ctx).Parry(MeleeNodes.State(ctx).Object) ? Step.Next : Step.Fail;
    }

    sealed class DrawStep : Instruction
    {
        FighterState? fighter;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            var name = ctx.Text("weapon");
            if (!MeleeNodes.Service(ctx).Draw(fighter.Object, name.Length == 0 ? null : name)) return Step.Fail;
            return ctx.Bool("wait") ? Tick(ctx) : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (fighter == null) return Step.Fail;
            if (fighter.Drawn) return Step.Next;
            return fighter.Phase == MeleePhase.Draw || fighter.Phase == MeleePhase.Sheathe ? Step.Running : Step.Fail;
        }
    }

    sealed class SheatheStep : Instruction
    {
        FighterState? fighter;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            if (!MeleeNodes.Service(ctx).Sheathe(fighter.Object)) return Step.Fail;
            return ctx.Bool("wait") ? Tick(ctx) : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (fighter == null) return Step.Fail;
            if (fighter.Phase == MeleePhase.Sheathe) return Step.Running;
            return !fighter.Drawn && !fighter.InHand ? Step.Next : Step.Fail;
        }
    }

    sealed class SwitchWeaponStep : Instruction
    {
        FighterState? fighter;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            var name = ctx.Text("weapon");
            if (!MeleeNodes.Service(ctx).SwitchWeapon(fighter.Object, name.Length == 0 ? null : name)) return Step.Fail;
            return ctx.Bool("wait") ? Tick(ctx) : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (fighter == null) return Step.Fail;
            if (fighter.Phase == MeleePhase.Sheathe || fighter.Phase == MeleePhase.Draw) return Step.Running;
            return fighter.Drawn ? Step.Next : Step.Fail;
        }
    }

    sealed class ChargeAttackStep : Instruction
    {
        FighterState? fighter;
        double hold;
        double end;
        bool released, wait;
        int number;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            if (!MeleeNodes.Service(ctx).Charge(fighter.Object, ctx.Text("input"))) return Step.Fail;
            hold = ctx.Number("seconds");
            end = ctx.Host.Time + Math.Max(0, hold);
            released = false;
            wait = ctx.Bool("wait");
            return Tick(ctx);
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (fighter == null) return Step.Fail;
            if (!released)
            {
                if (!fighter.Charging) return Step.Fail;   // staggered or cut
                if (hold > 0 ? ctx.Host.Time + 1e-9 < end : fighter.ChargeProgress < 1) return Step.Running;
                released = true;
                number = MeleeNodes.Service(ctx).ReleaseCharge(fighter.Object);
                if (number == 0) return Step.Fail;
                if (!wait) return Step.Next;
            }
            if (fighter.Swings == number && fighter.Attacking) return Step.Running;
            return Step.Next;
        }
    }

    sealed class SelectTargetStep : Instruction
    {
        public static readonly SelectTargetStep Shared = new SelectTargetStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var mode = ctx.Enum("mode");
            var picked = MeleeNodes.Service(ctx).SelectTarget(MeleeNodes.State(ctx).Object, mode, mode == "object" ? ctx.ResolveObject("target") : null);
            return picked != null || mode == "clear" ? Step.Next : Step.Fail;
        }
    }

    sealed class ExecuteStep : Instruction
    {
        FighterState? fighter;

        protected override Step Enter(InstructionContext ctx)
        {
            fighter = MeleeNodes.State(ctx);
            var target = ctx.ResolveObject("target");
            if (target == null || Equals(target, fighter.Object)) target = MeleeNodes.Service(ctx).Opening(fighter.Object);
            if (target == null) return Step.Fail;
            if (!MeleeNodes.Service(ctx).Execute(fighter.Object, target, ctx.Number("damage"), ctx.Number("seconds"), ctx.Number("hitAt"),
                    ctx.Number("distance"), ctx.Number("throw"), ctx.Bool("needsOpening"))) return Step.Fail;
            return ctx.Bool("wait") ? Tick(ctx) : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) =>
            fighter != null && fighter.Phase == MeleePhase.Execute ? Step.Running : Step.Next;
    }

    sealed class SlowStep : Instruction
    {
        public static readonly SlowStep Shared = new SlowStep();

        protected override Step Enter(InstructionContext ctx)
        {
            MeleeNodes.Service(ctx).Slow(MeleeNodes.State(ctx).Object, ctx.Number("scale"), Math.Max(0, ctx.Number("seconds")));
            return Step.Next;
        }
    }
}
