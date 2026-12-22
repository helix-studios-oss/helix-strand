using System;
using System.Collections.Generic;

namespace Strand.Modules.Character
{
    /// <summary>
    /// How a character moves. Engines show them on the character component; the Set speeds, Set jump and
    /// Set gravity Instructions change them while playing. Public fields so engines can serialize them.
    /// </summary>
    [Serializable]
    public sealed class CharacterSettings
    {
        /// <summary>Meters per second when walking.</summary>
        public double WalkSpeed = 4.5;

        /// <summary>Meters per second when running (the sprint input held).</summary>
        public double RunSpeed = 7.5;

        /// <summary>Meters per second when crouching.</summary>
        public double CrouchSpeed = 2;

        /// <summary>How fast it speeds up on the ground, in meters per second per second.</summary>
        public double Acceleration = 50;

        /// <summary>How fast it stops on the ground when there is no input.</summary>
        public double Deceleration = 60;

        /// <summary>How much it can steer in the air: 0 none, 1 as on the ground.</summary>
        public double AirControl = 0.4;

        /// <summary>
        /// Off: speeds change at a steady rate (Acceleration and Deceleration in meters per second per second).
        /// On: like a spring, fast at first and gentle near the target speed, and a new direction eases round
        /// too; Acceleration (getting faster) and Deceleration (slowing down) are then how quickly, per second
        /// (about 10 and 4).
        /// </summary>
        public bool SmoothSpeed = false;

        /// <summary>Meters per second per second, down.</summary>
        public double Gravity = 25;

        /// <summary>Gravity is multiplied by this while falling, for snappier jumps. 1 keeps it the same.</summary>
        public double FallMultiplier = 1.5;

        /// <summary>The fastest it falls, in meters per second.</summary>
        public double MaxFallSpeed = 30;

        /// <summary>How high a jump goes, in meters (holding the jump input; a tap goes about half).</summary>
        public double JumpHeight = 1.5;

        /// <summary>Letting go of the jump input early cuts the jump short. Off: every jump goes the full height.</summary>
        public bool VariableJumpHeight = true;

        /// <summary>Seconds after a jump before it can jump again (an air jump too).</summary>
        public double JumpCooldown = 0;

        /// <summary>Jumps it can do in the air: 1 is a double jump.</summary>
        public int AirJumps = 0;

        /// <summary>Seconds after walking off a ledge during which it can still jump.</summary>
        public double CoyoteTime = 0.12;

        /// <summary>Seconds a jump input is remembered before landing.</summary>
        public double JumpBuffer = 0.12;

        /// <summary>Degrees per second it turns toward where it moves. 0 never turns.</summary>
        public double TurnSpeed = 720;

        /// <summary>
        /// Seconds it takes to ease into and out of a turn (about how long a turn takes). 0 turns at a steady
        /// Turn Speed, which is then also the most it turns per second.
        /// </summary>
        public double TurnSmoothing = 0;

        /// <summary>
        /// Turns toward where it actually goes (its speed, which eases into a new direction) instead of
        /// where the input points.
        /// </summary>
        public bool FaceVelocity = false;

        /// <summary>Its height standing, in meters.</summary>
        public double Height = 1.8;

        /// <summary>Its height crouching, in meters.</summary>
        public double CrouchHeight = 1.1;

        /// <summary>Meters per second when prone (lying down).</summary>
        public double ProneSpeed = 1;

        /// <summary>Its height when prone, in meters.</summary>
        public double ProneHeight = 0.5;

        /// <summary>The actions it can do (Action Sets): dodges, rolls, slides, gestures, stances, a stroll.</summary>
        public List<ActionSpec> Actions = new List<ActionSpec>();

        /// <summary>Idle gestures it plays after standing still for a while. Null: none.</summary>
        public IdleRule? Idle;

        /// <summary>Its radius, in meters (headless worlds; engines use their collider).</summary>
        public double Radius = 0.35;

