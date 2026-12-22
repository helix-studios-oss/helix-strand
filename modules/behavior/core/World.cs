using System;
using System.Collections.Generic;

namespace Strand.Modules.Behavior
{
    /// <summary>What a movement order reports each tick.</summary>
    public enum MoveStatus
    {
        /// <summary>Still on the way.</summary>
        Moving,
        /// <summary>Within the stop distance of the destination.</summary>
        Arrived,
        /// <summary>The destination cannot be reached (no path).</summary>
        Blocked,
    }

    /// <summary>How an agent perceives the world. Engines read them from an agent component.</summary>
    public sealed class AgentSenses
    {
        public static readonly AgentSenses Default = new AgentSenses();

        /// <summary>How far the agent sees, in meters.</summary>
        public double SightRange { get; set; } = 15;

        /// <summary>The field of view, in degrees: 120 sees 60 degrees to each side; 360 sees all around.</summary>
        public double SightAngle { get; set; } = 120;

        /// <summary>The height of the eyes above the agent's position, where sight lines start.</summary>
        public double EyeHeight { get; set; } = 1.6;

        /// <summary>Multiplies the radius of the noises the agent hears: 0.5 is hard of hearing, 2 hears twice as far.</summary>
        public double Hearing { get; set; } = 1;
    }

    /// <summary>
    /// What the Behavior module needs from an engine: where things are, what blocks the view and how
    /// agents move. Engines implement it (Unity uses transforms, physics and the NavMesh); without one,
    /// the module uses a <see cref="SimpleWorld"/>.
    /// </summary>
    public interface IBehaviorWorld
    {
        /// <summary>False when the object no longer exists (destroyed). Its memory is then dropped.</summary>
        bool Exists(object obj);

        /// <summary>True when the object exists and is active: only present objects see, hear and are seen.</summary>
        bool IsPresent(object obj);

        bool TryGetPosition(object obj, out Point3 position);

        /// <summary>The direction the object faces (its forward).</summary>
        Point3 Forward(object obj);

        AgentSenses SensesOf(object agent);

        /// <summary>The point a viewer looks at to see the object (its center, not its feet).</summary>
        Point3 AimPoint(object target);

        /// <summary>False when something blocks the straight line from <paramref name="eyes"/> to the target.</summary>
        bool HasLineOfSight(object viewer, Point3 eyes, object target);

        /// <summary>Present objects with a tag, in a stable order.</summary>
        IEnumerable<object> Tagged(string tag);

        /// <summary>The stops of a route: the positions of its children in order, or its own position if it has none.</summary>
        IReadOnlyList<Point3> Stops(object route);

        /// <summary>
        /// Moves an agent toward a destination for <paramref name="dt"/> seconds. Called every tick while a
        /// movement Instruction runs (with dt 0 when it starts) and whenever the destination changes.
        /// </summary>
        MoveStatus Steer(object agent, Point3 destination, double speed, double stopDistance, double dt);

        /// <summary>Stops an agent where it is.</summary>
        void Halt(object agent);

        /// <summary>Turns an agent toward a point around the vertical axis. Returns true when it faces it.</summary>
        bool Turn(object agent, Point3 point, double degreesPerSecond, double dt);

        /// <summary>A random point an agent could walk to, within <paramref name="radius"/> of a center.</summary>
        Point3 RandomPoint(object agent, Point3 center, double radius, Random random);

        /// <summary>
        /// The agent an object acts for: itself, or the agent it belongs to (in Unity, a child object with
        /// Events and no agent of its own acts for the agent above it).
        /// </summary>
        object AgentFor(object obj);
    }

    /// <summary>
    /// A world without an engine, for tests and simulations: bodies are points that move in straight
    /// lines on the ground. Nothing blocks the view unless <see cref="LineOfSight"/> says so.
    /// </summary>
    public sealed class SimpleWorld : IBehaviorWorld
    {
        readonly Dictionary<object, Body> bodies = new Dictionary<object, Body>();

        /// <summary>Objects that act for another one (a sub-behavior and its agent).</summary>
        public Dictionary<object, object> Owners { get; } = new Dictionary<object, object>();

        public object AgentFor(object obj) => Owners.TryGetValue(obj, out var owner) ? owner : obj;
        readonly List<Body> order = new List<Body>();

