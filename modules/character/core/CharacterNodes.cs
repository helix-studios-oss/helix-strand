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

        // ---- actions (Action Sets, spec §9)
        public const string Do = "character.action.do@1";
        public const string StopAction = "character.action.stop@1";
        public const string Play = "character.action.play@1";
        public const string SetStance = "character.action.stance@1";
        public const string Face = "character.action.face@1";
        public const string LookAt = "character.action.look-at@1";

        public const string IsDoing = "character.state.is-doing@1";
        public const string IsProne = "character.state.is-prone@1";
        public const string IsInvulnerable = "character.state.is-invulnerable@1";
        public const string IsIdle = "character.state.is-idle@1";
        public const string CurrentAction = "character.state.action@1";
        public const string CurrentStance = "character.state.stance@1";

        public const string OnActionStart = "character.event.on-action-start@1";
        public const string OnActionEnd = "character.event.on-action-end@1";
        public const string OnActionMoment = "character.event.on-action-moment@1";
        public const string OnTargetChange = "character.event.on-target-change@1";

        /// <summary>Parameter hint: the id of one of the character's actions (engines offer a menu of them).</summary>
        public const string ActionHint = "character-action";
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
                    Bool("run").WithDescription("Runs instead of walking."),
                    Number("seconds", 0).WithLabel("Time limit").WithDescription("Gives up after this many seconds, with ok = false. 0: never."))
                .WithDescription("Walks a character to an object and waits until it arrives, even if the player controls it (cutscenes). It goes in a straight line, or along the NavMesh when its driver uses one. Finishes with ok = false when it gets stuck for 2 seconds, its time runs out or the object disappears.")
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
            AddActions(catalog);
            return catalog;
        }

        static void AddActions(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Do, "Do action", () => new DoStep(), Character(),
                    String("action", "").WithHint(CharacterIds.ActionHint).WithDescription("The action's name in the character's Action Sets (dodge, roll, wave…)."),
                    Bool("wait", true).WithLabel("Wait until it ends").WithDescription("On: goes on when a timed action (dodge, roll, slide, gesture) ends. Off: goes on at once."))
                .WithDescription("Makes a character do one of the actions of its Action Sets: dodge, roll, slide, a gesture, crouch, go prone, stroll. Finishes with ok = false when it has no such action or cannot do it now (in the air, on cooldown, busy).")
                .WithIcon("zap").WithSummary("{character} does {action}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.StopAction, "Stop action", () => StopActionStep.Shared, Character(),
                    String("action", "").WithHint(CharacterIds.ActionHint).WithDescription("Only this action. Empty: whatever it is doing."))
                .WithDescription("Cuts short the timed action a character is doing (a gesture, a slide). Finishes with ok = false when it was doing none.")
                .WithIcon("octagon-x").WithSummary("{character} stops[ {action}]"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Play, "Play animation", () => new PlayStep(), Character(),
                    String("animation", "").WithDescription("The Animator state (or trigger) to play."),
                    Number("seconds", 1).WithDescription("How long it lasts; the Instruction waits that long."),
                    Bool("still", true).WithLabel("Stand still").WithDescription("On: the character cannot move while it plays. Off: it can walk (an upper-body animation)."),
                    Object("face").WithLabel("Face").WithDescription("Turns to this object first, if set (open the chest it stands at)."))
                .WithDescription("Plays a one-off animation on a character as an action named after it: When an action starts and ends fire for it.")
                .WithIcon("clapperboard").WithSummary("{character} plays {animation}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.SetStance, "Set stance", () => SetStanceStep.Shared, Character(),
                    Enum("stance", "standing", "standing", "crouched", "prone")
                        .WithOptionLabel("standing", "Standing").WithOptionLabel("crouched", "Crouched").WithOptionLabel("prone", "Prone"))
                .WithDescription("Makes a character stand, crouch or lie prone, and stay so without holding any input. Standing up needs room above the head.")
                .WithIcon("person-standing").WithSummary("{character} goes {stance}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.Face, "Face", () => new FaceStep(), Character(),
                    Object("to").WithDescription("What to turn to."),
                    Bool("wait", true).WithLabel("Wait until it faces it"))
                .WithDescription("Turns a character in place toward an object, at its turn speed, and keeps facing it while it stands. Moving lets it turn freely again. Use it after Walk to, to take a position.")
                .WithIcon("compass").WithSummary("{character} turns to {to}"));
            catalog.Add(NodeDescriptor.Instruction(CharacterIds.LookAt, "Look at", () => LookAtStep.Shared, Character(),
                    Object("target").WithDescription("What to look at (its head, if it is a character)."),
                    Bool("look", true).WithLabel("Look").WithDescription("Off: stops looking and goes back to its Look At setting."))
                .WithDescription("Turns a character's head and chest toward an object (engines need the IK Look At section on).")
                .WithIcon("scan-eye").WithSummary("{character} looks at {target}: {look}"));

            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsDoing, "Is doing action", c => State(c).IsDoing(c.Text("action")), Character(),
                    String("action", "").WithHint(CharacterIds.ActionHint).WithDescription("Empty: any timed action."))
                .WithDescription("True while the character does the action: a timed one running, or a stance or stroll it is in.")
                .WithIcon("zap").WithSummary("{character} is doing[ {action}]"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsProne, "Is prone", c => State(c).Prone, Character())
                .WithDescription("True while the character lies prone.")
                .WithIcon("arrow-down-to-line").WithSummary("{character} is prone"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsInvulnerable, "Is invulnerable", c => State(c).Invulnerable, Character())
                .WithDescription("True inside the invulnerable window of the action it does (the middle of a dodge): hits should miss.")
                .WithIcon("shield").WithSummary("{character} is invulnerable"));
            catalog.Add(NodeDescriptor.ForCondition(CharacterIds.IsIdle, "Is idle", c => State(c).IdleTime >= c.Number("seconds"), Character(),
                    Number("seconds", 1).WithDescription("For at least this long."))
                .WithDescription("True while the character stands still on the ground doing nothing.")
                .WithIcon("hourglass").WithSummary("{character} is idle[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.ForSignal(CharacterIds.CurrentAction, "Current action", ParamType.String, c => Value.FromText(State(c).Action?.Id ?? ""), Character())
                .WithDescription("The id of the timed action the character does, or empty.")
                .WithIcon("zap").WithSummary("action of {character}"));
            catalog.Add(NodeDescriptor.ForSignal(CharacterIds.CurrentStance, "Stance", ParamType.String, c => Value.FromText(StanceName(State(c).Stance)), Character())
                .WithDescription("standing, crouched or prone.")
                .WithIcon("person-standing").WithSummary("stance of {character}"));

            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnActionStart, "When an action starts", ActionFilter())
                .WithDescription("Fires on a character's own Events when it starts an action. Args: action.")
                .WithIcon("zap").WithSummary("When it starts[ {action}]"));
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnActionEnd, "When an action ends", ActionFilter())
                .WithDescription("Fires on a character's own Events when an action ends. Args: action, completed (false when it was stopped or interrupted).")
                .WithIcon("circle-check").WithSummary("When it ends[ {action}]"));
            catalog.Add(NodeDescriptor.Trigger(CharacterIds.OnActionMoment, "When an action reaches a moment", ActionFilter(),
                    String("moment", "").WithDescription("Only this moment. Empty: any."))
                .WithDescription("Fires on a character's own Events at a named moment of a timed action (the hand reaches the lid). Args: action, moment.")
                .WithIcon("timer").WithSummary("When {action} reaches[ {moment}]"));
            CharacterExtraNodes.AddTo(catalog);
        }

        static ParamDescriptor ActionFilter() => String("action", "").WithHint(CharacterIds.ActionHint).WithDescription("Only this action. Empty: any.");

        internal static string StanceName(Stance stance) => stance switch
        {
            Stance.Crouched => "crouched",
            Stance.Prone => "prone",
            _ => "standing",
        };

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
        double limit, start;

        protected override Step Enter(InstructionContext ctx)
        {
            service = CharacterNodes.Service(ctx);
            obj = ctx.RequireObject("character");
            limit = ctx.Number("seconds");
            start = ctx.Now("game");
            var to = ctx.RequireObject("to");
            var world = service.World;
            order = service.BeginWalk(obj, () => world.IsPresent(to) && world.TryGetPosition(to, out var p) ? p : (Vec3?)null,
                ctx.Number("stop"), ctx.Bool("run"));
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (order != null && !order.Ended && limit > 0 && ctx.Now("game") - start >= limit) service!.EndWalk(obj!, order);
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

namespace Strand.Modules.Character
{
    sealed class DoStep : Instruction
    {
        ActionRun? run;

        protected override Step Enter(InstructionContext ctx)
        {
            run = CharacterNodes.Service(ctx).Do(ctx.RequireObject("character"), ctx.Text("action"));
            if (run == null) return Step.Fail;
            return ctx.Bool("wait") && !run.Ended ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx) => run == null || run.Ended ? Step.Next : Step.Running;
    }

    sealed class StopActionStep : Instruction
    {
        public static readonly StopActionStep Shared = new StopActionStep();

        protected override Step Enter(InstructionContext ctx) =>
            CharacterNodes.Service(ctx).Stop(ctx.RequireObject("character"), ctx.Text("action")) ? Step.Next : Step.Fail;
    }

    sealed class PlayStep : Instruction
    {
        CharacterService? service;
        object? obj;
        ActionSpec? spec;
        ActionRun? run;
        bool turning;

        protected override Step Enter(InstructionContext ctx)
        {
            service = CharacterNodes.Service(ctx);
            obj = ctx.RequireObject("character");
            string animation = ctx.Text("animation");
            spec = new ActionSpec
            {
                Id = animation,
                Kind = ActionKind.Gesture,
                Animation = animation,
                Duration = Math.Max(0, ctx.Number("seconds")),
                LockMovement = ctx.Bool("still"),
                NeedsGround = false,
                Buffer = 0,
            };
            var face = ctx.ResolveObject("face");
            if (face != null && !ReferenceEquals(face, obj) && service.World.TryGetPosition(face, out var at))
            {
                var state = service.Character(obj);
                var to = (at - CharacterNodes.PositionOf(service, obj)).Flat;
                if (to.Length > 1e-3)
                {
                    state.FaceGoal = to.Normalized;
                    turning = true;
                    return Step.Running;
                }
            }
            return Begin();
        }

        Step Begin()
        {
            turning = false;
            run = service!.Do(obj!, spec!, Vec3.Zero);
            if (run == null) return Step.Fail;
            return run.Ended ? Step.Next : Step.Running;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            if (turning)
            {
                var state = service!.Character(obj!);
                if (state.FaceGoal is Vec3 goal && Vec3.Angle(service.World.Forward(obj!).Flat, goal) > 3) return Step.Running;
                return Begin();
            }
            return run == null || run.Ended ? Step.Next : Step.Running;
        }

        protected override void Cancel(InstructionContext ctx)
        {
            if (service != null && obj != null && run != null && !run.Ended) service.Stop(obj, run.Id);
        }
    }

    sealed class SetStanceStep : Instruction
    {
        public static readonly SetStanceStep Shared = new SetStanceStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var stance = ctx.Enum("stance") switch
            {
                "crouched" => Stance.Crouched,
                "prone" => Stance.Prone,
                _ => Stance.Standing,
            };
            CharacterNodes.Service(ctx).SetStance(ctx.RequireObject("character"), stance);
            return Step.Next;
        }
    }

    sealed class FaceStep : Instruction
    {
        CharacterService? service;
        object? obj;
        Vec3 goal;

        protected override Step Enter(InstructionContext ctx)
        {
            service = CharacterNodes.Service(ctx);
            obj = ctx.RequireObject("character");
            var to = (CharacterNodes.PositionOf(service, ctx.RequireObject("to")) - CharacterNodes.PositionOf(service, obj)).Flat;
            if (to.Length < 1e-3) return Step.Next;
            goal = to.Normalized;
            service.Character(obj).FaceGoal = goal;
            return ctx.Bool("wait") ? Step.Running : Step.Next;
        }

        protected override Step Tick(InstructionContext ctx)
        {
            var state = service!.Character(obj!);
            // Something else took over the facing (it moved, another Face): done.
            if (state.FaceGoal is not Vec3 g || Vec3.Angle(g, goal) > 0.01) return Step.Next;
            return Vec3.Angle(service.World.Forward(obj!).Flat, goal) > 3 ? Step.Running : Step.Next;
        }
    }

    sealed class LookAtStep : Instruction
    {
        public static readonly LookAtStep Shared = new LookAtStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var state = CharacterNodes.State(ctx);
            state.LookTarget = ctx.Bool("look") ? ctx.RequireObject("target") : null;
            return Step.Next;
        }
    }
}
