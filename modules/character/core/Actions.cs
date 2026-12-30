using System;
using System.Collections.Generic;

namespace Strand.Modules.Character
{
    /// <summary>How tall a character carries itself. Changes its height, its speed and what it can do.</summary>
    public enum Stance
    {
        Standing,
        Crouched,
        Prone,
    }

    /// <summary>What an action does. Engines show one type per kind in their Action Sets.</summary>
    public enum ActionKind
    {
        /// <summary>A quick step in a direction (back when no direction is held), with a window in which hits miss.</summary>
        Dodge,

        /// <summary>A roll: like a dodge, longer, low (crouch height) and turning to where it rolls.</summary>
        Roll,

        /// <summary>A slide while running: keeps its speed and slows down low to the ground, then ends crouched.</summary>
        Slide,

        /// <summary>An animation with moments in it (wave, open, pick up, sit idle). It may hold the character still.</summary>
        Gesture,

        /// <summary>Changes the stance: crouch, go prone or stand up. With Toggle, pressing again stands up.</summary>
        Stance,

        /// <summary>Walks slower (a stroll) until it is pressed again.</summary>
        WalkToggle,

        /// <summary>
        /// Done by another module (Melee's block, parry or draw): the Character module checks when it may start and
        /// hands it to the <see cref="ICharacterActionHandler"/> named in <see cref="ActionSpec.Handler"/>.
        /// </summary>
        Module,
    }

    /// <summary>
    /// Runs the Module actions of another module (Melee: block, parry, draw…). Register it with
    /// <see cref="CharacterService.AddHandler"/> under the name its actions put in <see cref="ActionSpec.Handler"/>.
    /// </summary>
    public interface ICharacterActionHandler
    {
        /// <summary>Starts the action now; false when it cannot (the press is then dropped).</summary>
        bool Start(CharacterState character, ActionSpec spec);

        /// <summary>The player let go of the action's button (only for <see cref="ActionSpec.Hold"/> actions).</summary>
        void Release(CharacterState character, ActionSpec spec);

        /// <summary>True while the character does it (Is doing an action).</summary>
        bool IsDoing(CharacterState character, ActionSpec spec);
    }

    /// <summary>A named instant of a timed action ("hand reaches the lid" at 0.6 s): it fires When an action reaches a moment.</summary>
    [Serializable]
    public sealed class ActionMoment
    {
        public ActionMoment() { }

        public ActionMoment(double at, string name)
        {
            At = at;
            Name = name;
        }

        /// <summary>Seconds after the action starts.</summary>
        public double At;

        public string Name = "";
    }

    /// <summary>
    /// One action of a character, as data: what it does (<see cref="Kind"/>) and its numbers. Engines build these
    /// from the Action Sets of the character component; the "Do action" Instruction and the player's buttons start
    /// them by <see cref="Id"/>. Spec: modules/character/spec/character-v0.md §9.
    /// </summary>
    [Serializable]
    public sealed class ActionSpec
    {
        /// <summary>The name Instructions and Triggers use ("dodge", "wave").</summary>
        public string Id = "";

        public ActionKind Kind;

        /// <summary>The animation engines play when it starts (an Animator state or trigger). Empty: none.</summary>
        public string Animation = "";

        /// <summary>Seconds the animation takes to blend in.</summary>
        public double Fade = 0.1;

        /// <summary>Seconds before it can be done again, counted from its end (from its start for instant ones).</summary>
        public double Cooldown = 0;

        /// <summary>A player press that cannot start it yet is remembered this many seconds (pressed just before landing).</summary>
        public double Buffer = 0.15;

        /// <summary>Only on the ground.</summary>
        public bool NeedsGround = true;

        /// <summary>Not while prone.</summary>
        public bool NotProne = true;

        // ---- timed actions (Dodge, Roll, Slide, Gesture)

        /// <summary>Seconds it lasts.</summary>
        public double Duration = 0.5;

