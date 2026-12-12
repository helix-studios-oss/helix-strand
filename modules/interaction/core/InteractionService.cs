using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Interaction
{
    public enum InteractionPhase
    {
        /// <summary>Walking to where it stands to use it.</summary>
        Approaching,
        /// <summary>Turning to face it.</summary>
        Turning,
        /// <summary>The hand goes out to it.</summary>
        Reaching,
        /// <summary>On it: pressing, turning, sitting, in cover, pushing.</summary>
        Holding,
        /// <summary>The hand comes back.</summary>
        Returning,
    }

    /// <summary>One interaction of a character with an interactive, from the walk there to the hand coming back.</summary>
    public sealed class InteractionRun
    {
        internal InteractionRun(object character, Interactive item, InteractionHand hand)
        {
            Character = character;
            Item = item;
            Hand = hand;
        }

        public object Character { get; }
        public Interactive Item { get; internal set; }
        /// <summary>The hand that reaches (Left, Right or Both; None for seats and cover).</summary>
        public InteractionHand Hand { get; }
        /// <summary>The way the character faces while it uses it.</summary>
        public Vec3 Facing { get; internal set; }
        public InteractionPhase Phase { get; internal set; }
        /// <summary>How far the hand is along its way, 0 (its animation) to 1 (on the interactive), eased.</summary>
        public double Reach => Smooth(t);
        /// <summary>It reached the interactive and used it.</summary>
        public bool Used { get; internal set; }
        public bool Ended { get; internal set; }
        /// <summary>Why it ended: done, released, dropped, interrupted or gone.</summary>
        public string How { get; internal set; } = "";

        internal double t, held, phaseTime;
        internal WalkOrder? walk;
        internal bool jumpHeld = true;

        static double Smooth(double x)
        {
            x = x < 0 ? 0 : x > 1 ? 1 : x;
            return x * x * (3 - 2 * x);
        }
    }

    /// <summary>What a character does with interactives: what it has in focus, what it does, what it carries.</summary>
    public sealed class Interactor
    {
        internal Interactor(object obj) => Object = obj;

        public object Object { get; }
        /// <summary>The interactive it would use now, or null.</summary>
        public Interactive? Focus { get; internal set; }
        /// <summary>What it is doing, or null.</summary>
        public InteractionRun? Current { get; internal set; }
        /// <summary>What it carries, or null.</summary>
        public Interactive? Carrying { get; internal set; }
        public InteractionHand CarryHand { get; internal set; }
        /// <summary>In cover: hidden from sight.</summary>
        public bool Hidden { get; internal set; }
    }

    /// <summary>
    /// Buttons, switches, wheels, things to pick up and carry, pushables, seats and cover for the characters of
    /// one Host that can interact. Every tick it picks each character's focus and moves its interaction along;
    /// it fires When used on the interactive's own Events and the start, end and focus Triggers on the
    /// character's own Events. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class InteractionService
    {
        /// <summary>The id of the Character action an interaction plays while the hand reaches (it holds the character still).</summary>
        public const string ActionId = "interact";

        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, Interactor> interactors = new Dictionary<object, Interactor>();
        readonly List<CharacterState> buffer = new List<CharacterState>();
        readonly List<Interactive> items = new List<Interactive>();

        InteractionService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            host.Ticked += OnTicked;
        }

        public static InteractionService Of(Host host) => host.Service(h => new InteractionService(h));

        /// <summary>The engine's interactives. Defaults to a <see cref="SimpleInteractionWorld"/>.</summary>
        public IInteractionWorld World { get; set; } = new SimpleInteractionWorld();

        public CharacterService Characters => characters;

        /// <summary>A character's interactor (it is made the first time it is asked for).</summary>
        public Interactor Get(object character)
        {
            if (interactors.TryGetValue(character, out var i)) return i;
            characters.Character(character);
            i = new Interactor(character);
            interactors.Add(character, i);
            return i;
        }

        public bool TryGet(object character, out Interactor interactor) => interactors.TryGetValue(character, out interactor!);

        /// <summary>The character carrying an object, or null.</summary>
        public object? CarrierOf(object obj)
        {
            foreach (var i in interactors.Values)
                if (i.Carrying != null && Equals(i.Carrying.Object, obj)) return i.Object;
            return null;
        }

        // ---- what scripts and the player ask for

        /// <summary>
        /// Uses an interactive (its focus when <paramref name="obj"/> is null). Carrying something, with nothing
        /// named, puts it down. During a hold (seat, cover, push) it lets go. Returns the run, or null when it
        /// cannot (nothing there, disabled, busy, hands full).
        /// </summary>
        public InteractionRun? Interact(object character, object? obj = null)
        {
            var who = Get(character);
            var state = characters.Character(character);
            if (who.Current is InteractionRun busy)
            {
                if (busy.Item.Holds && busy.Phase == InteractionPhase.Holding && obj == null)
                {
                    End(who, "released");
                    return busy;
                }
                return null;
            }
            if (obj == null && who.Carrying != null) return Drop(who);
            var item = obj != null ? Fresh(obj) : who.Focus;
            if (item == null || !item.Enabled || CarrierOf(item.Object) != null) return null;
            if (who.Carrying != null && item.Hand != InteractionHand.None) return null; // hands full
            if (state.Controller != null || state.Action != null || state.Ragdoll) return null;

            var hand = item.Hand;
            if (hand == InteractionHand.Either)
            {
                characters.World.TryGetPosition(character, out var feet);
                var forward = characters.World.Forward(character).Flat;
                var right = new Vec3(forward.Z, 0, -forward.X);
                hand = Vec3.Dot((item.Position - feet).Flat, right) >= 0 ? InteractionHand.Right : InteractionHand.Left;
            }
            var run = new InteractionRun(character, item, hand) { jumpHeld = true, Facing = item.Forward };
            if (item.AnyFacing)
            {
                characters.World.TryGetPosition(character, out var from);
                var to = (item.Position - from).Flat;
                run.Facing = to.Length > 0.05 ? to.Normalized : characters.World.Forward(character).Flat.Normalized;
            }
            who.Current = run;
            FireCharacter(character, InteractionIds.OnStart, item, new Dictionary<string, Value> { ["kind"] = Value.FromText(Interactive.Name(item.Kind)) });

            if (item.Approach > 0 && Distance(character, StandPoint(item, run.Facing)) > 0.25)
            {
                run.Phase = InteractionPhase.Approaching;
                run.walk = characters.BeginWalk(character, () => Fresh(item.Object) is Interactive now ? StandPoint(now, run.Facing) : (Vec3?)null, 0.1, false);
            }
            else
            {
                run.Phase = InteractionPhase.Turning;
            }
            return run;
        }

        /// <summary>Lets go of what it holds (stands up, leaves cover, stops pushing) or puts down what it carries. False when neither.</summary>
        public bool Release(object character)
        {
            var who = Get(character);
            if (who.Current is InteractionRun run)
            {
                End(who, "released");
                return true;
            }
            if (who.Carrying != null)
            {
                Drop(who);
                return true;
            }
            return false;
        }

        /// <summary>Flips or sets a switch from a script (no one pulls it). False when the object is not a switch.</summary>
        public bool SetOn(object obj, bool on)
        {
            var item = Fresh(obj);
            if (item == null || item.Kind != InteractionKind.Switch) return false;
            item.On = on;
            World.SetOn(obj, on);
            return true;
        }

        /// <summary>Where a character stands to use an interactive, facing <paramref name="facing"/>.</summary>
        public static Vec3 StandPoint(Interactive item, Vec3 facing) => item.Position - facing * item.Approach;

        public static Vec3 StandPoint(Interactive item) => StandPoint(item, item.Forward);

        // ---- every tick

        void OnTicked(double dt)
        {
            double step = Math.Max(0, Math.Min(0.1, dt));
            items.Clear();
            items.AddRange(World.Interactives);
            buffer.Clear();
            buffer.AddRange(characters.Characters);
            foreach (var state in buffer)
            {
                var obj = state.Object;
                if (!interactors.TryGetValue(obj, out var who))
                {
                    if (!characters.World.IsPresent(obj) || !World.IsInteractor(obj)) continue;
                    who = Get(obj);
                }
                if (!characters.World.IsPresent(obj))
                {
                    if (who.Current != null) End(who, "gone");
                    continue;
                }
                if (who.Current is InteractionRun run) Advance(who, state, run, step);
                UpdateFocus(who, state);
            }
        }

        void UpdateFocus(Interactor who, CharacterState state)
        {
            Interactive? best = null;
            if (who.Current == null && state.Controller == null && !state.Ragdoll)
            {
                characters.World.TryGetPosition(who.Object, out var feet);
                var forward = characters.World.Forward(who.Object).Flat.Normalized;
                double bestScore = double.MaxValue;
                foreach (var item in items)
                {
                    if (!item.Enabled || CarrierOf(item.Object) != null) continue;
                    if (who.Carrying != null && item.Hand != InteractionHand.None) continue;
                    var to = item.Position - feet;
                    double flat = to.Flat.Length;
                    if (flat > item.Range || to.Y < -1 || to.Y > 2.5) continue;
                    double angle = flat < 0.2 ? 0 : Vec3.Angle(forward, to.Flat);
                    if (angle > item.Angle / 2) continue;
                    double score = flat + angle / 90;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = item;
                    }
                }
            }
            if (Same(best, who.Focus)) return;
            var old = who.Focus;
            who.Focus = best;
            if (old != null) FireCharacter(who.Object, InteractionIds.OnUnfocus, old, new Dictionary<string, Value> { ["verb"] = Value.FromText(old.VerbOrDefault) });
            if (best != null) FireCharacter(who.Object, InteractionIds.OnFocus, best, new Dictionary<string, Value> { ["verb"] = Value.FromText(best.VerbOrDefault) });
        }

        static bool Same(Interactive? a, Interactive? b) => a == null ? b == null : b != null && Equals(a.Object, b.Object);

        void Advance(Interactor who, CharacterState state, InteractionRun run, double dt)
        {
            var now = Fresh(run.Item.Object);
            if (now == null)
            {
                End(who, "gone");
                return;
            }
            run.Item = now;
            var item = now;
            run.phaseTime += dt;
            var input = state.Player ? characters.PlayerInput(who.Object) : CharacterInput.None;
            bool jumpPressed = input.Jump && !run.jumpHeld;
            run.jumpHeld = input.Jump;

            switch (run.Phase)
            {
                case InteractionPhase.Approaching:
                    if (run.walk == null || run.walk.Ended)
                    {
                        if (run.walk != null && !run.walk.Arrived)
                        {
                            End(who, "interrupted");
                            return;
                        }
                        Next(run, InteractionPhase.Turning);
                    }
                    break;

                case InteractionPhase.Turning:
                    state.FaceGoal = run.Facing;
                    double off = Vec3.Angle(characters.World.Forward(who.Object).Flat, run.Facing);
                    if (off < 8 || run.phaseTime > 0.6 || item.Holds)
                    {
                        if (item.Holds) Enter(who, state, run);
                        else
                        {
                            var spec = new ActionSpec
                            {
                                Id = ActionId, Kind = ActionKind.Gesture, Animation = item.Animation,
                                Duration = item.Reach + item.Hold + item.Back, LockMovement = true, NeedsGround = false,
                            };
                            characters.Do(who.Object, spec);
                            Next(run, InteractionPhase.Reaching);
                        }
                    }
                    break;

                case InteractionPhase.Reaching:
                    run.t += dt / Math.Max(0.01, item.Reach);
                    if (run.t >= 1)
                    {
                        run.t = 1;
                        Use(who, run);
                        Next(run, InteractionPhase.Holding);
                    }
                    break;

                case InteractionPhase.Holding:
                    if (item.Holds)
                    {
                        Hold(who, state, run, input, jumpPressed, dt);
                        break;
                    }
                    run.held += dt;
                    if (run.held >= item.Hold) Next(run, InteractionPhase.Returning);
                    break;

                case InteractionPhase.Returning:
                    run.t -= dt / Math.Max(0.01, item.Back);
                    if (run.t <= 0)
                    {
                        run.t = 0;
                        End(who, "done");
                    }
                    break;
            }
        }

        static void Next(InteractionRun run, InteractionPhase phase)
        {
            run.Phase = phase;
            run.phaseTime = 0;
        }

        // Seats, cover and pushables take the character until it lets go.
        void Enter(Interactor who, CharacterState state, InteractionRun run)
        {
            var item = run.Item;
            if (item.Kind == InteractionKind.Cover && item.Crouch) characters.SetStance(who.Object, Stance.Crouched);
            if (!characters.TakeControl(who.Object, this))
            {
                End(who, "interrupted");
                return;
            }
            if (item.Kind == InteractionKind.Seat || item.Kind == InteractionKind.Cover)
                characters.World.Teleport(who.Object, item.Position, item.Forward);
            else
                characters.World.Face(who.Object, item.Forward);
            if (item.Kind == InteractionKind.Cover) who.Hidden = true;
            run.t = item.Kind == InteractionKind.Push ? 1 : 0;
            Use(who, run);
            Next(run, InteractionPhase.Holding);
        }

        void Hold(Interactor who, CharacterState state, InteractionRun run, CharacterInput input, bool jumpPressed, double dt)
        {
            var item = run.Item;
            double along = Vec3.Dot(input.Move, item.Forward);
            if (jumpPressed || item.Kind == InteractionKind.Cover && along < -0.7)
            {
                End(who, "released");
                return;
            }
            if (item.Kind != InteractionKind.Push || Math.Abs(along) < 0.1) return;
            var delta = item.Forward * (along * item.PushSpeed * dt);
            if (along > 0)
            {
                // Pushing: the object goes first and the character follows; a blocked object holds both.
                if (World.MoveObject(item.Object, delta)) characters.World.Move(who.Object, delta, state.Height, dt);
                return;
            }
            // Pulling: the character steps back first; the object follows as far as the character got.
            characters.World.TryGetPosition(who.Object, out var before);
            characters.World.Move(who.Object, delta, state.Height, dt);
            characters.World.TryGetPosition(who.Object, out var after);
            var moved = item.Forward * Vec3.Dot(after - before, item.Forward);
            if (moved.Length > 1e-6) World.MoveObject(item.Object, moved);
        }

        void Use(Interactor who, InteractionRun run)
        {
            var item = run.Item;
            run.Used = true;
            switch (item.Kind)
            {
                case InteractionKind.Switch:
                    item.On = !item.On;
                    World.SetOn(item.Object, item.On);
                    break;
                case InteractionKind.Pick:
                case InteractionKind.Carry:
                    who.Carrying = item;
                    who.CarryHand = run.Hand;
                    World.Carry(item.Object, who.Object, run.Hand, item.Position, item.Forward);
                    break;
            }
            FireOwn(item.Object, who.Object, new Dictionary<string, Value>
            {
                ["kind"] = Value.FromText(Interactive.Name(item.Kind)),
                ["on"] = Value.FromBool(item.On),
            });
        }

        InteractionRun Drop(Interactor who)
        {
            var item = who.Carrying!;
            characters.World.TryGetPosition(who.Object, out var feet);
            var forward = characters.World.Forward(who.Object).Flat.Normalized;
            who.Carrying = null;
            World.Carry(item.Object, null, who.CarryHand, feet + forward * 0.8, forward);
            var run = new InteractionRun(who.Object, item, who.CarryHand) { Ended = true, How = "dropped" };
            FireCharacter(who.Object, InteractionIds.OnEnd, item, new Dictionary<string, Value>
            {
                ["kind"] = Value.FromText(Interactive.Name(item.Kind)),
                ["how"] = Value.FromText("dropped"),
            });
            return run;
        }

        void End(Interactor who, string how)
        {
            var run = who.Current;
            if (run == null) return;
            who.Current = null;
            run.Ended = true;
            run.How = how;
            var item = run.Item;
            if (run.walk != null && !run.walk.Ended) characters.EndWalk(who.Object, run.walk);
            if (characters.TryGetCharacter(who.Object, out var state))
            {
                if (state.Action?.Id == ActionId) characters.Stop(who.Object, ActionId);
                state.FaceGoal = null;
                if (ReferenceEquals(state.Controller, this))
                {
                    if (item.Kind == InteractionKind.Seat) characters.World.Teleport(who.Object, item.Position + item.Forward * 0.6, item.Forward);
                    characters.ReleaseControl(who.Object, this, Vec3.Zero, true);
                    if (item.Kind == InteractionKind.Cover && item.Crouch) characters.SetStance(who.Object, Stance.Standing);
                }
            }
            if (item.Kind == InteractionKind.Cover) who.Hidden = false;
            FireCharacter(who.Object, InteractionIds.OnEnd, item, new Dictionary<string, Value>
            {
                ["kind"] = Value.FromText(Interactive.Name(item.Kind)),
                ["how"] = Value.FromText(how),
            });
        }

        Interactive? Fresh(object obj)
        {
            foreach (var i in items)
                if (Equals(i.Object, obj)) return i;
            return World.Describe(obj);
        }

        double Distance(object character, Vec3 point)
        {
            characters.World.TryGetPosition(character, out var feet);
            return (point - feet).Flat.Length;
        }

        // ---- triggers

        void FireCharacter(object character, string trigger, Interactive item, Dictionary<string, Value> args)
        {
            string kind = Interactive.Name(item.Kind);
            host.FireAll(trigger, (ev, node) => Equals(characters.OwnerOf(ev), character) && Matches(node, kind),
                _ => new RunArgs(null, item.Object, args));
        }

        void FireOwn(object obj, object character, Dictionary<string, Value> args)
        {
            host.FireAll(InteractionIds.OnUse, (ev, node) => Equals(characters.OwnerOf(ev), obj),
                _ => new RunArgs(null, character, args));
        }

        static bool Matches(CompiledNode node, string kind)
        {
            if (!node.TryGetLiteral("kind", out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == kind;
        }
    }
}
