using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Values;

namespace Strand.Modules.Camera
{
    /// <summary>A position, a direction or a velocity in world space, in meters. Y is up. (Same as the Character module's, so this module does not need it.)</summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public static readonly Vec3 Zero = new Vec3(0, 0, 0);
        public static readonly Vec3 Up = new Vec3(0, 1, 0);
        public static readonly Vec3 Forward = new Vec3(0, 0, 1);

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        /// <summary>The horizontal part (Y = 0).</summary>
        public Vec3 Flat => new Vec3(X, 0, Z);

        public Vec3 Normalized
        {
            get
            {
                double length = Length;
                return length < 1e-9 ? Zero : new Vec3(X / length, Y / length, Z / length);
            }
        }

        public Vec3 WithY(double y) => new Vec3(X, y, Z);

        /// <summary>The same direction, at most <paramref name="max"/> long.</summary>
        public Vec3 ClampLength(double max)
        {
            double length = Length;
            return length > max && length > 0 ? this * (max / length) : this;
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, double k) => new Vec3(a.X * k, a.Y * k, a.Z * k);
        public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
        public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);

        public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static Vec3 Cross(Vec3 a, Vec3 b) =>
            new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        /// <summary>The point at <paramref name="t"/> (0 = a, 1 = b) on the line from a to b.</summary>
        public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;

        public static Vec3 Min(Vec3 a, Vec3 b) => new Vec3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
        public static Vec3 Max(Vec3 a, Vec3 b) => new Vec3(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));

        public static double Distance(Vec3 a, Vec3 b) => (a - b).Length;

        /// <summary>The distance on the ground, ignoring height.</summary>
        public static double FlatDistance(Vec3 a, Vec3 b) => (a - b).Flat.Length;

        /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static Vec3 MoveTowards(Vec3 current, Vec3 target, double maxDelta)
        {
            var d = target - current;
            double length = d.Length;
            return length <= maxDelta || length < 1e-9 ? target : current + d * (maxDelta / length);
        }

        /// <summary>
        /// Turns a horizontal direction toward another by at most <paramref name="maxDegrees"/>, around the
        /// vertical axis. Returns the target when it is that close.
        /// </summary>
        public static Vec3 RotateTowards(Vec3 from, Vec3 to, double maxDegrees)
        {
            var a = from.Flat.Normalized;
            var b = to.Flat.Normalized;
            if (b == Zero) return a;
            if (a == Zero) return b;
            double angleA = Math.Atan2(a.X, a.Z);
            double delta = Math.Atan2(b.X, b.Z) - angleA;
            while (delta > Math.PI) delta -= 2 * Math.PI;
            while (delta < -Math.PI) delta += 2 * Math.PI;
            double max = maxDegrees * Math.PI / 180;
            if (Math.Abs(delta) <= max) return b;
            double angle = angleA + Math.Sign(delta) * max;
            return new Vec3(Math.Sin(angle), 0, Math.Cos(angle));
        }

        public Value ToValue() => Value.FromVector(X, Y, Z);

        /// <summary>A vector value with 2 or 3 components (a 2D vector is X and Y, at Z 0).</summary>
        public static Vec3 FromVector(IReadOnlyList<double> v) =>
            new Vec3(v.Count > 0 ? v[0] : 0, v.Count > 1 ? v[1] : 0, v.Count > 2 ? v[2] : 0);

        public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object? obj) => obj is Vec3 p && Equals(p);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, {2:0.##})", X, Y, Z);
    }
}
