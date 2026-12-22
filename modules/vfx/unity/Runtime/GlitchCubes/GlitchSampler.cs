#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Vfx
{
    /// <summary>
    /// Cuts a body into cubes: the cells of a grid that its surface goes through, as it is posed right now. Skinned
    /// meshes are baked in their current pose (no Read/Write needed); other meshes are read when they allow it, and
    /// stand in as their box when they don't.
    /// </summary>
    public static class GlitchSampler
    {
        /// <summary>Points tried per cell of surface: enough that few cells are missed.</summary>
        const float Density = 4f;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<Vector3> Vertices = new List<Vector3>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<int> Triangles = new List<int>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<long> Seen = new HashSet<long>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<Vector3> Cells = new List<Vector3>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Mesh? baked;

        /// <summary>True for a renderer cubes can be cut from: a skinned or plain mesh that is on and has some volume.</summary>
        public static bool CanSample(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) return false;
            var mesh = MeshOf(renderer);
            if (mesh == null || mesh.vertexCount < 3) return false;
            // Flat things (a health bar's quads, a label) are not part of the body.
            var size = mesh.bounds.size;
            return Mathf.Min(size.x, Mathf.Min(size.y, size.z)) > 1e-5f;
        }

        static Mesh? MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter)) return filter.sharedMesh;
            return null;
        }

        /// <summary>The space the renderers fill together; false when none can be sampled.</summary>
        public static bool TryGetBounds(IReadOnlyList<Renderer> renderers, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (!CanSample(renderers[i])) continue;
                if (any) bounds.Encapsulate(renderers[i].bounds);
                else bounds = renderers[i].bounds;
                any = true;
            }
            return any;
        }

        /// <summary>
        /// The middles of the cells (cubes of side <paramref name="cell"/>) the renderers' surface goes through, at most
        /// <paramref name="max"/> of them picked at random. The grid's rows start at <paramref name="floorY"/>, so the
        /// lowest cubes sit on the ground.
        /// </summary>
        public static Vector3[] Sample(IReadOnlyList<Renderer> renderers, float cell, int max, float floorY, int seed)
        {
            cell = Mathf.Max(0.001f, cell);
            Seen.Clear();
            Cells.Clear();
            int salt = seed;
            for (int i = 0; i < renderers.Count; i++)
            {
                var renderer = renderers[i];
                if (!CanSample(renderer)) continue;
                salt = unchecked(salt * 31 + 17);
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    if (baked == null) baked = new Mesh { name = "Strand Glitch Bake", hideFlags = HideFlags.HideAndDontSave };
                    skinned.BakeMesh(baked, true);
                    AddMesh(baked, skinned.transform.localToWorldMatrix, cell, floorY, salt);
                }
                else
                {
                    var mesh = MeshOf(renderer)!;
                    if (mesh.isReadable) AddMesh(mesh, renderer.transform.localToWorldMatrix, cell, floorY, salt);
                    else AddBox(mesh.bounds, renderer.transform.localToWorldMatrix, cell, floorY, salt);
                }
            }
            int count = Cells.Count;
            if (count > max && max > 0)
            {
                // Part of a shuffle: the first "max" end up a random pick of all of them.
                for (int i = 0; i < max; i++)
                {
                    int j = i + Mathf.Min(count - i - 1, Mathf.FloorToInt(GlitchBurst.Hash(seed, i) * (count - i)));
                    (Cells[i], Cells[j]) = (Cells[j], Cells[i]);
                }
                count = max;
            }
            var result = new Vector3[count];
            Cells.CopyTo(0, result, 0, count);
            Seen.Clear();
            Cells.Clear();
            Vertices.Clear();
            Triangles.Clear();
            return result;
        }

        static void AddMesh(Mesh mesh, Matrix4x4 toWorld, float cell, float floorY, int salt)
        {
            mesh.GetVertices(Vertices);
            for (int v = 0; v < Vertices.Count; v++) Vertices[v] = toWorld.MultiplyPoint3x4(Vertices[v]);
            int counter = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                mesh.GetTriangles(Triangles, sub);
                for (int t = 0; t + 2 < Triangles.Count; t += 3)
                    AddTriangle(Vertices[Triangles[t]], Vertices[Triangles[t + 1]], Vertices[Triangles[t + 2]], cell, floorY, salt, ref counter);
            }
        }

        /// <summary>A mesh that can't be read stands in as its box (in its own space, so it turns with the object).</summary>
        static void AddBox(Bounds box, Matrix4x4 toWorld, float cell, float floorY, int salt)
        {
            var min = box.min;
            var max = box.max;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = toWorld.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
            int counter = 0;
            void Face(int a, int b, int c, int d)
            {
                AddTriangle(corners[a], corners[b], corners[c], cell, floorY, salt, ref counter);
                AddTriangle(corners[b], corners[d], corners[c], cell, floorY, salt, ref counter);
            }
            Face(0, 1, 2, 3);
            Face(4, 5, 6, 7);
            Face(0, 1, 4, 5);
            Face(2, 3, 6, 7);
            Face(0, 2, 4, 6);
            Face(1, 3, 5, 7);
        }

        /// <summary>Scatters points over a triangle, as many as its area asks for, and keeps the cells they fall in.</summary>
        static void AddTriangle(Vector3 a, Vector3 b, Vector3 c, float cell, float floorY, int salt, ref int counter)
        {
            var ab = b - a;
            var ac = c - a;
            float area = Vector3.Cross(ab, ac).magnitude * 0.5f;
            if (area <= 0f || float.IsNaN(area)) return;
            float wanted = area / (cell * cell) * Density;
            int points = Mathf.FloorToInt(wanted);
            // A triangle smaller than a cell still gets its share: now and then, a point.
            if (GlitchBurst.Hash(salt, counter++) < wanted - points) points++;
            points = Mathf.Min(points, 20000);
            float inv = 1f / cell;
            for (int k = 0; k < points; k++)
            {
                float u = GlitchBurst.Hash(salt, counter++);
                float v = GlitchBurst.Hash(salt, counter++);
                if (u + v > 1f)
                {
                    u = 1f - u;
                    v = 1f - v;
                }
                var p = a + ab * u + ac * v;
                int ix = Mathf.FloorToInt(p.x * inv);
                int iy = Mathf.FloorToInt((p.y - floorY) * inv);
                int iz = Mathf.FloorToInt(p.z * inv);
                if (iy < 0) iy = 0;   // what dips under the ground counts as its lowest row
                long key = ((long)(ix & 0x1FFFFF) << 42) | ((long)(iy & 0x1FFFFF) << 21) | (long)(iz & 0x1FFFFF);
                if (!Seen.Add(key)) continue;
                Cells.Add(new Vector3((ix + 0.5f) * cell, floorY + (iy + 0.5f) * cell, (iz + 0.5f) * cell));
            }
        }
    }
}
