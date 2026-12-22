#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Destruction
{
    /// <summary>
    /// The built-in look of the module: blood drops and bleeding stumps, dust and debris, the blast of an explosive, the
    /// caps that close a cut and the inside of broken things. Two shared particle systems emit everything.
    /// </summary>
    static class DestructionEffects
    {
        // Rebuilt when a scene unloads them; static fields reset with the domain.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static ParticleSystem? drops, puffs;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Material? dot;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Mesh? sphere;
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<Color, Material> capMaterials = new Dictionary<Color, Material>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<Material, Material> insides = new Dictionary<Material, Material>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<(Transform At, Vector3 Axis, float Until, Color Color)> bleeding = new List<(Transform, Vector3, float, Color)>();

        /// <summary>Drops that spray from <paramref name="point"/> along <paramref name="direction"/> and fall.</summary>
        public static void Spray(Vector3 point, Vector3 direction, int count, Color color, float speed = 2.6f, float spread = 0.55f, float size = 0.045f)
        {
            if (count <= 0) return;
            var ps = Drops();
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                p.position = point;
                p.velocity = (direction + Random.insideUnitSphere * spread).normalized * speed * Random.Range(0.35f, 1f);
                p.startColor = Color.Lerp(color, color * 0.6f, Random.value);
                p.startSize = size * Random.Range(0.5f, 1.5f);
                p.startLifetime = Random.Range(0.5f, 1.1f);
                ps.Emit(p, 1);
            }
        }

        /// <summary>A stump that keeps dripping for <paramref name="seconds"/>.</summary>
        public static void Bleed(Transform at, Vector3 localAxis, float seconds, Color color)
        {
            if (seconds > 0) bleeding.Add((at, localAxis, Time.time + seconds, color));
        }

        public static void StopBleeding(Transform at) => bleeding.RemoveAll(b => b.At == at);

        /// <summary>A cloud of dust and chips where something broke.</summary>
        public static void Dust(Vector3 center, float size, Color color)
        {
            var ps = Puffs();
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            int count = Mathf.Clamp(Mathf.RoundToInt(size * 26f), 8, 60);
            for (int i = 0; i < count; i++)
            {
                p.position = center + Random.insideUnitSphere * size * 0.4f;
                p.velocity = Random.insideUnitSphere * 1.6f + Vector3.up * 0.4f;
                p.startColor = new Color(color.r, color.g, color.b, 0.55f);
                p.startSize = Random.Range(0.25f, 0.6f) * Mathf.Clamp(size, 0.4f, 2f);
                p.startLifetime = Random.Range(0.7f, 1.4f);
                puffs!.Emit(p, 1);
            }
            Spray(center, Vector3.up, count / 2, color * 0.8f, 3f, 1f, 0.05f);
        }

        /// <summary>The fireball and smoke of an explosion.</summary>
        public static void Blast(Vector3 center, float radius)
        {
            var ps = Puffs();
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < 40; i++)
            {
                bool fire = i < 22;
                p.position = center + Random.insideUnitSphere * radius * 0.15f;
                p.velocity = Random.insideUnitSphere * radius * (fire ? 2.2f : 1.2f) + Vector3.up * (fire ? 1f : 1.8f);
                p.startColor = fire ? Color.Lerp(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.35f, 0.08f), Random.value) : new Color(0.18f, 0.17f, 0.16f, 0.7f);
                p.startSize = Random.Range(0.6f, 1.2f) * radius * (fire ? 0.45f : 0.7f);
                p.startLifetime = fire ? Random.Range(0.25f, 0.5f) : Random.Range(1.2f, 2.2f);
                ps.Emit(p, 1);
            }
            Spray(center, Vector3.up, 30, new Color(1f, 0.6f, 0.2f), radius * 2.2f, 1.2f, 0.06f);
        }

        /// <summary>Every frame: the bleeding stumps drip.</summary>
        public static void Tick()
        {
            float now = Time.time;
            for (int i = bleeding.Count - 1; i >= 0; i--)
            {
                var b = bleeding[i];
                if (b.At == null || now >= b.Until || !b.At.gameObject.activeInHierarchy)
                {
                    bleeding.RemoveAt(i);
                    continue;
                }
                if (Random.value > 0.55f) continue;
                Spray(b.At.position, b.At.TransformDirection(b.Axis), 1, b.Color, 1.4f, 0.35f, 0.035f);
            }
        }

        /// <summary>A unit sphere (the caps' shape).</summary>
        public static Mesh Sphere()
        {
            if (sphere != null) return sphere;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = go.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
            return sphere;
        }

        /// <summary>A plain material of a colour, for caps (made once per colour).</summary>
        public static Material Cap(Color color)
        {
            if (capMaterials.TryGetValue(color, out var m) && m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { name = "Strand Cut", color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.65f);
            capMaterials[color] = m;
            return m;
        }

        /// <summary>The inside of a broken thing: its own material, darker (made once per material).</summary>
        public static Material Inside(Material outside)
        {
            if (insides.TryGetValue(outside, out var m) && m != null) return m;
            m = new Material(outside) { name = outside.name + " (inside)" };
            var darker = outside.color * 0.62f;
            darker.a = 1;
            m.color = darker;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", darker);
            insides[outside] = m;
            return m;
        }

        /// <summary>Adds a closing cap (a flattened sphere across <paramref name="axis"/>) at a cut.</summary>
        public static GameObject AddCap(Transform parent, Vector3 at, Vector3 axis, float radius, Material material)
        {
            var cap = new GameObject("Cut");
            cap.transform.SetParent(parent, true);
            cap.transform.SetPositionAndRotation(at, Quaternion.LookRotation(axis));
            // The parent may be scaled (a bone of a scaled model): the cap's size is in world meters.
            var s = parent.lossyScale;
            cap.transform.localScale = new Vector3(2f * radius / Mathf.Max(1e-4f, Mathf.Abs(s.x)), 2f * radius / Mathf.Max(1e-4f, Mathf.Abs(s.y)),
                0.8f * radius / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
            cap.AddComponent<MeshFilter>().sharedMesh = Sphere();
            var r = cap.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            return cap;
        }

        static ParticleSystem Drops() => drops != null ? drops : drops = Particles("Strand Blood Drops", true);

        static ParticleSystem Puffs() => puffs != null ? puffs : puffs = Particles("Strand Dust", false);

        static ParticleSystem Particles(string name, bool falls)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = falls ? 1.2f : -0.04f;
            main.maxParticles = 3000;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            if (!falls)
            {
                var drag = ps.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.drag = 2.5f;
            }
            else
            {
                // Drops stop on the floor instead of falling through it.
                var collision = ps.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.World;
                collision.mode = ParticleSystemCollisionMode.Collision3D;
                collision.dampen = 1f;
                collision.bounce = 0f;
                collision.lifetimeLoss = 0f;
                collision.quality = ParticleSystemCollisionQuality.Low;
            }
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, falls ? AnimationCurve.Linear(0f, 1f, 1f, 0.6f) : AnimationCurve.Linear(0f, 0.5f, 1f, 1.5f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(falls ? 1f : 0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Dot();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static Material Dot()
        {
            if (dot != null) return dot;
            const int N = 32;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = new Vector2(x - N / 2f + 0.5f, y - N / 2f + 0.5f).magnitude / (N / 2f);
                    float a = Mathf.Clamp01((1f - d) * 2.2f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            dot = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit")) { name = "Strand Destruction Dot", mainTexture = tex };
            return dot;
        }
    }

    /// <summary>A piece that fell off (a limb, a chunk): it shrinks away after a while. Only so many stay at once.</summary>
    [AddComponentMenu("")]
    sealed class DestructionPiece : MonoBehaviour
    {
        /// <summary>The most pieces at once; the oldest go first.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static int Max = 80;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly LinkedList<DestructionPiece> all = new LinkedList<DestructionPiece>();

        /// <summary>A mesh made for this piece, destroyed with it.</summary>
        public Mesh? Mesh;

        float until = float.PositiveInfinity, fade = 0.45f;
        Vector3 size;
        LinkedListNode<DestructionPiece>? node;

        public static DestructionPiece On(GameObject go, float lifetime)
        {
            var piece = go.AddComponent<DestructionPiece>();
            piece.until = lifetime > 0 ? Time.time + lifetime : float.PositiveInfinity;
            piece.size = go.transform.localScale;
            piece.node = all.AddLast(piece);
            while (all.Count > Max && all.First != null)
            {
                var old = all.First.Value;
                all.RemoveFirst();
                old.node = null;
                if (old != null && old != piece) Destroy(old.gameObject);
            }
            return piece;
        }

        void Update()
        {
            float left = until - Time.time;
            if (left > fade) return;
            if (left <= 0f) { Destroy(gameObject); return; }
            transform.localScale = size * (left / fade);
        }

        void OnDestroy()
        {
            if (node != null) all.Remove(node);
            if (Mesh != null) Destroy(Mesh);
        }
    }
}
