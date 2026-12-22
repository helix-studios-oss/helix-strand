using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Character
{
    /// <summary>
    /// The characters of one Host. At the end of every tick it moves each present character (the
    /// player's input, a scripted walk or nothing) and fires the jump, land, leave-ground and footstep
    /// Triggers on the character's own Events. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class CharacterService
    {
        readonly Host host;
        readonly Dictionary<object, CharacterState> states = new Dictionary<object, CharacterState>();
        readonly List<CharacterState> order = new List<CharacterState>();
        readonly ConditionalWeakTable<EventInstance, object?[]> ownerOf = new ConditionalWeakTable<EventInstance, object?[]>();
        readonly List<CharacterEvent> events = new List<CharacterEvent>();
        readonly List<object> present = new List<object>();
        readonly Dictionary<string, ICharacterActionHandler> handlers = new Dictionary<string, ICharacterActionHandler>(StringComparer.OrdinalIgnoreCase);

        CharacterService(Host host)
        {
            this.host = host;
            host.Ticked += OnTicked;
        }

        public static CharacterService Of(Host host) => host.Service(h => new CharacterService(h));

        public Host Host => host;

        /// <summary>The engine's world. Defaults to a <see cref="SimpleCharacterWorld"/>.</summary>
        public ICharacterWorld World { get; set; } = new SimpleCharacterWorld();

        /// <summary>The characters that moved so far, in the order they appeared.</summary>
        public IReadOnlyList<CharacterState> Characters => order;

        /// <summary>The state of a character. Fails with a clear error when the object is not one.</summary>
        public CharacterState Character(object obj)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (states.TryGetValue(obj, out var state)) return state;
            if (!World.IsCharacter(obj))
                throw new StrandException(ErrorCodes.InvalidValue, $"{host.NameOf(obj)} is not a character. Add a Strand Character to it.");
            state = new CharacterState(obj, World.SettingsOf(obj), World.StartsAsPlayer(obj));
            state.FindHandler = HandlerOf;
            states.Add(obj, state);
            order.Add(state);
            return state;
        }

        public bool TryGetCharacter(object obj, out CharacterState state) => states.TryGetValue(obj, out state!);

        /// <summary>The object an Event belongs to (its Self).</summary>
        public object? OwnerOf(EventInstance ev)
        {
            if (!ownerOf.TryGetValue(ev, out var box))
            {
                box = new[] { host.ResolveObject(ev, RunArgs.Empty, null) };
                ownerOf.Add(ev, box);
            }
            return box[0];
        }

        // ---- actions (used by the nodes and by other modules)

        /// <summary>Jumps now if the character can (see <see cref="CharacterState.Jump"/>).</summary>
        public bool Jump(object obj, double height)
        {
            var state = Character(obj);
            events.Clear();
            bool jumped = state.Jump(height, events);
            Fire(state, events);
            return jumped;
        }

        public void Launch(object obj, double height, Vec3 horizontal)
        {
            var state = Character(obj);
            events.Clear();
            state.Launch(height, horizontal, events);
            Fire(state, events);
        }

        /// <summary>Knocks a character back with a velocity (see <see cref="CharacterState.Knock"/>).</summary>
        public void Knock(object obj, Vec3 velocity)
        {
            var state = Character(obj);
            events.Clear();
            state.Knock(velocity, events);
            Fire(state, events);
        }

        /// <summary>Teleports a character and stops it.</summary>
        public void Teleport(object obj, Vec3 position, Vec3 forward)
        {
            var state = Character(obj);
            state.ResetMotion();
            World.Teleport(obj, position, forward);
        }

        /// <summary>Starts a scripted walk; the previous one ends without arriving.</summary>
        public WalkOrder BeginWalk(object obj, Func<Vec3?> destination, double stop, bool run) =>
            Character(obj).BeginWalk(destination, Math.Max(0.05, stop), run);

        public void EndWalk(object obj, WalkOrder order)
        {
            if (states.TryGetValue(obj, out var state) && state.Walk == order) state.EndWalk(false);
        }

        /// <summary>
        /// Lets another module move a character (climbing, riding a zip line): its movement model stops and
        /// its velocity is cleared. Returns false when someone else controls it.
        /// </summary>
        public bool TakeControl(object obj, object controller)
        {
            var state = Character(obj);
            if (state.Controller != null && !ReferenceEquals(state.Controller, controller)) return false;
            if (state.Action != null)
            {
                events.Clear();
                state.StopAction(events, false);
                Fire(state, events);
            }
            state.Controller = controller;
            state.EndWalk(false);
            state.ResetMotion();
            return true;
        }

        /// <summary>
        /// Gives the character back its movement model, with a starting velocity. <paramref name="grounded"/>:
        /// it was put down on the ground (climbing out on top), so no landing fires.
        /// </summary>
        public void ReleaseControl(object obj, object controller, Vec3 velocity, bool grounded = false)
        {
            if (!states.TryGetValue(obj, out var state) || !ReferenceEquals(state.Controller, controller)) return;
            World.TryGetPosition(obj, out var at);
            state.Controller = null;
            state.AfterControl(at, velocity, grounded);
        }

        /// <summary>The controller that holds a character while its ragdoll is on.</summary>
        public static readonly object RagdollController = new RagdollToken();

        sealed class RagdollToken
        {
            public override string ToString() => "Ragdoll";
        }

        /// <summary>
        /// Turns a character's ragdoll on: it falls limp with the velocity it had, and nothing moves it until
        /// <see cref="Recover"/>. Returns false when it has no ragdoll or another module controls it.
        /// </summary>
        public bool Ragdoll(object obj)
        {
            var state = Character(obj);
            if (state.Ragdoll) return true;
            var velocity = state.Velocity;
            if (!TakeControl(obj, RagdollController)) return false;
            if (!World.SetRagdoll(obj, true, velocity))
            {
                ReleaseControl(obj, RagdollController, velocity);
                return false;
            }
            state.Ragdoll = true;
            return true;
        }

        /// <summary>Turns the ragdoll off: the character stands up where its body lies. Returns false when it was not limp.</summary>
        public bool Recover(object obj)
        {
            if (!states.TryGetValue(obj, out var state) || !state.Ragdoll) return false;
            World.SetRagdoll(obj, false, Vec3.Zero);
            state.Ragdoll = false;
            ReleaseControl(obj, RagdollController, Vec3.Zero);
            return true;
        }

        // ---- actions (Action Sets)

        /// <summary>
        /// Starts one of a character's actions by id, now or not at all. <paramref name="move"/> is the direction
        /// for a dodge or a roll (null: where the player points). Returns the run (already ended for stances and
        /// strolls), or null when the character has no such action or cannot do it now.
        /// </summary>
        public ActionRun? Do(object obj, string id, Vec3? move = null)
        {
            var state = Character(obj);
            var spec = state.Find(id);
            return spec == null ? null : Start(state, spec, move ?? PlayerInput(obj).Move, false);
        }

        /// <summary>Starts an action that is not in the character's sets (the Play animation Instruction).</summary>
        public ActionRun? Do(object obj, ActionSpec spec, Vec3? move = null) =>
            Start(Character(obj), spec, move ?? PlayerInput(obj).Move, false);

        /// <summary>
        /// The player pressed an action's button: it starts now, or is remembered for its buffer time (a dodge
        /// pressed just before landing). Engines call it from their input.
        /// </summary>
        public ActionRun? Press(object obj, string id)
        {
            var state = Character(obj);
            var spec = state.Find(id);
            return spec == null ? null : Start(state, spec, PlayerInput(obj).Move, true);
        }

        ActionRun? Start(CharacterState state, ActionSpec spec, Vec3 move, bool press)
        {
            events.Clear();
            var run = press ? state.Press(spec, move, World, events) : state.Start(spec, move, World, events);
            Fire(state, events);
            return run;
        }

        /// <summary>
        /// The player let go of an action's button. Engines call it for every release; only actions that
        /// <see cref="ActionSpec.Hold"/> care (a block lowers the guard, a held crouch stands up).
        /// </summary>
        public void Release(object obj, string id)
        {
            if (!states.TryGetValue(obj, out var state)) return;
            var spec = state.Find(id);
            if (spec == null || !spec.Hold) return;
            if (spec.Kind == ActionKind.Stance)
            {
                if (state.Stance == spec.Stance) state.SetStance(Stance.Standing, World);
            }
            else if (spec.Kind == ActionKind.Module) HandlerOf(spec.Handler)?.Release(state, spec);
        }

        /// <summary>Registers the handler of another module's actions (Kind Module, Handler = <paramref name="name"/>).</summary>
        public void AddHandler(string name, ICharacterActionHandler handler)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A handler needs a name.", nameof(name));
            handlers[name] = handler ?? throw new ArgumentNullException(nameof(handler));
        }

        ICharacterActionHandler? HandlerOf(string name) => name != null && handlers.TryGetValue(name, out var h) ? h : null;

        /// <summary>Stops the timed action a character does (only if it is <paramref name="id"/>, when given). Returns false when there was none.</summary>
        public bool Stop(object obj, string id = "")
        {
            if (!states.TryGetValue(obj, out var state) || state.Action == null) return false;
            if (!string.IsNullOrEmpty(id) && state.Action.Id != id) return false;
            events.Clear();
            state.StopAction(events, false);
            Fire(state, events);
            return true;
        }

        /// <summary>Puts a character in a stance (standing and crouched need room above the head).</summary>
        public void SetStance(object obj, Stance stance) => Character(obj).SetStance(stance, World);

        /// <summary>The player's input for a character this tick, or none when the player does not control it.</summary>
        public CharacterInput PlayerInput(object obj) =>
            states.TryGetValue(obj, out var state) && state.Player ? World.ReadPlayerInput(obj) : CharacterInput.None;

        // ---- every tick

        void OnTicked(double dt)
        {
            // Long frames are cut to 0.1 s so a hitch does not throw characters through floors.
            double step = Math.Max(0, Math.Min(0.1, dt));

            present.Clear();
            foreach (var obj in World.Characters)
                if (World.IsPresent(obj)) present.Add(obj);

            foreach (var obj in present)
            {
                var state = Character(obj);
                World.Sync(obj, state);
                var input = state.Player ? World.ReadPlayerInput(obj) : CharacterInput.None;
                events.Clear();
                state.Step(World, input, step * Math.Max(0, state.TimeScale), events);
                Fire(state, events);
            }

            for (int i = order.Count - 1; i >= 0; i--)
            {
                if (World.Exists(order[i].Object)) continue;
                order[i].EndWalk(false);
                states.Remove(order[i].Object);
                order.RemoveAt(i);
            }
        }

        /// <summary>
        /// Every jump, landing, leave-ground and footstep, before its Triggers fire. Engines use it for footstep
        /// sounds and animation triggers.
        /// </summary>
        public event Action<CharacterState, CharacterEvent>? Happened;

        void Fire(CharacterState state, List<CharacterEvent> list)
        {
            if (list.Count == 0) return;
            var copy = list.ToArray();
            foreach (var e in copy)
            {
                Happened?.Invoke(state, e);
                switch (e.Kind)
                {
                    case CharacterEventKind.Jumped:
                        FireOwn(state, CharacterIds.OnJump, null, new Dictionary<string, Value> { ["air"] = Value.FromBool(e.Air) });
                        break;
                    case CharacterEventKind.Landed:
                        FireOwn(state, CharacterIds.OnLand, node => !node.TryGetLiteral("height", out var h) || h.Kind != ValueKind.Number || e.Height >= h.AsNumber,
                            new Dictionary<string, Value> { ["height"] = Value.FromNumber(e.Height), ["speed"] = Value.FromNumber(e.Speed) });
                        break;
                    case CharacterEventKind.LeftGround:
                        FireOwn(state, CharacterIds.OnLeaveGround, null, new Dictionary<string, Value> { ["jumped"] = Value.FromBool(e.Air) });
                        break;
                    case CharacterEventKind.Step:
                        FireOwn(state, CharacterIds.OnStep, null, new Dictionary<string, Value> { ["foot"] = Value.FromText(e.Foot), ["speed"] = Value.FromNumber(e.Speed) });
                        break;
                    case CharacterEventKind.ActionStarted:
                        FireOwn(state, CharacterIds.OnActionStart, node => Matches(node, "action", e.Action),
                            new Dictionary<string, Value> { ["action"] = Value.FromText(e.Action) });
                        break;
                    case CharacterEventKind.ActionEnded:
                        FireOwn(state, CharacterIds.OnActionEnd, node => Matches(node, "action", e.Action),
                            new Dictionary<string, Value> { ["action"] = Value.FromText(e.Action), ["completed"] = Value.FromBool(e.Completed) });
                        break;
                    case CharacterEventKind.ActionMoment:
                        FireOwn(state, CharacterIds.OnActionMoment, node => Matches(node, "action", e.Action) && Matches(node, "moment", e.Moment),
                            new Dictionary<string, Value> { ["action"] = Value.FromText(e.Action), ["moment"] = Value.FromText(e.Moment) });
                        break;
                }
            }
        }

        /// <summary>Sets what a character targets (null: nothing) and fires its When the target changes Triggers.</summary>
        public void SetTarget(CharacterState state, object? target)
        {
            if (Equals(state.Target, target)) return;
            var previous = state.Target;
            state.Target = target;
            FireOwn(state, CharacterIds.OnTargetChange, null, new Dictionary<string, Value>
            {
                ["target"] = host.ObjectValue(target),
                ["previous"] = host.ObjectValue(previous),
            });
        }

        /// <summary>The character's target while it still exists, or null.</summary>
        public object? TargetOf(CharacterState state)
        {
            var t = state.Target;
            if (t != null && host.ObjectAlive != null && !host.ObjectAlive(t)) state.Target = t = null;
            return t;
        }

        /// <summary>A Trigger's text filter: empty (or not a literal) matches everything.</summary>
        static bool Matches(CompiledNode node, string param, string value) =>
            !node.TryGetLiteral(param, out var v) || v.Kind != ValueKind.Text || v.AsText.Length == 0 || v.AsText == value;

        void FireOwn(CharacterState state, string trigger, Func<CompiledNode, bool>? match, Dictionary<string, Value> args)
        {
            host.FireAll(trigger, (ev, node) => Equals(OwnerOf(ev), state.Object) && (match == null || match(node)),
                _ => new RunArgs(null, null, args));
        }
    }
}
