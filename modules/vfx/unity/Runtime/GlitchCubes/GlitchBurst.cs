#nullable enable
using UnityEngine;

namespace Strand.Modules.Vfx
{
    /// <summary>The numbers a burst of cubes runs with, read once when it starts.</summary>
    public struct GlitchBurstSettings
    {
        /// <summary>Side of a cube, meters.</summary>
        public float Size;
        public float Force;
        /// <summary>Seconds the cubes hold the body's shape before the first one lets go.</summary>
        public float Hold;
        /// <summary>Seconds over which the cubes let go.</summary>
        public float Spread;
        /// <summary>0 smooth, 1 all in jerks.</summary>
        public float Glitch;
        /// <summary>Times 9.81 m/s².</summary>
        public float Gravity;
        public float Bounce;
        /// <summary>Seconds the longest-lived cube lasts after it lets go.</summary>
        public float Life;
        public float Opacity;
        /// <summary>Height of the ground under the body.</summary>
        public float FloorY;
        /// <summary>The layers cubes land on. 0: only the flat ground at <see cref="FloorY"/>.</summary>
        public int FloorLayers;
    }

    /// <summary>
    /// The cubes of a Glitch Cubes death effect: where each one is, how it flies, bounces and goes out. The physics run
    /// in small fixed steps; what is shown only changes a few times per second per cube, snapped to a grid, which is
    /// what makes it read as a glitch. The same numbers always give the same burst.
    /// </summary>
    public sealed class GlitchBurst
    {
        const float Step = 1f / 120f;
        /// <summary>Height of the bands that tear sideways before the burst, meters.</summary>
        const float Band = 0.11f;
        const int Prime = 7919;

        readonly GlitchBurstSettings s;
        readonly int n;
        readonly int seed;
        readonly Transform? body;

        // what each cube is
        readonly Vector3[] origin;
        readonly int[] band;
        readonly float[] release;
        readonly float[] life;
        readonly float[] size;
        readonly float[] phase;
        readonly Vector3[] axis;

        // how it moves
        readonly Vector3[] position;
        readonly Vector3[] velocity;
        readonly float[] spin;
        readonly float[] angle;
        readonly float[] floor;
        readonly Vector3[] checkedAt;
        readonly bool[] rest;
        readonly bool[] ground;
        readonly bool[] dead;
        readonly byte[] bounces;

        // what is shown: it changes in jerks
        readonly int[] lastStep;
        readonly Vector3[] shownPosition;
        readonly Quaternion[] shownRotation;
        readonly float[] shownSize;
        readonly float[] shownAlpha;
        readonly bool[] shown;
        readonly Vector3[] echo;
        readonly bool[] hasEcho;

        readonly RaycastHit[] hits = new RaycastHit[8];
        float time;
        float pending;

        /// <summary>What to draw this frame, filled by <see cref="Write"/>: one matrix and one opacity per visible cube.</summary>
        public Matrix4x4[] Matrices { get; }
        public float[] Alphas { get; }
        public int Visible { get; private set; }

        public int Count => n;
        public float Time => time;
        /// <summary>Seconds until the last cube is out.</summary>
        public float Duration { get; }
        /// <summary>The space the cubes can reach, for culling.</summary>
        public Bounds Bounds { get; }

