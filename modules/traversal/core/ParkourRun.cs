using System;
using Strand.Modules.Character;

namespace Strand.Modules.Traversal
{
    /// <summary>One parkour move of a character, from the take-off to where it lands, stands or hangs.</summary>
    public sealed class ParkourRun
    {
        internal enum Path
        {
            /// <summary>Straight there.</summary>
            Line,
            /// <summary>A parabola over the straight line.</summary>
            Arc,
            /// <summary>Up first, then in (climbing onto something, jumping up to a ledge).</summary>
            Rise,
            /// <summary>Out first, then down (lowering itself over an edge).</summary>
            Lower,
        }

        internal ParkourRun(object character, ParkourMove move) { Character = character; Move = move; }

        public object Character { get; }
        public ParkourMove Move { get; }
        public string Name => ParkourSelector.Name(Move);
        /// <summary>Seconds since it started.</summary>
        public double Elapsed { get; internal set; }
        /// <summary>Seconds it takes, the take-off included.</summary>
        public double Duration => Delay + Seconds;
        /// <summary>How much faster than normal it plays (arriving fast).</summary>
        public double Playback { get; internal set; } = 1;
        public bool Ended { get; internal set; }
        /// <summary>Where the feet end up.</summary>
        public Vec3 Target => to;
        /// <summary>0 during the take-off, 1 at the end.</summary>
        public double Progress => Seconds <= 0 ? 1 : Clamp01((Elapsed - Delay) / Seconds);

        internal double Seconds, Delay, arc;
        internal Vec3 from, to, fromFacing, toFacing, exitVelocity;
        internal Path path;
        internal bool grounded;
        internal Traversable? ledge;

        internal Vec3 Position
        {
            get
            {
                double t = Progress;
                switch (path)
                {
                    case Path.Arc:
                    {
                        double p = t * 2 - 1;
                        return Lerp(from, to, t) + Vec3.Up * ((1 - p * p) * arc);
                    }
                    case Path.Rise:
                    {
                        double y = Smooth(t / 0.6), xz = Smooth((t - 0.35) / 0.65);
                        var flat = Lerp(from, to, xz);
                        return flat.WithY(from.Y + (to.Y - from.Y) * y);
                    }
                    case Path.Lower:
                    {
                        double xz = Smooth(t / 0.5), y = Smooth((t - 0.25) / 0.75);
                        var flat = Lerp(from, to, xz);
                        return flat.WithY(from.Y + (to.Y - from.Y) * y);
                    }
                    default:
                        return Lerp(from, to, t);
                }
            }
        }

        internal Vec3 Facing
        {
            get
            {
                double t = Clamp01(Progress / 0.25);
                var f = (fromFacing * (1 - t) + toFacing * t).Flat;
                return f.Length > 1e-3 ? f.Normalized : toFacing;
            }
        }

        static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Smooth(double x)
        {
            x = Clamp01(x);
            return x * x * (3 - 2 * x);
        }
    }
}
