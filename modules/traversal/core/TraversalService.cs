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

        TraversalService(Host host)
        {
            this.host = host;
            characters = CharacterService.Of(host);
            host.Ticked += OnTicked;
        }

        public static TraversalService Of(Host host) => host.Service(h => new TraversalService(h));

        /// <summary>The engine's traversables. Defaults to a <see cref="SimpleTraversalWorld"/>.</summary>
        public ITraversalWorld World { get; set; } = new SimpleTraversalWorld();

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
            var hold = new Hold(on, along, side, characters.PlayerInput(character).Jump);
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
                    if (holds.ContainsKey(obj)) LetGo(obj, "gone", Vec3.Zero);
                    continue;
                }
                if (holds.TryGetValue(obj, out var hold))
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
                    if (toward < -0.5 || input.Crouch)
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
                    if (input.Crouch)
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
                    feet = on.A + on.Direction * hold.Along + on.Normal * (s.Radius + 0.1) - Vec3.Up * s.Height;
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