        /// <param name="points">The middle of each cube, in world space, on a grid of the cube's size.</param>
        /// <param name="body">The body the cubes come from: its own colliders are never a floor.</param>
        public GlitchBurst(Vector3[] points, GlitchBurstSettings settings, int seed, Transform? body)
        {
            s = settings;
            s.Size = Mathf.Max(0.001f, s.Size);
            s.Life = Mathf.Max(0.05f, s.Life);
            s.Glitch = Mathf.Clamp01(s.Glitch);
            s.Opacity = Mathf.Clamp01(s.Opacity);
            this.seed = seed;
            this.body = body;
            n = points.Length;
            origin = points;
            band = new int[n];
            release = new float[n];
            life = new float[n];
            size = new float[n];
            phase = new float[n];
            axis = new Vector3[n];
            position = (Vector3[])points.Clone();
            velocity = new Vector3[n];
            spin = new float[n];
            angle = new float[n];
            floor = new float[n];
            checkedAt = new Vector3[n];
            rest = new bool[n];
            ground = new bool[n];
            dead = new bool[n];
            bounces = new byte[n];
            lastStep = new int[n];
            shownPosition = (Vector3[])points.Clone();
            shownRotation = new Quaternion[n];
            shownSize = new float[n];
            shownAlpha = new float[n];
            shown = new bool[n];
            echo = new Vector3[n];
            hasEcho = new bool[n];
            Matrices = new Matrix4x4[n * 2];
            Alphas = new float[n * 2];

            var middle = Vector3.zero;
            var bounds = n > 0 ? new Bounds(points[0], Vector3.zero) : new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < n; i++)
            {
                middle += points[i];
                bounds.Encapsulate(points[i]);
            }
            if (n > 0) middle /= n;
            float last = 0f;
            for (int i = 0; i < n; i++)
            {
                int id = Id(i);
                var o = points[i];
                band[i] = Mathf.FloorToInt((o.y - s.FloorY) / Band);
                release[i] = s.Hold + s.Spread * (0.55f * Hash(seed ^ 0x51ED, band[i]) + 0.45f * Hash(id, 1));
                // Away from the middle of the body and up; one in five only crumbles.
                float yaw = Mathf.Atan2(o.z - middle.z, o.x - middle.x) + (Hash(id, 2) - 0.5f) * 1.4f;
                float r3 = Hash(id, 3);
                float away = s.Force * (0.35f + 2.9f * r3 * r3);
                float up = s.Force * (0.8f + 3f * Hash(id, 4));
                if (Hash(id, 5) < 0.22f)
                {
                    away *= 0.25f;
                    up *= 0.25f;
                }
                velocity[i] = new Vector3(Mathf.Cos(yaw) * away, up, Mathf.Sin(yaw) * away);
                life[i] = s.Life * (0.5f + 0.5f * Hash(id, 6));
                size[i] = s.Size * (0.55f + 0.75f * Hash(id, 7));
                phase[i] = Hash(id, 8);
                var a = new Vector3(Hash(id, 9) - 0.5f, Hash(id, 10) - 0.5f, Hash(id, 11) - 0.5f);
                axis[i] = a.sqrMagnitude > 1e-8f ? a.normalized : Vector3.up;
                spin[i] = 2f + 10f * Hash(id, 12);
                floor[i] = s.FloorY;
                checkedAt[i] = new Vector3(float.MaxValue, 0f, 0f);
                lastStep[i] = -1;
                shownRotation[i] = Quaternion.identity;
                last = Mathf.Max(last, release[i] + life[i]);
            }
            Duration = last + 0.02f;
            // Far enough for the strongest cube: it never leaves this box while it lives.
            float reach = 1f + s.Force * (3.3f + 3.8f) * Mathf.Min(s.Life, 3f);
            bounds.Expand(new Vector3(reach * 2f, reach * 2f, reach * 2f));
            Bounds = bounds;
        }

        int Id(int i) => unchecked(seed + i * Prime);

        /// <summary>A number from 0 (included) to 1 (not included) that is always the same for the same two numbers.</summary>
        public static float Hash(int a, int b)
        {
            unchecked
            {
                uint x = (((uint)a ^ 0x9E3779B9u) * 0x85EBCA6Bu) ^ (((uint)b + 0x165667B1u) * 0xC2B2AE35u);
                x ^= x >> 15;
                x *= 0x2C1B3C6Du;
                x ^= x >> 12;
                x *= 0x297A2D39u;
                x ^= x >> 15;
                return (x >> 8) * (1f / 16777216f);
            }
        }

        static float Smooth01(float v)
        {
            v = Mathf.Clamp01(v);
            return v * v * (3f - 2f * v);
        }

        /// <summary>Moves the burst on by some seconds, in fixed steps (a long frame catches up to a quarter of a second).</summary>
        public void Advance(float seconds)
        {
            if (seconds <= 0f) return;
            pending += Mathf.Min(seconds, 0.25f);
            while (pending >= Step)
            {
                pending -= Step;
                StepOnce();
            }
        }

