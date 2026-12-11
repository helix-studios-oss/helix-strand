using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Values;

namespace Strand.Modules.Behavior
{
    /// <summary>A position or a direction in world space, in meters. Y is up.</summary>
    public readonly struct Point3 : IEquatable<Point3>
    {
        public Point3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public static readonly Point3 Zero = new Point3(0, 0, 0);
        public static readonly Point3 Up = new Point3(0, 1, 0);
        public static readonly Point3 Forward = new Point3(0, 0, 1);

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        /// <summary>The same point at height 0: distances and directions on the ground.</summary>
        public Point3 Flat => new Point3(X, 0, Z);

        public Point3 Normalized
        {
            get
            {
                double length = Length;
                return length < 1e-9 ? Zero : new Point3(X / length, Y / length, Z / length);
            }
        }

        public static Point3 operator +(Point3 a, Point3 b) => new Point3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Point3 operator -(Point3 a, Point3 b) => new Point3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Point3 operator *(Point3 a, double k) => new Point3(a.X * k, a.Y * k, a.Z * k);
        public static bool operator ==(Point3 a, Point3 b) => a.Equals(b);
        public static bool operator !=(Point3 a, Point3 b) => !a.Equals(b);

        public static double Distance(Point3 a, Point3 b) => (a - b).Length;

        /// <summary>The distance on the ground, ignoring height.</summary>
        public static double FlatDistance(Point3 a, Point3 b) => (a - b).Flat.Length;

        public static double Dot(Point3 a, Point3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        /// <summary>The angle between two directions on the ground, in degrees (0 to 180).</summary>
        public static double FlatAngle(Point3 a, Point3 b)
        {
            var u = a.Flat.Normalized;
            var v = b.Flat.Normalized;
            if (u == Zero || v == Zero) return 0;
            double cos = Math.Max(-1, Math.Min(1, Dot(u, v)));
            return Math.Acos(cos) * 180 / Math.PI;
        }

        public Value ToValue() => Value.FromVector(X, Y, Z);

        /// <summary>A vector value with 2 or 3 components (a 2D vector is X and Y, at Z 0).</summary>
        public static Point3 FromVector(IReadOnlyList<double> v) =>
            new Point3(v.Count > 0 ? v[0] : 0, v.Count > 1 ? v[1] : 0, v.Count > 2 ? v[2] : 0);

        public bool Equals(Point3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object? obj) => obj is Point3 p && Equals(p);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, {2:0.##})", X, Y, Z);
    }
}
