using System;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Stats
{
    /// <summary>Node ids of the stats module (spec: modules/stats/spec/stats-v0.md).</summary>
    public static class StatsIds
    {
        public const string StatValue = "stats.stat.value@1";
        public const string SetBase = "stats.stat.set-base@1";
        public const string AddModifier = "stats.stat.add-modifier@1";
        public const string RemoveModifier = "stats.stat.remove-modifier@1";

        public const string AttributeValue = "stats.attribute.value@1";
        public const string AttributeMax = "stats.attribute.max@1";
        public const string AttributePercent = "stats.attribute.percent@1";
        public const string Change = "stats.attribute.change@1";
        public const string Set = "stats.attribute.set@1";
        public const string Fill = "stats.attribute.fill@1";
        public const string IsEmpty = "stats.attribute.is-empty@1";

        public const string Deal = "stats.damage.deal@1";
        public const string IsDead = "stats.damage.is-dead@1";

        public const string AddEffect = "stats.effect.add@1";
        public const string RemoveEffect = "stats.effect.remove@1";
        public const string HasEffect = "stats.effect.has@1";
        public const string ClearEffects = "stats.effect.clear@1";
        public const string EffectStacks = "stats.effect.stacks@1";
        public const string EffectRemaining = "stats.effect.remaining@1";

        public const string FormulaValue = "stats.formula.value@1";
        public const string FormulaCheck = "stats.formula.check@1";

        public const string AddExperience = "stats.level.add-xp@1";
        public const string ToNextLevel = "stats.level.xp-to-next@1";
        public const string LevelProgress = "stats.level.progress@1";
        public const string OnLevelUp = "stats.level.on-level-up@1";
        public const string OnEffectTick = "stats.effect.on-tick@1";

        public const string OnChange = "stats.attribute.on-change@1";
        public const string OnEmpty = "stats.attribute.on-empty@1";
        public const string OnDamage = "stats.damage.on-damage@1";
        public const string OnEffectStart = "stats.effect.on-start@1";
        public const string OnEffectEnd = "stats.effect.on-end@1";

        /// <summary>Inspector hints: a stat or attribute name of the object.</summary>
        public const string StatHint = "stats-stat";
        public const string AttributeHint = "stats-attribute";
    }

    /// <summary>Adds the stats module's nodes to a catalog. Engines add the world (see <see cref="IStatsWorld"/>).</summary>
    public static class StatsNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- stats
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.StatValue, "Stat", ParamType.Number,
                    c => Value.FromNumber(Guard(() => Service(c).StatOf(Target(c), c.Text("stat")).Value)), Who(), StatParam())
                .WithDescription("The value of a stat with its modifiers: (base + flat) × (1 + percent / 100).")
                .WithIcon("bar-chart-3").WithSummary("{stat} of {target}"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.SetBase, "Set stat", () => SetBaseStep.Shared, Who(), StatParam(),
                    Number("value", 0).WithDescription("The new base value. Modifiers still apply on top of it."))
                .WithDescription("Sets the base value of a stat: level ups, upgrades, difficulty. Attributes it is the maximum of stay at most the new value.")
                .WithIcon("bar-chart-3").WithSummary("Set {stat} of {target} to {value}"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.AddModifier, "Add modifier", () => AddModifierStep.Shared, Who(), StatParam(),
                    String("id", "bonus").WithLabel("Name").WithDescription("Adding a modifier with the same name again replaces it, and Remove modifier removes it by name."),
                    Number("flat", 0).WithDescription("Added to the base: +10 attack."),
                    Number("percent", 0).WithDescription("Multiplies: 50 is ×1.5, -25 is ×0.75."),
                    Number("seconds", 0).WithDescription("How long it lasts. 0: until removed."))
                .WithDescription("Changes a stat for a while or until removed: equipment, buffs, curses. Several modifiers add up.")
                .WithIcon("trending-up").WithSummary("Add {id} to {stat} of {target}[ +{flat}][ {percent}%][ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.RemoveModifier, "Remove modifier", () => RemoveModifierStep.Shared, Who(),
                    String("id", "bonus").WithLabel("Name"),
                    String("stat", "").WithHint(StatsIds.StatHint).WithDescription("Empty: from every stat."))
                .WithDescription("Removes the modifiers with this name. Finishes with ok = false when there were none.")
                .WithIcon("trending-down").WithSummary("Remove {id} from {target}[ {stat}]"));

            // ---- attributes
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.AttributeValue, "Attribute", ParamType.Number,
                    c => Value.FromNumber(Service(c).AttributeOf(Target(c), c.Text("attribute")).Current), Who(), AttributeParam())
                .WithDescription("The current value of an attribute, such as health.")
                .WithIcon("heart").WithSummary("{attribute} of {target}"));
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.AttributeMax, "Attribute maximum", ParamType.Number,
                    c => Value.FromNumber(MaxOf(c)), Who(), AttributeParam())
                .WithDescription("The maximum of an attribute: the value of its max stat.")
                .WithIcon("heart").WithSummary("most {attribute} of {target}"));
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.AttributePercent, "Attribute percent", ParamType.Number,
                    c =>
                    {
                        double max = MaxOf(c);
                        return Value.FromNumber(max <= 0 ? 0 : Service(c).AttributeOf(Target(c), c.Text("attribute")).Current * 100 / max);
                    }, Who(), AttributeParam())
                .WithDescription("How full an attribute is, from 0 to 100: health bars, low health warnings.")
                .WithIcon("percent").WithSummary("{attribute} % of {target}"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.Change, "Change attribute", () => ChangeStep.Shared, Who(), AttributeParam(),
                    Number("amount", 10).WithDescription("Positive heals or refills, negative spends. It stays between 0 and its maximum."),
                    Bool("needsEnough", false).WithLabel("Needs enough").WithDescription("On: when spending more than it has, nothing changes and it finishes with ok = false (stamina for a dodge, mana for a spell)."))
                .WithDescription("Adds to or takes from an attribute: heal, spend stamina or mana. It does not count as damage (no defense, no When it is damaged).")
                .WithIcon("heart-pulse").WithSummary("Change {attribute} of {target} by {amount}"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.Set, "Set attribute", () => SetStep.Shared, Who(), AttributeParam(),
                    Number("value", 0))
                .WithDescription("Sets an attribute, kept between 0 and its maximum.")
                .WithIcon("heart").WithSummary("Set {attribute} of {target} to {value}"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.Fill, "Fill attribute", () => FillStep.Shared, Who(), AttributeParam())
                .WithDescription("Fills an attribute to its maximum: a full heal, a respawn, a rest at a campfire.")
                .WithIcon("battery-full").WithSummary("Fill {attribute} of {target}"));
            catalog.Add(NodeDescriptor.ForCondition(StatsIds.IsEmpty, "Is attribute empty",
                    c => Service(c).AttributeOf(Target(c), c.Text("attribute")).Current <= 0, Who(), AttributeParam())
                .WithDescription("True when an attribute is at 0.")
                .WithIcon("battery").WithSummary("{attribute} of {target} is empty"));

            // ---- damage
            catalog.Add(NodeDescriptor.Instruction(StatsIds.Deal, "Damage", () => DealStep.Shared, Who(),
                    Number("amount", 10).WithDescription("Before defense: the target loses amount × 100 / (100 + defense) health."),
                    String("kind", "hit").WithDescription("Any name, such as hit, fire, fall or poison. When it is damaged can listen to one kind."),
                    Object("from").WithDescription("Who did it: Target of When it is damaged. Self by default."))
                .WithDescription("Hurts an object: its defense stat lowers the amount, which comes off its health, and When it is damaged fires on its own Events. Objects without stats only get the Trigger (breakable props).")
                .WithIcon("swords").WithSummary("Damage {target} by {amount}[ ({kind})]"));
            catalog.Add(NodeDescriptor.ForCondition(StatsIds.IsDead, "Is dead", c => Service(c).IsDead(Target(c)), Who())
                .WithDescription("True when the object has stats and its health is at 0.")
                .WithIcon("skull").WithSummary("{target} is dead"));

            // ---- effects
            catalog.Add(NodeDescriptor.Instruction(StatsIds.AddEffect, "Add effect", () => AddEffectStep.Shared, Who(),
                    String("effect", "poison").WithDescription("Its name. Adding it again renews it with the new values and time."),
                    Number("seconds", 5).WithDescription("How long it lasts. 0: until removed."),
                    String("stat", "").WithHint(StatsIds.StatHint).WithDescription("A stat it changes while it lasts. Empty: none."),
                    Number("flat", 0).WithDescription("Added to the stat."),
                    Number("percent", 0).WithDescription("Multiplies the stat: -50 halves it."),
                    String("attribute", "").WithHint(StatsIds.AttributeHint).WithDescription("An attribute it changes every second. Empty: none."),
                    Number("perSecond", 0).WithLabel("Per second").WithDescription("Change each second: -5 is poison, +5 is a healing aura."),
                    Enum("kind", "neutral", "neutral", "positive", "negative").WithDescription("Whether it helps or harms: Remove effects can clear one kind, and effect lists color it."),
                    Number("maxStacks", 1).WithLabel("Max stacks").WithDescription("Adding it again while it is on adds a stack, up to this: each stack adds its change again (3 stacks of -5 poison is -15)."),
                    Bool("hidden", false).WithDescription("On: effect lists do not show it."))
                .WithDescription("Puts a timed effect on an object: poisoned, burning, slowed, hasted, regenerating. When an effect starts, ticks (every second) and ends fire on its own Events.")
                .WithIcon("sparkles").WithSummary("Add {effect} to {target}[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(StatsIds.RemoveEffect, "Remove effect", () => RemoveEffectStep.Shared, Who(),
                    String("effect", "poison"))
                .WithDescription("Ends an effect now (an antidote, a cleanse). Finishes with ok = false when the object does not have it.")
                .WithIcon("sparkles").WithSummary("Remove {effect} from {target}"));
            catalog.Add(NodeDescriptor.ForCondition(StatsIds.HasEffect, "Has effect", c => Service(c).HasEffect(Target(c), c.Text("effect")), Who(),
                    String("effect", "poison"))
                .WithDescription("True while the object has the effect.")
                .WithIcon("sparkles").WithSummary("{target} has {effect}"));

            catalog.Add(NodeDescriptor.Instruction(StatsIds.ClearEffects, "Remove effects", () => new ClearEffectsStep(), Who(),
                    Enum("kind", "negative", "any", "positive", "negative", "neutral").WithDescription("Which effects end: negative is a cleanse, positive a dispel."))
                .WithDescription("Ends every effect of one kind at once. Finishes with ok = false when there were none.")
                .WithIcon("sparkles").WithSummary("Remove {kind} effects from {target}"));
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.EffectStacks, "Effect stacks", ParamType.Number,
                    c => Value.FromNumber(Service(c).TryGetBlock(Target(c), out var b) && b.FindEffect(c.Text("effect")) is { } e ? e.Stacks : 0), Who(),
                    String("effect", "poison"))
                .WithDescription("How many stacks of an effect the object has; 0 without it.")
                .WithIcon("layers").WithSummary("stacks of {effect} on {target}"));
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.EffectRemaining, "Effect time left", ParamType.Number,
                    c => Value.FromNumber(Service(c).TryGetBlock(Target(c), out var b) && b.FindEffect(c.Text("effect")) is { } e
                        ? (double.IsPositiveInfinity(e.Until) ? -1 : Math.Max(0, e.Until - c.Host.Time)) : 0), Who(),
                    String("effect", "poison"))
                .WithDescription("Seconds until an effect ends: 0 without it, -1 for one that lasts until removed.")
                .WithIcon("timer").WithSummary("time left of {effect} on {target}"));

            // ---- formulas
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.FormulaValue, "Formula", ParamType.Number,
                    c => Value.FromNumber(Service(c).Evaluate(c.Text("formula"), c.ResolveObject("self"), c.ResolveObject("target"))),
                    FormulaParam("self.attack * 2 - target.defense"),
                    Object("self").WithDescription("Whose stats bare names and self.name read. Self by default."),
                    Object("target").WithDescription("Whose stats target.name reads, such as the run's Target."))
                .WithDescription("Works out a formula from stats: damage, prices, chances, rewards. Numbers, + - * / % ^, dice (2d6), stats and attributes by name, and min, max, round, floor, ceil, abs, sqrt, clamp, random, roll and chance.")
                .WithIcon("square-function").WithSummary("{formula}"));
            catalog.Add(NodeDescriptor.ForCondition(StatsIds.FormulaCheck, "Formula check",
                    c => Service(c).Evaluate(c.Text("formula"), c.ResolveObject("self"), c.ResolveObject("target")) != 0,
                    FormulaParam("roll(1, 20) + strength >= 15"),
                    Object("self").WithDescription("Whose stats bare names and self.name read. Self by default."),
                    Object("target").WithDescription("Whose stats target.name reads."))
                .WithDescription("True when a formula with a comparison holds (or works out to anything but 0): skill checks, saving throws, chances.")
                .WithIcon("dices").WithSummary("{formula}"));

            // ---- levels
            catalog.Add(NodeDescriptor.Instruction(StatsIds.AddExperience, "Add experience", () => new AddExperienceStep(), Who(),
                    Number("amount", 50).WithDescription("Experience to add. Its level goes up as its progression table says."))
                .WithDescription("Gives experience to an object with a progression table: it levels up, and When it levels up fires on its own Events. Finishes with ok = false when it gained no level.")
                .WithIcon("chevrons-up").WithSummary("Give {amount} experience to {target}"));
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.ToNextLevel, "Experience to next level", ParamType.Number,
                    c => Value.FromNumber(Service(c).ExperienceToNext(Target(c))), Who())
                .WithDescription("Experience still needed for the next level; 0 at the highest level.")
                .WithIcon("chevrons-up").WithSummary("experience {target} needs"));
            catalog.Add(NodeDescriptor.ForSignal(StatsIds.LevelProgress, "Level progress", ParamType.Number,
                    c => Value.FromNumber(Service(c).LevelProgress(Target(c)) * 100), Who())
                .WithDescription("How far into its current level, from 0 to 100: experience bars.")
                .WithIcon("percent").WithSummary("level progress of {target}"));

            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnLevelUp, "When it levels up")
                .WithDescription("Fires on an object's own Events when experience takes it to a higher level. Target is who gave it. Args: level, previous.")
                .WithIcon("chevrons-up").WithSummary("When it levels up"));
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnEffectTick, "While an effect lasts",
                    String("effect", "").WithDescription("Only this effect. Empty: any."))
                .WithDescription("Fires on an object's own Events every second while an effect is on it: sparks, sounds, spreading fire. Target is who caused the effect. Args: effect, stacks.")
                .WithIcon("sparkles").WithSummary("Every second while[ {effect}] lasts"));
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnChange, "When an attribute changes",
                    String("attribute", "").WithHint(StatsIds.AttributeHint).WithDescription("Only this attribute. Empty: any."))
                .WithDescription("Fires on an object's own Events when one of its attributes changes (not for regeneration). Target is who caused it. Args: attribute, value, previous, change.")
                .WithIcon("heart-pulse").WithSummary("When[ {attribute}] changes"));
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnEmpty, "When an attribute runs out",
                    String("attribute", "health").WithHint(StatsIds.AttributeHint).WithDescription("Only this attribute. Empty: any."))
                .WithDescription("Fires on an object's own Events when an attribute reaches 0: health for death, stamina for exhaustion. Target is who caused it. Args: attribute.")
                .WithIcon("skull").WithSummary("When[ {attribute}] runs out"));
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnDamage, "When it is damaged",
                    String("kind", "").WithDescription("Only this kind of damage. Empty: any."))
                .WithDescription("Fires on an object's own Events when something damages it, before its health goes down. Target is who did it. Args: amount (after defense), kind.")
                .WithIcon("swords").WithSummary("When it is damaged[ by {kind}]"));
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnEffectStart, "When an effect starts",
                    String("effect", "").WithDescription("Only this effect. Empty: any."))
                .WithDescription("Fires on an object's own Events when it gets an effect it did not have. Args: effect.")
                .WithIcon("sparkles").WithSummary("When[ {effect}] starts"));
            catalog.Add(NodeDescriptor.Trigger(StatsIds.OnEffectEnd, "When an effect ends",
                    String("effect", "").WithDescription("Only this effect. Empty: any."))
                .WithDescription("Fires on an object's own Events when an effect runs out or is removed. Args: effect.")
                .WithIcon("sparkles").WithSummary("When[ {effect}] ends"));
            return catalog;
        }

        static ParamDescriptor Who() => Object("target").WithLabel("Of").WithDescription("The object with stats. Self by default.");
        static ParamDescriptor StatParam() => String("stat", "max-health").WithHint(StatsIds.StatHint).WithDescription("A stat of the object, such as max-health, attack or defense.");
        static ParamDescriptor FormulaParam(string example) => String("formula", example)
            .WithDescription("Like self.attack * 2 - target.defense, or roll(1, 20) + strength >= 15. Write max_health for the stat max-health.");
        static ParamDescriptor AttributeParam() => String("attribute", "health").WithHint(StatsIds.AttributeHint).WithDescription("An attribute of the object, such as health or stamina.");

        internal static StatsService Service(NodeContext c) => StatsService.Of(c.Host);
        internal static object Target(NodeContext c) => c.RequireObject("target");

        static double MaxOf(NodeContext c)
        {
            var service = Service(c);
            var obj = Target(c);
            return Guard(() => service.Block(obj).MaxOf(service.AttributeOf(obj, c.Text("attribute"))));
        }

        /// <summary>A stat formula that cannot be worked out fails the run with its message.</summary>
        static double Guard(Func<double> read)
        {
            try { return read(); }
            catch (FormulaException e) { throw new StrandException(ErrorCodes.InvalidValue, e.Message); }
        }
    }

    sealed class SetBaseStep : Instruction
    {
        public static readonly SetBaseStep Shared = new SetBaseStep();

        protected override Step Enter(InstructionContext ctx)
        {
            StatsNodes.Service(ctx).SetBase(StatsNodes.Target(ctx), ctx.Text("stat"), ctx.Number("value"));
            return Step.Next;
        }
    }

    sealed class AddModifierStep : Instruction
    {
        public static readonly AddModifierStep Shared = new AddModifierStep();

        protected override Step Enter(InstructionContext ctx)
        {
            StatsNodes.Service(ctx).AddModifier(StatsNodes.Target(ctx), ctx.Text("stat"), ctx.Text("id"), ctx.Number("flat"), ctx.Number("percent"), ctx.Number("seconds"));
            return Step.Next;
        }
    }

    sealed class RemoveModifierStep : Instruction
    {
        public static readonly RemoveModifierStep Shared = new RemoveModifierStep();

        protected override Step Enter(InstructionContext ctx) =>
            StatsNodes.Service(ctx).RemoveModifier(StatsNodes.Target(ctx), ctx.Text("id"), ctx.Text("stat")) > 0 ? Step.Next : Step.Fail;
    }

    sealed class ChangeStep : Instruction
    {
        public static readonly ChangeStep Shared = new ChangeStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = StatsNodes.Service(ctx);
            var obj = StatsNodes.Target(ctx);
            string id = ctx.Text("attribute");
            double amount = ctx.Number("amount");
            if (ctx.Bool("needsEnough") && amount < 0 && service.AttributeOf(obj, id) is { } a && a.Current + amount < a.Min) return Step.Fail;
            service.Change(obj, id, amount, service.OwnerOf(ctx.Event));
            return Step.Next;
        }
    }

    sealed class SetStep : Instruction
    {
        public static readonly SetStep Shared = new SetStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = StatsNodes.Service(ctx);
            service.Set(StatsNodes.Target(ctx), ctx.Text("attribute"), ctx.Number("value"), service.OwnerOf(ctx.Event));
            return Step.Next;
        }
    }

    sealed class FillStep : Instruction
    {
        public static readonly FillStep Shared = new FillStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = StatsNodes.Service(ctx);
            var obj = StatsNodes.Target(ctx);
            var a = service.AttributeOf(obj, ctx.Text("attribute"));
            service.Set(obj, a.Id, service.Block(obj).MaxOf(a), service.OwnerOf(ctx.Event));
            return Step.Next;
        }
    }

    sealed class DealStep : Instruction
    {
        public static readonly DealStep Shared = new DealStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = StatsNodes.Service(ctx);
            service.Damage(StatsNodes.Target(ctx), Math.Max(0, ctx.Number("amount")), ctx.Text("kind"), ctx.RequireObject("from"));
            return Step.Next;
        }
    }

    sealed class AddEffectStep : Instruction
    {
        public static readonly AddEffectStep Shared = new AddEffectStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = StatsNodes.Service(ctx);
            service.AddEffect(StatsNodes.Target(ctx), ctx.Text("effect"), ctx.Number("seconds"), ctx.Text("stat"), ctx.Number("flat"),
                ctx.Number("percent"), ctx.Text("attribute"), ctx.Number("perSecond"), service.OwnerOf(ctx.Event),
                KindOf(ctx.Enum("kind")) ?? EffectKind.Neutral, (int)Math.Max(1, Math.Round(ctx.Number("maxStacks"))), ctx.Bool("hidden"));
            return Step.Next;
        }

        internal static EffectKind? KindOf(string kind) => kind switch
        {
            "positive" => EffectKind.Positive,
            "negative" => EffectKind.Negative,
            "neutral" => EffectKind.Neutral,
            _ => null,
        };
    }

    sealed class ClearEffectsStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx) =>
            StatsNodes.Service(ctx).ClearEffects(StatsNodes.Target(ctx), AddEffectStep.KindOf(ctx.Enum("kind"))) > 0 ? Step.Next : Step.Fail;
    }

    sealed class AddExperienceStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            var service = StatsNodes.Service(ctx);
            return service.AddExperience(StatsNodes.Target(ctx), ctx.Number("amount"), service.OwnerOf(ctx.Event)) > 0 ? Step.Next : Step.Fail;
        }
    }

    sealed class RemoveEffectStep : Instruction
    {
        public static readonly RemoveEffectStep Shared = new RemoveEffectStep();

        protected override Step Enter(InstructionContext ctx) =>
            StatsNodes.Service(ctx).RemoveEffect(StatsNodes.Target(ctx), ctx.Text("effect")) ? Step.Next : Step.Fail;
    }
}