        void StepOnce()
        {
            time += Step;
            float t = time;
            float gravity = 9.81f * s.Gravity;
            float glitch = s.Glitch;
            float cell = s.Size;
            float stepRate = Mathf.Lerp(60f, 12f, glitch);
            float dragXZ = Mathf.Exp(-0.9f * Step), dragY = Mathf.Exp(-0.25f * Step), slide = Mathf.Exp(-9f * Step);
            float snap = cell * Mathf.Min(1f, glitch * 1.25f);
            float turn = Mathf.PI / 4f * glitch;
            for (int i = 0; i < n; i++)
            {
                if (dead[i]) continue;
                float age = t - release[i];
                if (age < 0f) continue;
                if (age >= life[i])
                {
                    dead[i] = true;
                    continue;
                }
                float half = size[i] * 0.5f;
                if (!rest[i])
                {
                    var v = velocity[i];
                    var p = position[i];
                    v.y -= gravity * Step;
                    v.x *= dragXZ;
                    v.z *= dragXZ;
                    v.y *= dragY;
                    p += v * Step;
                    angle[i] += spin[i] * Step;
                    ground[i] = false;
                    if (p.y - half < floor[i] && v.y <= 0f)
                    {
                        if (s.FloorLayers != 0) FindFloor(i, p);
                        if (p.y - half < floor[i])
                        {
                            p.y = floor[i] + half;
                            ground[i] = true;
                            if (v.y < -0.9f)
                            {
                                v.y = -v.y * s.Bounce * (0.6f + 0.4f * Hash(Id(i), 20 + bounces[i]));
                                v.x *= 0.72f;
                                v.z *= 0.72f;
                                spin[i] *= 0.6f;
                                if (bounces[i] < 200) bounces[i]++;
                            }
                            else
                            {
                                v.y = 0f;
                                v.x *= slide;
                                v.z *= slide;
                                spin[i] *= slide;
                                if (v.x * v.x + v.z * v.z < 0.05f * 0.05f) rest[i] = true;
                            }
                        }
                    }
                    velocity[i] = v;
                    position[i] = p;
                }

                // What is shown only changes when this cube's next step comes.
                int k = Mathf.FloorToInt(age * stepRate + phase[i]);
                if (k == lastStep[i]) continue;
                lastStep[i] = k;
                float f = age / life[i];
                int id = Id(i);
                var at = position[i];
                float baseY = float.IsNegativeInfinity(floor[i]) ? s.FloorY : floor[i];
                hasEcho[i] = false;
                if (snap > 0f)
                {
                    at.x = Mathf.Round(at.x / snap) * snap;
                    at.z = Mathf.Round(at.z / snap) * snap;
                    at.y = baseY + half + Mathf.Round((at.y - baseY - half) / snap) * snap;
                    if (!rest[i] && Hash(id, 1000 + k) < 0.16f * glitch)
                    {
                        // A glitch jump: it is suddenly a few cells away, and leaves a faint copy behind.
                        echo[i] = at;
                        hasEcho[i] = true;
                        float h = Hash(id, 2000 + k);
                        float d = (1 + Mathf.FloorToInt(Hash(id, 3000 + k) * 4f)) * cell * (Hash(id, 4000 + k) < 0.5f ? -1f : 1f);
                        if (h < 0.42f) at.x += d;
                        else if (h < 0.84f) at.z += d;
                        else at.y += Mathf.Abs(d);
                    }
                }
                shownPosition[i] = at;
                float off = f < 0.45f ? 0.05f * glitch : Mathf.Lerp(0.12f, 0.7f, (f - 0.45f) / 0.55f);
                shown[i] = Hash(id, 5000 + k) >= off;
                shownSize[i] = size[i] * (f < 0.5f ? 1f : Mathf.Lerp(1f, 0.35f, (f - 0.5f) / 0.5f));
                float heat = 1f - Smooth01(age / 0.45f);
                shownAlpha[i] = Mathf.Lerp(s.Opacity, Mathf.Min(1f, s.Opacity + 0.3f), heat) * (f > 0.6f ? Mathf.Lerp(1f, 0.6f, (f - 0.6f) / 0.4f) : 1f);
                float shownAngle = turn > 0.001f ? Mathf.Round(angle[i] / turn) * turn : angle[i];
                shownRotation[i] = Quaternion.AngleAxis(shownAngle * Mathf.Rad2Deg, axis[i]);
            }
        }