        /// <summary>Named instants (When an action reaches a moment).</summary>
        public List<ActionMoment> Moments = new List<ActionMoment>();

        /// <summary>Hits miss from this second of the action…</summary>
        public double InvulnerableFrom = 0;

        /// <summary>…to this one. Equal to From: never.</summary>
        public double InvulnerableTo = 0;

        // ---- Dodge, Roll

        /// <summary>Meters it travels.</summary>
        public double Distance = 3;

        /// <summary>With no direction held it goes back (a dodge) instead of forward (a roll).</summary>
        public bool BackWithoutInput = true;

        // ---- Slide

        /// <summary>Slide: it only starts at this speed or faster (meters per second), so it needs a run.</summary>
        public double MinSpeed = 5;

        /// <summary>Slide: the speed it starts at, at least (meters per second).</summary>
        public double Speed = 8;

        /// <summary>Slide: pressing the crouch input while running slides too.</summary>
        public bool SlideOnCrouch = true;

        // ---- Gesture

        /// <summary>Gesture: the character stands still while it plays. Off: it can walk (an upper-body gesture).</summary>
        public bool LockMovement = true;

        /// <summary>Gesture: moving (the player's input) or jumping stops it (idle gestures).</summary>
        public bool Interruptible = false;

        // ---- Stance, WalkToggle

        /// <summary>Stance: the stance it goes to.</summary>
        public Stance Stance = Stance.Crouched;

        /// <summary>Stance: pressing again while in that stance stands up.</summary>
        public bool Toggle = true;

        /// <summary>WalkToggle: the share of the walk speed it strolls at.</summary>
        public double SpeedScale = 0.5;

        // ---- Module

        /// <summary>Module: the handler that runs it ("melee").</summary>
        public string Handler = "";

        /// <summary>Module: what the handler does ("block", "draw").</summary>
        public string Command = "";

        /// <summary>Module: what it does it with (an attack's or a weapon's name). Empty: the handler's default.</summary>
        public string Argument = "";

        /// <summary>Module or Stance: it lasts while the button is held (a block, a crouch); letting go ends it.</summary>
        public bool Hold;

        public bool IsTimed => Kind == ActionKind.Dodge || Kind == ActionKind.Roll || Kind == ActionKind.Slide || Kind == ActionKind.Gesture;

        public ActionSpec Clone()
        {
            var copy = (ActionSpec)MemberwiseClone();
            copy.Moments = new List<ActionMoment>(Moments);
            return copy;
        }
    }

    /// <summary>Idle gestures: after standing still for a while the character plays one of these actions.</summary>
    [Serializable]
    public sealed class IdleRule
    {
        /// <summary>Seconds standing still before the first one, and between one and the next.</summary>
        public double After = 8;

        /// <summary>Ids of Gesture actions to pick from.</summary>
        public List<string> Gestures = new List<string>();

        /// <summary>Picks at random; off plays them in order.</summary>
        public bool Random = true;
    }

    /// <summary>A timed action that is running: which one, for how long, and where it goes.</summary>
    public sealed class ActionRun
    {
        internal ActionRun(ActionSpec spec, Vec3 direction, double speed, bool idle)
        {
            Spec = spec;
            Direction = direction;
            StartSpeed = speed;
            Idle = idle;
        }

        public ActionSpec Spec { get; }
        public string Id => Spec.Id;

        /// <summary>Seconds since it started.</summary>
        public double Time { get; internal set; }

        /// <summary>Where it moves, flat and of length 1 (zero for gestures).</summary>
        public Vec3 Direction { get; }

        /// <summary>Slide: the speed it started at.</summary>
        public double StartSpeed { get; }

        /// <summary>Started by the idle rule.</summary>
        public bool Idle { get; }

        /// <summary>It ended: finished, stopped or interrupted.</summary>
        public bool Ended { get; internal set; }

        /// <summary>It ended by running its whole length.</summary>
        public bool Completed { get; internal set; }

        internal int NextMoment;