        /// <summary>Meters between footsteps ("When it takes a step").</summary>
        public double StepLength = 1.6;

        /// <summary>Meters between footsteps at run speed, blended from <see cref="StepLength"/> at walk speed. 0: Step Length always.</summary>
        public double RunStepLength;

        /// <summary>Meters between footsteps at this speed.</summary>
        public double StepAt(double speed)
        {
            if (RunStepLength <= 0 || RunSpeed <= WalkSpeed) return StepLength;
            double t = Math.Max(0, Math.Min(1, (speed - WalkSpeed) / (RunSpeed - WalkSpeed)));
            return StepLength + (RunStepLength - StepLength) * t;
        }

        public CharacterSettings Clone()
        {
            var copy = (CharacterSettings)MemberwiseClone();
            copy.Actions = Actions.ConvertAll(a => a.Clone());
            return copy;
        }
    }

    /// <summary>What a <see cref="ICharacterLocomotion"/> may change in one tick of movement.</summary>
    public struct MotionShape
    {
        /// <summary>The top speed for this tick, m/s. Comes in as the character's own.</summary>
        public double Speed;

        /// <summary>The character sprints. Comes in from the input; set false to cancel the sprint.</summary>
        public bool Sprinting;

        /// <summary>Where the body should face (horizontal). Null: the character's own rotation.</summary>
        public Vec3? Facing;

        /// <summary>Degrees per second the body may turn. 0: the character's own Turn Speed.</summary>
        public double TurnSpeed;
    }

    /// <summary>Shapes a character's movement every tick (the Locomotion module). Set on <see cref="CharacterState.Locomotion"/>.</summary>
    public interface ICharacterLocomotion
    {
        /// <summary>Called once per tick of movement, after the stance and before the speed, with the input it moves by.</summary>
        void Shape(CharacterState character, ICharacterWorld world, CharacterInput input, double dt, ref MotionShape shape);
    }

    /// <summary>
    /// Takes a character over before it moves (the Traversal module's parkour: a vault on the jump press, a
    /// slide on the crouch press). Add it to <see cref="CharacterState.Reflexes"/>.
    /// </summary>
    public interface ICharacterReflex
    {
        /// <summary>
        /// Called once per tick of movement while no module controls the character and it does no action, with
        /// the input it would move by and whether jump was pressed this tick. Return true after taking control
        /// (<see cref="CharacterService.TakeControl"/>): the character does not move this tick and the press is spent.
        /// </summary>
        bool React(CharacterState character, ICharacterWorld world, CharacterInput input, bool jumpPressed, double dt);
    }

    /// <summary>What the player asks a character to do this tick.</summary>
    public readonly struct CharacterInput
    {
        public CharacterInput(Vec3 move, bool jump, bool sprint, bool crouch)
        {
            Move = move.Flat.ClampLength(1);
            Jump = jump;
            Sprint = sprint;
            Crouch = crouch;
        }

        public static readonly CharacterInput None = default;

        /// <summary>Where to walk, on the ground plane in world space, at most 1 long (engines turn the stick by the camera).</summary>
        public Vec3 Move { get; }

        /// <summary>The jump input is held.</summary>
        public bool Jump { get; }

        /// <summary>The run input is held.</summary>
        public bool Sprint { get; }

        /// <summary>The crouch input is held.</summary>
        public bool Crouch { get; }
    }

    /// <summary>What happened when a character moved.</summary>
    public readonly struct MoveResult
    {
        public MoveResult(bool grounded, bool hitCeiling, bool hitWall)
        {
            Grounded = grounded;
            HitCeiling = hitCeiling;
            HitWall = hitWall;
        }

        /// <summary>It stands on something.</summary>
        public bool Grounded { get; }

        /// <summary>Its head hit something.</summary>
        public bool HitCeiling { get; }

        /// <summary>A wall stopped it.</summary>
        public bool HitWall { get; }
    }

