using System;
using System.Globalization;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// A rotation, as a unit quaternion. The axes are Unity's (X right, Y up, Z forward) and the components
    /// are the same as Unity's Quaternion, so engines copy them as they are. Angles are in degrees.
    /// </summary>
    public readonly struct Quat : IEquatable<Quat>
    {
        public Quat(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double W { get; }

        public static readonly Quat Identity = new Quat(0, 0, 0, 1);

        const double Deg = Math.PI / 180;

        /// <summary>Like Unity's Quaternion.Euler: roll around Z, then pitch around X (positive looks down), then yaw around Y.</summary>
        public static Quat Euler(double pitch, double yaw, double roll) =>
            Axis(Vec3.Up, yaw) * Axis(new Vec3(1, 0, 0), pitch) * Axis(Vec3.Forward, roll);

        /// <summary>A rotation of <paramref name="degrees"/> around a unit axis.</summary>
        public static Quat Axis(Vec3 axis, double degrees)
        {
            double h = degrees * Deg / 2, s = Math.Sin(h);
            return new Quat(axis.X * s, axis.Y * s, axis.Z * s, Math.Cos(h));
        }

        /// <summary>Looks along <paramref name="forward"/>, with <paramref name="up"/> as close to up as it can be (Unity's LookRotation).</summary>
        public static Quat LookRotation(Vec3 forward, Vec3 up)
        {
            var f = forward.Normalized;
            if (f == Vec3.Zero) return Identity;
            var r = Vec3.Cross(up, f).Normalized;
            if (r == Vec3.Zero) r = Vec3.Cross(Math.Abs(f.Y) < 0.99 ? Vec3.Up : Vec3.Forward, f).Normalized;
            var u = Vec3.Cross(f, r);
            double m00 = r.X, m01 = u.X, m02 = f.X;
            double m10 = r.Y, m11 = u.Y, m12 = f.Y;
            double m20 = r.Z, m21 = u.Z, m22 = f.Z;
            double trace = m00 + m11 + m22;
            if (trace > 0)
            {
                double s = Math.Sqrt(trace + 1) * 2;
                return new Quat((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25 * s).Normalized;
            }
            if (m00 > m11 && m00 > m22)
            {
                double s = Math.Sqrt(1 + m00 - m11 - m22) * 2;
                return new Quat(0.25 * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s).Normalized;
            }
            if (m11 > m22)
            {
                double s = Math.Sqrt(1 + m11 - m00 - m22) * 2;
                return new Quat((m01 + m10) / s, 0.25 * s, (m12 + m21) / s, (m02 - m20) / s).Normalized;
            }
            double t = Math.Sqrt(1 + m22 - m00 - m11) * 2;
            return new Quat((m02 + m20) / t, (m12 + m21) / t, 0.25 * t, (m10 - m01) / t).Normalized;
        }

        public static Quat LookRotation(Vec3 forward) => LookRotation(forward, Vec3.Up);

        public Quat Normalized
        {
            get
            {
                double n = Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
                return n < 1e-12 ? Identity : new Quat(X / n, Y / n, Z / n, W / n);
            }
        }

        public Quat Inverse => new Quat(-X, -Y, -Z, W);

        public static Quat operator *(Quat a, Quat b) => new Quat(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public static Vec3 operator *(Quat q, Vec3 v)
        {
            var u = new Vec3(q.X, q.Y, q.Z);
            var t = Vec3.Cross(u, v) * 2;
            return v + t * q.W + Vec3.Cross(u, t);
        }

        public Vec3 Forward => this * Vec3.Forward;
        public Vec3 Up => this * Vec3.Up;
        public Vec3 Right => this * new Vec3(1, 0, 0);

        /// <summary>Degrees around Y of the forward direction (0 looks along +Z, 90 along +X).</summary>
        public double Yaw
        {
            get
            {
                var f = Forward;
                return Math.Atan2(f.X, f.Z) / Deg;
            }
        }

        /// <summary>Degrees of the forward direction below the horizon (Unity's pitch: positive looks down).</summary>
        public double Pitch => -Math.Asin(Math.Max(-1, Math.Min(1, Forward.Y))) / Deg;

        public static double Dot(Quat a, Quat b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;

        /// <summary>Degrees between two rotations.</summary>
        public static double Angle(Quat a, Quat b) => Math.Acos(Math.Min(1, Math.Abs(Dot(a, b)))) * 2 / Deg;

        /// <summary>Spherical interpolation, the short way around.</summary>
        public static Quat Slerp(Quat a, Quat b, double t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            double dot = Dot(a, b);
            if (dot < 0)
            {
                b = new Quat(-b.X, -b.Y, -b.Z, -b.W);
                dot = -dot;
            }
            if (dot > 0.9995)
                return new Quat(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t).Normalized;
            double theta = Math.Acos(dot), sin = Math.Sin(theta);
            double wa = Math.Sin((1 - t) * theta) / sin, wb = Math.Sin(t * theta) / sin;
            return new Quat(a.X * wa + b.X * wb, a.Y * wa + b.Y * wb, a.Z * wa + b.Z * wb, a.W * wa + b.W * wb);
        }

        /// <summary>Turns from a toward b by at most <paramref name="maxDegrees"/>.</summary>
        public static Quat RotateTowards(Quat a, Quat b, double maxDegrees)
        {
            double angle = Angle(a, b);
            return angle <= maxDegrees || angle < 1e-9 ? b : Slerp(a, b, maxDegrees / angle);
        }

        public bool Equals(Quat other) => X == other.X && Y == other.Y && Z == other.Z && W == other.W;
        public override bool Equals(object? obj) => obj is Quat q && Equals(q);
        public override int GetHashCode() => (X, Y, Z, W).GetHashCode();

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "(pitch {0:0.#}, yaw {1:0.#})", Pitch, Yaw);
    }
}