        public double Progress => Spec.Duration > 0 ? Math.Min(1, Time / Spec.Duration) : 1;
    }

    public sealed partial class CharacterState
    {
        readonly Dictionary<string, double> cooldowns = new Dictionary<string, double>();
        ActionSpec? buffered;
        double bufferLeft;
        int idleNext;
        bool crouchWasHeld;
        System.Random? idleRandom;

        /// <summary>The timed action it is doing (a dodge, a gesture), or null.</summary>
        public ActionRun? Action { get; private set; }

        /// <summary>Lies on the ground: low, slow, cannot jump.</summary>
        public bool Prone { get; private set; }

        /// <summary>Crouched by a Stance action or the Set stance Instruction (stays crouched without the crouch input).</summary>
        public bool CrouchToggled { get; private set; }

        /// <summary>Strolls (a Walk toggle action).</summary>
        public bool Strolling { get; private set; }

        /// <summary>The share of the walk speed it strolls at.</summary>
        public double StrollScale { get; private set; } = 0.5;

        public Stance Stance => Prone ? Stance.Prone : Crouching ? Stance.Crouched : Stance.Standing;

        /// <summary>Hits should miss it now: inside the invulnerable window of the action it is doing, or made invulnerable for a while.</summary>
        public bool Invulnerable =>
            InvulnerableLeft > 0 ||
            Action is ActionRun run && run.Spec.InvulnerableTo > run.Spec.InvulnerableFrom &&
            run.Time >= run.Spec.InvulnerableFrom && run.Time < run.Spec.InvulnerableTo;

        /// <summary>Seconds it has stood still on the ground, doing nothing (resets when it moves or acts).</summary>
        public double IdleTime { get; private set; }

        /// <summary>Something is in its hands (engines set it: a gun out). It isn't idle then: no idle gestures, and one playing stops.</summary>
        public bool HandsFull { get; set; }

        /// <summary>Where it turns to instead of its rotation setting (Face Instruction); null: as usual.</summary>
        public Vec3? FaceGoal { get; set; }

        /// <summary>What it looks at (Look at Instruction). Engines turn the head; null: their own setting.</summary>
        public object? LookTarget { get; set; }

        /// <summary>True while it does the action with this id (a timed one running, or a stance or stroll it is in).</summary>
        public bool IsDoing(string id)
        {
            if (string.IsNullOrEmpty(id)) return Action != null;
            if (Action != null && Action.Id == id) return true;
            var spec = Find(id);
            if (spec == null) return false;
            return spec.Kind switch
            {
                ActionKind.Stance => Stance == spec.Stance && spec.Stance != Stance.Standing,
                ActionKind.WalkToggle => Strolling,
                ActionKind.Module => FindHandler?.Invoke(spec.Handler)?.IsDoing(this, spec) ?? false,
                _ => false,
            };
        }

        /// <summary>Finds the handler of Module actions by name (set by the Character module).</summary>
        internal Func<string, ICharacterActionHandler?>? FindHandler;

        /// <summary>The action of its settings with this id, or null.</summary>
        public ActionSpec? Find(string id)
        {
            foreach (var a in Settings.Actions)
                if (a != null && a.Id == id) return a;
            return null;
        }

        /// <summary>Seconds before the action can be done again (0 when ready).</summary>
        public double CooldownOf(string id) => cooldowns.TryGetValue(id, out var left) ? Math.Max(0, left) : 0;