    /// <summary>
    /// What the Character module needs from an engine: which objects are characters, their input and
    /// collisions. Engines implement it (Unity: the Strand Character component, a Character Controller and
    /// the Input System); without one, the module uses a <see cref="SimpleCharacterWorld"/>.
    /// </summary>
    public interface ICharacterWorld
    {
        /// <summary>The characters in the scene, in a stable order. Each is moved every tick while present.</summary>
        IEnumerable<object> Characters { get; }

        /// <summary>False when the object no longer exists (destroyed).</summary>
        bool Exists(object obj);

        /// <summary>True when the object exists and is active.</summary>
        bool IsPresent(object obj);

        /// <summary>True when the object is a character (Unity: it has a Strand Character).</summary>
        bool IsCharacter(object obj);

        /// <summary>A character's settings. The module changes them in place.</summary>
        CharacterSettings SettingsOf(object character);

        /// <summary>True when the character starts controlled by the player.</summary>
        bool StartsAsPlayer(object character);

        /// <summary>The player's input for a character this tick, already turned to world space.</summary>
        CharacterInput ReadPlayerInput(object character);

        /// <summary>Where any object is (its feet, for a character).</summary>
        bool TryGetPosition(object obj, out Vec3 position);

        /// <summary>The direction an object faces.</summary>
        Vec3 Forward(object obj);

        /// <summary>
        /// Moves a character by <paramref name="delta"/>, stopping at what it collides with and sliding along
        /// it, with the given height (it changes when crouching). Engines also carry it with moving ground.
        /// </summary>
        MoveResult Move(object character, Vec3 delta, double height, double dt);

        /// <summary>Turns a character to face a horizontal direction.</summary>
        void Face(object character, Vec3 direction);

        /// <summary>Puts a character somewhere at once, facing a direction.</summary>
        void Teleport(object character, Vec3 position, Vec3 forward);

        /// <summary>True when there is room above the character to be this tall (to stand up).</summary>
        bool HasRoom(object character, double height);

        /// <summary>
        /// Called every tick before a character moves, so the engine can refresh its settings (values that read
        /// variables) and what it needs for facing. Headless worlds do nothing.
        /// </summary>
        void Sync(object character, CharacterState state);

        /// <summary>
        /// Where the character should turn this tick: <paramref name="moving"/> is where it moves on its own
        /// (zero when it stands still or is pushed). Return null to keep facing as it does. Engines answer with
        /// the character's rotation setting (where it moves, where the camera looks, a target…).
        /// </summary>
        Vec3? FacingDirection(object character, CharacterState state, Vec3 moving);

        /// <summary>
        /// The next point to walk to on the way from <paramref name="from"/> to <paramref name="to"/>: the
        /// destination itself in a straight line, or the next corner of a navigation path.
        /// </summary>
        Vec3 NextWaypoint(object character, Vec3 from, Vec3 to);

        /// <summary>
        /// Turns a character's ragdoll on (it falls limp, starting with <paramref name="velocity"/>) or off (it
        /// stands up where the body lies). Returns false when the character has no ragdoll.
        /// </summary>
        bool SetRagdoll(object character, bool on, Vec3 velocity);
    }

    /// <summary>
    /// A world without an engine, for tests, servers and the MCP simulator: characters are boxes that move
    /// on a floor at height 0 and among solid <see cref="Boxes"/>.
    /// </summary>
    public sealed class SimpleCharacterWorld : ICharacterWorld
    {
        const double Skin = 1e-6;

        public sealed class Body
        {
            public Vec3 Position { get; set; }
            public Vec3 Forward { get; set; } = Vec3.Forward;
            public bool Present { get; set; } = true;
            public bool Destroyed { get; set; }

            /// <summary>Null for an object that is not a character (a target, a marker).</summary>
            public CharacterSettings? Settings { get; set; }

            public bool Player { get; set; }

            /// <summary>The player's input; tests and simulators set it.</summary>
            public CharacterInput Input { get; set; }

