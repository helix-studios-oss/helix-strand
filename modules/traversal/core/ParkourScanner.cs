using System;
using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// Fills an <see cref="ObstacleScan"/> with the engine's rays: the face in front (low rays; only a high one =
    /// something to slide under), its top, depth and the ground behind it, room to stand on top, a ledge on it,
    /// and an edge in front of the feet with a ledge under it.
    /// </summary>
    public static class ParkourScanner
    {
        static readonly double[] LowRays = { 0.3, 0.65 };
        static readonly double[] HighRays = { 1.0, 1.35, 1.7 };
        static readonly double[] EdgeProbes = { 0.2, 0.45, 0.7 };

        public static ObstacleScan Scan(IParkourWorld world, object character, Vec3 feet, Vec3 forward, ParkourSettings settings,
            double radius, double height, IEnumerable<Traversable> ledges)
        {
            var s = ObstacleScan.Empty;
            forward = forward.Flat;
            if (forward.Length < 1e-3) return s;
            forward = forward.Normalized;
            var r = settings.Rules;
            double reach = r.MaxDistance + r.RunningExtraReach + 0.25;

            ProbeHit front = default;
            if (Face(world, character, feet, forward, reach, LowRays, ref front)) s.Found = true;
            else if (Face(world, character, feet, forward, reach, HighRays, ref front))
            {
                s.Found = true;
                s.HighOnly = true;
            }

            if (s.Found)
            {
                var n = front.Normal.Flat;
                n = n.Length > 1e-3 ? n.Normalized : -forward;
                var inward = -n;
                s.Front = front.Point;
                s.Inward = inward;
                s.Facing = Vec3.Dot(inward, forward);
                s.Distance = Math.Max(0, Vec3.Dot((front.Point - feet).Flat, inward));
                s.Hint = front.Hint;
                if (!s.HighOnly) Above(ref s, world, character, feet, front, inward, settings, radius, height, ledges);
                else Under(ref s, world, character, feet, forward, front, inward, settings);
            }

            foreach (double ahead in EdgeProbes)
            {
                if (!EdgeWithin(world, character, feet, forward, radius + ahead, r, out double drop)) continue;
                s.EdgeAhead = true;
                s.DropHeight = drop;
                break;
            }
            if (s.EdgeAhead) s.DropLedge = FindLedge(ledges, feet + forward * (radius * 0.5), -forward, radius + 1, 0.6, 0.3);
            return s;
        }

        /// <summary>No ground <paramref name="distance"/> ahead of the feet (a drop of more than half a meter): an edge.</summary>
        public static bool EdgeWithin(IParkourWorld world, object character, Vec3 feet, Vec3 forward, double distance, ParkourRules r, out double drop)
        {
            drop = double.MaxValue;
            var probe = feet + forward * distance + Vec3.Up * 0.3;
            if (world.Cast(character, probe, -Vec3.Up, 0.8, out _)) return false;
            if (world.Cast(character, probe, -Vec3.Up, r.JumpDownMaxHeight + 1.3, out var below)) drop = feet.Y - below.Point.Y;
            return true;
        }

        /// <summary>
        /// The Hang traversable whose edge passes within <paramref name="maxDistance"/> (flat) and <paramref name="maxRise"/>
        /// (height) of a point, with its wall the way <paramref name="inward"/> points (dot at least <paramref name="minDot"/>).
        /// </summary>
        public static Traversable? FindLedge(IEnumerable<Traversable> ledges, Vec3 point, Vec3 inward, double maxDistance, double minDot, double maxRise)
        {
            Traversable? best = null;
            double bestDistance = double.MaxValue;
            foreach (var t in ledges)
            {
                if (t.Kind != TraversalKind.Hang) continue;
                if (Vec3.Dot(-t.Normal, inward) < minDot) continue;
                var dir = t.Direction;
                double along = Math.Max(0, Math.Min(t.Length, Vec3.Dot(point - t.A, dir)));
                var on = t.A + dir * along;
                if (Math.Abs(on.Y - point.Y) > maxRise) continue;
                double d = (on - point).Flat.Length;
                if (d > maxDistance || d >= bestDistance) continue;
                bestDistance = d;
                best = t;
            }
            return best;
        }

        static bool Face(IParkourWorld world, object character, Vec3 feet, Vec3 forward, double reach, double[] heights, ref ProbeHit front)
        {
            foreach (double h in heights)
            {
                if (!world.Cast(character, feet + Vec3.Up * h, forward, reach, out var hit)) continue;
                if (Math.Abs(hit.Normal.Y) > 0.5) continue; // a slope or a step's top, not a face
                front = hit;
                return true;
            }
            return false;
        }

        static void Above(ref ObstacleScan s, IParkourWorld world, object character, Vec3 feet, ProbeHit front, Vec3 inward,
            ParkourSettings settings, double radius, double height, IEnumerable<Traversable> ledges)
        {
            var r = settings.Rules;
            double topReach = r.LedgeMaxHeight + 0.4;
            var above = (front.Point + inward * 0.1).WithY(feet.Y + topReach);
            if (!world.Cast(character, above, -Vec3.Up, topReach - 0.05, out var top) || top.Normal.Y < 0.7 || top.Point.Y < feet.Y + 0.1) return;
            s.TopHeight = top.Point.Y - feet.Y;
            s.Top = top.Point;

            // Depth: a ray back toward the face from behind, just under the top.
            double probe = r.VaultOverMaxDepth + 0.5;
            var face = front.Point.WithY(Math.Max(feet.Y + 0.2, top.Point.Y - 0.15));
            if (world.Cast(character, face + inward * probe, -inward, probe, out var back)) s.Depth = Math.Max(0.05, probe - back.Distance);

            if (s.Depth < double.MaxValue)
            {
                var land = (face + inward * (s.Depth + settings.LandOffset)).WithY(top.Point.Y + 0.4);
                if (world.Cast(character, land, -Vec3.Up, s.TopHeight + r.MaxLandingDrop + 0.4, out var ground) && ground.Normal.Y > 0.6)
                {
                    s.LandingFound = true;
                    s.LandingHeight = ground.Point.Y - feet.Y;
                    s.Landing = ground.Point;
                }
            }
            s.RoomOnTop = world.Fits(character, top.Point + inward * (radius + 0.15), radius * 0.9, height);
            s.Ledge = FindLedge(ledges, top.Point, inward, 0.45, 0.7, 0.3);
        }

        static void Under(ref ObstacleScan s, IParkourWorld world, object character, Vec3 feet, Vec3 forward, ProbeHit front, Vec3 inward, ParkourSettings settings)
        {
            var r = settings.Rules;
            var under = (front.Point + inward * 0.1).WithY(feet.Y + 0.05);
            s.Clearance = world.Cast(character, under, Vec3.Up, r.SlideMaxClearance + 0.5, out var ceiling)
                ? ceiling.Point.Y - feet.Y
                : front.Point.Y - feet.Y;
            double run = s.Distance + settings.SlideLength;
            bool blocked = world.Cast(character, feet + Vec3.Up * 0.35, forward, run, out _);
            var exit = feet + forward * run;
            if (!blocked && world.Cast(character, exit + Vec3.Up * 0.6, -Vec3.Up, 1.4, out var ground))
            {
                s.ExitFound = true;
                s.SlideExit = ground.Point;
            }
        }
    }

    /// <summary>
    /// Parkour in a <see cref="SimpleCharacterWorld"/>: rays against its boxes and floor. For tests, servers and the
    /// MCP simulator.
    /// </summary>
    public sealed class SimpleParkourWorld : IParkourWorld
    {
        readonly SimpleCharacterWorld world;

        public SimpleParkourWorld(SimpleCharacterWorld world) => this.world = world;

        /// <summary>The characters that do parkour, with their settings.</summary>
        public Dictionary<object, ParkourSettings> Settings { get; } = new Dictionary<object, ParkourSettings>();

        /// <summary>Hints on boxes, by their place in <see cref="SimpleCharacterWorld.Boxes"/>.</summary>
        public Dictionary<int, SurfaceHint> Hints { get; } = new Dictionary<int, SurfaceHint>();

        public bool HasParkour(object character) => Settings.ContainsKey(character);

        public ParkourSettings SettingsOf(object character) => Settings.TryGetValue(character, out var s) ? s : new ParkourSettings();

        public bool Cast(object character, Vec3 origin, Vec3 direction, double length, out ProbeHit hit)
        {
            hit = default;
            var d = direction.Normalized;
            double best = length;
            bool found = false;
            for (int i = 0; i < world.Boxes.Count; i++)
            {
                var b = world.Boxes[i];
                if (!RayBox(origin, d, b.Min, b.Max, out double t, out var normal) || t > best) continue;
                best = t;
                hit = new ProbeHit { Point = origin + d * t, Normal = normal, Distance = t, Hint = Hints.TryGetValue(i, out var h) ? h : SurfaceHint.Auto };
                found = true;
            }
            if (world.Floor is double floor && d.Y < -1e-9 && origin.Y >= floor)
            {
                double t = (origin.Y - floor) / -d.Y;
                if (t <= best)
                {
                    hit = new ProbeHit { Point = origin + d * t, Normal = Vec3.Up, Distance = t };
                    found = true;
                }
            }
            return found;
        }

        public bool Fits(object character, Vec3 feet, double radius, double height)
        {
            foreach (var b in world.Boxes)
                if (feet.X + radius > b.Min.X && feet.X - radius < b.Max.X && feet.Z + radius > b.Min.Z && feet.Z - radius < b.Max.Z &&
                    feet.Y + height > b.Min.Y + 1e-6 && feet.Y + 0.05 < b.Max.Y - 1e-6)
                    return false;
            return true;
        }

        // Slab test; t >= 0 from outside the box.
        static bool RayBox(Vec3 o, Vec3 d, Vec3 min, Vec3 max, out double t, out Vec3 normal)
        {
            t = 0;
            normal = Vec3.Zero;
            double tmin = double.NegativeInfinity, tmax = double.PositiveInfinity;
            int axis = -1;
            double sign = 0;
            for (int a = 0; a < 3; a++)
            {
                double oa = a == 0 ? o.X : a == 1 ? o.Y : o.Z;
                double da = a == 0 ? d.X : a == 1 ? d.Y : d.Z;
                double lo = a == 0 ? min.X : a == 1 ? min.Y : min.Z;
                double hi = a == 0 ? max.X : a == 1 ? max.Y : max.Z;
                if (Math.Abs(da) < 1e-12)
                {
                    if (oa < lo || oa > hi) return false;
                    continue;
                }
                double t1 = (lo - oa) / da, t2 = (hi - oa) / da;
                double near = Math.Min(t1, t2), far = Math.Max(t1, t2);
                if (near > tmin)
                {
                    tmin = near;
                    axis = a;
                    sign = da > 0 ? -1 : 1;
                }
                tmax = Math.Min(tmax, far);
                if (tmin > tmax) return false;
            }
            if (axis < 0 || tmin < 0) return false; // starts inside: not a hit
            t = tmin;
            normal = axis == 0 ? new Vec3(sign, 0, 0) : axis == 1 ? new Vec3(0, sign, 0) : new Vec3(0, 0, sign);
            return true;
        }
    }
}