        /// <summary>
        /// The ground under a cube that is about to land: looked up again only once it has moved a little, so a cube that
        /// leaves a platform falls off it and one that reaches a step lands on it.
        /// </summary>
        void FindFloor(int i, Vector3 p)
        {
            var seen = checkedAt[i];
            float dx = p.x - seen.x, dz = p.z - seen.z;
            if (dx * dx + dz * dz < 0.2f * 0.2f) return;
            checkedAt[i] = p;
            float from = (float.IsNegativeInfinity(floor[i]) ? s.FloorY : floor[i]) + 0.6f;
            int count = Physics.RaycastNonAlloc(new Vector3(p.x, from, p.z), Vector3.down, hits, 1.2f, s.FloorLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int h = 0; h < count; h++)
            {
                var c = hits[h].collider;
                if (c == null || (body != null && c.transform.IsChildOf(body))) continue;
                if (hits[h].point.y > best) best = hits[h].point.y;
            }
            floor[i] = best;
        }

        /// <summary>
        /// Fills <see cref="Matrices"/> and <see cref="Alphas"/> with the cubes to draw now. <paramref name="right"/> is
        /// the camera's right on the ground (x, z): before the burst, bands of the body tear along it.
        /// </summary>
        public void Write(Vector2 right)
        {
            int count = 0;
            float t = time;
            float glitch = s.Glitch;
            float cell = s.Size;
            int tick = Mathf.FloorToInt(t * 16f);
            float tear = 0.24f * glitch * (0.35f + 0.65f * Smooth01(s.Hold > 0f ? t / s.Hold : 1f));
            float stepRate = Mathf.Lerp(60f, 12f, glitch);
            float pop = Mathf.Max(1f / stepRate, 0.05f);
            float flash = 1f - Smooth01((t - 0.03f) / 0.12f);
            float rx = right.x, rz = right.y;
            for (int i = 0; i < n; i++)
            {
                if (dead[i]) continue;
                int id = Id(i);
                float age = t - release[i];
                if (age < 0f)
                {
                    // Still the body's shape: bands slip sideways, some cubes blink off, a few stretch into scanlines.
                    if (Hash(id, 6000 + tick) < 0.22f * glitch) continue;
                    int b = band[i];
                    float slip = 0f;
                    if (Hash(unchecked(seed + b * 131), 7000 + tick) < 0.45f * glitch)
                        slip = (Hash(unchecked(seed + b * 17), 8000 + tick) - 0.5f) * 2f * tear;
                    var scale = new Vector3(cell * 0.92f, cell * 0.92f, cell * 0.92f);
                    if (Hash(id, 9000 + tick) < 0.05f * glitch)
                    {
                        float stretch = 3f + 4f * Hash(id, 9500 + tick);
                        scale.x *= 1f + (stretch - 1f) * Mathf.Abs(rx);
                        scale.z *= 1f + (stretch - 1f) * Mathf.Abs(rz);
                        scale.y *= 0.6f;
                    }
                    var o = origin[i];
                    Matrices[count] = Matrix4x4.TRS(new Vector3(o.x + rx * slip, o.y, o.z + rz * slip), Quaternion.identity, scale);
                    Alphas[count++] = Mathf.Lerp(s.Opacity, 1f, flash);
                    continue;
                }
                // Its last moment: a bright, bigger blink, like a spark going out.
                bool last = age >= life[i] - pop;
                if (!shown[i] && !last) continue;
                float side = shownSize[i], alpha = shownAlpha[i];
                var at = shownPosition[i];
                if (last)
                {
                    side *= 1.5f;
                    alpha = 1f;
                }
                if (ground[i] && !float.IsNegativeInfinity(floor[i])) at.y = floor[i] + side * 0.5f;
                var cube = new Vector3(side, side, side);
                Matrices[count] = Matrix4x4.TRS(at, shownRotation[i], cube);
                Alphas[count++] = alpha;
                if (hasEcho[i])
                {
                    Matrices[count] = Matrix4x4.TRS(echo[i], shownRotation[i], cube);
                    Alphas[count++] = alpha * 0.35f;
                }
            }
            Visible = count;
        }
    }
}
