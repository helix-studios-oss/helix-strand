#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Audio;
using Strand.Modules.Stats;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// The built-in look of shots, made in code so a gun needs no assets: a flash of light at the muzzle, smoke and
    /// the empty case, sparks, dust or blood where bullets land, bullet holes on walls and props, and a fireball for
    /// blasts. And the gun's sounds, in 3D on the Sound Effects channel.
    /// </summary>
    sealed class ShotEffects
    {
        const int MaxHoles = 64;
        // Meters a sound is heard at: full volume within the first, fading evenly to silence at the second.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Vector2 ShotRange = new Vector2(6f, 90f), HandlingRange = new Vector2(2f, 18f), ImpactRange = new Vector2(2f, 40f), BlastRange = new Vector2(8f, 120f);
        // Impacts and the gun's own clicks are quieter than its shots.
        const float HandlingVolume = 0.7f, ImpactVolume = 0.6f;
        // The new magazine goes in at this part of a reload: the Character module's reload (IK: Aim) puts it in then.
        const float ReloadEndAt = 0.66f;

        ParticleSystem? sparks, smoke;
        Material? glow, hole;
        Texture2D? dot;
        readonly Queue<GameObject> holes = new Queue<GameObject>();
        readonly Dictionary<StrandGun, ShotFade> flashes = new Dictionary<StrandGun, ShotFade>();
        readonly List<(float At, StrandGun Gun, Action<StrandGun> Run)> later = new List<(float, StrandGun, Action<StrandGun>)>();
        AudioClip? lastShot, lastImpact;
        float lastImpactAt = -1f;

        static void Sound(AudioClip? clip, Vector3 at, float volume, Vector2 range)
        {
            if (clip != null && volume > 0f) StrandAudio.Play(clip, "sfx", volume, Random.Range(0.95f, 1.05f), at, false, range.x, range.y);
        }

        /// <summary>One of the takes, not the one it played last: the same take twice in a row sounds like a machine.</summary>
        static AudioClip? Pick(AudioClip[] takes, ref AudioClip? last)
        {
            if (takes == null || takes.Length == 0) return null;
            int i = Random.Range(0, takes.Length);
            if (takes.Length > 1 && takes[i] == last) i = (i + 1) % takes.Length;
            return last = takes[i];
        }

        /// <summary>Runs something for a gun in a moment, unless the gun was put away meanwhile.</summary>
        void After(float seconds, StrandGun gun, Action<StrandGun> run)
        {
            if (seconds <= 0f) run(gun);
            else later.Add((Time.time + seconds, gun, run));
        }

        public void Tick()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                var (at, gun, run) = later[i];
                if (Time.time < at) continue;
                later.RemoveAt(i);
                if (gun != null && gun.isActiveAndEnabled) run(gun);
            }
        }

        /// <summary>The slide (or pump) goes back and forward, with its sound.</summary>
        static void Rack(StrandGun gun)
        {
            var part = gun.Slide;
            if (part == null) return;
            Sound(gun.SlideSound, part.position, gun.Volume * HandlingVolume, HandlingRange);
            var slide = part.TryGetComponent<ShotSlide>(out var made) ? made : part.gameObject.AddComponent<ShotSlide>();
            slide.Play(gun.transform, gun.SlideTravel, SlideSeconds(gun));
        }

        // Fast guns cycle within the time between two shots.
        static float SlideSeconds(StrandGun gun) => Mathf.Min(0.3f, 0.45f / Mathf.Max(0.01f, (float)gun.Settings.FireRate));

        public void Reload(StrandGun gun, float seconds)
        {
            Sound(gun.ReloadSound, gun.transform.position, gun.Volume * HandlingVolume, HandlingRange);
            if (gun.ReloadEndSound != null)
                After(seconds * ReloadEndAt, gun, g => Sound(g.ReloadEndSound, g.transform.position, g.Volume * HandlingVolume, HandlingRange));
            // The slide closes as the reload ends.
            if (gun.Slide != null) After(seconds - SlideSeconds(gun), gun, Rack);
        }

        public void Empty(StrandGun gun) => Sound(gun.EmptySound, gun.transform.position, gun.Volume * HandlingVolume, HandlingRange);

        public void Jam(StrandGun gun) => Sound(gun.JamSound, gun.transform.position, gun.Volume * HandlingVolume, HandlingRange);

        /// <summary>Clearing a jam: the rack's sound, and the Slide back and forth halfway.</summary>
        public void Unjam(StrandGun gun, float seconds)
        {
            Sound(gun.UnjamSound != null ? gun.UnjamSound : gun.SlideSound, gun.transform.position, gun.Volume * HandlingVolume, HandlingRange);
            if (gun.Slide != null) After(seconds * 0.5f, gun, Rack);
        }

        /// <summary>A quick reload: in time, the magazine goes home now; fumbled, the empty click.</summary>
        public void Quick(StrandGun gun, bool inTime) =>
            Sound(inTime ? gun.ReloadEndSound : gun.EmptySound, gun.transform.position, gun.Volume * HandlingVolume, HandlingRange);

        public void Flash(StrandGun gun)
        {
            Sound(Pick(gun.FireSounds, ref lastShot), gun.Muzzle.position, gun.Volume, ShotRange);
            // A stream pours: its look is its Stream Object or the built-in flame, not a flash and a case per shot.
            if (gun.Settings.Stream) return;
            if (gun.Slide != null) After(gun.SlideDelay, gun, Rack);
            // The empty case jumps out. Bullets only: a grenade keeps its case.
            if (gun.Casings != null && gun.Settings.ProjectileSpeed <= 0) gun.Casings.Emit(1);
            if (gun.MuzzleFlashPrefab != null)
            {
                var made = Object.Instantiate(gun.MuzzleFlashPrefab, gun.Muzzle.position, gun.Muzzle.rotation, gun.Muzzle);
                Object.Destroy(made, 2f);
                // Its lights flash with the shot instead of staying lit until it is removed.
                foreach (var light in made.GetComponentsInChildren<Light>())
                {
                    var fade = light.gameObject.AddComponent<ShotFade>();
                    fade.light = light;
                    fade.intensity = light.intensity;
                    fade.lightOnly = true;
                    fade.Show(0.06f);
                }
                return;
            }
            if (!gun.MuzzleFlash) return;
            if (!flashes.TryGetValue(gun, out var flash) || flash == null)
            {
                var go = new GameObject("Muzzle Flash");
                go.transform.SetParent(gun.Muzzle, false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 4f;
                light.color = gun.TracerColor;
                light.shadows = LightShadows.None;
                // Two crossed glowing quads: a star seen from any side.
                for (int i = 0; i < 2; i++)
                {
                    var quad = Quad("Flash", Glow(), go.transform);
                    quad.localRotation = Quaternion.Euler(0, i == 0 ? 0 : 90, 0);
                    quad.localScale = new Vector3(0.16f, 0.16f, 1f);
                    quad.localPosition = new Vector3(0, 0, 0.06f);
                }
                var face = Quad("Flash Front", Glow(), go.transform);
                face.localScale = new Vector3(0.12f, 0.12f, 1f);
                face.localRotation = Quaternion.Euler(0, 180, 0);
                flash = go.AddComponent<ShotFade>();
                flash.light = light;
                flash.intensity = 3f;
                flash.keep = true;
                flashes[gun] = flash;
            }
            flash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            flash.transform.localScale = Vector3.one * Random.Range(0.8f, 1.25f);
            flash.Show(0.05f);
            // A puff of smoke ahead of the muzzle.
            Burst(Particles(false), gun.Muzzle.position, gun.Muzzle.forward, 3, 1.6f, 0.3f, new Color(0.62f, 0.62f, 0.65f, 0.3f), 0.1f, 0.5f);
            // Without Casings, the case jumps out of the right side, a little ahead of the grip.
            // shortcut: a glowing dot, not a case that bounces; give the gun Casings for real ones.
            if (gun.Casings != null || gun.Settings.ProjectileSpeed > 0) return;
            var at = gun.transform.InverseTransformPoint(gun.Muzzle.position);
            at.z = Mathf.Min(at.z, 0.08f);
            Burst(Particles(true), gun.transform.TransformPoint(at), (gun.transform.right + gun.transform.up * 0.7f).normalized, 1, 3f, 0.2f, new Color(0.95f, 0.75f, 0.3f), 0.035f, 0.8f);
        }

        public void Impact(StrandGun? gun, Vector3 point, Vector3 normal, GameObject? on, float blast, string surface = "")
        {
            bool flesh = blast <= 0f && on != null && on.GetComponentInParent<StrandStats>() != null;
            // What it landed on, for its own look and sound (not for blasts, nor flesh).
            var type = blast > 0f || flesh ? null : StrandSurfaceType.Find(surface);
            // One sound for the pellets of a shot, which land together.
            if (gun != null && (blast > 0f || Time.time - lastImpactAt > 0.04f))
            {
                lastImpactAt = Time.time;
                bool own = type != null && type.ImpactSounds.Length > 0;
                Sound(Pick(own ? type!.ImpactSounds : gun.ImpactSounds, ref lastImpact), point,
                    gun.Volume * (blast > 0f ? 1f : ImpactVolume) * (own ? type!.Volume : 1f), blast > 0f ? BlastRange : ImpactRange);
            }
            bool holes = type == null || type.Holes;
            var holeMaterial = type != null && type.HoleMaterial != null ? type.HoleMaterial : gun != null ? gun.HoleMaterial : null;
            float holeSize = type != null ? type.HoleSize : 1f;
            var prefab = type != null && type.ImpactPrefab != null ? type.ImpactPrefab
                : gun == null ? null : flesh && gun.FleshImpactPrefab != null ? gun.FleshImpactPrefab : gun.ImpactPrefab;
            if (prefab != null)
            {
                var made = Object.Instantiate(prefab, point, normal.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(normal) : Quaternion.identity);
                Object.Destroy(made, 2f);
                // The hole outlasts the effect.
                if (blast <= 0f && !flesh && holes && (gun == null || gun.Impacts)) Hole(point, normal, on, holeMaterial, holeSize);
                return;
            }
            if (gun != null && !gun.Impacts) return;
            var falling = Particles(true);
            var floating = Particles(false);
            if (blast > 0f)
            {
                Burst(falling, point, Vector3.up, 30, 3f + blast * 2f, 0.9f, new Color(1f, 0.7f, 0.3f), 0.06f, 0.6f);
                Burst(floating, point, Vector3.up, 24, 1f + blast, 1f, new Color(1f, 0.5f, 0.15f), 0.5f, 0.35f);
                Burst(floating, point, Vector3.up, 16, 0.6f + blast * 0.4f, 1f, new Color(0.3f, 0.3f, 0.32f, 0.7f), 0.7f, 1.3f);
                var go = new GameObject("Blast Light");
                go.transform.position = point + Vector3.up * 0.3f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = blast * 3f + 2f;
                light.color = new Color(1f, 0.6f, 0.25f);
                var fade = go.AddComponent<ShotFade>();
                fade.light = light;
                fade.intensity = 8f;
                fade.Show(0.35f);
                return;
            }
            if (flesh)
            {
                Burst(falling, point, normal, 8, 1.2f, 0.7f, new Color(0.55f, 0.04f, 0.04f), 0.05f, 0.35f);
                return;
            }
            int sparks = Mathf.RoundToInt(7 * (type != null ? type.SparkAmount : 1f));
            if (sparks > 0) Burst(falling, point, normal, sparks, 4f, 0.5f, type != null ? type.Sparks : new Color(1f, 0.82f, 0.45f), 0.025f, 0.22f);
            Burst(floating, point, normal, type != null ? 6 : 4, 0.5f, 0.6f, type != null ? type.Dust : new Color(0.55f, 0.53f, 0.5f, 0.5f), 0.12f, 0.6f);
            if (holes) Hole(point, normal, on, holeMaterial, holeSize);
        }

        /// <summary>A stream's fire for one frame: flames from the muzzle that reach about its Range and burn out.</summary>
        public void Flame(StrandGun gun, GunSettings s, float dt)
        {
            var muzzle = gun.Muzzle;
            float reach = Mathf.Max(1f, (float)s.Range);
            // The smoke system's drag (3) stops a flame after about its speed / 3.
            float speed = reach * 3f;
            float spread = Mathf.Tan(Mathf.Max(1f, (float)s.Spread) * 0.5f * Mathf.Deg2Rad);
            var ps = Particles(false);
            flameDebt += 70f * dt;
            int n = Mathf.FloorToInt(flameDebt);
            flameDebt -= n;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < n; i++)
            {
                var dir = (muzzle.forward + Random.insideUnitSphere * spread).normalized;
                p.position = muzzle.position + dir * Random.Range(0f, 0.15f);
                p.velocity = dir * speed * Random.Range(0.75f, 1f);
                p.startColor = Color.Lerp(new Color(1f, 0.85f, 0.35f, 0.9f), new Color(1f, 0.35f, 0.08f, 0.8f), Random.value);
                p.startSize = Random.Range(0.12f, 0.3f);
                p.startLifetime = Random.Range(0.45f, 0.7f);
                ps.Emit(p, 1);
            }
            if (Random.value < 0.25f) Burst(ps, muzzle.position + muzzle.forward * reach * 0.8f, Vector3.up, 1, 0.8f, 0.4f, new Color(0.2f, 0.2f, 0.22f, 0.45f), 0.6f, 1.1f);
        }

        float flameDebt;

        void Hole(Vector3 point, Vector3 normal, GameObject? on, Material? material, float size = 1f)
        {
            if (normal.sqrMagnitude < 1e-6f) return;
            var quad = Quad("Bullet Hole", material != null ? material : Hole(), null);
            quad.SetPositionAndRotation(point + normal * 0.004f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
            quad.localScale = Vector3.one * Random.Range(0.05f, 0.08f) * size;
            // It moves with what it is on (a swinging plate): that object, or its rigidbody when the object is scaled
            // unevenly and would stretch it.
            var parent = on != null ? on.transform : null;
            if (parent != null && !IsUniform(parent.lossyScale))
            {
                var body = parent.GetComponentInParent<Rigidbody>();
                parent = body != null && IsUniform(body.transform.lossyScale) ? body.transform : null;
            }
            if (parent != null) quad.SetParent(parent, true);
            holes.Enqueue(quad.gameObject);
            while (holes.Count > MaxHoles)
            {
                var old = holes.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }

        static bool IsUniform(Vector3 s) => Mathf.Abs(s.x - s.y) < 0.01f * Mathf.Abs(s.x) + 1e-4f && Mathf.Abs(s.x - s.z) < 0.01f * Mathf.Abs(s.x) + 1e-4f;

        static void Burst(ParticleSystem ps, Vector3 point, Vector3 normal, int count, float speed, float spread, Color color, float size, float life)
        {
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                var dir = (normal + Random.insideUnitSphere * spread).normalized;
                p.position = point + normal * 0.02f;
                p.velocity = dir * speed * Random.Range(0.4f, 1f);
                p.startColor = color;
                p.startSize = size * Random.Range(0.6f, 1.4f);
                p.startLifetime = life * Random.Range(0.6f, 1.2f);
                ps.Emit(p, 1);
            }
        }

        /// <summary>One system for sparks and blood (they fall), one for smoke, dust and fire (they drift and slow down).</summary>
        ParticleSystem Particles(bool falls)
        {
            var made = falls ? sparks : smoke;
            if (made != null) return made;
            var go = new GameObject(falls ? "Strand Shot Sparks" : "Strand Shot Smoke");
            made = go.AddComponent<ParticleSystem>();
            if (falls) sparks = made; else smoke = made;
            made.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = made.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = falls ? 1f : -0.05f;
            if (!falls)
            {
                var drag = made.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.drag = 3f;
            }
            main.maxParticles = 2000;
            var emission = made.emission;
            emission.rateOverTime = 0f;
            var shape = made.shape;
            shape.enabled = false;
            var size = made.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, falls ? AnimationCurve.Linear(0f, 1f, 1f, 0.2f) : AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            var colour = made.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Glow();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            made.Play();
            return made;
        }

        static Transform Quad(string name, Material material, Transform? parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (parent != null) go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>A soft round dot: white in the middle, clear at the edge.</summary>
        Texture2D Dot()
        {
            if (dot != null) return dot;
            const int N = 32;
            dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Shot Dot", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = new Vector2(x - N / 2f + 0.5f, y - N / 2f + 0.5f).magnitude / (N / 2f);
                float a = Mathf.Clamp01(1f - d);
                dot.SetPixel(x, y, new Color(1, 1, 1, a * a));
            }
            dot.Apply();
            return dot;
        }

        Material Glow()
        {
            if (glow != null) return glow;
            glow = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit")) { name = "Shot Glow", mainTexture = Dot() };
            glow.color = new Color(1f, 0.85f, 0.55f);
            return glow;
        }

        Material Hole()
        {
            if (hole != null) return hole;
            hole = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit")) { name = "Bullet Hole", mainTexture = Dot() };
            hole.color = new Color(0.05f, 0.05f, 0.06f, 0.9f);
            return hole;
        }
    }

    /// <summary>Moves a gun's slide (or pump) back along the barrel and forward again.</summary>
    [AddComponentMenu("")]
    sealed class ShotSlide : MonoBehaviour
    {
        Transform gun = null!;
        Vector3 rest;
        float travel, seconds, start;

        void Awake() => rest = transform.localPosition;

        public void Play(Transform gun, float travel, float seconds)
        {
            this.gun = gun;
            this.travel = travel;
            this.seconds = Mathf.Max(0.01f, seconds);
            start = Time.time;
            enabled = true;
        }

        void Update()
        {
            float t = (Time.time - start) / seconds;
            // Back fast, forward a little slower.
            float back = t >= 1f ? 0f : t < 0.4f ? t / 0.4f : (1f - t) / 0.6f;
            var along = -gun.forward * (travel * Mathf.SmoothStep(0f, 1f, back));
            transform.localPosition = rest + (transform.parent != null ? transform.parent.InverseTransformVector(along) : along);
            if (t >= 1f) enabled = false;
        }
    }

    /// <summary>Shows a flash for a moment and fades its light; a kept one hides, a light only one turns its light off, the others are destroyed.</summary>
    [AddComponentMenu("")]
    sealed class ShotFade : MonoBehaviour
    {
        public Light? light;
        public float intensity = 3f;
        public bool keep, lightOnly;
        float start, seconds;

        public void Show(float duration)
        {
            start = Time.time;
            seconds = Mathf.Max(0.01f, duration);
            gameObject.SetActive(true);
            if (light != null) light.intensity = intensity;
        }

        void Update()
        {
            float t = (Time.time - start) / seconds;
            if (light != null) light.intensity = intensity * Mathf.Clamp01(1f - t);
            if (t < 1f) return;
            if (lightOnly)
            {
                if (light != null) light.enabled = false;
                enabled = false;
            }
            else if (keep) gameObject.SetActive(false);
            else Destroy(gameObject);
        }
    }
}
