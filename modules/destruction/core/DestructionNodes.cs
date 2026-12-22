using System.Linq;
using Strand.Catalog;
using Strand.Runtime;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Destruction
{
    /// <summary>Node ids of the destruction module.</summary>
    public static class DestructionIds
    {
        public const string Sever = "destruction.limb.sever@1";
        public const string Mend = "destruction.limb.mend@1";
        public const string IsSevered = "destruction.limb.is-severed@1";

        public const string Damage = "destruction.object.damage@1";
        public const string Break = "destruction.object.break@1";
        public const string Rebuild = "destruction.object.rebuild@1";
        public const string IsBroken = "destruction.object.is-broken@1";

        public const string OnSever = "destruction.event.on-sever@1";
        public const string OnBreak = "destruction.event.on-break@1";
    }

    /// <summary>Adds the destruction module's nodes to a catalog.</summary>
    public static class DestructionNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(DestructionIds.Sever, "Sever a limb", () => SeverStep.Shared, Character(),
                    LimbParam("head", "random").WithOptionLabel("random", "A random one still on"),
                    Force(6), From("The limb flies away from this object. Empty: outward from the body."))
                .WithDescription("Cuts a limb off a character with a Strand Dismember (an arm takes its forearm along): it flies off as a piece with its own physics, and the stump is capped. Losing a lethal limb empties its health. Finishes with ok = false when the limb is already off.")
                .WithIcon("bone").WithSummary("sever {character}'s {limb}"));
            catalog.Add(NodeDescriptor.Instruction(DestructionIds.Mend, "Mend limbs", () => MendStep.Shared, Character())
                .WithDescription("Puts every limb of a character back on and forgets their wounds (a respawn, a revive). The pieces already cut off stay where they are until they fade.")
                .WithIcon("heart-pulse").WithSummary("mend {character}'s limbs"));
            catalog.Add(NodeDescriptor.ForCondition(DestructionIds.IsSevered, "Limb is severed",
                    c => Service(c).IsSevered(c.RequireObject("character"), LimbInfo.Parse(c.Enum("limb"))),
                    Character(), LimbParam("any", "any").WithOptionLabel("any", "Any limb"))
                .WithDescription("True when a character has lost that limb (or any limb).")
                .WithIcon("bone").WithSummary("{character}'s {limb} is severed"));

            catalog.Add(NodeDescriptor.Instruction(DestructionIds.Damage, "Damage an object", () => DamageStep.Shared, Thing(),
                    Number("amount", 10).WithLabel("Amount").WithDescription("Health it takes off. At 0 the object breaks."),
                    Force(4), From("It breaks away from this object. Empty: from its middle."))
                .WithDescription("Takes health off a Strand Destructible, as a hit does; at 0 it breaks into pieces. Finishes with ok = false when it is not destructible or already broken.")
                .WithIcon("brick-wall").WithSummary("damage {object} by {amount}"));
            catalog.Add(NodeDescriptor.Instruction(DestructionIds.Break, "Break", () => BreakStep.Shared, Thing(),
                    Force(4), From("The pieces fly away from this object. Empty: from its middle."))
                .WithDescription("Breaks a Strand Destructible into pieces now, whatever its health (a trap, a cutscene). An explosive one blows up. Finishes with ok = false when it is already broken.")
                .WithIcon("brick-wall").WithSummary("break {object}"));
            catalog.Add(NodeDescriptor.Instruction(DestructionIds.Rebuild, "Rebuild", () => RebuildStep.Shared, Thing())
                .WithDescription("Makes a broken Strand Destructible whole again where it started, with full health. Finishes with ok = false when it is not broken.")
                .WithIcon("refresh-cw").WithSummary("rebuild {object}"));
            catalog.Add(NodeDescriptor.ForCondition(DestructionIds.IsBroken, "Is broken", c => Service(c).IsBroken(c.RequireObject("object")), Thing())
                .WithDescription("True while a Strand Destructible lies in pieces.")
                .WithIcon("brick-wall").WithSummary("{object} is broken"));

            catalog.Add(NodeDescriptor.Trigger(DestructionIds.OnSever, "When a limb is severed", LimbParam("any", "any").WithOptionLabel("any", "Any limb"))
                .WithDescription("Fires on a character's own Events when it loses a limb (by a hit or Sever a limb). Args: limb, lethal (true when losing it kills). Other: who cut it.")
                .WithIcon("bone").WithSummary("When[ its {limb}] is severed"));
            catalog.Add(NodeDescriptor.Trigger(DestructionIds.OnBreak, "When it breaks")
                .WithDescription("Fires on a Strand Destructible's own Events when it breaks into pieces. Other: what broke it.")
                .WithIcon("brick-wall").WithSummary("When it breaks"));
            return catalog;
        }

        static ParamDescriptor Character() => Object("character").WithDescription("The character, with a Strand Dismember. Self by default.");

        static ParamDescriptor Thing() => Object("object").WithDescription("The object, with a Strand Destructible. Self by default.");

        static ParamDescriptor Force(double value) => Number("force", value).WithLabel("Force")
            .WithDescription("How hard what comes off is thrown (an impulse, about m/s for a light piece).");

        static ParamDescriptor From(string description) => Object("from").WithLabel("From").WithDescription(description);

        static ParamDescriptor LimbParam(string def, string extra)
        {
            var values = new[] { extra }.Concat(LimbInfo.All).ToArray();
            return Enum("limb", def, values).WithLabel("Limb")
                .WithOptionLabel("head", "Head").WithOptionLabel("left-arm", "Left arm").WithOptionLabel("left-forearm", "Left forearm")
                .WithOptionLabel("right-arm", "Right arm").WithOptionLabel("right-forearm", "Right forearm")
                .WithOptionLabel("left-leg", "Left leg").WithOptionLabel("left-shin", "Left shin")
                .WithOptionLabel("right-leg", "Right leg").WithOptionLabel("right-shin", "Right shin");
        }

        internal static DestructionService Service(NodeContext c) => DestructionService.Of(c.Host);

        /// <summary>Away from the "from" object (when set), else zero: the world picks.</summary>
        internal static Vec3 Away(NodeContext c, object obj)
        {
            if (c.Reference("from") == null) return Vec3.Zero;
            var world = Service(c).World;
            return world.TryGetPosition(c.RequireObject("from"), out var from) && world.TryGetPosition(obj, out var at)
                ? (at - from).Normalized
                : Vec3.Zero;
        }
    }

    sealed class SeverStep : Instruction
    {
        public static readonly SeverStep Shared = new SeverStep();
        static readonly System.Random Random = new System.Random();

        protected override Step Enter(InstructionContext ctx)
        {
            var who = ctx.RequireObject("character");
            var service = DestructionNodes.Service(ctx);
            var limb = LimbInfo.Parse(ctx.Enum("limb"));
            if (limb == null)
            {
                // A random one of those still on.
                var on = service.Body(who) is DismemberState b ? Limbs.All & ~b.Severed : Limbs.None;
                var left = Enumerable.Range(0, LimbInfo.Count).Where(i => LimbInfo.Has(on, (Limb)i)).ToArray();
                if (left.Length == 0) return Step.Fail;
                limb = (Limb)left[Random.Next(left.Length)];
            }
            return service.Sever(who, limb.Value, DestructionNodes.Away(ctx, who), ctx.Number("force"), ctx.ResolveObject("from")) ? Step.Next : Step.Fail;
        }
    }

    sealed class MendStep : Instruction
    {
        public static readonly MendStep Shared = new MendStep();

        protected override Step Enter(InstructionContext ctx) =>
            DestructionNodes.Service(ctx).Mend(ctx.RequireObject("character")) ? Step.Next : Step.Fail;
    }

    sealed class DamageStep : Instruction
    {
        public static readonly DamageStep Shared = new DamageStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var obj = ctx.RequireObject("object");
            return DestructionNodes.Service(ctx).Damage(obj, ctx.Number("amount"), null, DestructionNodes.Away(ctx, obj), ctx.Number("force"), ctx.ResolveObject("from")) > 0
                ? Step.Next
                : Step.Fail;
        }
    }

    sealed class BreakStep : Instruction
    {
        public static readonly BreakStep Shared = new BreakStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var obj = ctx.RequireObject("object");
            return DestructionNodes.Service(ctx).Break(obj, null, DestructionNodes.Away(ctx, obj), ctx.Number("force"), ctx.ResolveObject("from")) ? Step.Next : Step.Fail;
        }
    }

    sealed class RebuildStep : Instruction
    {
        public static readonly RebuildStep Shared = new RebuildStep();

        protected override Step Enter(InstructionContext ctx) =>
            DestructionNodes.Service(ctx).Rebuild(ctx.RequireObject("object")) ? Step.Next : Step.Fail;
    }
}
