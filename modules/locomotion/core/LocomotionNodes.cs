using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Locomotion
{
    /// <summary>Node ids of the locomotion module (spec: modules/locomotion/spec/locomotion-v0.md).</summary>
    public static class LocomotionIds
    {
        public const string SetGait = "locomotion.action.set-gait@1";
        public const string SetRotation = "locomotion.action.set-rotation@1";
        public const string Aim = "locomotion.action.aim@1";
        public const string SetOverlay = "locomotion.action.set-overlay@1";
        public const string NextOverlay = "locomotion.action.next-overlay@1";

        public const string GaitIs = "locomotion.state.gait-is@1";
        public const string RotationIs = "locomotion.state.rotation-is@1";
        public const string IsAiming = "locomotion.state.is-aiming@1";
        public const string OverlayIs = "locomotion.state.overlay-is@1";
        public const string Gait = "locomotion.state.gait@1";
        public const string Overlay = "locomotion.state.overlay@1";

        public const string OnGaitChange = "locomotion.event.on-gait-change@1";
        public const string OnAim = "locomotion.event.on-aim@1";
        public const string OnOverlayChange = "locomotion.event.on-overlay-change@1";

        /// <summary>Parameter hint: the name of one of the character's overlays (engines offer a menu of them).</summary>
        public const string OverlayHint = "locomotion-overlay";
    }

    /// <summary>Adds the locomotion module's nodes to a catalog. It needs the character module's nodes too.</summary>
    public static class LocomotionNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(LocomotionIds.SetGait, "Set gait", () => SetGaitStep.Shared, Character(),
                    GaitParam("gait", "run"))
                .WithDescription("Sets the gait a character keeps when the sprint input is not held: walk or run. Sprint makes it sprint whenever it moves. Its overlay can still hold it to a walk.")
                .WithIcon("footprints").WithSummary("{character} keeps to {gait}"));
            catalog.Add(NodeDescriptor.Instruction(LocomotionIds.SetRotation, "Set rotation mode", () => SetRotationStep.Shared, Character(),
                    Enum("mode", "velocity", "velocity", "view")
                        .WithOptionLabel("velocity", "Where it goes").WithOptionLabel("view", "Where the camera looks"))
                .WithDescription("Where the character faces: where it goes, or where the camera looks (it then walks sideways and backwards without turning, and still turns to where it goes when it sprints). Aiming faces the view whatever this says.")
                .WithIcon("compass").WithSummary("{character} faces {mode}"));
            catalog.Add(NodeDescriptor.Instruction(LocomotionIds.Aim, "Aim", () => AimStep.Shared, Character(),
                    Bool("aim", true).WithLabel("Aim").WithDescription("Off: stops aiming (the aim input still aims while held)."))
                .WithDescription("Makes a character aim: it faces where the camera looks, turning fast, never further than its Aiming Yaw Limit behind it, and its overlay takes its aimed pose. It cannot sprint while aiming unless its rules say so.")
                .WithIcon("crosshair").WithSummary("{character} aims: {aim}"));
            catalog.Add(NodeDescriptor.Instruction(LocomotionIds.SetOverlay, "Set overlay", () => SetOverlayStep.Shared, Character(),
                    String("overlay", "").WithHint(LocomotionIds.OverlayHint).WithDescription("The overlay's name in the character's Overlays list. Empty: none."))
                .WithDescription("Lays one of the character's overlays over its locomotion (a rifle held, a box carried, an injured arm): the one on goes out, then the new one comes in. Finishes with ok = false when it has no overlay with that name.")
                .WithIcon("layers").WithSummary("{character} holds {overlay}"));
            catalog.Add(NodeDescriptor.Instruction(LocomotionIds.NextOverlay, "Next overlay", () => NextOverlayStep.Shared, Character(),
                    Enum("direction", "next", "next", "previous").WithOptionLabel("next", "Next").WithOptionLabel("previous", "Previous"))
                .WithDescription("Goes to the next overlay of the character's list (or the one before), going round through none.")
                .WithIcon("layers").WithSummary("{character}: {direction} overlay"));

            catalog.Add(NodeDescriptor.ForCondition(LocomotionIds.GaitIs, "Gait is", c => LocomotionService.GaitName(Loco(c).Model.Gait) == c.Enum("gait"), Character(),
                    GaitParam("gait", "run"))
                .WithDescription("True while the character really moves at that gait: by its speed, never above what the rules allow (a sprint asked for while crouched is a run).")
                .WithIcon("footprints").WithSummary("{character} is at {gait}"));
            catalog.Add(NodeDescriptor.ForCondition(LocomotionIds.RotationIs, "Rotation mode is", c => LocomotionService.RotationName(Loco(c).Model.RotationMode) == c.Enum("mode"), Character(),
                    Enum("mode", "velocity", "velocity", "view", "aiming")
                        .WithOptionLabel("velocity", "Where it goes").WithOptionLabel("view", "Where the camera looks").WithOptionLabel("aiming", "Aiming"))
                .WithDescription("True while the character faces that way.")
                .WithIcon("compass").WithSummary("{character} faces {mode}"));
            catalog.Add(NodeDescriptor.ForCondition(LocomotionIds.IsAiming, "Is aiming", c => Loco(c).Model.RotationMode == RotationMode.Aiming, Character())
                .WithDescription("True while the character aims (the input or Aim), and the rules let it: not during an action, not in the air unless allowed.")
                .WithIcon("crosshair").WithSummary("{character} is aiming"));
            catalog.Add(NodeDescriptor.ForCondition(LocomotionIds.OverlayIs, "Overlay is", c => string.Equals(Loco(c).OverlayName, c.Text("overlay"), System.StringComparison.OrdinalIgnoreCase), Character(),
                    String("overlay", "").WithHint(LocomotionIds.OverlayHint).WithDescription("Empty: true when it has none."))
                .WithDescription("True while the character has this overlay asked for (it may still be coming in).")
                .WithIcon("layers").WithSummary("{character} holds {overlay}"));
            catalog.Add(NodeDescriptor.ForSignal(LocomotionIds.Gait, "Gait", ParamType.String, c => Value.FromText(LocomotionService.GaitName(Loco(c).Model.Gait)), Character())
                .WithDescription("walk, run or sprint: the gait the character really moves at.")
                .WithIcon("footprints").WithSummary("gait of {character}"));
            catalog.Add(NodeDescriptor.ForSignal(LocomotionIds.Overlay, "Overlay", ParamType.String, c => Value.FromText(Loco(c).OverlayName), Character())
                .WithDescription("The name of the overlay asked for, or empty.")
                .WithIcon("layers").WithSummary("overlay of {character}"));

            catalog.Add(NodeDescriptor.Trigger(LocomotionIds.OnGaitChange, "When the gait changes", GaitParam("gait", "any", true))
                .WithDescription("Fires on a character's own Events when the gait it really moves at changes. Args: gait, from (walk, run or sprint).")
                .WithIcon("footprints").WithSummary("When it starts to {gait}"));
            catalog.Add(NodeDescriptor.Trigger(LocomotionIds.OnAim, "When it aims",
                    Enum("when", "any", "any", "start", "stop").WithOptionLabel("any", "Starts or stops").WithOptionLabel("start", "Starts aiming").WithOptionLabel("stop", "Stops aiming"))
                .WithDescription("Fires on a character's own Events when it starts or stops aiming. Args: aiming.")
                .WithIcon("crosshair").WithSummary("When it {when} aiming"));
            catalog.Add(NodeDescriptor.Trigger(LocomotionIds.OnOverlayChange, "When the overlay changes",
                    String("overlay", "").WithHint(LocomotionIds.OverlayHint).WithDescription("Only to this overlay. Empty: any."))
                .WithDescription("Fires on a character's own Events when another overlay is asked for. Args: overlay (empty for none), from.")
                .WithIcon("layers").WithSummary("When it takes[ {overlay}]"));
            return catalog;
        }

        static ParamDescriptor Character() => Object("character").WithDescription("The character. Self by default.");

        static ParamDescriptor GaitParam(string name, string def, bool any = false)
        {
            var p = any ? Enum(name, def, "any", "walk", "run", "sprint") : Enum(name, def, "walk", "run", "sprint");
            if (any) p = p.WithOptionLabel("any", "Any");
            return p.WithOptionLabel("walk", "Walk").WithOptionLabel("run", "Run").WithOptionLabel("sprint", "Sprint");
        }

        internal static LocomotionService Service(NodeContext c) => LocomotionService.Of(c.Host);

        internal static Locomotor Loco(NodeContext c) => Service(c).Get(c.RequireObject("character"));

        internal static Gait ParseGait(string name) => name == "walk" ? Locomotion.Gait.Walking : name == "sprint" ? Locomotion.Gait.Sprinting : Locomotion.Gait.Running;
    }

    sealed class SetGaitStep : Instruction
    {
        public static readonly SetGaitStep Shared = new SetGaitStep();

        protected override Step Enter(InstructionContext ctx)
        {
            LocomotionNodes.Service(ctx).SetGait(ctx.RequireObject("character"), LocomotionNodes.ParseGait(ctx.Enum("gait")));
            return Step.Next;
        }
    }

    sealed class SetRotationStep : Instruction
    {
        public static readonly SetRotationStep Shared = new SetRotationStep();

        protected override Step Enter(InstructionContext ctx)
        {
            LocomotionNodes.Service(ctx).SetRotation(ctx.RequireObject("character"), ctx.Enum("mode") == "view" ? RotationMode.ViewDirection : RotationMode.VelocityDirection);
            return Step.Next;
        }
    }

    sealed class AimStep : Instruction
    {
        public static readonly AimStep Shared = new AimStep();

        protected override Step Enter(InstructionContext ctx)
        {
            LocomotionNodes.Service(ctx).SetAim(ctx.RequireObject("character"), ctx.Bool("aim"));
            return Step.Next;
        }
    }

    sealed class SetOverlayStep : Instruction
    {
        public static readonly SetOverlayStep Shared = new SetOverlayStep();

        protected override Step Enter(InstructionContext ctx) =>
            LocomotionNodes.Service(ctx).SetOverlay(ctx.RequireObject("character"), ctx.Text("overlay")) ? Step.Next : Step.Fail;
    }

    sealed class NextOverlayStep : Instruction
    {
        public static readonly NextOverlayStep Shared = new NextOverlayStep();

        protected override Step Enter(InstructionContext ctx)
        {
            LocomotionNodes.Service(ctx).StepOverlay(ctx.RequireObject("character"), ctx.Enum("direction") == "previous" ? -1 : 1);
            return Step.Next;
        }
    }
}