            /// <summary>
            /// Where it turns instead of where it moves (a strafing character facing a target); null faces where
            /// it moves. Tests and simulators set it.
            /// </summary>
            public Vec3? Facing { get; set; }

            /// <summary>Points to walk through on the way to a destination (a navigation path), nearest first.</summary>
            public List<Vec3> Waypoints { get; } = new List<Vec3>();

            /// <summary>False: Set ragdoll fails (the character has no ragdoll).</summary>
            public bool HasRagdoll { get; set; } = true;

            /// <summary>Its ragdoll is on.</summary>
            public bool Ragdoll { get; set; }
        }

        /// <summary>A solid box between two corners.</summary>
        public readonly struct Box
        {
            public Box(Vec3 min, Vec3 max)
            {
                Min = new Vec3(Math.Min(min.X, max.X), Math.Min(min.Y, max.Y), Math.Min(min.Z, max.Z));
                Max = new Vec3(Math.Max(min.X, max.X), Math.Max(min.Y, max.Y), Math.Max(min.Z, max.Z));
            }

            public Vec3 Min { get; }
            public Vec3 Max { get; }
        }

        public Dictionary<object, Body> Bodies { get; } = new Dictionary<object, Body>();
        readonly List<object> characters = new List<object>();

        public List<Box> Boxes { get; } = new List<Box>();

        /// <summary>The height of the floor. Null: no floor (characters fall forever).</summary>
        public double? Floor { get; set; } = 0;

        public Body Add(object obj, Vec3 position, CharacterSettings? character = null, bool player = false)
        {
            var body = new Body { Position = position, Settings = character, Player = player };
            Bodies[obj] = body;
            if (character != null && !characters.Contains(obj)) characters.Add(obj);
            return body;
        }

        /// <summary>Makes an object of this world a character (adding it if needed).</summary>
        public Body MakeCharacter(object obj, CharacterSettings? settings = null, bool player = true)
        {
            var body = Find(obj) ?? Add(obj, Vec3.Zero);
            body.Settings = settings ?? body.Settings ?? new CharacterSettings();
            body.Player = player;
            if (!characters.Contains(obj)) characters.Add(obj);
            return body;
        }

        public Body? Find(object obj) => obj != null && Bodies.TryGetValue(obj, out var b) ? b : null;

        public IEnumerable<object> Characters => characters;

        public bool Exists(object obj) => Find(obj) is Body b && !b.Destroyed;

        public bool IsPresent(object obj) => Find(obj) is Body b && !b.Destroyed && b.Present;

        public bool IsCharacter(object obj) => Find(obj)?.Settings != null;

        public CharacterSettings SettingsOf(object character)
        {
            var body = Find(character) ?? throw new ArgumentException("not in this world", nameof(character));
            return body.Settings ??= new CharacterSettings();
        }

        public bool StartsAsPlayer(object character) => Find(character)?.Player ?? false;

        public CharacterInput ReadPlayerInput(object character) => Find(character)?.Input ?? CharacterInput.None;

        public bool TryGetPosition(object obj, out Vec3 position)
        {
            var body = Find(obj);
            position = body?.Position ?? Vec3.Zero;
            return body != null && !body.Destroyed;
        }

        public Vec3 Forward(object obj) => Find(obj)?.Forward ?? Vec3.Forward;

        public void Face(object character, Vec3 direction)
        {
            if (Find(character) is Body b && direction.Flat.Length > 1e-9) b.Forward = direction.Flat.Normalized;
        }

        public void Teleport(object character, Vec3 position, Vec3 forward)
        {
            if (Find(character) is not Body b) return;
            b.Position = position;
            if (forward.Flat.Length > 1e-9) b.Forward = forward.Flat.Normalized;
        }

        public void Sync(object character, CharacterState state) { }

        public Vec3? FacingDirection(object character, CharacterState state, Vec3 moving)
        {
            if (Find(character)?.Facing is Vec3 facing) return facing;
            return moving.Flat.Length > 1e-9 ? moving : (Vec3?)null;
        }

