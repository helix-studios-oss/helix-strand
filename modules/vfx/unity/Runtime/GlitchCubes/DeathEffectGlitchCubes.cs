#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Vfx
{
    /// <summary>
    /// The body is cut into small translucent cubes on a grid. For a moment they keep its shape, torn sideways in bands
    /// like a broken video signal; then they burst, jump in jerks, fall, bounce on the floor and go out one by one
    /// with a last bright blink, like sparks.
    /// </summary>
    [Serializable]
    [StrandType("Glitch Cubes", Icon = "boxes", Order = 0,
        Description = "The body breaks into small translucent cubes that jump like a retro glitch, fall, bounce on the floor and go out like sparks.")]
    public sealed class DeathEffectGlitchCubes : DeathEffectType
    {
        public GlitchCubesLook cubes = new GlitchCubesLook();
        public GlitchCubesBurst burst = new GlitchCubesBurst();
        public GlitchCubesGlitch glitch = new GlitchCubesGlitch();
        public GlitchCubesFall fall = new GlitchCubesFall();
        public GlitchCubesFade fade = new GlitchCubesFade();

        public override DeathEffectRun? Begin(DeathEffectSource source) => GlitchCubesRun.Begin(this, source);
    }

    /// <summary>How the cubes look.</summary>
    [Serializable]
    [StrandSection(Icon = "boxes", Title = "Cubes")]
    public sealed class GlitchCubesLook
    {
        [Tooltip("Side of a cube, in meters. The body is cut on a grid of this size: smaller cubes follow its shape better.")]
        [Min(0.005f)] public float size = 0.03f;

        [Tooltip("The most cubes at once. A body that needs more keeps this many, picked at random.")]
        [Range(50, 8000)] public int max = 2000;

        [Tooltip("Colour of the cubes. Raise its intensity to make them glow with Bloom.")]
        [ColorUsage(false, true)] public Color color = Color.white;

        [Tooltip("How solid the faces are. The edges are always a little brighter.")]
        [Range(0f, 1f)] public float opacity = 0.25f;

        [Tooltip("Optional: your own material for the cubes (it must have GPU Instancing on). Empty: the built-in translucent cube.")]
        public Material? material;
    }

    /// <summary>How the body breaks.</summary>
    [Serializable]
    [StrandSection(Icon = "zap", Title = "Burst")]
    public sealed class GlitchCubesBurst
    {
        [Tooltip("How hard the cubes fly out and up. 1 scatters them about a meter around.")]
        [Min(0f)] public float force = 1f;

        [Tooltip("Seconds the body stays whole as a trembling silhouette of cubes before the first one lets go.")]
        [Min(0f)] public float hold = 0.26f;

        [Tooltip("Seconds over which the cubes let go, band by band. 0: all at once.")]
        [Min(0f)] public float spread = 0.34f;
    }

    /// <summary>How broken it moves.</summary>
    [Serializable]
    [StrandSection(Icon = "activity", Title = "Glitch")]
    public sealed class GlitchCubesGlitch
    {
        [Tooltip("0: the cubes move smoothly. 1: they move in jerks a few times per second, snapped to a grid, with sudden jumps that leave a faint copy behind, and the silhouette tears sideways before it breaks.")]
        [Range(0f, 1f)] public float amount = 0.25f;
    }

    /// <summary>How the cubes fall.</summary>
    [Serializable]
    [StrandSection(Icon = "arrow-down-to-line", Title = "Fall")]
    public sealed class GlitchCubesFall
    {
        [Tooltip("Times the usual gravity (9.81 m/s²). Less: they float down.")]
        [Min(0f)] public float gravity = 1.6f;

        [Tooltip("How much speed a cube keeps when it hits the floor. 0: it stays where it lands.")]
        [Range(0f, 1f)] public float bounce = 0.8f;

        [Tooltip("The layers the cubes land on. The floor is looked for under the body and under each cube; the body's own colliders never count.")]
        public LayerMask floor = Physics.DefaultRaycastLayers;
    }

    /// <summary>How the cubes go out.</summary>
    [Serializable]
    [StrandSection(Icon = "timer", Title = "Fade")]
    public sealed class GlitchCubesFade
    {
        [Tooltip("Seconds the longest-lived cube lasts after it lets go. Each one lasts between half of this and all of it, shrinks and flickers near the end, and goes out with a bright blink.")]
        [Min(0.1f)] public float life = 2f;
    }

    /// <summary>A Glitch Cubes effect while it plays: the burst and what draws it.</summary>
    sealed class GlitchCubesRun : DeathEffectRun
    {
        readonly GlitchBurst burst;
        readonly GlitchCubesDrawer drawer;
        readonly Color color;

        GlitchCubesRun(GlitchBurst burst, GlitchCubesDrawer drawer, Color color)
        {
            this.burst = burst;
            this.drawer = drawer;
            this.color = color;
        }

        public static GlitchCubesRun? Begin(DeathEffectGlitchCubes settings, DeathEffectSource source)
        {
            if (!GlitchSampler.TryGetBounds(source.Renderers, out var bounds)) return null;
            int floorLayers = settings.fall.floor.value;
            float floorY = FloorUnder(bounds, floorLayers, source.Body.transform);
            float size = Mathf.Max(0.005f, settings.cubes.size);
            var points = GlitchSampler.Sample(source.Renderers, size, Mathf.Max(1, settings.cubes.max), floorY, source.Seed);
            if (points.Length == 0) return null;
            var burst = new GlitchBurst(points, new GlitchBurstSettings
            {
                Size = size,
                Force = Mathf.Max(0f, settings.burst.force),
                Hold = Mathf.Max(0f, settings.burst.hold),
                Spread = Mathf.Max(0f, settings.burst.spread),
                Glitch = settings.glitch.amount,
                Gravity = Mathf.Max(0f, settings.fall.gravity),
                Bounce = Mathf.Clamp01(settings.fall.bounce),
                Life = settings.fade.life,
                Opacity = settings.cubes.opacity,
                FloorY = floorY,
                FloorLayers = floorLayers,
            }, source.Seed, source.Body.transform);
            return new GlitchCubesRun(burst, new GlitchCubesDrawer(settings.cubes.material), settings.cubes.color);
        }

        /// <summary>
        /// The ground under the body: the first thing below its middle that is not part of it, no lower than a little
        /// under its feet. Nothing there (a fall into the void): its lowest point.
        /// </summary>
        static float FloorUnder(Bounds bounds, int layers, Transform body)
        {
            float feet = bounds.min.y;
            if (layers == 0) return feet;
            var hits = Physics.RaycastAll(bounds.center, Vector3.down, bounds.extents.y + 0.75f, layers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(body)) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            return float.IsNegativeInfinity(best) ? feet : best;
        }

        public override float Duration => burst.Duration;
        public override float Time => burst.Time;
        public override void Advance(float seconds) => burst.Advance(seconds);
        public override string Status => $"{burst.Count} cubes, {burst.Visible} drawn, {burst.Time:0.0} / {burst.Duration:0.0} s";

        public override void Draw(Camera? camera, int layer)
        {
            // Bands tear along the view's right, so the tearing reads from wherever it is seen.
            var view = camera != null ? camera : Camera.main;
            var right = new Vector2(1f, 0f);
            if (view != null)
            {
                var r = view.transform.right;
                var flat = new Vector2(r.x, r.z);
                if (flat.sqrMagnitude > 1e-6f) right = flat.normalized;
            }
            burst.Write(right);
            drawer.Draw(burst, color, camera, layer);
        }
    }
}
