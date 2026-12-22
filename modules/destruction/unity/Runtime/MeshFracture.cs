#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Destruction
{
    /// <summary>A mesh broken into chunks: shared by every object made of that mesh, so breaking costs nothing.</summary>
    sealed class Fracture
    {
        /// <summary>Each chunk, centred on its middle.</summary>
        public readonly Mesh[] Meshes;
        /// <summary>Where each chunk's middle is, in the source's space.</summary>
        public readonly Vector3[] Middles;
        public readonly float[] Volumes;
        /// <summary>Each chunk's corners, in the source's space.</summary>
        public readonly Vector3[][] Points;
        /// <summary>The chunks each one touches.</summary>
        public readonly int[][] Neighbours;

        public Fracture(Mesh[] meshes, Vector3[] middles, float[] volumes, Vector3[][] points, int[][] neighbours)
        {
            Meshes = meshes;
            Middles = middles;
            Volumes = volumes;
            Points = points;
            Neighbours = neighbours;
        }

        public int Count => Meshes.Length;

        public bool Alive
        {
            get
            {
                foreach (var m in Meshes) if (m == null) return false;
                return true;
            }
        }
    }

    /// <summary>
    /// Breaks a mesh into chunks by cutting it again and again with random planes (the biggest chunk first, across its
    /// longest side), or in two along one plane (a blade). Every cut is closed with a cap on both sides, in an extra
    /// submesh: the inside. Caps are fans around the cut's middle, right for convex shapes (crates, barrels, pillars,
    /// rocks) and close enough for most others. Chunks are kept per mesh, two ways of breaking each.
    /// </summary>
    static class MeshFracture
    {
        struct V
        {
            public Vector3 P, N;
            public Vector2 U;

            public static V Lerp(V a, V b, float t) =>
                new V { P = Vector3.Lerp(a.P, b.P, t), N = Vector3.Lerp(a.N, b.N, t).normalized, U = Vector2.Lerp(a.U, b.U, t) };
        }

        /// <summary>Triangles as plain vertex triples, per submesh (the last one is the inside), and the cuts around it.</summary>
        sealed class Chunk
        {
            public readonly List<V>[] Subs;
            // A point is in the chunk when it is behind every one of these (and in the source).
            public readonly List<Plane> Sides = new List<Plane>();
            public Bounds Bounds;

            public Chunk(int subs)
            {
                Subs = new List<V>[subs];
                for (int i = 0; i < subs; i++) Subs[i] = new List<V>();
            }

            public bool Empty
            {
                get
                {
                    foreach (var s in Subs) if (s.Count > 0) return false;
                    return true;
                }
            }

            public void Measure()
            {
                bool first = true;
                foreach (var s in Subs)
                    foreach (var v in s)
                    {
                        if (first) { Bounds = new Bounds(v.P, Vector3.zero); first = false; }
                        else Bounds.Encapsulate(v.P);
                    }
            }

            public float Volume => Mathf.Max(1e-6f, Bounds.size.x) * Mathf.Max(1e-6f, Bounds.size.y) * Mathf.Max(1e-6f, Bounds.size.z);

            public bool Holds(Vector3 p, float slack)
            {
                foreach (var side in Sides) if (side.GetDistanceToPoint(p) > slack) return false;
                return true;
            }
        }

        const int Variants = 2;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<(Mesh, int, Vector3Int), List<Fracture>> kept = new Dictionary<(Mesh, int, Vector3Int), List<Fracture>>();

        /// <summary>
        /// The chunks of <paramref name="source"/> in about <paramref name="count"/> pieces, shown at <paramref name="scale"/>
        /// (a plank wall is cut across its length, not its thickness): one of the ways kept for it.
        /// </summary>
        public static Fracture Get(Mesh source, int count, Vector3 scale)
        {
            var list = Kept(source, count, ref scale);
            if (list.Count < Variants) list.Add(Make(source, count, scale));
            return list[Random.Range(0, list.Count)];
        }

        /// <summary>Breaks it ahead of time (when a level loads), so the first hit doesn't stall.</summary>
        public static void Warm(Mesh source, int count, Vector3 scale)
        {
            var list = Kept(source, count, ref scale);
            while (list.Count < Variants) list.Add(Make(source, count, scale));
        }

        /// <summary>The ways kept for a mesh; objects of about the same proportions share them (the scale is rounded so).</summary>
        static List<Fracture> Kept(Mesh source, int count, ref Vector3 scale)
        {
            var size = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            float most = Mathf.Max(1e-6f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            var key = Vector3Int.Max(Vector3Int.one, Vector3Int.RoundToInt(size / most * 20f));
            scale = (Vector3)key / 20f;
            if (!kept.TryGetValue((source, count, key), out var list)) kept.Add((source, count, key), list = new List<Fracture>());
            list.RemoveAll(f => !f.Alive);
            return list;
        }

        // Every play starts with none: meshes made in another play are gone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            foreach (var list in kept.Values)
                foreach (var f in list)
                    foreach (var m in f.Meshes)
                        if (m != null) Object.Destroy(m);
            kept.Clear();
        }

        static Fracture Make(Mesh source, int count, Vector3 scale)
        {
            var whole = Whole(source);
            var chunks = new List<Chunk> { whole };
            // Chosen as it is seen (scaled): the biggest chunk, across its longest side.
            float Seen(Chunk c)
            {
                var s = Vector3.Scale(c.Bounds.size, scale);
                return Mathf.Max(1e-6f, s.x) * Mathf.Max(1e-6f, s.y) * Mathf.Max(1e-6f, s.z);
            }
            for (int tries = count * 6; chunks.Count < count && tries > 0; tries--)
            {
                int at = 0;
                for (int i = 1; i < chunks.Count; i++) if (Seen(chunks[i]) > Seen(chunks[at])) at = i;
                var c = chunks[at];
                var size = Vector3.Scale(c.Bounds.size, scale);
                var longest = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
                // A plane seen with normal n is, in the mesh's own space, the one with normal scale × n.
                var normal = Vector3.Scale((longest + Random.insideUnitSphere * 0.75f).normalized, scale).normalized;
                var point = c.Bounds.center + Vector3.Scale(Random.insideUnitSphere * 0.25f, c.Bounds.size);
                if (!Cut(c, new Plane(normal, point), out var front, out var back)) continue;
                chunks[at] = front;
                chunks.Add(back);
            }

            int n = chunks.Count;
            var meshes = new Mesh[n];
            var middles = new Vector3[n];
            var volumes = new float[n];
            var points = new Vector3[n][];
            for (int i = 0; i < n; i++)
            {
                meshes[i] = ToMesh(chunks[i], source.name);
                middles[i] = chunks[i].Bounds.center;
                volumes[i] = chunks[i].Volume;
                var corners = new HashSet<Vector3>();
                foreach (var s in chunks[i].Subs) foreach (var v in s) corners.Add(v.P);
                points[i] = new Vector3[corners.Count];
                corners.CopyTo(points[i]);
            }

            // Touching: a corner of one lies in the other (both sit in the source, so only the cuts can keep them apart).
            float slack = Mathf.Max(1e-4f, whole.Bounds.size.magnitude * 2e-3f);
            var touching = new List<int>[n];
            for (int i = 0; i < n; i++) touching[i] = new List<int>();
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var bi = chunks[i].Bounds;
                    bi.Expand(slack * 2f);
                    if (!bi.Intersects(chunks[j].Bounds)) continue;
                    bool touch = false;
                    foreach (var p in points[i]) if (chunks[j].Holds(p, slack)) { touch = true; break; }
                    if (!touch) foreach (var p in points[j]) if (chunks[i].Holds(p, slack)) { touch = true; break; }
                    if (!touch) continue;
                    touching[i].Add(j);
                    touching[j].Add(i);
                }
            var neighbours = new int[n][];
            for (int i = 0; i < n; i++) neighbours[i] = touching[i].ToArray();
            return new Fracture(meshes, middles, volumes, points, neighbours);
        }

        /// <summary>
        /// <paramref name="source"/> cut in two along <paramref name="plane"/> (in its own space): each half centred on its
        /// middle (returned too). Just the whole mesh when the plane misses it. The meshes are new: destroy them with the halves.
        /// </summary>
        public static List<(Mesh Mesh, Vector3 Middle, float Volume)> Halves(Mesh source, Plane plane)
        {
            var whole = Whole(source);
            var halves = new List<(Mesh, Vector3, float)>();
            if (Cut(whole, plane, out var front, out var back))
                foreach (var c in new[] { front, back }) halves.Add((ToMesh(c, source.name), c.Bounds.center, c.Volume));
            else halves.Add((ToMesh(whole, source.name), whole.Bounds.center, whole.Volume));
            return halves;
        }

        static Chunk Whole(Mesh source)
        {
            var whole = new Chunk(source.subMeshCount + 1);
            var vertices = source.vertices;
            var normals = source.normals;
            var uv = source.uv;
            for (int s = 0; s < source.subMeshCount; s++)
                foreach (int i in source.GetTriangles(s))
                    whole.Subs[s].Add(new V
                    {
                        P = vertices[i],
                        N = i < normals.Length ? normals[i] : Vector3.up,
                        U = i < uv.Length ? uv[i] : Vector2.zero,
                    });
            whole.Measure();
            return whole;
        }

        static bool Cut(Chunk chunk, Plane plane, out Chunk front, out Chunk back)
        {
            int subs = chunk.Subs.Length;
            front = new Chunk(subs);
            back = new Chunk(subs);
            var rim = new List<Vector3>();
            for (int s = 0; s < subs; s++)
            {
                var list = chunk.Subs[s];
                for (int t = 0; t + 2 < list.Count; t += 3)
                {
                    V a = list[t], b = list[t + 1], c = list[t + 2];
                    float da = plane.GetDistanceToPoint(a.P), db = plane.GetDistanceToPoint(b.P), dc = plane.GetDistanceToPoint(c.P);
                    bool fa = da >= 0f, fb = db >= 0f, fc = dc >= 0f;
                    if (fa == fb && fb == fc)
                    {
                        var into = (fa ? front : back).Subs[s];
                        into.Add(a);
                        into.Add(b);
                        into.Add(c);
                        continue;
                    }
                    // The corner alone on its side first, keeping the winding.
                    V l, x, y;
                    float dl, dx, dy;
                    bool lf;
                    if (fa != fb && fa != fc) { l = a; x = b; y = c; dl = da; dx = db; dy = dc; lf = fa; }
                    else if (fb != fa && fb != fc) { l = b; x = c; y = a; dl = db; dx = dc; dy = da; lf = fb; }
                    else { l = c; x = a; y = b; dl = dc; dx = da; dy = db; lf = fc; }
                    var lx = V.Lerp(l, x, dl / (dl - dx));
                    var ly = V.Lerp(l, y, dl / (dl - dy));
                    var lone = (lf ? front : back).Subs[s];
                    var other = (lf ? back : front).Subs[s];
                    lone.Add(l); lone.Add(lx); lone.Add(ly);
                    other.Add(lx); other.Add(x); other.Add(y);
                    other.Add(lx); other.Add(y); other.Add(ly);
                    rim.Add(lx.P);
                    rim.Add(ly.P);
                }
            }
            if (front.Empty || back.Empty) return false;
            // The front's cut looks toward the back, and the back's toward the front.
            Cap(front, rim, -plane.normal);
            Cap(back, rim, plane.normal);
            front.Sides.AddRange(chunk.Sides);
            front.Sides.Add(plane.flipped);
            back.Sides.AddRange(chunk.Sides);
            back.Sides.Add(plane);
            front.Measure();
            back.Measure();
            return true;
        }

        static void Cap(Chunk chunk, List<Vector3> rim, Vector3 normal)
        {
            var points = new List<Vector3>();
            foreach (var p in rim)
            {
                bool known = false;
                foreach (var q in points) if ((p - q).sqrMagnitude < 1e-8f) { known = true; break; }
                if (!known) points.Add(p);
            }
            if (points.Count < 3) return;
            var middle = Vector3.zero;
            foreach (var p in points) middle += p;
            middle /= points.Count;
            var u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var w = Vector3.Cross(normal, u);
            points.Sort((p, q) => Mathf.Atan2(Vector3.Dot(p - middle, w), Vector3.Dot(p - middle, u))
                .CompareTo(Mathf.Atan2(Vector3.Dot(q - middle, w), Vector3.Dot(q - middle, u))));
            var inside = chunk.Subs[chunk.Subs.Length - 1];
            V At(Vector3 p) => new V { P = p, N = normal, U = new Vector2(Vector3.Dot(p - middle, u), Vector3.Dot(p - middle, w)) };
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                var q = points[(i + 1) % points.Count];
                if (Vector3.Dot(Vector3.Cross(p - middle, q - middle), normal) < 0f) (p, q) = (q, p);
                inside.Add(At(middle));
                inside.Add(At(p));
                inside.Add(At(q));
            }
        }

        static Mesh ToMesh(Chunk chunk, string name)
        {
            var middle = chunk.Bounds.center;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>[chunk.Subs.Length];
            for (int s = 0; s < chunk.Subs.Length; s++)
            {
                indices[s] = new List<int>(chunk.Subs[s].Count);
                foreach (var v in chunk.Subs[s])
                {
                    indices[s].Add(positions.Count);
                    positions.Add(v.P - middle);
                    normals.Add(v.N);
                    uvs.Add(v.U);
                }
            }
            var mesh = new Mesh { name = name + " (piece)" };
            if (positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = indices.Length;
            for (int s = 0; s < indices.Length; s++) mesh.SetTriangles(indices[s], s, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
