using System;
using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Traversal
{
    /// <summary>What a character can do on a traversable.</summary>
    public enum TraversalKind
    {
        /// <summary>A ladder or a climbing wall: up and down (and sideways when it is wide).</summary>
        Climb,
        /// <summary>A ledge to hang from: shimmy sideways, climb up or drop.</summary>
        Hang,
        /// <summary>A line to slide along to its end.</summary>
        Zipline,
    }

    /// <summary>
    /// Something characters can climb, hang from or ride, in world space this tick (engines rebuild it from
    /// their transforms, so moving ladders and lines work).
    /// </summary>
    public sealed class Traversable
    {
        public Traversable(object obj, TraversalKind kind, Vec3 a, Vec3 b, Vec3 normal)
        {
            Object = obj ?? throw new ArgumentNullException(nameof(obj));
            Kind = kind;
            A = a;
            B = b;
            Normal = normal.Flat.Normalized;
        }

        public object Object { get; }
        public TraversalKind Kind { get; }

        /// <summary>Climb: the bottom of the climbing face. Hang: one end of the ledge. Zipline: where it starts.</summary>
        public Vec3 A { get; }

        /// <summary>Climb: the top of the climbing face. Hang: the other end of the ledge. Zipline: where it ends.</summary>
        public Vec3 B { get; }

        /// <summary>Climb and Hang: horizontal, pointing out of the wall toward the climber.</summary>
        public Vec3 Normal { get; }

        /// <summary>Climb: how wide the face is, in meters (0 for a ladder).</summary>
        public double Width { get; set; }

        /// <summary>Climb and Hang: meters per second. Zipline: the riding speed.</summary>
        public double Speed { get; set; } = 2;

        /// <summary>Characters grab it by themselves (walking into a ladder, falling past a ledge, jumping into a line).</summary>
        public bool AutoGrab { get; set; } = true;

        public double Length => (B - A).Length;

        /// <summary>The direction from A to B.</summary>
        public Vec3 Direction => (B - A).Normalized;

        public static string Name(TraversalKind kind) => kind switch
        {
            TraversalKind.Climb => "climb",
            TraversalKind.Hang => "hang",
            _ => "zipline",
        };
    }

    /// <summary>What the Traversal module needs from an engine: the traversables of the scene.</summary>
    public interface ITraversalWorld
    {
        /// <summary>The present traversables, with their geometry this tick.</summary>
        IEnumerable<Traversable> Traversables { get; }

        /// <summary>The traversable on an object, or null when it has none.</summary>
        Traversable? Describe(object obj);
    }

    /// <summary>A list of traversables, for tests, servers and the MCP simulator.</summary>
    public sealed class SimpleTraversalWorld : ITraversalWorld
    {
        public List<Traversable> Items { get; } = new List<Traversable>();

        public IEnumerable<Traversable> Traversables => Items;

        public Traversable? Describe(object obj) => Items.Find(t => Equals(t.Object, obj));
    }

    /// <summary>A character holding on to a traversable.</summary>
    public sealed class Hold
    {
        internal Hold(Traversable on, double along, double side, bool jumpHeld)
        {
            On = on;
            Along = along;
            Side = side;
            JumpHeld = jumpHeld;
        }

        public Traversable On { get; internal set; }

        /// <summary>Meters from A toward B (the feet on a climb, the hands on a ledge or a line).</summary>
        public double Along { get; internal set; }

        /// <summary>Climb: meters sideways from the middle of the face.</summary>
        public double Side { get; internal set; }

        internal bool JumpHeld { get; set; }
        internal bool CrouchHeld { get; set; }
    }
}
