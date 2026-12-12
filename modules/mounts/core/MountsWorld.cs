using System;
using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// What the Mounts module needs from an engine: which objects are mounts and riders, the ground and walls a
    /// mount moves over, its seat, and the rider's buttons. Every method takes the engine's own objects.
    /// </summary>
    public interface IMountsWorld
    {
        /// <summary>The mounts in the world.</summary>
        void Mounts(List<object> into);

        bool IsPresent(object obj);

        /// <summary>True when the object is a mount (Unity: it has a Strand Mount).</summary>
        bool IsMount(object obj);

        MountSettings SettingsOf(object mount);

        /// <summary>A character's riding settings, or null when it cannot ride (Unity: it has no Strand Rider).</summary>
        RiderSettings? RiderOf(object character);

        bool TryGetPose(object obj, out Vec3 position, out Vec3 forward);

        /// <summary>
        /// True when there is ground right under the mount: within a step of its feet on the ground, touching it in
        /// the air (it landed).
        /// </summary>
        bool Grounded(object mount, bool airborne);

        /// <summary>
        /// Moves a mount's body by a step of its model, along <paramref name="heading"/> (its heading before the
        /// step; it ends turned by the step's yaw): stopping at walls head on, brushing along glancing ones,
        /// keeping its feet on the ground, rising and falling in the air.
        /// </summary>
        MountMoveResult Move(object mount, MountStep step, double heading, bool airborne, double dt);

        /// <summary>Puts a mount somewhere at once, standing, facing a heading.</summary>
        void Teleport(object mount, Vec3 position, double heading);

        /// <summary>
        /// The origin of the seat's frame for a rider: where its feet are once seated (the saddle minus its seated
        /// hips), as if the mount stood level.
        /// </summary>
        Vec3 SeatRoot(object mount, object rider);

        /// <summary>The height of the ground under a point (the point's own height when there is none). The mount and the rider are not ground.</summary>
        double GroundAt(object mount, object rider, Vec3 point);

        /// <summary>True when the rider's body fits standing with its feet at <paramref name="feet"/> (nothing but the mount and itself there).</summary>
        bool IsClear(object mount, object rider, Vec3 feet);

        /// <summary>Puts the rider's body where the ride has it this step.</summary>
        void PlaceRider(object mount, object rider, in RiderPlacement placement);

        /// <summary>
        /// The ride went on to another phase: the engine plays the rider's animation for it, and turns the rider's
        /// own body off while it rides (on at None).
        /// </summary>
        void ShowPhase(object mount, object rider, RidePhase phase, MountSide side);

        /// <summary>The buttons a player's rider pressed this tick. False: none.</summary>
        bool TryReadRiderInput(object rider, out RiderButtons buttons);
    }

    /// <summary>
    /// A headless world for tests and the MCP simulator: mounts are points with a heading on the floor and boxes of a
    /// <see cref="SimpleCharacterWorld"/>, which also holds the riders.
    /// </summary>
    public sealed class SimpleMountsWorld : IMountsWorld
    {
        public sealed class Body
        {
            public Vec3 Position { get; set; }
            public double Heading { get; set; }
            public bool Present { get; set; } = true;
            public MountSettings Settings { get; set; } = new MountSettings();

            /// <summary>The saddle from the root, facing its heading.</summary>
            public Vec3 Seat { get; set; } = new Vec3(0, 1.55, 0.5);
        }

        readonly List<object> order = new List<object>();

        public SimpleMountsWorld(SimpleCharacterWorld characters) => Characters = characters;

        public SimpleCharacterWorld Characters { get; }
        public Dictionary<object, Body> Bodies { get; } = new Dictionary<object, Body>();
        public Dictionary<object, RiderSettings> Riders { get; } = new Dictionary<object, RiderSettings>();

        /// <summary>Every character can ride, with the plain tracks, unless it is in <see cref="Riders"/> or this is false.</summary>
        public bool EveryoneRides { get; set; } = true;

        /// <summary>Where a seated rider's hips are above its feet.</summary>
        public double Hips { get; set; } = 0.65;

        /// <summary>It steps onto things this high without leaving the ground.</summary>
        public double StepHeight { get; set; } = 0.55;

        /// <summary>The buttons riders press (tests set it).</summary>
        public Func<object, RiderButtons>? Buttons { get; set; }

        /// <summary>Every phase shown, in order.</summary>
        public List<(object Mount, object Rider, RidePhase Phase, MountSide Side)> Shown { get; } = new List<(object, object, RidePhase, MountSide)>();

        public Body Add(object mount, Vec3 position, double heading = 0, MountSettings? settings = null)
        {
            var body = new Body { Position = position, Heading = heading, Settings = settings ?? new MountSettings() };
            Bodies[mount] = body;
            if (!order.Contains(mount)) order.Add(mount);
            return body;
        }

        public void Mounts(List<object> into)
        {
            foreach (var m in order)
                if (Bodies.TryGetValue(m, out var b) && b.Present) into.Add(m);
        }

        public bool IsPresent(object obj) => Bodies.TryGetValue(obj, out var b) ? b.Present : Characters.IsPresent(obj);
        public bool IsMount(object obj) => Bodies.ContainsKey(obj);
        public MountSettings SettingsOf(object mount) => Bodies[mount].Settings;

        public RiderSettings? RiderOf(object character)
        {
            if (Riders.TryGetValue(character, out var r)) return r;
            if (!EveryoneRides || !Characters.IsCharacter(character)) return null;
            r = new RiderSettings();
            Riders[character] = r;
            return r;
        }

        public bool TryGetPose(object obj, out Vec3 position, out Vec3 forward)
        {
            if (Bodies.TryGetValue(obj, out var b))
            {
                position = b.Position;
                forward = MountMath.Direction(b.Heading);
                return true;
            }
            forward = Characters.Forward(obj);
            return Characters.TryGetPosition(obj, out position);
        }

        /// <summary>The highest floor or box top under a point, no higher than <paramref name="reach"/> above it.</summary>
        public double? Ground(Vec3 at, double reach)
        {
            double? best = Characters.Floor is double f && f <= at.Y + reach ? f : (double?)null;
            foreach (var box in Characters.Boxes)
            {
                if (at.X < box.Min.X || at.X > box.Max.X || at.Z < box.Min.Z || at.Z > box.Max.Z) continue;
                if (box.Max.Y > at.Y + reach) continue;
                if (best == null || box.Max.Y > best) best = box.Max.Y;
            }
            return best;
        }

        public bool Grounded(object mount, bool airborne)
        {
            var b = Bodies[mount];
            var g = Ground(b.Position, StepHeight);
            if (g == null) return false;
            double above = b.Position.Y - g.Value;
            return airborne ? above <= 0.02 : above <= StepHeight;
        }

        public MountMoveResult Move(object mount, MountStep step, double heading, bool airborne, double dt)
        {
            var b = Bodies[mount];
            var forward = MountMath.Direction(heading);
            var move = forward * step.Forward;
            bool blocked = false;
            if (Math.Abs(step.Forward) > 1e-6)
            {
                bool ahead = step.Forward > 0;
                var chest = b.Position + Vec3.Up * 1.05 + forward * (ahead ? 0.9 : -0.7) + move + forward * (ahead ? 0.35 : -0.35);
                if (Inside(chest, 0.4))
                {
                    blocked = true;
                    move = Vec3.Zero;
                }
            }
            var next = b.Position + move;
            var ground = Ground(next, StepHeight);
            if (airborne)
            {
                next = next.WithY(next.Y + step.Vertical);
                if (ground is double g && next.Y < g) next = next.WithY(g);
            }
            else if (ground is double g) next = next.WithY(g);
            b.Position = next;
            b.Heading = MountMath.WrapAngle(heading + step.Yaw);
            return new MountMoveResult(blocked, false);
        }

        bool Inside(Vec3 p, double radius)
        {
            foreach (var box in Characters.Boxes)
                if (p.X > box.Min.X - radius && p.X < box.Max.X + radius && p.Y > box.Min.Y && p.Y < box.Max.Y &&
                    p.Z > box.Min.Z - radius && p.Z < box.Max.Z + radius)
                    return true;
            return false;
        }

        public void Teleport(object mount, Vec3 position, double heading)
        {
            var b = Bodies[mount];
            b.Position = position;
            b.Heading = MountMath.WrapAngle(heading);
        }

        public Vec3 SeatRoot(object mount, object rider)
        {
            var b = Bodies[mount];
            return b.Position + MountMath.Rotate(b.Seat - new Vec3(0, Hips, 0), b.Heading);
        }

        public double GroundAt(object mount, object rider, Vec3 point) => Ground(point, 1.2) ?? point.Y;

        public bool IsClear(object mount, object rider, Vec3 feet)
        {
            for (double h = 0.3; h <= 1.5; h += 0.4)
                if (Inside(feet + Vec3.Up * h, 0.28)) return false;
            return true;
        }

        public void PlaceRider(object mount, object rider, in RiderPlacement placement)
        {
            var b = Bodies[mount];
            var at = SeatRoot(mount, rider) + MountMath.Rotate(placement.Local, b.Heading);
            if (placement.Land > 0) at = at.WithY(MountMath.Lerp(at.Y, GroundAt(mount, rider, at), placement.Land));
            if (Characters.Bodies.TryGetValue(rider, out var body))
            {
                body.Position = at;
                body.Forward = MountMath.Direction(b.Heading + placement.Yaw);
            }
        }

        public void ShowPhase(object mount, object rider, RidePhase phase, MountSide side) => Shown.Add((mount, rider, phase, side));

        public bool TryReadRiderInput(object rider, out RiderButtons buttons)
        {
            buttons = Buttons?.Invoke(rider) ?? default;
            return buttons.Mount || buttons.Whistle;
        }
    }
}