        /// <summary>A point in the simple world.</summary>
        public sealed class Body
        {
            internal Body(object obj) { Object = obj; }
            public object Object { get; }
            public Point3 Position { get; set; }
            public Point3 Forward { get; set; } = Point3.Forward;
            public string Tag { get; set; } = "Untagged";
            public bool Present { get; set; } = true;
            public bool Destroyed { get; set; }
            public AgentSenses Senses { get; set; } = new AgentSenses();
            /// <summary>Stops of a route; null means the body's own position.</summary>
            public List<Point3>? Stops { get; set; }
            /// <summary>The height of the point others look at.</summary>
            public double Height { get; set; } = 1;
        }

        /// <summary>The body of an object, created at the origin the first time it is asked for.</summary>
        public Body this[object obj]
        {
            get
            {
                if (!bodies.TryGetValue(obj, out var body))
                {
                    body = new Body(obj);
                    bodies[obj] = body;
                    order.Add(body);
                }
                return body;
            }
        }

        public IReadOnlyList<Body> Bodies => order;

        /// <summary>Decides whether a viewer can see a target (walls). By default nothing blocks the view.</summary>
        public Func<object, object, bool>? LineOfSight { get; set; }

        /// <summary>Optional: the tag of objects that have no body yet (a simulator's scene objects).</summary>
        public Func<object, string>? TagOf { get; set; }

        public bool Exists(object obj) => !bodies.TryGetValue(obj, out var b) || !b.Destroyed;

        public bool IsPresent(object obj) => !bodies.TryGetValue(obj, out var b) || (b.Present && !b.Destroyed);

        public bool TryGetPosition(object obj, out Point3 position)
        {
            position = this[obj].Position;
            return true;
        }

        public Point3 Forward(object obj) => this[obj].Forward;

        public AgentSenses SensesOf(object agent) => this[agent].Senses;

        public Point3 AimPoint(object target)
        {
            var body = this[target];
            return body.Position + Point3.Up * body.Height;
        }

        public bool HasLineOfSight(object viewer, Point3 eyes, object target) => LineOfSight?.Invoke(viewer, target) ?? true;

        public IEnumerable<object> Tagged(string tag)
        {
            foreach (var body in order)
            {
                string bodyTag = TagOf?.Invoke(body.Object) ?? body.Tag;
                if (bodyTag == tag && body.Present && !body.Destroyed) yield return body.Object;
            }
        }

        public IReadOnlyList<Point3> Stops(object route)
        {
            var body = this[route];
            return body.Stops != null && body.Stops.Count > 0 ? body.Stops : new[] { body.Position };
        }

        public MoveStatus Steer(object agent, Point3 destination, double speed, double stopDistance, double dt)
        {
            var body = this[agent];
            var to = (destination - body.Position).Flat;
            double distance = to.Length;
            if (distance <= stopDistance + 1e-6) return MoveStatus.Arrived;
            var direction = to.Normalized;
            body.Forward = direction;
            double step = Math.Min(Math.Max(0, speed) * dt, distance - stopDistance);
            body.Position += direction * step;
            return distance - step <= stopDistance + 1e-6 ? MoveStatus.Arrived : MoveStatus.Moving;
        }

        public void Halt(object agent) { }

        public bool Turn(object agent, Point3 point, double degreesPerSecond, double dt)
        {
            var body = this[agent];
            var to = (point - body.Position).Flat.Normalized;
            if (to == Point3.Zero) return true;
            double angle = Point3.FlatAngle(body.Forward, to);
            double step = degreesPerSecond <= 0 ? angle : degreesPerSecond * dt;
            if (step >= angle - 1e-6)
            {
                body.Forward = to;
                return true;
            }
            // Rotate around Y toward the target by step degrees.
            var f = body.Forward.Flat.Normalized;
            double cross = f.Z * to.X - f.X * to.Z; // > 0: the target is to the right (clockwise seen from above)
            double radians = step * Math.PI / 180 * (cross >= 0 ? 1 : -1);
            double cos = Math.Cos(radians), sin = Math.Sin(radians);
            body.Forward = new Point3(f.X * cos + f.Z * sin, 0, -f.X * sin + f.Z * cos).Normalized;
            return false;
        }

        public Point3 RandomPoint(object agent, Point3 center, double radius, Random random)
        {
            double r = radius * Math.Sqrt(random.NextDouble());
            double a = random.NextDouble() * Math.PI * 2;
            return new Point3(center.X + r * Math.Cos(a), center.Y, center.Z + r * Math.Sin(a));
        }
    }
}
