using System;
using Strand.Modules.Character;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// The way a rider's body takes getting on (it ends on the seat) or off (it starts on it), as points in the
    /// seat's frame (x right, y up, z forward; the origin is where the rider's feet are once seated), evenly spread
    /// over the move, each with the way the body faces (degrees from the seat's forward). Measured from the
    /// animation, so the body goes where the animation's legs go.
    /// </summary>
    public sealed class MountTrack
    {
        readonly Vec3[] points;
        readonly double[] yaws;

        public MountTrack(Vec3[] points, double[] yaws, double seconds)
        {
            if (points == null || points.Length < 2) throw new ArgumentException("A track needs two points at least.", nameof(points));
            if (yaws == null || yaws.Length != points.Length) throw new ArgumentException("One yaw per point.", nameof(yaws));
            this.points = (Vec3[])points.Clone();
            this.yaws = (double[])yaws.Clone();
            Seconds = Math.Max(0.05, seconds);
        }

        /// <summary>How long the move lasts (the length of its clip).</summary>
        public double Seconds { get; }

        public int Count => points.Length;
        public Vec3 Start => points[0];
        public Vec3 End => points[points.Length - 1];
        public double StartYaw => yaws[0];
        public double EndYaw => yaws[yaws.Length - 1];

        /// <summary>The body's place and facing at <paramref name="t"/> (0 .. 1), with every length multiplied by <paramref name="scale"/>.</summary>
        public void Sample(double t, double scale, out Vec3 position, out double yaw)
        {
            double at = MountMath.Clamp01(t) * (points.Length - 1);
            int i = Math.Min(points.Length - 2, (int)at);
            double f = at - i;
            position = MountMath.Lerp(points[i], points[i + 1], f) * scale;
            yaw = yaws[i] + MountMath.DeltaAngle(yaws[i], yaws[i + 1]) * f;
        }

        /// <summary>
        /// A plain track for when there is no animation to measure: from a point beside the seat up onto it, rising
        /// first and coming across after (a leg over the saddle), turning as it goes. Reversed, it gets off.
        /// </summary>
        public static MountTrack Arc(Vec3 from, double fromYaw, double seconds, int samples = 16, bool reversed = false)
        {
            samples = Math.Max(2, samples);
            var points = new Vec3[samples];
            var yaws = new double[samples];
            for (int i = 0; i < samples; i++)
            {
                double t = i / (double)(samples - 1);
                double rise = MountMath.SmoothStep01(t / 0.7);
                double across = MountMath.SmoothStep01((t - 0.25) / 0.75);
                int at = reversed ? samples - 1 - i : i;
                points[at] = new Vec3(from.X * (1 - across), from.Y * (1 - rise), from.Z * (1 - across));
                yaws[at] = fromYaw * (1 - across);
            }
            return new MountTrack(points, yaws, seconds);
        }

        /// <summary>
        /// The track used for a side when the rider has none measured: from beside the saddle (or behind it) about
        /// its feet 0.8 m below where they are once seated.
        /// </summary>
        public static MountTrack Default(MountSide side, bool dismount)
        {
            var from = side switch
            {
                MountSide.Left => new Vec3(-0.5, -0.8, -0.1),
                MountSide.Right => new Vec3(0.5, -0.8, -0.1),
                _ => new Vec3(0, -0.8, -1.5),
            };
            double yaw = side switch
            {
                MountSide.Left => 87,
                MountSide.Right => -87,
                _ => 0,
            };
            return Arc(from, yaw, dismount ? 1.2 : 1.6, 16, dismount);
        }

        /// <summary>
        /// How much of the body's own place (where it stood when it started) is left <paramref name="t"/> into
        /// getting on: 1 at the start, 0 from <paramref name="portion"/> on. The rest is the track.
        /// </summary>
        public static double Settle(double t, double portion) => portion <= 0 ? 0 : 1 - MountMath.SmoothStep01(t / portion);
    }

    /// <summary>Picks the side a rider gets on from, or gets off to.</summary>
    public static class MountSidePicker
    {
        /// <summary>
        /// The free side whose starting point is nearest to <paramref name="rider"/> (all in the seat's frame).
        /// <paramref name="starts"/> and <paramref name="free"/> go by <see cref="MountSide"/>. False when none is free.
        /// </summary>
        public static bool Nearest(Vec3 rider, Vec3[] starts, bool[] free, out MountSide side)
        {
            side = MountSide.Left;
            double best = double.MaxValue;
            bool found = false;
            int count = Math.Min(starts?.Length ?? 0, free?.Length ?? 0);
            for (int i = 0; i < count && i < 3; i++)
            {
                if (!free![i]) continue;
                double distance = (starts![i] - rider).Flat.Length;
                if (distance >= best) continue;
                best = distance;
                side = (MountSide)i;
                found = true;
            }
            return found;
        }

        /// <summary>The side to get off to: the one asked for when it is free, else the first free of left, right, back. False when the rider is boxed in.</summary>
        public static bool ForDismount(MountSide wanted, bool[] free, out MountSide side)
        {
            side = wanted;
            if (free == null) return false;
            if ((int)wanted < free.Length && free[(int)wanted]) return true;
            for (int i = 0; i < free.Length && i < 3; i++)
            {
                if (!free[i]) continue;
                side = (MountSide)i;
                return true;
            }
            return false;
        }
    }
}
