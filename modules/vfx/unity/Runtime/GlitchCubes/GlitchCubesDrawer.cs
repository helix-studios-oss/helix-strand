#nullable enable
using UnityEngine;
using UnityEngine.Rendering;

namespace Strand.Modules.Vfx
{
    /// <summary>
    /// Draws the cubes of a burst with GPU instancing: one mesh, one material, a few draw calls, no GameObjects. Each
    /// cube brings its own opacity; the colour is the same for all, so their order does not matter.
    /// </summary>
    public sealed class GlitchCubesDrawer
    {
        /// <summary>Cubes per draw call (instancing takes up to 1023).</summary>
        const int Batch = 500;
        const string ShaderName = "Strand/Glitch Cube";
        const string MaterialResource = "StrandGlitchCube";

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly int FadeId = Shader.PropertyToID("_Fade");
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly int ColorId = Shader.PropertyToID("_Color");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Mesh? cube;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Material? shared;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static bool warned;

        readonly Material? material;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Matrix4x4[] matrices = new Matrix4x4[Batch];
        readonly float[] fades = new float[Batch];

        /// <param name="custom">A material of your own (it must draw instanced). Null: the built-in translucent cube.</param>
        public GlitchCubesDrawer(Material? custom) => material = custom != null ? custom : Shared();

        /// <summary>The built-in material: translucent faces with brighter edges, lit by nothing.</summary>
        static Material? Shared()
        {
            if (shared != null) return shared;
            shared = Resources.Load<Material>(MaterialResource);
            if (shared == null)
            {
                var shader = Shader.Find(ShaderName);
                if (shader != null) shared = new Material(shader) { name = "Strand Glitch Cube", enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
            }
            if (shared == null && !warned)
            {
                warned = true;
                Debug.LogWarning("[Strand] Glitch Cubes: the shader '" + ShaderName + "' is missing, so the cubes can't be drawn. Reimport the Strand VFX package.");
            }
            return shared;
        }

        /// <summary>A cube of side 1 around its middle, with flat faces.</summary>
        static Mesh Cube()
        {
            if (cube != null) return cube;
            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var triangles = new int[36];
            var faces = new[]
            {
                (Vector3.right, Vector3.up, Vector3.forward), (Vector3.left, Vector3.up, Vector3.back),
                (Vector3.up, Vector3.forward, Vector3.right), (Vector3.down, Vector3.forward, Vector3.left),
                (Vector3.forward, Vector3.up, Vector3.left), (Vector3.back, Vector3.up, Vector3.right),
            };
            for (int f = 0; f < 6; f++)
            {
                var (normal, up, side) = faces[f];
                int v = f * 4;
                vertices[v] = (normal - up - side) * 0.5f;
                vertices[v + 1] = (normal + up - side) * 0.5f;
                vertices[v + 2] = (normal + up + side) * 0.5f;
                vertices[v + 3] = (normal - up + side) * 0.5f;
                for (int k = 0; k < 4; k++) normals[v + k] = normal;
                int t = f * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            cube = new Mesh { name = "Strand Glitch Cube", hideFlags = HideFlags.HideAndDontSave };
            cube.vertices = vertices;
            cube.normals = normals;
            cube.triangles = triangles;
            cube.bounds = new Bounds(Vector3.zero, Vector3.one);
            cube.UploadMeshData(true);
            return cube;
        }

        /// <summary>Draws the cubes a burst wrote, for this frame only. Camera null: every camera.</summary>
        public void Draw(GlitchBurst burst, Color color, Camera? camera, int layer)
        {
            if (material == null || burst.Visible == 0) return;
            var mesh = Cube();
            block.SetColor(ColorId, color);
            var parameters = new RenderParams(material)
            {
                matProps = block,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                layer = layer,
                worldBounds = burst.Bounds,
                camera = camera,
            };
            for (int start = 0; start < burst.Visible; start += Batch)
            {
                int count = Mathf.Min(Batch, burst.Visible - start);
                System.Array.Copy(burst.Matrices, start, matrices, 0, count);
                System.Array.Copy(burst.Alphas, start, fades, 0, count);
                // The arrays keep their full length: a property block can't change an array's size once set.
                block.SetFloatArray(FadeId, fades);
                Graphics.RenderMeshInstanced(parameters, mesh, 0, matrices, count);
            }
        }
    }
}