        /// <summary>
        /// Starts an action now if it can. <paramref name="move"/> is where the player points (for dodges).
        /// Returns the timed action started, the instant action's result as a finished run, or null when it cannot.
        /// </summary>
        public ActionRun? Start(ActionSpec spec, Vec3 move, ICharacterWorld world, List<CharacterEvent> events, bool idle = false)
        {
            if (spec == null || !CanStart(spec, world)) return null;
            switch (spec.Kind)
            {
                case ActionKind.Stance:
                    SetStance(spec.Toggle && Stance == spec.Stance ? Stance.Standing : spec.Stance, world);
                    return Instant(spec, events);
                case ActionKind.WalkToggle:
                    Strolling = !Strolling;
                    StrollScale = Math.Max(0.05, spec.SpeedScale);
                    return Instant(spec, events);
                case ActionKind.Module:
                    var handler = FindHandler?.Invoke(spec.Handler);
                    if (handler == null || !handler.Start(this, spec)) return null;
                    return Instant(spec, events);
            }

            Vec3 direction = Vec3.Zero;
            double speed = 0;
            var forward = world.Forward(Object).Flat.Normalized;
            if (spec.Kind == ActionKind.Dodge || spec.Kind == ActionKind.Roll)
            {
                direction = move.Flat.Length > 0.1 ? move.Flat.Normalized : spec.BackWithoutInput ? -forward : forward;
            }
            else if (spec.Kind == ActionKind.Slide)
            {
                var flat = Velocity.Flat;
                direction = flat.Length > 0.1 ? flat.Normalized : forward;
                speed = Math.Max(flat.Length, spec.Speed);
            }

            StopAction(events, false);
            EndWalk(false);
            dashLeft = 0;
            if (spec.Kind != ActionKind.Gesture || spec.LockMovement)
            {
                // Standing up for a dodge or a roll; a slide goes low by itself.
                Prone = false;
                if (spec.Kind != ActionKind.Slide) CrouchToggled = false;
            }
            var run = new ActionRun(spec, direction, speed, idle);
            Action = run;
            IdleTime = 0;
            events.Add(new CharacterEvent(CharacterEventKind.ActionStarted, action: spec.Id, animation: spec.Animation));
            if (spec.Kind == ActionKind.Roll && direction.Length > 0) FaceGoal = null;
            return run;
        }

        ActionRun Instant(ActionSpec spec, List<CharacterEvent> events)
        {
            if (spec.Cooldown > 0) cooldowns[spec.Id] = spec.Cooldown;
            IdleTime = 0;
            events.Add(new CharacterEvent(CharacterEventKind.ActionStarted, action: spec.Id, animation: spec.Animation));
            events.Add(new CharacterEvent(CharacterEventKind.ActionEnded, action: spec.Id, completed: true));
            return new ActionRun(spec, Vec3.Zero, 0, false) { Ended = true, Completed = true };
        }

        bool CanStart(ActionSpec spec, ICharacterWorld world)
        {
            if (Ragdoll) return false;
            // A module that holds the character still takes its own actions (a freeflow strike pressed mid-glide).
            if (Controller != null && !(spec.Kind == ActionKind.Module && Controller is ICharacterActionHandler holder &&
                                        ReferenceEquals(holder, FindHandler?.Invoke(spec.Handler)))) return false;
            if (CooldownOf(spec.Id) > 0) return false;
            if (Allow != null && !Allow(spec)) return false;
            if (spec.NeedsGround && !Grounded) return false;
            if (spec.NotProne && Prone && !(spec.Kind == ActionKind.Stance)) return false;
            // A timed action does not cut another one short, unless that one is an idle or interruptible gesture.
            if (Action != null && spec.IsTimed && !(Action.Idle || Action.Spec.Interruptible)) return false;
            switch (spec.Kind)
            {
                case ActionKind.Slide:
                    return Velocity.Flat.Length >= spec.MinSpeed - 1e-6;
                case ActionKind.Dodge:
                case ActionKind.Roll:
                    // Under a low ceiling it cannot stand up to dodge.
                    return !Crouching || world.HasRoom(Object, Settings.Height);
                case ActionKind.Stance:
                    return true;
            }
            return true;
        }

