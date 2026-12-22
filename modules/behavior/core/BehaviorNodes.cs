using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Modules.Behavior
{
    /// <summary>Node ids of the behavior module (spec: modules/behavior/spec/behavior-v0.md).</summary>
    public static partial class BehaviorIds
    {
        public const string SetState = "behavior.state.set@1";
        public const string Back = "behavior.state.back@1";
        public const string StateIs = "behavior.state.is@1";
        public const string Current = "behavior.state.current@1";
        public const string Seconds = "behavior.state.seconds@1";
        public const string OnEnter = "behavior.state.on-enter@1";
        public const string OnExit = "behavior.state.on-exit@1";
        public const string WhileIn = "behavior.state.while-in@1";

        public const string CanSee = "behavior.sense.can-see@1";
        public const string IsNear = "behavior.sense.is-near@1";
        public const string Distance = "behavior.sense.distance@1";
        public const string LastSeen = "behavior.sense.last-seen@1";
        public const string LastHeard = "behavior.sense.last-heard@1";
        public const string MakeNoise = "behavior.sense.make-noise@1";
        public const string OnSee = "behavior.sense.on-see@1";
        public const string OnLoseSight = "behavior.sense.on-lose-sight@1";
        public const string OnHear = "behavior.sense.on-hear@1";

        public const string MoveTo = "behavior.move.to@1";
        public const string MoveToPosition = "behavior.move.to-position@1";
        public const string Flee = "behavior.move.flee@1";
        public const string Patrol = "behavior.move.patrol@1";
        public const string Wander = "behavior.move.wander@1";
        public const string Face = "behavior.move.face@1";
        public const string FacePosition = "behavior.move.face-position@1";
        public const string Stop = "behavior.move.stop@1";
        public const string IsMoving = "behavior.move.is-moving@1";

        public const string Best = "behavior.decide.best@1";
        public const string Option = "behavior.decide.option@1";
        public const string First = "behavior.decide.first@1";
        public const string LastDecision = "behavior.decide.last@1";

        /// <summary>Hint of state parameters: engines show the states the agent's Events use.</summary>
        public const string StateHint = "behavior-state";

        /// <summary>Seconds without moving 0.25 m after which a movement gives up (finishes with ok = false).</summary>
        public const double StuckSeconds = 2;
    }

    /// <summary>Adds the behavior nodes to a catalog. Engines call it from their node provider.</summary>
    public static partial class BehaviorNodes
    {
        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // ---- states
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.SetState, "Change state", () => new SetStateStep(back: false), Agent(),
                    String("state", null).WithHint(BehaviorIds.StateHint).WithDescription("The new state: any name, such as patrol, chase or search."),
                    Bool("again", false).WithLabel("Restart if already in it").WithDescription("Ends and starts the state again when the agent is already in it."))
                .WithDescription("Changes an agent's state. The runs started by the old state's Triggers stop (this one too, if it is one of them), \"When a state ends\" fires, then \"When a state starts\". Finishes with ok = false when the agent is already in that state.")
                .WithIcon("workflow").WithSummary("Change state of {agent} to {state}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Back, "Go back to previous state", () => new SetStateStep(back: true), Agent())
                .WithDescription("Changes an agent back to the state it was in before the current one. Finishes with ok = false when there is none.")
                .WithIcon("undo-2").WithSummary("Change state of {agent} back to the previous one"));
            catalog.Add(NodeDescriptor.ForCondition(BehaviorIds.StateIs, "State is", c => Service(c).Agent(AgentArg(c)).State == c.Text("state"),
                    Agent(), String("state", null).WithHint(BehaviorIds.StateHint))
                .WithDescription("True when an agent is in a state.")
                .WithIcon("workflow").WithSummary("{agent} is in state {state}"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.Current, "Current state", ParamType.String,
                    c => Value.FromText(Service(c).Agent(AgentArg(c)).State), Agent())
                .WithDescription("The state an agent is in (empty before its first state).")
                .WithIcon("tag").WithSummary("state of {agent}"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.Seconds, "Time in state", ParamType.Number,
                    c => Value.FromNumber(Service(c).SecondsInState(AgentArg(c))), Agent())
                .WithDescription("Seconds of game time since an agent's current state started.")
                .WithIcon("timer").WithSummary("seconds {agent} has been in its state"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.OnEnter, "When a state starts", TriggerState())
                .WithDescription("Fires on the agent's own Events when it enters the state. Its runs stop when the state ends. Args: state, previous.")
                .WithIcon("log-in").WithSummary("When state {state} starts"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.OnExit, "When a state ends", TriggerState())
                .WithDescription("Fires on the agent's own Events when it leaves the state, after the state's runs stopped. Args: state, next.")
                .WithIcon("log-out").WithSummary("When state {state} ends"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.WhileIn, "While in state", TriggerState(),
                    Number("every", 0).WithLabel("Every (seconds)").WithDescription("0 fires on every tick. With the default reentry (ignore), a run that is still going is left alone."))
                .WithDescription("Fires on the agent's own Events again and again while it is in the state, from its first tick. Its runs stop when the state ends. Args: state, seconds.")
                .WithIcon("repeat").WithSummary("While in state {state}[ every {every} s]"));

            // ---- senses
            catalog.Add(NodeDescriptor.ForCondition(BehaviorIds.CanSee, "Can see",
                    c => Service(c).CanSee(AgentArg(c), c.RequireObject("target"), c.Number("range"), c.Number("angle")),
                    Agent(), Object("target").WithDescription("What it looks for."), Range(), Angle())
                .WithDescription("True when the agent sees the target: close enough, inside its field of view and with nothing in between. The agent remembers where it saw it (Last seen position).")
                .WithIcon("eye").WithSummary("{agent} can see {target}[ within {range} m][ in {angle}°]"));
            catalog.Add(NodeDescriptor.ForCondition(BehaviorIds.IsNear, "Is near", c => DistanceOf(c, "agent", "target") <= c.Number("distance"),
                    Agent(), Object("target"), Number("distance", 2).WithDescription("In meters."))
                .WithDescription("True when the target is within a distance of the agent, seen or not.")
                .WithIcon("radar").WithSummary("{agent} is within {distance} m of {target}"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.Distance, "Distance", ParamType.Number, c => Value.FromNumber(DistanceOf(c, "from", "to")),
                    Object("from"), Object("to"))
                .WithDescription("The distance between two objects, in meters.")
                .WithIcon("ruler").WithSummary("distance from {from} to {to}"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.LastSeen, "Last seen position", ParamType.Vector3, c =>
                    {
                        var service = Service(c);
                        var agent = AgentArg(c);
                        return (service.LastSeen(agent, c.RequireObject("target")) ?? PositionOf(service, agent)).ToValue();
                    },
                    Agent(), Object("target"))
                .WithDescription("Where the agent last saw the target (with Can see or a sight Trigger). Its own position if it never saw it. Move there to search.")
                .WithIcon("map-pin").WithSummary("where {agent} last saw {target}"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.LastHeard, "Last heard position", ParamType.Vector3, c =>
                    {
                        var service = Service(c);
                        var agent = AgentArg(c);
                        return (service.Agent(agent).LastHeard ?? PositionOf(service, agent)).ToValue();
                    },
                    Agent())
                .WithDescription("Where the agent last heard a noise. Its own position if it never heard one.")
                .WithIcon("audio-lines").WithSummary("where {agent} last heard a noise"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.MakeNoise, "Make a noise", () => MakeNoiseStep.Shared,
                    Object("at").WithDescription("Where the noise comes from. It is the Target of the runs it starts."),
                    Number("radius", 10).WithDescription("How far it is heard, in meters (each agent's hearing multiplies it)."),
                    String("kind", "noise").WithDescription("A name for the sound, such as whistle or footsteps. \"When it hears\" can filter by it."))
                .WithDescription("Makes a noise that agents nearby hear: they remember where it was (Last heard position) and their \"When it hears\" Triggers fire. The source does not hear itself. Finishes with ok = false when nobody heard it.")
                .WithIcon("megaphone").WithSummary("Make a “{kind}” noise at {at}[ heard up to {radius} m]"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.OnSee, "When it sees", SightTag(), Range(), Angle())
                .WithDescription("Fires on an agent's Events when an object with the tag comes into view. Target is that object. Checked every tick. Args: tag, position.")
                .WithIcon("eye").WithSummary("When it sees {tag}[ within {range} m][ in {angle}°]"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.OnLoseSight, "When it loses sight", SightTag(), Range(), Angle())
                .WithDescription("Fires on an agent's Events when an object with the tag it saw goes out of view (hidden, too far or gone). Target is that object. Args: tag, position (where it last saw it).")
                .WithIcon("eye-off").WithSummary("When it loses sight of {tag}[ within {range} m][ in {angle}°]"));
            catalog.Add(NodeDescriptor.Trigger(BehaviorIds.OnHear, "When it hears",
                    String("kind", "").WithDescription("Only noises of this kind. Empty means any noise."))
                .WithDescription("Fires on an agent's Events when it hears a noise (Make a noise). Target is the object that made it. Args: kind, position, distance.")
                .WithIcon("ear").WithSummary("When it hears[ “{kind}”]"));

            // ---- movement
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.MoveTo, "Move to", () => new MoveToStep(toObject: true), Agent(),
                    Object("target").WithDescription("Where to go. If it moves, the agent follows it."), Speed(3.5),
                    Number("stop", 1).WithLabel("Stop at").WithDescription("Distance from the target at which it arrives, in meters."))
                .WithDescription("Walks an agent to an object and waits until it arrives, following it if it moves (a chase). Uses the agent's NavMesh Agent when it has one. Finishes with ok = false when it cannot get there, gets stuck for 2 seconds, or the target disappears.")
                .WithIcon("footprints").WithSummary("{agent} moves to {target}[ at {speed} m/s]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.MoveToPosition, "Move to position", () => new MoveToStep(toObject: false), Agent(),
                    Vector3("position").WithDescription("A point in the world, often a Signal such as Last seen position."), Speed(3.5),
                    Number("stop", 0.3).WithLabel("Stop at").WithDescription("Distance from the point at which it arrives, in meters."))
                .WithDescription("Walks an agent to a point and waits until it arrives. Finishes with ok = false when it cannot get there or gets stuck for 2 seconds.")
                .WithIcon("map-pinned").WithSummary("{agent} moves to {position}[ at {speed} m/s]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Flee, "Flee from", () => new FleeStep(), Agent(),
                    Object("threat"), Speed(4.5),
                    Number("distance", 10).WithLabel("Until").WithDescription("Stops fleeing at this distance from the threat, in meters."))
                .WithDescription("Runs an agent away from a threat until it is far enough. Finishes with ok = false when it is cornered (stuck for 2 seconds) or the threat disappears.")
                .WithIcon("rabbit").WithSummary("{agent} flees from {threat} until {distance} m away"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Patrol, "Patrol", () => new PatrolStep(), Agent(),
                    Object("route").WithDescription("An object whose children are the stops, in order."), Speed(2.5),
                    Number("wait", 1).WithDescription("Seconds it waits at each stop."),
                    Enum("mode", "loop", "loop", "back-and-forth", "once").WithOptionLabel("loop", "in a loop")
                        .WithOptionLabel("back-and-forth", "back and forth").WithOptionLabel("once", "once"))
                .WithDescription("Walks an agent along a route from the stop nearest to it, waiting at each one. In a loop or back and forth it goes on until the run stops (as when its state ends); once finishes at the last stop. Stops it cannot reach are skipped.")
                .WithIcon("route").WithSummary("{agent} patrols {route}[ {mode}]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Wander, "Wander", () => new WanderStep(), Agent(),
                    Number("radius", 6).WithDescription("How far from where it started wandering, in meters."), Speed(2),
                    Number("wait", 2).WithDescription("About how many seconds it rests between walks."),
                    Number("seconds", 0).WithLabel("For (seconds)").WithDescription("0 wanders until the run stops."))
                .WithDescription("Walks an agent to random points around where it started, resting between walks. Finishes after the seconds given, or never with 0.")
                .WithIcon("shuffle").WithSummary("{agent} wanders within {radius} m[ for {seconds} s]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Face, "Turn to face", () => new FaceStep(toObject: true), Agent(),
                    Object("target"),
                    Number("speed", 360).WithLabel("Degrees per second").WithDescription("0 turns at once."))
                .WithDescription("Stops an agent and turns it to face an object, then goes on. Finishes with ok = false when the target disappears.")
                .WithIcon("scan-eye").WithSummary("{agent} turns to face {target}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.FacePosition, "Turn to face position", () => new FaceStep(toObject: false), Agent(),
                    Vector3("position").WithDescription("A point in the world, often a Signal such as Last heard position."),
                    Number("speed", 360).WithLabel("Degrees per second").WithDescription("0 turns at once."))
                .WithDescription("Stops an agent and turns it to face a point (where a noise came from), then goes on.")
                .WithIcon("scan-eye").WithSummary("{agent} turns to face {position}"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Stop, "Stop moving", () => StopStep.Shared, Agent())
                .WithDescription("Stops an agent where it is. The movement Instruction it was following finishes with ok = false.")
                .WithIcon("circle-stop").WithSummary("{agent} stops moving"));
            catalog.Add(NodeDescriptor.ForCondition(BehaviorIds.IsMoving, "Is moving", c => Service(c).IsMoving(AgentArg(c)), Agent())
                .WithDescription("True while an agent follows a movement Instruction (Move to, Patrol, Wander…), waits included.")
                .WithIcon("footprints").WithSummary("{agent} is moving"));

            // ---- decisions
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Best, "Do the best option", () => new BestStep(),
                    Instructions("options").WithDescription("Option nodes. The one with the highest score among those whose Conditions are true runs."))
                .WithDescription("Picks one of the Options inside it: among those whose Conditions are true, the one with the highest score (the first on a tie). Runs it and finishes with its result. Scores can be Signals, such as a distance or a variable. Finishes with ok = false when no option is possible. Put it in a loop or a \"While in state\" Event to decide again and again.")
                .WithIcon("brain").WithSummary("Do the best option"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.Option, "Option", () => new OptionStep(),
                    String("name", null).WithDescription("A name to recognize the choice (Last decision)."),
                    Number("score", 1).WithDescription("How good this option is now. Higher wins."),
                    Conditions("when").WithLabel("Possible when").WithDescription("The option is only possible when these are true."),
                    Instructions("then").WithDescription("What the agent does when it picks this option."))
                .WithDescription("One choice of \"Do the best option\". Elsewhere it runs like an If: when its Conditions are false it finishes with ok = false, so \"Try in order\" goes on to the next one. Finishes with the result of its last Instruction.")
                .WithIcon("lightbulb").WithSummary("Option {name}[ scored {score}]"));
            catalog.Add(NodeDescriptor.Instruction(BehaviorIds.First, "Try in order", () => new FirstStep(),
                    Instructions("options").WithDescription("Instructions tried one after the other."))
                .WithDescription("Runs the Instructions inside it one at a time and stops at the first one that finishes with ok = true (\"chase; if that fails, search; if that fails, patrol\"). Finishes with ok = false when none works.")
                .WithIcon("list-ordered").WithSummary("Try in order until one works"));
            catalog.Add(NodeDescriptor.ForSignal(BehaviorIds.LastDecision, "Last decision", ParamType.String,
                    c => Value.FromText(Service(c).Agent(AgentArg(c)).LastDecision), Agent())
                .WithDescription("The name of the option \"Do the best option\" last picked in the agent's Events.")
                .WithIcon("brain").WithSummary("last decision of {agent}"));
            AddTree(catalog);
            AddPlanner(catalog);
            AddAgents(catalog);
            return catalog;
        }

        /// <summary>The agent a node works on: its "agent" parameter (Self by default), or the agent that object acts for.</summary>
        internal static object AgentArg(NodeContext c)
        {
            var obj = c.RequireObject("agent");
            return Service(c).World.AgentFor(obj);
        }

        static ParamDescriptor Agent() => Object("agent").WithDescription("The agent. Self by default.");
        static ParamDescriptor Speed(double speed) => Number("speed", speed).WithDescription("Meters per second.");
        static ParamDescriptor Range() => Number("range", 0).WithDescription("How far it sees, in meters. 0 uses the agent's sight.");
        static ParamDescriptor Angle() => Number("angle", 0).WithLabel("Field of view").WithDescription("In degrees: 120 sees 60° to each side, 360 all around. 0 uses the agent's sight.");
        static ParamDescriptor SightTag() => String("tag", "Player").WithDescription("Objects with this tag are watched.");
        static ParamDescriptor TriggerState() => String("state", "").WithHint(BehaviorIds.StateHint).WithDescription("The state. Empty means any state.");

        internal static BehaviorService Service(NodeContext c) => BehaviorService.Of(c.Host);

        internal static Point3 PositionOf(BehaviorService service, object obj)
        {
            service.World.TryGetPosition(obj, out var p);
            return p;
        }

        static double DistanceOf(NodeContext c, string a, string b)
        {
            var service = Service(c);
            return Point3.Distance(PositionOf(service, c.RequireObject(a)), PositionOf(service, c.RequireObject(b)));
        }
    }

    sealed class SetStateStep : Instruction
    {
        readonly bool back;

        public SetStateStep(bool back) { this.back = back; }

        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            var agent = BehaviorNodes.AgentArg(ctx);
            bool changed = back ? service.GoBack(agent) : service.SetState(agent, ctx.Text("state"), ctx.Bool("again"));
            return changed ? Step.Next : Step.Fail;
        }
    }

    sealed class MakeNoiseStep : Instruction
    {
        public static readonly MakeNoiseStep Shared = new MakeNoiseStep();

        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            var source = ctx.RequireObject("at");
            int heard = service.MakeNoise(source, BehaviorNodes.PositionOf(service, source), Math.Max(0, ctx.Number("radius")), ctx.Text("kind"));
            return heard > 0 ? Step.Next : Step.Fail;
        }
    }

    sealed class StopStep : Instruction
    {
        public static readonly StopStep Shared = new StopStep();

        protected override Step Enter(InstructionContext ctx)
        {
            BehaviorNodes.Service(ctx).StopMoving(BehaviorNodes.AgentArg(ctx));
            return Step.Next;
        }
    }

    /// <summary>
    /// Base of the movement Instructions: owns the agent's movement order, measures the time between
    /// ticks and gives up when the agent stops making progress.
    /// </summary>
    abstract class MoveStep : Instruction
    {
        protected BehaviorService Service = null!;
        protected IBehaviorWorld World = null!;
        protected object AgentObject = null!;
        protected double Now;
        MoveOrder? order;
        double lastTime;
        Point3 anchor;
        double anchorTime;

        protected sealed override Step Enter(InstructionContext ctx)
        {
            Service = BehaviorNodes.Service(ctx);
            World = Service.World;
            AgentObject = BehaviorNodes.AgentArg(ctx);
            order = Service.BeginMove(AgentObject);
            Now = lastTime = ctx.Now("game");
            ResetStuck();
            return Finish(Start(ctx));
        }

        protected sealed override Step Tick(InstructionContext ctx)
        {
            if (order == null || order.Ended) return Step.Fail; // another movement took over, or Stop moving
            if (!World.Exists(AgentObject)) return Finish(Step.Fail);
            Now = ctx.Now("game");
            double dt = Math.Max(0, Now - lastTime);
            lastTime = Now;
            return Finish(Update(ctx, dt));
        }

        protected sealed override void Cancel(InstructionContext ctx)
        {
            if (order != null) Service.EndMove(AgentObject, order);
        }

        Step Finish(Step step)
        {
            if (!step.IsRunning && order != null) Service.EndMove(AgentObject, order);
            return step;
        }

        /// <summary>Called on the first tick with dt 0. Return Step.Running to go on.</summary>
        protected abstract Step Start(InstructionContext ctx);

        protected abstract Step Update(InstructionContext ctx, double dt);

        /// <summary>Steers toward a point and reports Blocked when the agent did not move for <see cref="BehaviorIds.StuckSeconds"/>.</summary>
        protected MoveStatus Go(Point3 destination, double speed, double stop, double dt)
        {
            var status = World.Steer(AgentObject, destination, Math.Max(0, speed), Math.Max(0, stop), dt);
            if (status != MoveStatus.Moving) return status;
            World.TryGetPosition(AgentObject, out var at);
            if (Point3.FlatDistance(at, anchor) >= 0.25)
            {
                anchor = at;
                anchorTime = Now;
            }
            else if (Now - anchorTime >= BehaviorIds.StuckSeconds) return MoveStatus.Blocked;
            return MoveStatus.Moving;
        }

        protected void ResetStuck()
        {
            World.TryGetPosition(AgentObject, out anchor);
            anchorTime = Now;
        }

        protected Point3 Here()
        {
            World.TryGetPosition(AgentObject, out var at);
            return at;
        }

        protected static Step Result(MoveStatus status) =>
            status == MoveStatus.Moving ? Step.Running : status == MoveStatus.Arrived ? Step.Next : Step.Fail;
    }

    sealed class MoveToStep : MoveStep
    {
        readonly bool toObject;
        object? target;
        Point3 point;

        public MoveToStep(bool toObject) { this.toObject = toObject; }

        protected override Step Start(InstructionContext ctx)
        {
            if (toObject) target = ctx.RequireObject("target");
            else point = Point3.FromVector(ctx.Vector("position"));
            return Update(ctx, 0);
        }

        protected override Step Update(InstructionContext ctx, double dt)
        {
            if (target != null)
            {
                if (!World.IsPresent(target) || !World.TryGetPosition(target, out point)) return Step.Fail;
            }
            return Result(Go(point, ctx.Number("speed"), ctx.Number("stop"), dt));
        }
    }

    sealed class FleeStep : MoveStep
    {
        object threat = null!;

        protected override Step Start(InstructionContext ctx)
        {
            threat = ctx.RequireObject("threat");
            return Update(ctx, 0);
        }

        protected override Step Update(InstructionContext ctx, double dt)
        {
            if (!World.IsPresent(threat) || !World.TryGetPosition(threat, out var from)) return Step.Fail;
            var here = Here();
            if (Point3.FlatDistance(here, from) >= ctx.Number("distance")) return Step.Next;
            var away = (here - from).Flat.Normalized;
            if (away == Point3.Zero) away = World.Forward(AgentObject).Flat.Normalized;
            if (away == Point3.Zero) away = Point3.Forward;
            double speed = ctx.Number("speed");
            var status = Go(here + away * Math.Max(2, speed), speed, 0, dt);
            return status == MoveStatus.Moving || status == MoveStatus.Arrived ? Step.Running : Step.Fail;
        }
    }

    sealed class PatrolStep : MoveStep
    {
        IReadOnlyList<Point3> stops = Array.Empty<Point3>();
        int index;
        int direction = 1;
        int blocked;
        double waitUntil = double.NaN;

        protected override Step Start(InstructionContext ctx)
        {
            stops = World.Stops(ctx.RequireObject("route"));
            if (stops.Count == 0) return Step.Fail;
            var here = Here();
            index = 0;
            for (int i = 1; i < stops.Count; i++)
                if (Point3.FlatDistance(here, stops[i]) < Point3.FlatDistance(here, stops[index])) index = i;
            direction = 1;
            blocked = 0;
            waitUntil = double.NaN;
            return Update(ctx, 0);
        }

        protected override Step Update(InstructionContext ctx, double dt)
        {
            string mode = ctx.Enum("mode");
            if (!double.IsNaN(waitUntil))
            {
                if (Now < waitUntil) return Step.Running;
                waitUntil = double.NaN;
                Advance(mode);
                ResetStuck();
            }
            var status = Go(stops[index], ctx.Number("speed"), 0.3, dt);
            if (status == MoveStatus.Moving) return Step.Running;
            if (status == MoveStatus.Blocked)
            {
                if (++blocked >= stops.Count) return Step.Fail;
                if (mode == "once" && index == stops.Count - 1) return Step.Fail;
                Advance(mode);
                ResetStuck();
                return Step.Running;
            }
            blocked = 0;
            if (mode == "once" && index == stops.Count - 1) return Step.Next;
            World.Halt(AgentObject);
            waitUntil = Now + Math.Max(0, ctx.Number("wait"));
            return Step.Running;
        }

        void Advance(string mode)
        {
            int n = stops.Count;
            if (n <= 1) return;
            if (mode == "back-and-forth")
            {
                if (index + direction < 0 || index + direction >= n) direction = -direction;
                index += direction;
            }
            else if (mode == "once") index = Math.Min(index + 1, n - 1);
            else index = (index + 1) % n;
        }
    }

    sealed class WanderStep : MoveStep
    {
        Point3 center;
        Point3 destination;
        double endAt;
        double waitUntil = double.NaN;

        protected override Step Start(InstructionContext ctx)
        {
            center = Here();
            double seconds = ctx.Number("seconds");
            endAt = seconds > 0 ? Now + seconds : double.PositiveInfinity;
            waitUntil = double.NaN;
            destination = World.RandomPoint(AgentObject, center, Math.Max(0, ctx.Number("radius")), Service.Random);
            return Update(ctx, 0);
        }

        protected override Step Update(InstructionContext ctx, double dt)
        {
            if (Now >= endAt - 1e-9) return Step.Next;
            if (!double.IsNaN(waitUntil))
            {
                if (Now < waitUntil) return Step.Running;
                waitUntil = double.NaN;
                destination = World.RandomPoint(AgentObject, center, Math.Max(0, ctx.Number("radius")), Service.Random);
                ResetStuck();
            }
            var status = Go(destination, ctx.Number("speed"), 0.2, dt);
            if (status == MoveStatus.Moving) return Step.Running;
            World.Halt(AgentObject);
            waitUntil = Now + Math.Max(0, ctx.Number("wait")) * (0.5 + Service.Random.NextDouble());
            return Step.Running;
        }
    }

    sealed class FaceStep : MoveStep
    {
        readonly bool toObject;
        object? target;
        Point3 point;

        public FaceStep(bool toObject) { this.toObject = toObject; }

        protected override Step Start(InstructionContext ctx)
        {
            target = toObject ? ctx.RequireObject("target") : null;
            if (!toObject) point = Point3.FromVector(ctx.Vector("position"));
            World.Halt(AgentObject);
            return Update(ctx, 0);
        }

        protected override Step Update(InstructionContext ctx, double dt)
        {
            if (target != null && (!World.IsPresent(target) || !World.TryGetPosition(target, out point))) return Step.Fail;
            return World.Turn(AgentObject, point, ctx.Number("speed"), dt) ? Step.Next : Step.Running;
        }
    }

    sealed class BestStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            int best = -1;
            double bestScore = double.NegativeInfinity;
            string name = "";
            int count = ctx.ChildCount("options");
            for (int i = 0; i < count; i++)
            {
                var option = ctx.Child("options", i);
                if (!option.Node.Enabled || option.Node.Descriptor.Id != BehaviorIds.Option) continue;
                if (!option.Check("when")) continue;
                double score = option.Number("score");
                if (double.IsNaN(score) || score <= bestScore) continue;
                best = i;
                bestScore = score;
                name = option.Text("name");
            }
            if (best < 0) return Step.Fail;
            var service = BehaviorNodes.Service(ctx);
            var agent = service.AgentOf(ctx.Event);
            if (agent != null) service.Agent(agent).LastDecision = name;
            service.PickedOption = ctx.Child("options", best).Node;
            return Step.PushOne("options", best);
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome) =>
            outcome == ListOutcome.Done ? (ctx.ChildOk ? Step.Next : Step.Fail) : Propagate(outcome);
    }

    sealed class OptionStep : Instruction
    {
        protected override Step Enter(InstructionContext ctx)
        {
            var service = BehaviorNodes.Service(ctx);
            bool picked = service.PickedOption == ctx.Node;
            service.PickedOption = null;
            if (!picked && !ctx.Check("when")) return Step.Fail;
            return Step.Push("then");
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome) =>
            outcome == ListOutcome.Done ? (ctx.ChildOk ? Step.Next : Step.Fail) : Propagate(outcome);
    }

    sealed class FirstStep : Instruction
    {
        int index;

        protected override Step Enter(InstructionContext ctx)
        {
            index = -1;
            return TryNext(ctx);
        }

        protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
        {
            if (outcome != ListOutcome.Done) return Propagate(outcome);
            return ctx.ChildOk ? Step.Next : TryNext(ctx);
        }

        Step TryNext(InstructionContext ctx)
        {
            int count = ctx.ChildCount("options");
            while (++index < count)
                if (ctx.Child("options", index).Node.Enabled) return Step.PushOne("options", index);
            return Step.Fail;
        }
    }
}
