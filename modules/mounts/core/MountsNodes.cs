using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Mounts
{
    /// <summary>Node ids of the mounts module (spec: modules/mounts/spec/mounts-v0.md).</summary>
    public static class MountsIds
    {
        public const string GetOn = "mounts.rider.get-on@1";
        public const string GetOff = "mounts.rider.get-off@1";
        public const string Call = "mounts.rider.call@1";
        public const string RiderIs = "mounts.rider.is@1";

        public const string Jump = "mounts.mount.jump@1";
        public const string Gesture = "mounts.mount.gesture@1";
        public const string Rest = "mounts.mount.rest@1";
        public const string ThrowOff = "mounts.mount.throw-off@1";
        public const string MountIs = "mounts.mount.is@1";
        public const string Speed = "mounts.mount.speed@1";
        public const string GaitOf = "mounts.mount.gait@1";
        public const string Breath = "mounts.mount.breath@1";

        public const string OnMount = "mounts.event.on-mount@1";
        public const string OnDismount = "mounts.event.on-dismount@1";
        public const string OnBlocked = "mounts.event.on-blocked@1";
        public const string OnCall = "mounts.event.on-call@1";
        public const string OnGait = "mounts.event.on-gait@1";
        public const string OnJump = "mounts.event.on-jump@1";
        public const string OnLand = "mounts.event.on-land@1";
        public const string OnBreath = "mounts.event.on-breath@1";
    }

    /// <summary>Adds the mounts module's nodes to a catalog. Engines add the world (see <see cref="IMountsWorld"/>).</summary>
    public static class MountsNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- the rider
            catalog.Add(NodeDescriptor.Instruction(MountsIds.GetOn, "Get on mount", () => GetOnStep.Shared, Rider(),
                    Object("mount").WithDescription("The mount (an object with a Strand Mount). Empty: the nearest free mount within reach."))
                .WithDescription("A character gets on a mount from the nearest free side, along the way its animation takes; its body is the mount's until it gets off. Finishes with ok = false when it cannot: no free mount within reach, the mount is moving, there is no room on any side, or the character is busy.")
                .WithIcon("log-in").WithSummary("{rider} gets on[ {mount}]"));
            catalog.Add(NodeDescriptor.Instruction(MountsIds.GetOff, "Get off mount", () => GetOffStep.Shared, Rider())
                .WithDescription("A rider asks to get off: the mount stops first, then it gets off on the side it got on from (another one when there is no room there). Finishes with ok = false when it rides nothing.")
                .WithIcon("log-out").WithSummary("{rider} gets off its mount"));
            catalog.Add(NodeDescriptor.Instruction(MountsIds.Call, "Call mount", () => CallStep.Shared, Rider(),
                    Object("mount").WithDescription("The mount to call. Empty: the nearest free mount within the rider's whistle range."))
                .WithDescription("A whistle: the mount neighs, then comes at a canter (a gallop from far away) and stops beside the character. It gives up when something keeps it from getting there. Finishes with ok = false when no mount hears it.")
                .WithIcon("megaphone").WithSummary("{rider} calls[ {mount}]"));
            catalog.Add(NodeDescriptor.ForCondition(MountsIds.RiderIs, "Rider is", c => MountsService.PhaseName(Service(c).PhaseOf(c.RequireObject("rider"))) == c.Enum("state"), Rider(),
                    Enum("state", "riding", "on-foot", "getting-on", "riding", "getting-off")
                        .WithOptionLabel("on-foot", "On foot").WithOptionLabel("getting-on", "Getting on").WithOptionLabel("riding", "Riding")
                        .WithOptionLabel("getting-off", "Getting off"))
                .WithDescription("True while a character is on foot, getting on a mount, riding it or getting off.")
                .WithIcon("carrot").WithSummary("{rider} is {state}"));

            // ---- the mount
            catalog.Add(NodeDescriptor.Instruction(MountsIds.Jump, "Mount jumps", () => JumpStep.Shared, Mount())
                .WithDescription("The mount jumps on its next step, ridden or not, if it is on the ground and rested from its last jump.")
                .WithIcon("arrow-up").WithSummary("{mount} jumps"));
            catalog.Add(NodeDescriptor.Instruction(MountsIds.Gesture, "Mount gesture", () => GestureStep.Shared, Mount(),
                    Enum("gesture", "neigh", "neigh", "shake").WithOptionLabel("neigh", "Neigh").WithOptionLabel("shake", "Shake its head"))
                .WithDescription("A neigh or a shake of the head, if the mount is standing with nothing else to show. Finishes with ok = false when it cannot now.")
                .WithIcon("audio-lines").WithSummary("{mount} does {gesture}"));
            catalog.Add(NodeDescriptor.Instruction(MountsIds.Rest, "Rest mount", () => RestStep.Shared, Mount())
                .WithDescription("Gives a mount all its breath back: it can gallop again at once.")
                .WithIcon("heart-pulse").WithSummary("Rest {mount}"));
            catalog.Add(NodeDescriptor.Instruction(MountsIds.ThrowOff, "Throw off rider", () => ThrowOffStep.Shared, Mount(),
                    Bool("ragdoll", true).WithDescription("The rider falls limp (when it has a ragdoll)."))
                .WithDescription("Ends a ride at once: the rider is let go where it is, whatever it was doing. Finishes with ok = false when nobody rides the mount.")
                .WithIcon("zap").WithSummary("{mount} throws off its rider"));
            catalog.Add(NodeDescriptor.ForCondition(MountsIds.MountIs, "Mount is", c => MountIs(c), Mount(),
                    Enum("state", "free", "free", "ridden", "called", "airborne", "galloping", "exhausted")
                        .WithOptionLabel("free", "Free (nobody on it)").WithOptionLabel("ridden", "Ridden").WithOptionLabel("called", "Coming to a call")
                        .WithOptionLabel("airborne", "In the air").WithOptionLabel("galloping", "Galloping on its breath").WithOptionLabel("exhausted", "Out of breath"))
                .WithDescription("True while a mount is in that state. Out of breath, it will not gallop until it has some back.")
                .WithIcon("carrot").WithSummary("{mount} is {state}"));
            catalog.Add(NodeDescriptor.ForSignal(MountsIds.Speed, "Mount speed", ParamType.Number, c => Value.FromNumber(MountOf(c).Model.Speed), Mount())
                .WithDescription("How fast a mount goes along its heading, in m/s (negative backing up).")
                .WithIcon("gauge").WithSummary("speed of {mount}"));
            catalog.Add(NodeDescriptor.ForSignal(MountsIds.GaitOf, "Mount gait", ParamType.String, c => Value.FromText(MountsService.GaitName(MountOf(c).Model.Gait)), Mount())
                .WithDescription("A mount's gait: idle, walk, trot, canter or gallop.")
                .WithIcon("footprints").WithSummary("gait of {mount}"));
            catalog.Add(NodeDescriptor.ForSignal(MountsIds.Breath, "Mount breath", ParamType.Number, c => Value.FromNumber(MountOf(c).Model.StaminaShare), Mount())
                .WithDescription("How much breath a mount has for galloping, from 0 (none) to 1 (full).")
                .WithIcon("wind").WithSummary("breath of {mount}"));

            // ---- triggers
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnMount, "When riding starts")
                .WithDescription("Fires when a rider is seated on a mount, on the Events of both: Target is the other one. Args: side (left, right, back).")
                .WithIcon("log-in").WithSummary("When riding starts"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnDismount, "When riding ends")
                .WithDescription("Fires when a rider is back on foot, on the Events of both the rider and the mount: Target is the other one. Args: how (got-off, or thrown: the ride ended at once), side.")
                .WithIcon("log-out").WithSummary("When riding ends"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnBlocked, "When it cannot get off")
                .WithDescription("Fires on a rider's own Events when it asked to get off and there is no room on any side. Target is the mount.")
                .WithIcon("triangle-alert").WithSummary("When it cannot get off"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnCall, "When a call changes",
                    Enum("state", "any", "any", "coming", "arrived", "gave-up", "cancelled").WithOptionLabel("any", "Any of them")
                        .WithOptionLabel("coming", "The mount is coming").WithOptionLabel("arrived", "It arrived").WithOptionLabel("gave-up", "It gave up")
                        .WithOptionLabel("cancelled", "Cancelled").WithDescription("Which moment."))
                .WithDescription("Fires on the Events of a called mount and of who called it (Target is the other one): when it starts coming, arrives, gives up (something is in the way, or it took too long) or the call is cancelled. Args: state.")
                .WithIcon("megaphone").WithSummary("When a call[ {state}]"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnGait, "When its gait changes",
                    Enum("gait", "any", "any", "idle", "walk", "trot", "canter", "gallop").WithOptionLabel("any", "Any gait")
                        .WithOptionLabel("idle", "Stands").WithOptionLabel("walk", "Walk").WithOptionLabel("trot", "Trot").WithOptionLabel("canter", "Canter")
                        .WithOptionLabel("gallop", "Gallop").WithDescription("Only when it changes to this gait."))
                .WithDescription("Fires on a mount's own Events when it changes gait. Target is its rider, if any. Args: gait, from.")
                .WithIcon("footprints").WithSummary("When its gait changes[ to {gait}]"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnJump, "When the mount jumps")
                .WithDescription("Fires on a mount's own Events when it leaves the ground in a jump. Target is its rider, if any.")
                .WithIcon("arrow-up").WithSummary("When the mount jumps"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnLand, "When the mount lands")
                .WithDescription("Fires on a mount's own Events when it lands from a jump or a fall. Target is its rider, if any. Args: impact (how fast it came down, m/s).")
                .WithIcon("arrow-down").WithSummary("When the mount lands"));
            catalog.Add(NodeDescriptor.Trigger(MountsIds.OnBreath, "When its breath runs out",
                    Enum("event", "exhausted", "exhausted", "recovered", "any").WithOptionLabel("exhausted", "It runs out")
                        .WithOptionLabel("recovered", "It can gallop again").WithOptionLabel("any", "Either").WithDescription("Which moment."))
                .WithDescription("Fires on a mount's own Events when galloping leaves it out of breath, or when it has got enough back to gallop again. Target is its rider, if any. Args: event (exhausted, recovered).")
                .WithIcon("wind").WithSummary("When its breath[ {event}]"));
            return catalog;
        }

        static ParamDescriptor Rider() => Object("rider").WithDescription("The rider (a Strand Character with a Strand Rider). Self by default.");
        static ParamDescriptor Mount() => Object("mount").WithDescription("The mount (an object with a Strand Mount). Self by default.");

        internal static MountsService Service(NodeContext c) => MountsService.Of(c.Host);
        internal static MountState MountOf(NodeContext c) => Service(c).Mount(c.RequireObject("mount"));

        /// <summary>The object an optional parameter names: null when it is empty, and an error when it names something that is not there.</summary>
        internal static object? Optional(NodeContext c, string name) => c.Reference(name) == null ? null : c.RequireObject(name);

        static bool MountIs(NodeContext c)
        {
            var m = MountOf(c);
            return c.Enum("state") switch
            {
                "free" => m.IsFree,
                "ridden" => !m.IsFree,
                "called" => m.IsCalled,
                "airborne" => m.Model.Airborne,
                "galloping" => m.Model.Sprinting,
                "exhausted" => m.Model.Exhausted,
                _ => false,
            };
        }
    }

    sealed class GetOnStep : Instruction
    {
        public static readonly GetOnStep Shared = new GetOnStep();

        protected override Step Enter(InstructionContext ctx) =>
            MountsNodes.Service(ctx).GetOn(ctx.RequireObject("rider"), MountsNodes.Optional(ctx, "mount")) ? Step.Next : Step.Fail;
    }

    sealed class GetOffStep : Instruction
    {
        public static readonly GetOffStep Shared = new GetOffStep();

        protected override Step Enter(InstructionContext ctx) => MountsNodes.Service(ctx).GetOff(ctx.RequireObject("rider")) ? Step.Next : Step.Fail;
    }

    sealed class CallStep : Instruction
    {
        public static readonly CallStep Shared = new CallStep();

        protected override Step Enter(InstructionContext ctx) =>
            MountsNodes.Service(ctx).Call(ctx.RequireObject("rider"), MountsNodes.Optional(ctx, "mount")) != null ? Step.Next : Step.Fail;
    }

    sealed class JumpStep : Instruction
    {
        public static readonly JumpStep Shared = new JumpStep();

        protected override Step Enter(InstructionContext ctx)
        {
            MountsNodes.Service(ctx).Jump(ctx.RequireObject("mount"));
            return Step.Next;
        }
    }

    sealed class GestureStep : Instruction
    {
        public static readonly GestureStep Shared = new GestureStep();

        protected override Step Enter(InstructionContext ctx) =>
            MountsNodes.Service(ctx).Gesture(ctx.RequireObject("mount"), ctx.Enum("gesture") == "shake" ? MountPose.Shake : MountPose.Neigh) ? Step.Next : Step.Fail;
    }

    sealed class RestStep : Instruction
    {
        public static readonly RestStep Shared = new RestStep();

        protected override Step Enter(InstructionContext ctx)
        {
            MountsNodes.Service(ctx).Rest(ctx.RequireObject("mount"));
            return Step.Next;
        }
    }

    sealed class ThrowOffStep : Instruction
    {
        public static readonly ThrowOffStep Shared = new ThrowOffStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = MountsNodes.Service(ctx);
            var m = service.Mount(ctx.RequireObject("mount"));
            if (m.Rider is not object rider || !service.ThrowOff(rider)) return Step.Fail;
            if (ctx.Bool("ragdoll")) service.Characters.Ragdoll(rider);
            return Step.Next;
        }
    }
}