        /// <summary>Goes to a stance now: standing and crouched need room above the head.</summary>
        public void SetStance(Stance stance, ICharacterWorld world)
        {
            switch (stance)
            {
                case Stance.Prone:
                    Prone = true;
                    CrouchToggled = false;
                    Strolling = false;
                    break;
                case Stance.Crouched:
                    if (Prone && !world.HasRoom(Object, Settings.CrouchHeight)) return;
                    Prone = false;
                    CrouchToggled = true;
                    if (Grounded) Crouching = true; // at once, also while another module controls it
                    break;
                default:
                    if (Prone && !world.HasRoom(Object, Settings.CrouchHeight)) return;
                    Prone = false;
                    CrouchToggled = false;
                    ForceCrouch = false;
                    if (Crouching && world.HasRoom(Object, Settings.Height)) Crouching = false;
                    break;
            }
        }

        /// <summary>A player's press: starts the action, or remembers it for its buffer time.</summary>
        internal ActionRun? Press(ActionSpec spec, Vec3 move, ICharacterWorld world, List<CharacterEvent> events)
        {
            var run = Start(spec, move, world, events);
            if (run == null && spec.Buffer > 0 && spec.IsTimed)
            {
                buffered = spec;
                bufferLeft = spec.Buffer;
            }
            return run;
        }

        /// <summary>Stops the timed action it is doing. <paramref name="completed"/>: it ran its whole length.</summary>
        internal void StopAction(List<CharacterEvent> events, bool completed)
        {
            var run = Action;
            if (run == null) return;
            Action = null;
            run.Ended = true;
            run.Completed = completed;
            // The cooldown of a timed action counts from its end.
            if (run.Spec.Cooldown > 0) cooldowns[run.Id] = run.Spec.Cooldown;
            if (run.Spec.Kind == ActionKind.Slide && !Prone) CrouchToggled = !completed ? CrouchToggled : true;
            // A dodge keeps its facing: what is left of its speed would turn it round (Face Velocity), so it ends planted.
            if (run.Spec.Kind == ActionKind.Dodge) Velocity = Vec3.Up * Velocity.Y;
            events.Add(new CharacterEvent(CharacterEventKind.ActionEnded, action: run.Id, completed: completed));
        }

        /// <summary>The run's height when it is low (a roll, a slide); 0 when it is not.</summary>
        double ActionHeight =>
            Action is ActionRun run && (run.Spec.Kind == ActionKind.Roll || run.Spec.Kind == ActionKind.Slide) ? Settings.CrouchHeight : 0;

        /// <summary>The action's velocity this tick, or null when it does not move the character.</summary>
        Vec3? ActionVelocity()
        {
            var run = Action;
            if (run == null) return null;
            var s = run.Spec;
            switch (s.Kind)
            {
                case ActionKind.Dodge:
                case ActionKind.Roll:
                {
                    double duration = Math.Max(0.02, s.Duration);
                    // Fast at first, easing out: the speed falls linearly to a third, covering Distance in Duration.
                    double t = Math.Min(1, run.Time / duration);
                    double average = s.Distance / duration;
                    double speed = average * 1.5 * (1 - t * 2.0 / 3.0);
                    return run.Direction * speed;
                }
                case ActionKind.Slide:
                {
                    double t = Math.Min(1, run.Time / Math.Max(0.02, s.Duration));
                    return run.Direction * (run.StartSpeed * (1 - t) + Settings.CrouchSpeed * t);
                }
                case ActionKind.Gesture:
                    return s.LockMovement ? Vec3.Zero : (Vec3?)null;
            }
            return null;
        }

        /// <summary>The action's input filter: a locked gesture or a dodge takes the player's input away.</summary>
        CharacterInput FilterInput(CharacterInput input, List<CharacterEvent> events)
        {
            var run = Action;
            if (run == null) return input;
            if (run.Spec.Kind == ActionKind.Gesture && (run.Idle || run.Spec.Interruptible) && (input.Move.Length > 0.1 || input.Jump || (run.Idle && HandsFull)))
            {
                StopAction(events, false);
                return input;
            }
            if (run.Spec.Kind == ActionKind.Gesture && !run.Spec.LockMovement) return input;
            return CharacterInput.None;
        }