        /// <summary>The first waypoint farther than 0.1 m, else the destination.</summary>
        public Vec3 NextWaypoint(object character, Vec3 from, Vec3 to)
        {
            if (Find(character) is not Body b) return to;
            while (b.Waypoints.Count > 0 && Vec3.FlatDistance(from, b.Waypoints[0]) <= 0.1) b.Waypoints.RemoveAt(0);
            return b.Waypoints.Count > 0 ? b.Waypoints[0] : to;
        }

        public bool SetRagdoll(object character, bool on, Vec3 velocity)
        {
            if (Find(character) is not Body b || !b.HasRagdoll) return false;
            b.Ragdoll = on;
            return true;
        }

        public bool HasRoom(object character, double height)
        {
            if (Find(character) is not Body b) return true;
            double r = b.Settings?.Radius ?? 0.35;
            var p = b.Position;
            foreach (var box in Boxes)
                if (OverlapsXZ(box, p.X, p.Z, r) && p.Y + height > box.Min.Y + Skin && p.Y < box.Max.Y - Skin) return false;
            return true;
        }

        /// <summary>Moves one axis at a time (up or down first, then X, then Z) and stops at boxes and the floor.</summary>
        public MoveResult Move(object character, Vec3 delta, double height, double dt)
        {
            if (Find(character) is not Body b) return default;
            double r = b.Settings?.Radius ?? 0.35;
            double x = b.Position.X, y = b.Position.Y, z = b.Position.Z;
            bool grounded = false, ceiling = false, wall = false;

            // Vertical.
            double ny = y + delta.Y;
            if (delta.Y <= 0 && Floor is double floor && ny <= floor && y >= floor - 0.01)
            {
                ny = floor;
                grounded = true;
            }
            foreach (var box in Boxes)
            {
                if (!OverlapsXZ(box, x, z, r)) continue;
                if (delta.Y <= 0 && y >= box.Max.Y - 0.01 && ny <= box.Max.Y)
                {
                    ny = box.Max.Y;
                    grounded = true;
                }
                else if (delta.Y > 0 && y + height <= box.Min.Y + Skin && ny + height > box.Min.Y)
                {
                    ny = box.Min.Y - height;
                    ceiling = true;
                }
            }
            y = ny;

            // Horizontal, one axis at a time.
            double nx = x + delta.X;
            foreach (var box in Boxes)
            {
                if (!OverlapsY(box, y, height) || z + r <= box.Min.Z + Skin || z - r >= box.Max.Z - Skin) continue;
                if (delta.X > 0 && x + r <= box.Min.X + Skin && nx + r > box.Min.X) { nx = box.Min.X - r; wall = true; }
                else if (delta.X < 0 && x - r >= box.Max.X - Skin && nx - r < box.Max.X) { nx = box.Max.X + r; wall = true; }
            }
            x = nx;
            double nz = z + delta.Z;
            foreach (var box in Boxes)
            {
                if (!OverlapsY(box, y, height) || x + r <= box.Min.X + Skin || x - r >= box.Max.X - Skin) continue;
                if (delta.Z > 0 && z + r <= box.Min.Z + Skin && nz + r > box.Min.Z) { nz = box.Min.Z - r; wall = true; }
                else if (delta.Z < 0 && z - r >= box.Max.Z - Skin && nz - r < box.Max.Z) { nz = box.Max.Z + r; wall = true; }
            }
            z = nz;

            b.Position = new Vec3(x, y, z);
            return new MoveResult(grounded, ceiling, wall);
        }

        static bool OverlapsXZ(Box box, double x, double z, double r) =>
            x + r > box.Min.X + Skin && x - r < box.Max.X - Skin && z + r > box.Min.Z + Skin && z - r < box.Max.Z - Skin;

        static bool OverlapsY(Box box, double y, double height) => y + height > box.Min.Y + Skin && y < box.Max.Y - Skin;
    }
}
