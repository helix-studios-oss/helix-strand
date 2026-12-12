using System;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Character
{
    /// <summary>Node ids of the character module (spec: modules/character/spec/character-v0.md).</summary>
    public static class CharacterIds
    {
        public const string SetPlayer = "character.control.set-player@1";
        public const string IsPlayer = "character.control.is-player@1";

        public const string Jump = "character.action.jump@1";
        public const string Dash = "character.action.dash@1";
        public const string Launch = "character.action.launch@1";
        public const string Push = "character.action.push@1";
        public const string Teleport = "character.action.teleport@1";
        public const string WalkTo = "character.action.walk-to@1";
        public const string Crouch = "character.action.crouch@1";
        public const string Ragdoll = "character.action.ragdoll@1";
        public const string Recover = "character.action.recover@1";

        public const string SetSpeeds = "character.settings.speeds@1";
        public const string SetJump = "character.settings.jump@1";
        public const string SetGravity = "character.settings.gravity@1";

        public const string IsGrounded = "character.state.is-grounded@1";
        public const string IsCrouching = "character.state.is-crouching@1";
        public const string IsRunning = "character.state.is-running@1";
        public const string IsMoving = "character.state.is-moving@1";
        public const string IsFalling = "character.state.is-falling@1";
        public const string IsRagdoll = "character.state.is-ragdoll@1";
        public const string Speed = "character.state.speed@1";
        public const string Velocity = "character.state.velocity@1";

        public const string OnJump = "character.event.on-jump@1";
        public const string OnLand = "character.event.on-land@1";
        public const string OnLeaveGround = "character.event.on-leave-ground@1";
        public const string OnStep = "character.event.on-step@1";
    }

    /// <summary>Adds the character module's nodes to a catalog. Engines add the world (see <see cref="ICharacterWorld"/>).</summary>
    public static class CharacterNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- control
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.SetPlayer, "Set player control", () => SetPlayerStep.Shared, Character(),
                    Bool("on", true).WithLabel("Player controls it").WithDescription("On: the player's input moves it. Off: it stands still until an Instruction moves it (cutscenes, menus, death)."))
                .WithDescription("Gives the player control of a character, or takes it away.")
                .WithIcon("gamepad-2").WithSummary("Player controls {character}: {on}"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsPlayer, "Is player controlled", c => State(c).Player, Character())
                .WithDescription("True while the player's input moves the character.")
                .WithIcon("user-check").WithSummary("{character} is player controlled"));

            // ---- actions
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Jump, "Jump", () => JumpStep.Shared, Character(),
                    Number("height", 0).WithDescription("In meters. 0 uses the character's jump height."))
                .WithDescription("Makes a character jump: from the ground, just after walking off a ledge, or in the air if it has air jumps left. Finishes with ok = false when it cannot jump.")
                .WithIcon("arrow-big-up").WithSummary("{character} jumps[ {height} m]"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Dash, "Dash", () => new DashStep(), Character(),
                    Number("distance", 4).WithDescription("In meters."),
                    Number("seconds", 0.2).WithDescription("How long the dash takes. Gravity is off meanwhile."),
                    Enum("direction", "facing", "facing", "input")
                        .WithOptionLabel("facing", "Where it faces").WithOptionLabel("input", "Where the player points (else where it faces)"))
                .WithDescription("Moves a character fast in a straight line, then goes on when the dash ends. Walls stop it.")
                .WithIcon("wind").WithSummary("{character} dashes {distance} m"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Launch, "Launch", () => LaunchStep.Shared, Character(),
                    Number("height", 4).WithDescription("How high it goes, in meters."),
                    Number("forward", 0).WithDescription("Speed forward (where it faces), in meters per second."))
                .WithDescription("Throws a character up into the air: jump pads, springs, geysers. It gets its air jumps back.")
                .WithIcon("rocket").WithSummary("Launch {character} {height} m up[, {forward} m/s forward]"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Push, "Push", () => PushStep.Shared, Character(),
                    Object("from").WithDescription("What pushes it: the character is pushed away from it. Self by default."),
                    Number("force", 8).WithDescription("Speed away, in meters per second."),
                    Number("up", 3).WithDescription("Speed up, in meters per second."))
                .WithDescription("Knocks a character back, away from an object (a hit, an explosion, a bumper). The player cannot steer for a moment.")
                .WithIcon("move-right").WithSummary("Push {character} away from {from}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Teleport, "Teleport", () => TeleportStep.Shared, Character(),
                    Object("to").WithDescription("Where to: the character takes its position and faces where it faces (a checkpoint, a spawn point)."))
                .WithDescription("Moves a character somewhere at once and stops it.")
                .WithIcon("sparkles").WithSummary("Teleport {character} to {to}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.WalkTo, "Walk to", () => new WalkToStep(), Character(),
                    Object("to").WithDescription("Where to walk. If it moves, the character follows it."),
                    Number("stop", 0.3).WithLabel("Stop distance").WithDescription("Arrives this close, in meters."),
                    Bool("run").WithDescription("Runs instead of walking."))
                .WithDescription("Walks a character to an object and waits until it arrives, even if the player controls it (cutscenes). It goes in a straight line, or along the NavMesh when its driver uses one. Finishes with ok = false when it gets stuck for 2 seconds or the object disappears.")
                .WithIcon("footprints").WithSummary("{character} walks to {to}[, running: {run}]"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Crouch, "Crouch", () => CrouchStep.Shared, Character(),
                    Bool("crouch", true).WithLabel("Crouch").WithDescription("On: crouches. Off: stands up again when there is room."))
                .WithDescription("Makes a character crouch (lower and slower) or stand up. The player's crouch input also crouches it.")
                .WithIcon("chevrons-down").WithSummary("{character} crouches: {crouch}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Ragdoll, "Start ragdoll", () => RagdollStep.Shared, Character())
                .WithDescription("Makes a character fall limp with its ragdoll (a knockout, a death), keeping the speed it had. Nothing moves it until Recover from ragdoll. Finishes with ok = false when it has no ragdoll or another module holds it (a ladder).")
                .WithIcon("person-standing").WithSummary("{character} falls limp"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Recover, "Recover from ragdoll", () => RecoverStep.Shared, Character())
                .WithDescription("Stands a limp character up where its body lies and gives it back its movement. Finishes with ok = false when it was not limp.")
                .WithIcon("person-standing").WithSummary("{character} gets up"));

            // ---- settings
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.SetSpeeds, "Set speeds", () => SetSpeedsStep.Shared, Character(),
                    Number("walk", 4.5).WithDescription("Meters per second."),
                    Number("run", 7.5).WithDescription("Meters per second while the run input is held."))
                .WithDescription("Changes how fast a character walks and runs: slowed by mud, hasted by a potion.")
                .WithIcon("gauge").WithSummary("{character} walks at {walk} and runs at {run}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.SetJump, "Set jump", () => SetJumpStep.Shared, Character(),
                    Number("height", 1.5).WithDescription("In meters."),
                    Integer("airJumps", 0).WithLabel("Air jumps").WithDescription("Jumps in the air before landing: 1 is a double jump."))
                .WithDescription("Changes how high a character jumps and how many times it can jump in the air.")
                .WithIcon("chevrons-up").WithSummary("{character} jumps {height} m[ with {airJumps} air jumps]"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.SetGravity, "Set gravity", () => SetGravityStep.Shared, Character(),
                    Number("gravity", 25).WithDescription("Meters per second per second. Earth is about 9.8; games feel better higher."))
                .WithDescription("Changes the gravity of a character: low gravity zones, water, the moon.")
                .WithIcon("weight").WithSummary("Gravity of {character}: {gravity}"));

            // ---- state
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsGrounded, "Is on the ground", c => State(c).Grounded, Character())
                .WithDescription("True while the character stands on something.")
                .WithIcon("arrow-down-to-dot").WithSummary("{character} is on the ground"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsCrouching, "Is crouching", c => State(c).Crouching, Character())
                .WithDescription("True while the character crouches.")
                .WithIcon("chevrons-down").WithSummary("{character} is crouching"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsRunning, "Is running", c => State(c).Sprinting, Character())
                .WithDescription("True while the character runs (the run input held while moving).")
                .WithIcon("gauge").WithSummary("{character} is running"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsMoving, "Is moving", c => State(c).IsMoving, Character())
                .WithDescription("True while the character moves sideways (walking, running, sliding through the air).")
                .WithIcon("footprints").WithSummary("{character} is moving"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsFalling, "Is falling", c => State(c).IsFalling, Character())
                .WithDescription("True while the character is in the air and going down.")
                .WithIcon("arrow-down").WithSummary("{character} is falling"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsRagdoll, "Is ragdoll", c => State(c).Ragdoll, Character())
                .WithDescription("True while the character lies limp with its ragdoll.")
                .WithIcon("person-standing").WithSummary("{character} is limp"));
            catalog.Add(NodeDescriptor.ForSignal(CharacterIds.Speed, "Speed", ParamType.Number, c => Value.FromNumber(State(c).HorizontalSpeed), Character())
                .WithDescription("How fast the character moves sideways, in meters per second (falling not counted).")
                .WithIcon("gauge").WithSummary("speed of {character}"));
            catalog.Add(NodeDescriptor.ForSignal(CharacterIds.Velocity, "Velocity", ParamType.Vector3, c => State(c).Velocity.ToValue(), Character())
                .WithDescription("The character's velocity in meters per second; Y is up.")
                .WithIcon("move-3d").WithSummary("velocity of {character}"));

            // ---- events
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnJump, "When it jumps")
                .WithDescription("Fires on a character's own Events when it jumps. Args: air (true for an air jump).")
                .WithIcon("arrow-big-up").WithSummary("When it jumps"));
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnLand, "When it lands",
                    Number("height", 0).WithLabel("Fell at least").WithDescription("Only falls from this many meters or more. 0: every landing."))
                .WithDescription("Fires on a character's own Events when it lands. Args: height (meters fallen from the highest point), speed (falling speed).")
                .WithIcon("arrow-down-to-dot").WithSummary("When it lands[ from {height} m or more]"));
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnLeaveGround, "When it leaves the ground")
                .WithDescription("Fires on a character's own Events when it leaves the ground: a jump, a launch or walking off a ledge. Args: jumped.")
                .WithIcon("arrow-up-from-line").WithSummary("When it leaves the ground"));
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnStep, "When it takes a step")
                .WithDescription("Fires on a character's own Events at each footstep while it walks or runs on the ground (every Step Length meters). Args: foot (left or right), speed. Play footstep sounds here.")
                .WithIcon("footprints").WithSummary("When it takes a step"));
            return catalog;
        }

        static ParamDescriptor Character() => Object("character").WithDescription("The character. Self by default.");

        internal static CharacterService Service(NodeContext c) => CharacterService.Of(c.Host);

        internal static CharacterState State(NodeContext c) => Service(c).Character(c.RequireObject("character"));

        internal static Vec3 PositionOf(CharacterService service, object obj)
        {
            if (!service.World.TryGetPosition(obj, out var p))
                throw new StrandException(ErrorCodes.InvalidValue, $"{service.Host.NameOf(obj)} has no position");
            return p;
        }
    }

    sealed class SetPlayerStep : Instruction
    {
        public static readonly SetPlayerStep Shared = new SetPlayerStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var state = CharacterNodes.State(ctx);
            state.Player = ctx.Bool("on");
            if (!state.Player) state.Velocity = Vec3.Up * state.Velocity.Y;
            return Step.Next;
        }
    }

    sealed class JumpStep : Instruction
    {
        public static readonly JumpStep Shared = new JumpStep();

        protected override Step Enter(InstructionContext ctx) =>
            CharacterNodes.Service(ctx).Jump(ctx.RequireObject("character"), Math.Max(0, ctx.Number("height"))) ? Step.Next : Step.Fail;
    }

    sealed class DashStep : Instruction
    {
        CharacterState? state;

        protected override Step Enter(InstructionContext ctx)
        {
            var service = CharacterNodes.Service(ctx);
            var obj = ctx.RequireObject("character");
            state = service.Character(obj);
            var direction = service.World.Forward(obj);
            if (ctx.Text("direction") == "input")
            {
                var move = service.PlayerInput(obj).Move;
                if (move.Length > 0.1) direction = move;
            }
            state.Dash(direction, Math.Max(0, ctx.Number("distance")), ctx.Number("seconds"));
            return state.IsDashing ? Step.Running : Step.Fail;
        }

        protected override Step Tick(InstructionContext ctx) => state != null && state.IsDashing ? Step.Running : Step.Next;
    }

    sealed class LaunchStep : Instruction
    {
        public static readonly LaunchStep Shared = new LaunchStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = CharacterNodes.Service(ctx);
            var obj = ctx.RequireObject("character");
            service.Launch(obj, Math.Max(0, ctx.Number("height")), service.World.Forward(obj).Flat.Normalized * ctx.Number("forward"));
            return Step.Next;
        }
    }

    sealed class PushStep : Instruction
    {
        public static readonly PushStep Shared = new PushStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = CharacterNodes.Service(ctx);
            var obj = ctx.RequireObject("character");
            var from = ctx.RequireObject("from");
            var away = (CharacterNodes.PositionOf(service, obj) - CharacterNodes.PositionOf(service, from)).Flat.Normalized;
            if (away == Vec3.Zero) away = -service.World.Forward(obj).Flat.Normalized;
            service.Knock(obj, away * ctx.Number("force") + Vec3.Up * Math.Max(0, ctx.Number("up")));
            return Step.Next;
        }
    }

    sealed class TeleportStep : Instruction
    {
        public static readonly TeleportStep Shared = new TeleportStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = CharacterNodes.Service(ctx);
            var to = ctx.RequireObject("to");
            service.Teleport(ctx.RequireObject("character"), CharacterNodes.PositionOf(service, to), service.World.Forward(to));
            return Step.Next;
        }
    }

    sealed class WalkToStep : Instruction
    {
        CharacterService? service;
        object? obj;
        WalkOrder? order;

        protected override Step Enter(InstructionContext ctx)
        {
            service = CharacterNodes.Service(ctx);
            obj = ctx.RequireObject("character");
            var to = ctx.RequireObject("to");
            var world = service.World;
            order = service.BeginWalk(obj, () => world.IsPresent(to) && world.TryGetPosition(to, out var p) ? p : (Vec3?)null,
                ctx.Number("stop"), ctx.Bool("run"));
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (order == null || !order.Ended) return Step.Running;
            return order.Arrived ? Step.Next : Step.Fail;
        }

        protected override void Cancel(InstructionContext ctx)
        {
            if (service != null && obj != null && order != null) service.EndWalk(obj, order);
        }
    }

    sealed class CrouchStep : Instruction
    {
        public static readonly CrouchStep Shared = new CrouchStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CharacterNodes.State(ctx).ForceCrouch = ctx.Bool("crouch");
            return Step.Next;
        }
    }

    sealed class RagdollStep : Instruction
    {
        public static readonly RagdollStep Shared = new RagdollStep();

        protected override Step Enter(InstructionContext ctx) =>
            CharacterNodes.Service(ctx).Ragdoll(ctx.RequireObject("character")) ? Step.Next : Step.Fail;
    }

    sealed class RecoverStep : Instruction
    {
        public static readonly RecoverStep Shared = new RecoverStep();

        protected override Step Enter(InstructionContext ctx) =>
            CharacterNodes.Service(ctx).Recover(ctx.RequireObject("character")) ? Step.Next : Step.Fail;
    }

    sealed class SetSpeedsStep : Instruction
    {
        public static readonly SetSpeedsStep Shared = new SetSpeedsStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var s = CharacterNodes.State(ctx).Settings;
            s.WalkSpeed = Math.Max(0, ctx.Number("walk"));
            s.RunSpeed = Math.Max(0, ctx.Number("run"));
            return Step.Next;
        }
    }

    sealed class SetJumpStep : Instruction
    {
        public static readonly SetJumpStep Shared = new SetJumpStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var s = CharacterNodes.State(ctx).Settings;
            s.JumpHeight = Math.Max(0, ctx.Number("height"));
            s.AirJumps = (int)Math.Max(0, Math.Min(100, ctx.Number("airJumps")));
            return Step.Next;
        }
    }

    sealed class SetGravityStep : Instruction
    {
        public static readonly SetGravityStep Shared = new SetGravityStep();

        protected override Step Enter(InstructionContext ctx)
        {
            CharacterNodes.State(ctx).Settings.Gravity = Math.Max(0, ctx.Number("gravity"));
            return Step.Next;
        }
    }
}