        /// <summary>Advances the timers of actions: cooldowns, the buffered press, the running action and its moments, the idle rule.</summary>
        void TickActions(ICharacterWorld world, CharacterInput input, double dt, List<CharacterEvent> events)
        {
            if (InvulnerableLeft > 0) InvulnerableLeft = Math.Max(0, InvulnerableLeft - dt);
            if (cooldowns.Count > 0)
            {
                var keys = new List<string>(cooldowns.Keys);
                foreach (var k in keys)
                {
                    double left = cooldowns[k] - dt;
                    if (left <= 0) cooldowns.Remove(k);
                    else cooldowns[k] = left;
                }
            }

            var run = Action;
            if (run != null)
            {
                run.Time += dt;
                var moments = run.Spec.Moments;
                while (run.NextMoment < moments.Count)
                {
                    var m = SortedMoment(moments, run.NextMoment);
                    if (m.At > run.Time + 1e-9) break;
                    run.NextMoment++;
                    events.Add(new CharacterEvent(CharacterEventKind.ActionMoment, action: run.Id, moment: m.Name));
                }
                if (run.Time >= run.Spec.Duration - 1e-9) StopAction(events, true);
            }

            if (buffered != null)
            {
                bufferLeft -= dt;
                if (bufferLeft <= 0) buffered = null;
                else if (Start(buffered, input.Move, world, events) != null) buffered = null;
            }

            // Crouch pressed while running: a slide, if it has one that slides on crouch.
            bool crouchPressed = input.Crouch && !crouchWasHeld;
            crouchWasHeld = input.Crouch;
            if (crouchPressed && Sprinting && Action == null)
            {
                foreach (var spec in Settings.Actions)
                    if (spec != null && spec.Kind == ActionKind.Slide && spec.SlideOnCrouch && Start(spec, input.Move, world, events) != null) break;
            }

            // Standing still on the ground with nothing to do: the idle rule plays a gesture now and then.
            bool still = Grounded && Action == null && Walk == null && !HandsFull && input.Move.Length < 0.1 && HorizontalSpeed < 0.1 && !input.Jump;
            IdleTime = still ? IdleTime + dt : 0;
            var rule = Settings.Idle;
            if (still && rule != null && rule.Gestures.Count > 0 && IdleTime >= Math.Max(0.1, rule.After))
            {
                string id;
                if (rule.Random)
                {
                    idleRandom ??= new System.Random(7);
                    id = rule.Gestures[idleRandom.Next(rule.Gestures.Count)];
                }
                else id = rule.Gestures[idleNext++ % rule.Gestures.Count];
                var spec = Find(id);
                if (spec != null && spec.Kind == ActionKind.Gesture) Start(spec, Vec3.Zero, world, events, idle: true);
                IdleTime = 0;
            }
        }

        static ActionMoment SortedMoment(List<ActionMoment> moments, int index)
        {
            // Moments are usually written in order; sort a copy only when they are not.
            for (int i = 1; i < moments.Count; i++)
            {
                if (moments[i].At < moments[i - 1].At)
                {
                    var copy = new List<ActionMoment>(moments);
                    copy.Sort((a, b) => a.At.CompareTo(b.At));
                    return copy[index];
                }
            }
            return moments[index];
        }

        void ClearActions(List<CharacterEvent>? events)
        {
            if (Action != null)
            {
                if (events != null) StopAction(events, false);
                else { Action.Ended = true; Action = null; }
            }
            buffered = null;
            IdleTime = 0;
        }

        /// <summary>The direction the action turns it to: a roll faces where it rolls, a dodge keeps its facing.</summary>
        bool ActionTurn(out Vec3 moving)
        {
            moving = Vec3.Zero;
            var run = Action;
            if (run == null) return false;
            if (run.Spec.Kind == ActionKind.Roll || run.Spec.Kind == ActionKind.Slide) moving = run.Direction;
            else if (run.Spec.Kind == ActionKind.Gesture && !run.Spec.LockMovement) return false;
            return true;
        }

    }
}
