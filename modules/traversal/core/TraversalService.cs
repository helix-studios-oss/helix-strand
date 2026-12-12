using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// Climbing, hanging and zip lines for the characters of one Host. Every tick it moves the characters
    /// that hold on to something (with the player's input) and lets the others grab what they touch.
    /// While a character holds on, the Character module's movement is off. Get it with <see cref="Of"/>.
    /// </summary>
    public sealed class TraversalService
    {
        /// <summary>Seconds after letting go before the same character grabs anything by itself again.</summary>
        public const double GrabCooldown = 0.35;

        readonly Host host;
        readonly CharacterService characters;
        readonly Dictionary<object, Hold> holds = new Dictionary<object, Hold>();
        readonly Dictionary<object, double> lastHands = new Dictionary<object, double>();
        readonly Dictionary<object, double> cooldownUntil = new Dictionary<object, double>();
        readonly List<CharacterState> buffer = new List<CharacterState>();
        readonly Dictionary<object, ParkourRun> runs = new Dictionary<object, ParkourRun>();
        readonly Dictionary<object, bool> crouchHeld = new Dictionary<object, bool>();
        readonly List<Traversable> ledges = new List<Traversable>();
        readonly ParkourReflex reflex;

        TraversalService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            reflex = new ParkourReflex(this);
            host.Ticked += OnTicked;
        }

        public static TraversalService Of(Host host) => host.Service(h => new TraversalService(h));

        /// <summary>The engine's traversables. Defaults to a <see cref="SimpleTraversalWorld"/>.</summary>
        public ITraversalWorld World { get; set; } = new SimpleTraversalWorld();

        /// <summary>The engine's parkour (who does it, rays). Null: no parkour.</summary>
        public IParkourWorld? Parkour { get; set; }

        /// <summary>A parkour move starts.</summary>
        public event Action<ParkourRun>? ParkourStarted;

        /// <summary>A parkour move ends (landed, standing on top, or hanging from the ledge).</summary>
        public event Action<ParkourRun>? ParkourEnded;

        /// <summary>The parkour move a character is doing, or null.</summary>
        public ParkourRun? ParkourOf(object character) => runs.TryGetValue(character, out var r) ? r : null;

        public CharacterService Characters => characters;

        /// <summary>What a character holds on to, or null.</summary>
        public Hold? HoldOf(object character) => holds.TryGetValue(character, out var h) ? h : null;

        // ---- grab and let go

        /// <summary>
        /// Makes a character hold on to a traversable at the point nearest to it. Returns false when another
        /// module controls the character.
        /// </summary>
        public bool Grab(object character, Traversable on)
        {
            var state = characters.Character(character);
            if (runs.ContainsKey(character)) EndParkour(character, false);
            if (holds.ContainsKey(character)) LetGo(character, "let-go", Vec3.Zero);
            if (!characters.TakeControl(character, this)) return false;
            characters.World.TryGetPosition(character, out var feet);
            double along = 0, side = 0;
            switch (on.Kind)
            {
                case TraversalKind.Climb:
                    along = Clamp(Vec3.Dot(feet - on.A, on.Direction), 0, ClimbTop(on, state));
                    side = Clamp(Vec3.Dot(feet - on.A, Side(on)), -on.Width / 2, on.Width / 2);
                    break;
                case TraversalKind.Hang:
                    along = Clamp(Vec3.Dot((feet - on.A).Flat, on.Direction.Flat), 0, on.Length);
                    break;
                case TraversalKind.Zipline:
                    along = Clamp(Vec3.Dot(feet + Vec3.Up * state.Settings.Height - on.A, on.Direction), 0, Math.Max(0, on.Length - 0.5));
                    break;
            }
            var input = characters.PlayerInput(character);
            var hold = new Hold(on, along, side, input.Jump) { CrouchHeld = input.Crouch };
            holds[character] = hold;
            Place(state, hold);
            FireOwn(character, TraversalIds.OnStart, on, new Dictionary<string, Value> { ["kind"] = Value.FromText(Traversable.Name(on.Kind)) });
            return true;
        }

        /// <summary>
        /// Lets go: the character gets its movement back with <paramref name="velocity"/>. <paramref name="how"/>
        /// says why (top, bottom, jump, drop, end, let-go, gone); it is the Trigger's how arg.
        /// </summary>
        public bool LetGo(object character, string how, Vec3 velocity, bool grounded = false)
        {
            if (!holds.TryGetValue(character, out var hold)) return false;
            holds.Remove(character);
            characters.ReleaseControl(character, this, velocity, grounded);
            cooldownUntil[character] = host.Time + GrabCooldown;
            lastHands.Remove(character);
            FireOwn(character, TraversalIds.OnEnd, hold.On.Object, new Dictionary<string, Value>
            {
                ["kind"] = Value.FromText(Traversable.Name(hold.On.Kind)),
                ["how"] = Value.FromText(how),
            });
            return true;
        }

        // ---- every tick

        void OnTicked(double dt)
        {
            double step = Math.Max(0, Math.Min(0.1, dt));
            var world = characters.World;
            buffer.Clear();
            buffer.AddRange(characters.Characters);
            foreach (var state in buffer)
            {
                var obj = state.Object;
                if (!world.IsPresent(obj))
                {
                    if (runs.ContainsKey(obj)) EndParkour(obj, false);
                    if (holds.ContainsKey(obj)) LetGo(obj, "gone", Vec3.Zero);
                    continue;
                }
                if (Parkour != null && !state.Reflexes.Contains(reflex) && Parkour.HasParkour(obj)) state.Reflexes.Add(reflex);
                if (runs.TryGetValue(obj, out var run))
                {
                    AdvanceParkour(state, run, step);
                }
                else if (holds.TryGetValue(obj, out var hold))
                {
                    var now = Fresh(hold.On);
                    if (now == null) LetGo(obj, "gone", Vec3.Zero);
                    else
                    {
                        hold.On = now;
                        Update(state, hold, characters.PlayerInput(obj), step);
                    }
                }
                else if (state.Controller == null && (!cooldownUntil.TryGetValue(obj, out var until) || host.Time >= until))
                    TryAutoGrab(state, characters.PlayerInput(obj));

                if (world.TryGetPosition(obj, out var feet)) lastHands[obj] = feet.Y + state.Settings.Height;
            }
        }

        /// <summary>The traversable's geometry this tick, or null when it is gone.</summary>
        Traversable? Fresh(Traversable old)
        {
            foreach (var t in World.Traversables)
                if (Equals(t.Object, old.Object) && t.Kind == old.Kind) return t;
            return null;
        }

        void Update(CharacterState state, Hold hold, CharacterInput input, double dt)
        {
            var obj = state.Object;
            var on = hold.On;
            bool jump = input.Jump && !hold.JumpHeld;
            hold.JumpHeld = input.Jump;
            bool crouch = input.Crouch && !hold.CrouchHeld; // a press: a crouch held from before does not let go
            hold.CrouchHeld = input.Crouch;
            double toward = Vec3.Dot(input.Move, -on.Normal);
            double gravity = Math.Max(0.01, state.Settings.Gravity);
            switch (on.Kind)
            {
                case TraversalKind.Climb:
                {
                    if (jump)
                    {
                        LetGo(obj, "jump", on.Normal * 4 + Vec3.Up * Math.Sqrt(2 * gravity * 1.0));
                        return;
                    }
                    double top = ClimbTop(on, state);
                    hold.Along += toward * on.Speed * dt;
                    hold.Side = Clamp(hold.Side + Vec3.Dot(input.Move, Side(on)) * on.Speed * dt, -on.Width / 2, on.Width / 2);
                    if (hold.Along >= top && toward > 0.1)
                    {
                        // Climb out on top, onto what the climbable leans on.
                        var feet = on.B + Side(on) * hold.Side - on.Normal * (state.Settings.Radius + 0.3);
                        characters.World.Teleport(obj, feet, -on.Normal);
                        LetGo(obj, "top", Vec3.Zero, grounded: true);
                        return;
                    }
                    if (hold.Along <= 0 && toward < -0.1)
                    {
                        LetGo(obj, "bottom", Vec3.Zero);
                        return;
                    }
                    hold.Along = Clamp(hold.Along, 0, top);
                    break;
                }
                case TraversalKind.Hang:
                {
                    if (jump || toward > 0.5)
                    {
                        var hands = on.A + on.Direction * hold.Along;
                        characters.World.Teleport(obj, hands - on.Normal * (state.Settings.Radius + 0.3), -on.Normal);
                        LetGo(obj, "top", Vec3.Zero, grounded: true);
                        return;
                    }
                    if (toward < -0.5 || crouch)
                    {
                        LetGo(obj, "drop", Vec3.Zero);
                        return;
                    }
                    hold.Along = Clamp(hold.Along + Vec3.Dot(input.Move, on.Direction.Flat.Normalized) * on.Speed * dt, 0, on.Length);
                    break;
                }
                case TraversalKind.Zipline:
                {
                    var velocity = on.Direction * on.Speed;
                    if (jump)
                    {
                        LetGo(obj, "jump", velocity.Flat + Vec3.Up * Math.Sqrt(2 * gravity * 0.8));
                        return;
                    }
                    if (crouch)
                    {
                        LetGo(obj, "drop", velocity);
                        return;
                    }
                    hold.Along += on.Speed * dt;
                    if (hold.Along >= on.Length - 0.3)
                    {
                        hold.Along = on.Length - 0.3;
                        Place(state, hold);
                        LetGo(obj, "end", velocity * 0.5);
                        return;
                    }
                    break;
                }
            }
            Place(state, hold);
        }

        void Place(CharacterState state, Hold hold)
        {
            var on = hold.On;
            var s = state.Settings;
            Vec3 feet, facing;
            switch (on.Kind)
            {
                case TraversalKind.Climb:
                    feet = on.A + on.Direction * hold.Along + Side(on) * hold.Side + on.Normal * (s.Radius + 0.05);
                    facing = -on.Normal;
                    break;
                case TraversalKind.Hang:
                    feet = HangFeet(on, hold.Along, s);
                    facing = -on.Normal;
                    break;
                default:
                    feet = on.A + on.Direction * hold.Along - Vec3.Up * s.Height;
                    facing = on.Direction.Flat;
                    break;
            }
            characters.World.Teleport(state.Object, feet, facing);
        }

        void TryAutoGrab(CharacterState state, CharacterInput input)
        {
            var obj = state.Object;
            if (!characters.World.TryGetPosition(obj, out var feet)) return;
            var s = state.Settings;
            double hands = feet.Y + s.Height;
            bool hadHands = lastHands.TryGetValue(obj, out var before);
            foreach (var t in World.Traversables)
            {
                if (!t.AutoGrab) continue;
                switch (t.Kind)
                {
                    case TraversalKind.Climb:
                    {
                        var rel = feet - t.A;
                        double along = Vec3.Dot(rel, t.Direction);
                        double side = Vec3.Dot(rel, Side(t));
                        double front = Vec3.Dot(rel, t.Normal);
                        if (along >= -0.3 && along <= ClimbTop(t, state) && Math.Abs(side) <= t.Width / 2 + 0.3 &&
                            front >= -0.05 && front <= s.Radius + 0.6 && Vec3.Dot(input.Move, -t.Normal) > 0.5)
                        {
                            Grab(obj, t);
                            return;
                        }
                        break;
                    }
                    case TraversalKind.Hang:
                    {
                        double ledge = Math.Max(t.A.Y, t.B.Y);
                        if (state.Grounded || state.Velocity.Y > 0 || !hadHands) break;
                        if (before < ledge - 0.02 || hands > ledge + 0.15 || hands < ledge - 0.6) break;
                        var rel = (feet - t.A).Flat;
                        double along = Vec3.Dot(rel, t.Direction.Flat.Normalized);
                        double front = Vec3.Dot(rel, t.Normal);
                        if (along < 0 || along > t.Length || front < -0.2 || front > s.Radius + 0.5) break;
                        if (Vec3.Dot(input.Move, t.Normal) > 0.5) break;
                        Grab(obj, t);
                        return;
                    }
                    case TraversalKind.Zipline:
                    {
                        if (state.Grounded) break;
                        var top = feet + Vec3.Up * s.Height;
                        double along = Clamp(Vec3.Dot(top - t.A, t.Direction), 0, Math.Max(0, t.Length - 1));
                        if (Vec3.Distance(top, t.A + t.Direction * along) > 0.6) break;
                        Grab(obj, t);
                        return;
                    }
                }
            }
        }

        // ---- parkour

        /// <summary>
        /// What the probes find in front of a character (toward <paramref name="forward"/>), for parkour. Empty
        /// without a parkour world.
        /// </summary>
        public ObstacleScan Scan(object character, Vec3 forward)
        {
            if (Parkour == null || !characters.World.TryGetPosition(character, out var feet)) return ObstacleScan.Empty;
            var state = characters.Character(character);
            ledges.Clear();
            ledges.AddRange(World.Traversables);
            return ParkourScanner.Scan(Parkour, character, feet, forward, Parkour.SettingsOf(character), state.Settings.Radius, state.Settings.Height, ledges);
        }

        /// <summary>
        /// Makes a character try the parkour move its button would do in front of it (or at the edge under its
        /// feet). Returns the run, or null when there is none, it is not on the ground, or it is busy.
        /// </summary>
        public ParkourRun? DoParkour(object character, ParkourButton button, Vec3? direction = null)
        {
            if (Parkour == null || runs.ContainsKey(character) || holds.ContainsKey(character)) return null;
            var state = characters.Character(character);
            if (!state.Grounded || state.Controller != null || state.Ragdoll) return null;
            var forward = direction is Vec3 d && d.Flat.Length > 1e-3 ? d.Flat.Normalized : characters.World.Forward(character).Flat.Normalized;
            var settings = Parkour.SettingsOf(character);
            var scan = Scan(character, forward);
            var move = ParkourSelector.Choose(scan, button, Running(state), settings.Rules);
            return move != ParkourMove.None && settings.Moves.Contains(move) ? StartParkour(state, move, scan, forward, settings) : null;
        }

        static bool Running(CharacterState state) => state.Sprinting || state.HorizontalSpeed >= state.Settings.RunSpeed * 0.8;

        // Before the character moves: the jump or crouch press (or a sprint at an obstacle) may start a move.
        bool React(CharacterState state, CharacterInput input, bool jumpPressed)
        {
            var obj = state.Object;
            bool crouch = input.Crouch;
            bool crouchPressed = crouch && !(crouchHeld.TryGetValue(obj, out var was) && was);
            crouchHeld[obj] = crouch;
            if (Parkour == null || !state.Grounded || state.Ragdoll || !Parkour.HasParkour(obj)) return false;
            var settings = Parkour.SettingsOf(obj);
            bool moving = input.Move.Flat.Length > 0.1;
            bool auto = settings.AutoWhenSprinting && input.Sprint && moving && Running(state);
            if (!jumpPressed && !crouchPressed && !auto) return false;
            var forward = moving ? input.Move.Flat.Normalized : characters.World.Forward(obj).Flat.Normalized;
            var scan = Scan(obj, forward);
            bool running = Running(state);
            var move = jumpPressed ? ParkourSelector.Choose(scan, ParkourButton.Jump, running, settings.Rules)
                : crouchPressed ? ParkourSelector.Choose(scan, ParkourButton.Crouch, running, settings.Rules)
                : ParkourMove.None;
            if (move == ParkourMove.None && auto) move = ParkourSelector.ChooseAutomatic(scan, settings.Rules);
            if (move == ParkourMove.None || !settings.Moves.Contains(move)) return false;
            return StartParkour(state, move, scan, forward, settings) != null;
        }

        ParkourRun? StartParkour(CharacterState state, ParkourMove move, ObstacleScan scan, Vec3 forward, ParkourSettings settings)
        {
            var obj = state.Object;
            var world = characters.World;
            world.TryGetPosition(obj, out var feet);
            double speed = state.HorizontalSpeed;
            var s = state.Settings;
            var run = new ParkourRun(obj, move) { from = feet, fromFacing = world.Forward(obj).Flat.Normalized };
            switch (move)
            {
                case ParkourMove.Vault:
                case ParkourMove.VaultOver:
                {
                    run.Playback = ParkourSelector.PlaybackScale(speed, settings.ClipSpeed, settings.MaxPlaybackScale);
                    double total = move == ParkourMove.Vault ? settings.VaultSeconds : settings.VaultOverSeconds;
                    run.Delay = settings.VaultDelay / run.Playback;
                    run.Seconds = Math.Max(0.2, total - settings.VaultDelay) / run.Playback;
                    run.to = scan.Landing;
                    run.toFacing = scan.Inward;
                    run.path = settings.LiftBody ? ParkourRun.Path.Arc : ParkourRun.Path.Line;
                    // Over the top with a little room: the arc's peak above the line's middle.
                    run.arc = Math.Max(0.3, scan.TopHeight + 0.15 - scan.LandingHeight / 2);
                    run.exitVelocity = scan.Inward * Math.Max(settings.ExitSpeed, speed);
                    run.grounded = true;
                    break;
                }
                case ParkourMove.Slide:
                {
                    run.to = scan.SlideExit;
                    double distance = (run.to - feet).Flat.Length;
                    run.Seconds = Math.Max(1.0, distance / Math.Max(0.5, settings.SlideSpeed));
                    run.Delay = 0.05;
                    run.toFacing = forward;
                    run.path = ParkourRun.Path.Line;
                    run.exitVelocity = forward * Math.Max(settings.ExitSpeed, Math.Min(speed, settings.SlideSpeed));
                    run.grounded = true;
                    break;
                }
                case ParkourMove.StepUp:
                case ParkourMove.ClimbUp:
                    run.to = scan.Top + scan.Inward * (s.Radius + 0.15);
                    run.Seconds = move == ParkourMove.StepUp ? settings.StepUpSeconds : settings.ClimbUpSeconds;
                    run.toFacing = scan.Inward;
                    run.path = ParkourRun.Path.Rise;
                    run.grounded = true;
                    break;
                case ParkourMove.LedgeGrab:
                case ParkourMove.DropToLedge:
                {
                    var ledge = move == ParkourMove.LedgeGrab ? scan.Ledge : scan.DropLedge;
                    if (ledge == null) return null;
                    run.ledge = ledge;
                    double along = Clamp(Vec3.Dot((feet - ledge.A).Flat, ledge.Direction.Flat.Normalized), 0, ledge.Length);
                    run.to = HangFeet(ledge, along, s);
                    run.Seconds = move == ParkourMove.LedgeGrab ? settings.GrabSeconds : settings.DropSeconds;
                    run.toFacing = -ledge.Normal;
                    run.path = move == ParkourMove.LedgeGrab ? ParkourRun.Path.Rise : ParkourRun.Path.Lower;
                    break;
                }
                case ParkourMove.JumpDown:
                    run.Seconds = Math.Max(0.05, settings.JumpDownSeconds);
                    run.to = feet + forward * (settings.JumpDownSpeed * run.Seconds);
                    run.toFacing = forward;
                    run.path = ParkourRun.Path.Line;
                    run.exitVelocity = forward * settings.JumpDownSpeed;
                    break;
                default:
                    return null;
            }
            if (!characters.TakeControl(obj, this)) return null;
            runs[obj] = run;
            ParkourStarted?.Invoke(run);
            FireParkour(obj, run, "start");
            return run;
        }

        void AdvanceParkour(CharacterState state, ParkourRun run, double dt)
        {
            run.Elapsed += dt;
            characters.World.Teleport(state.Object, run.Position, run.Facing);
            if (run.Elapsed >= run.Duration) EndParkour(state.Object, true);
        }

        void EndParkour(object obj, bool arrived)
        {
            if (!runs.TryGetValue(obj, out var run)) return;
            runs.Remove(obj);
            run.Ended = true;
            if (arrived && run.ledge != null)
            {
                // Hands on the ledge: hanging, as if it had grabbed it (it keeps the control).
                if (Fresh(run.ledge) is Traversable now) Grab(obj, now);
                else characters.ReleaseControl(obj, this, Vec3.Zero);
            }
            else characters.ReleaseControl(obj, this, arrived ? run.exitVelocity : Vec3.Zero, arrived && run.grounded);
            ParkourEnded?.Invoke(run);
            FireParkour(obj, run, "end");
        }

        static Vec3 HangFeet(Traversable on, double along, CharacterSettings s) =>
            on.A + on.Direction * along + on.Normal * (s.Radius + 0.1) - Vec3.Up * s.Height;

        void FireParkour(object character, ParkourRun run, string when)
        {
            string move = run.Name;
            var args = new Dictionary<string, Value> { ["move"] = Value.FromText(move), ["when"] = Value.FromText(when) };
            host.FireAll(TraversalIds.OnParkour, (ev, node) => Equals(characters.OwnerOf(ev), character) && Literal(node, "move", move) && Literal(node, "when", when),
                _ => new RunArgs(null, null, args));
        }

        static bool Literal(CompiledNode node, string name, string value)
        {
            if (!node.TryGetLiteral(name, out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == value;
        }

        sealed class ParkourReflex : ICharacterReflex
        {
            readonly TraversalService service;
            public ParkourReflex(TraversalService service) => this.service = service;
            public bool React(CharacterState character, ICharacterWorld world, CharacterInput input, bool jumpPressed, double dt) =>
                service.React(character, input, jumpPressed);
        }

        /// <summary>The highest the feet go on a climb before climbing out on top.</summary>
        static double ClimbTop(Traversable t, CharacterState state) => Math.Max(0, t.Length - state.Settings.Height * 0.5);

        /// <summary>A horizontal direction along a climbing face.</summary>
        static Vec3 Side(Traversable t) => new Vec3(t.Normal.Z, 0, -t.Normal.X);

        static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

        void FireOwn(object character, string trigger, object target, Dictionary<string, Value> args)
        {
            string kind = args["kind"].AsText;
            host.FireAll(trigger, (ev, node) => Equals(characters.OwnerOf(ev), character) && Matches(node, kind),
                _ => new RunArgs(null, target, args));
        }

        static bool Matches(CompiledNode node, string kind)
        {
            if (!node.TryGetLiteral("kind", out var v) || v.Kind != ValueKind.Text) return true;
            return v.AsText.Length == 0 || v.AsText == "any" || v.AsText == kind;
        }
    }
}
