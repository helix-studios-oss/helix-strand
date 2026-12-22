#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Destruction
{
    /// <summary>
    /// Makes an object break: hits from Strand Guns and Strand Melee (or the Damage and Break Instructions) take its
    /// health, and at 0 it falls apart into chunks with physics, cut from its own meshes (or the pieces of a prefab you
    /// made). Standing things can break bit by bit: hits knock off the chunks where they land and what is left hanging
    /// falls. A blade that breaks it cuts it in two along the swing. It can blow up (an explosive barrel: damage, pushes
    /// and cuts around it), break when something hits it hard, and come back after a while. Its Events get When it breaks.
    /// </summary>
    [AddComponentMenu("Strand/Destructible")]
    [Icon("Packages/com.helixstudios.strand.destruction/Editor/StrandIcons/strand-destructible.png")]
    [DisallowMultipleComponent]
    public sealed class StrandDestructible : MonoBehaviour
    {
        [SerializeField] DestructibleHealth health = new DestructibleHealth();
        [SerializeField] DestructiblePieces pieces = new DestructiblePieces();
        [SerializeField] DestructibleExplosion explosion = new DestructibleExplosion();

        public DestructibleHealth Health => health;
        public DestructiblePieces Pieces => pieces;
        public DestructibleExplosion Explosion => explosion;

        // Where it started, and what it hid when it broke.
        Vector3 homePosition, homeScale;
        Quaternion homeRotation;
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<Collider> off = new List<Collider>();
        bool wasKinematic;

        // Bit by bit: its chunks in place of it (null: whole), per mesh.
        sealed class Part
        {
            public Fracture Fracture = null!;
            public Material[] Materials = null!;
            public GameObject?[] Standing = null!;
            public bool[] Grounded = null!;
        }
        List<Part>? parts;
        float totalMass;

        internal DestructibleRules Rules() => new DestructibleRules { Health = health.health, Respawn = health.respawnSeconds };

        void Awake()
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            homeScale = transform.localScale;
        }

        // The chunks are cut now, so the first hit doesn't stall.
        void Start()
        {
            if (pieces.prefab != null) return;
            var filters = Filters();
            foreach (var f in filters) MeshFracture.Warm(f.sharedMesh, Each(filters.Count), f.transform.lossyScale);
        }

        /// <summary>It breaks bit by bit: asked for, and nothing moves it (no Rigidbody, or a kinematic one).</summary>
        bool Crumbles => health.crumble && pieces.prefab == null && (!TryGetComponent<Rigidbody>(out var body) || body.isKinematic);

        int Each(int meshes) => Mathf.Max(2, pieces.count / Mathf.Max(1, meshes));

        /// <summary>Its meshes that can be cut: shown, and readable (Unity can't read one without Read/Write while playing).</summary>
        List<MeshFilter> Filters()
        {
            var filters = new List<MeshFilter>();
            foreach (var f in GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || f.GetComponent<DestructionPiece>() != null) continue;
                if (!f.sharedMesh.isReadable)
                {
                    Debug.LogWarning($"[Strand] {name}: turn Read/Write on in the import settings of {f.sharedMesh.name} so it breaks into pieces.", this);
                    continue;
                }
                filters.Add(f);
            }
            return filters;
        }

        Material[] Materials(MeshFilter filter)
        {
            var source = filter.sharedMesh;
            var materials = new List<Material>(filter.GetComponent<MeshRenderer>().sharedMaterials);
            while (materials.Count < source.subMeshCount) materials.Add(materials.Count > 0 ? materials[0] : DestructionEffects.Cap(Color.gray));
            var outside = materials.Count > 0 ? materials[0] : DestructionEffects.Cap(Color.gray);
            materials.Add(pieces.inside != null ? pieces.inside : DestructionEffects.Inside(outside));
            return materials.ToArray();
        }

        /// <summary>A chunk where it sits in <paramref name="tr"/>'s mesh, with a convex collider and no physics yet.</summary>
        GameObject Chunk(Transform tr, Mesh mesh, Vector3 middle, Material[] materials)
        {
            var go = new GameObject(name + " Piece");
            go.layer = gameObject.layer;
            go.transform.SetPositionAndRotation(tr.TransformPoint(middle), tr.rotation);
            go.transform.localScale = tr.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            return go;
        }

        /// <summary>Lets a chunk go with physics: thrown away from <paramref name="point"/>, or (gentle) just falling.</summary>
        void Release(GameObject go, float mass, Vector3 velocity, Vector3 point, Vector3 direction, float force, bool gentle, Mesh? owned)
        {
            go.transform.SetParent(null, true);
            var r = go.AddComponent<Rigidbody>();
            r.mass = Mathf.Max(0.05f, mass);
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var away = go.transform.position - point;
            away = away.sqrMagnitude > 1e-6f ? away.normalized : UnityEngine.Random.onUnitSphere;
            var push = gentle ? UnityEngine.Random.insideUnitSphere * 0.3f : (away * UnityEngine.Random.Range(0.6f, 1.2f) + direction * 0.6f) * force * pieces.push;
#if UNITY_6000_0_OR_NEWER
            r.linearVelocity = velocity + push;
#else
            r.velocity = velocity + push;
#endif
            r.angularVelocity = UnityEngine.Random.insideUnitSphere * (gentle ? 1.5f : 6f);
            DestructionPiece.On(go, pieces.lifetime * UnityEngine.Random.Range(0.85f, 1.15f)).Mesh = owned;
        }

        /// <summary>
        /// A hit that didn't break it, with <paramref name="left"/> (0..1) of its health left: when it crumbles, the chunks
        /// nearest <paramref name="point"/> come off until about that share of it stands, and then any left hanging fall.
        /// False when none stands any more.
        /// </summary>
        internal bool Chip(Vector3 point, Vector3 direction, float force, float left)
        {
            if (!Crumbles) return true;
            if (parts == null && !Split()) return true;
            int total = 0;
            var standing = new List<(Part Part, int Index)>();
            foreach (var part in parts!)
            {
                total += part.Standing.Length;
                for (int i = 0; i < part.Standing.Length; i++) if (part.Standing[i] != null) standing.Add((part, i));
            }
            int keep = Mathf.Max(1, Mathf.CeilToInt(total * Mathf.Clamp01(left)));
            if (standing.Count <= keep) return true;
            // Nearest the hit first: on it (inside its bounds), then by its middle.
            float Score((Part Part, int Index) c)
            {
                var go = c.Part.Standing[c.Index]!;
                var b = go.GetComponent<Renderer>().bounds;
                return Mathf.Sqrt(b.SqrDistance(point)) + 0.25f * Vector3.Distance(b.center, point);
            }
            standing.Sort((a, b) => Score(a).CompareTo(Score(b)));
            // Knocked out through the far side: hard enough to clear the chunks around it.
            var through = direction.sqrMagnitude > 1e-6f ? direction.normalized : (Middle() - point).normalized;
            for (int k = 0; k < standing.Count - keep; k++) Free(standing[k].Part, standing[k].Index, point, through, Mathf.Max(force, 3f), false);
            Fall(point);
            DestructionEffects.Dust(point, 0.5f, pieces.dust);
            foreach (var part in parts)
                foreach (var g in part.Standing)
                    if (g != null) return true;
            return false;
        }

        void Free(Part part, int i, Vector3 point, Vector3 direction, float force, bool gentle)
        {
            var go = part.Standing[i];
            if (go == null) return;
            part.Standing[i] = null;
            float volume = 0f;
            foreach (var v in part.Fracture.Volumes) volume += v;
            Release(go, totalMass / Mathf.Max(1, parts!.Count) * part.Fracture.Volumes[i] / Mathf.Max(1e-6f, volume), Vector3.zero, point, direction, force, gentle, null);
            // It sits wedged among the others: it passes through them for a moment, or they hold it in place.
            var own = go.GetComponent<Collider>();
            var others = new List<Collider>();
            foreach (var p in parts)
                foreach (var g in p.Standing)
                    if (g != null && g.TryGetComponent<Collider>(out var c))
                    {
                        Physics.IgnoreCollision(own, c, true);
                        others.Add(c);
                    }
            if (others.Count > 0 && isActiveAndEnabled) StartCoroutine(Touch(own, others, 0.4f));
        }

        static IEnumerator Touch(Collider own, List<Collider> others, float after)
        {
            yield return new WaitForSeconds(after);
            if (own == null) yield break;
            foreach (var c in others) if (c != null) Physics.IgnoreCollision(own, c, false);
        }

        /// <summary>Chunks no longer joined to one on the ground (through others still standing) fall.</summary>
        void Fall(Vector3 point)
        {
            foreach (var part in parts!)
            {
                int n = part.Standing.Length;
                var held = new bool[n];
                var queue = new Queue<int>();
                for (int i = 0; i < n; i++)
                    if (part.Standing[i] != null && part.Grounded[i]) { held[i] = true; queue.Enqueue(i); }
                while (queue.Count > 0)
                    foreach (int j in part.Fracture.Neighbours[queue.Dequeue()])
                        if (!held[j] && part.Standing[j] != null) { held[j] = true; queue.Enqueue(j); }
                for (int i = 0; i < n; i++) if (part.Standing[i] != null && !held[i]) Free(part, i, point, Vector3.zero, 0f, true);
            }
        }

        /// <summary>Puts its chunks in place of it, standing still. False when it has no mesh that can be cut.</summary>
        bool Split()
        {
            var filters = Filters();
            if (filters.Count == 0) return false;
            var made = new List<Part>();
            int each = Each(filters.Count);
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            var lowest = new List<float[]>();
            foreach (var filter in filters)
            {
                var f = MeshFracture.Get(filter.sharedMesh, each, filter.transform.lossyScale);
                var low = new float[f.Count];
                for (int i = 0; i < f.Count; i++)
                {
                    low[i] = float.PositiveInfinity;
                    foreach (var p in f.Points[i])
                    {
                        float y = filter.transform.TransformPoint(p).y;
                        low[i] = Mathf.Min(low[i], y);
                        top = Mathf.Max(top, y);
                    }
                    bottom = Mathf.Min(bottom, low[i]);
                }
                lowest.Add(low);
                made.Add(new Part { Fracture = f, Materials = Materials(filter), Standing = new GameObject?[f.Count], Grounded = new bool[f.Count] });
            }
            var body = GetComponent<Rigidbody>();
            totalMass = body != null ? body.mass : pieces.mass;
            Hide();
            float slack = Mathf.Max(0.02f, (top - bottom) * 0.03f);
            for (int k = 0; k < filters.Count; k++)
            {
                var part = made[k];
                for (int i = 0; i < part.Standing.Length; i++)
                {
                    var go = Chunk(filters[k].transform, part.Fracture.Meshes[i], part.Fracture.Middles[i], part.Materials);
                    go.transform.SetParent(transform, true);
                    part.Standing[i] = go;
                    part.Grounded[i] = lowest[k][i] <= bottom + slack;
                }
            }
            parts = made;
            return true;
        }

        /// <summary>The middle of what it shows.</summary>
        public Vector3 Middle()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return transform.position;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b.center;
        }

        /// <summary>
        /// Hides it and throws its chunks away from <paramref name="point"/>, plus <paramref name="direction"/> × force; with
        /// <paramref name="slice"/> (a blade's plane through the point) it falls in two along it instead.
        /// </summary>
        internal void Shatter(Vector3 point, Vector3 direction, float force, Vector3? slice = null)
        {
            if (parts != null)
            {
                foreach (var part in parts)
                    for (int i = 0; i < part.Standing.Length; i++) Free(part, i, point, direction, force, false);
                parts = null;
                DestructionEffects.Dust(Middle(), Size(), pieces.dust);
                if (pieces.effect != null) Destroy(Instantiate(pieces.effect, Middle(), Quaternion.identity), 10f);
                return;
            }
            var body = GetComponent<Rigidbody>();
            var velocity = Vector3.zero;
            if (body != null && !body.isKinematic)
#if UNITY_6000_0_OR_NEWER
                velocity = body.linearVelocity;
#else
                velocity = body.velocity;
#endif
            float mass = body != null ? body.mass : pieces.mass;
            var chunks = new List<(GameObject Go, float Volume, Mesh? Owned)>();
            var cut = pieces.prefab == null && slice is Vector3 normal && normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.zero;
            if (pieces.prefab != null) Prefab(chunks);
            else if (cut != Vector3.zero) Halve(chunks, cut);
            else Slice(chunks);
            float total = 0f;
            foreach (var c in chunks) total += c.Volume;
            var middleBefore = Middle();
            foreach (var (go, volume, owned) in chunks)
            {
                if (cut != Vector3.zero)
                {
                    // The halves slide apart along the cut, carried a little by the swing.
                    var side = Vector3.Dot(go.transform.position - middleBefore, cut) >= 0f ? cut : -cut;
                    Release(go, mass * volume / Mathf.Max(1e-6f, total), velocity + side * 0.9f * pieces.push + direction * force * 0.25f * pieces.push, point, direction, 0f, true, owned);
                    continue;
                }
                Release(go, mass * volume / Mathf.Max(1e-6f, total), velocity, point, direction, force, false, owned);
            }
            var middle = Middle();
            var size = Size();
            Hide();
            if (body != null)
            {
                wasKinematic = body.isKinematic;
                body.isKinematic = true;
            }
            DestructionEffects.Dust(middle, size, pieces.dust);
            if (pieces.effect != null) Destroy(Instantiate(pieces.effect, middle, Quaternion.identity), 10f);
        }

        float Size()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return 0.5f;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b.size.magnitude;
        }

        /// <summary>Its own meshes cut into chunks: each renderer gets its share of the count.</summary>
        void Slice(List<(GameObject, float, Mesh?)> chunks)
        {
            var filters = Filters();
            int each = Each(filters.Count);
            foreach (var filter in filters)
            {
                var f = MeshFracture.Get(filter.sharedMesh, each, filter.transform.lossyScale);
                var materials = Materials(filter);
                var lossy = filter.transform.lossyScale;
                for (int i = 0; i < f.Count; i++)
                    chunks.Add((Chunk(filter.transform, f.Meshes[i], f.Middles[i], materials), f.Volumes[i] * Mathf.Abs(lossy.x * lossy.y * lossy.z), null));
            }
        }

        /// <summary>Its own meshes cut in two through its middle by a plane facing <paramref name="normal"/> (a blade's swing).</summary>
        void Halve(List<(GameObject, float, Mesh?)> chunks, Vector3 normal)
        {
            var through = Middle();
            foreach (var filter in Filters())
            {
                var tr = filter.transform;
                // A plane goes into the mesh's space by the transpose of its matrix (right with any scale).
                var local = new Plane(tr.localToWorldMatrix.transpose.MultiplyVector(normal).normalized, tr.InverseTransformPoint(through));
                var materials = Materials(filter);
                var lossy = tr.lossyScale;
                foreach (var (mesh, middle, volume) in MeshFracture.Halves(filter.sharedMesh, local))
                    chunks.Add((Chunk(tr, mesh, middle, materials), volume * Mathf.Abs(lossy.x * lossy.y * lossy.z), mesh));
            }
        }

        /// <summary>The prefab's pieces where it stood: every child with a renderer, with a convex collider when it has none.</summary>
        void Prefab(List<(GameObject, float, Mesh?)> chunks)
        {
            var made = Instantiate(pieces.prefab!, transform.position, transform.rotation);
            made.transform.localScale = Vector3.Scale(made.transform.localScale, transform.lossyScale);
            var renderers = made.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                var go = r.gameObject;
                go.transform.SetParent(null, true);
                if (!go.TryGetComponent<Collider>(out _) && go.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null)
                {
                    var c = go.AddComponent<MeshCollider>();
                    c.sharedMesh = f.sharedMesh;
                    c.convex = true;
                }
                var size = r.bounds.size;
                chunks.Add((go, size.x * size.y * size.z, null));
            }
            Destroy(made);
        }

        void Hide()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.enabled && r.GetComponent<DestructionPiece>() == null) { r.enabled = false; hidden.Add(r); }
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.enabled) { c.enabled = false; off.Add(c); }
        }

        /// <summary>Whole again where it started, growing back in a moment.</summary>
        internal void Rebuild()
        {
            if (parts != null)
            {
                foreach (var part in parts)
                    foreach (var go in part.Standing)
                        if (go != null) Destroy(go);
                parts = null;
            }
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            foreach (var c in off) if (c != null) c.enabled = true;
            off.Clear();
            if (TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = wasKinematic;
                if (!body.isKinematic)
                {
#if UNITY_6000_0_OR_NEWER
                    body.linearVelocity = Vector3.zero;
#else
                    body.velocity = Vector3.zero;
#endif
                    body.angularVelocity = Vector3.zero;
                }
            }
            StopAllCoroutines();
            if (isActiveAndEnabled) StartCoroutine(Grow());
            else transform.localScale = homeScale;
        }

        IEnumerator Grow()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                transform.localScale = homeScale * Mathf.SmoothStep(0.05f, 1f, t);
                yield return null;
            }
            transform.localScale = homeScale;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (health.breakSpeed <= 0f || StrandRunner.Host is not Runtime.Host host) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < health.breakSpeed) return;
            var point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            var direction = -collision.relativeVelocity.normalized;
            DestructionService.Of(host).Break(gameObject, UnityDestructionWorld.P(point), UnityDestructionWorld.P(direction), speed * 0.25f, collision.gameObject);
        }
    }

    /// <summary>How much it takes and whether it comes back.</summary>
    [Serializable]
    [StrandSection(Icon = "heart-pulse", Title = "Health")]
    public sealed class DestructibleHealth
    {
        [Tooltip("Damage it takes before it breaks (a pistol shot does about 20, a sword slash 25).")]
        [Min(0.01f)] public float health = 30f;

        [Tooltip("It also breaks when something hits it (or it hits something) at least this fast, m/s. 0: only damage breaks it.")]
        [Min(0f)] public float breakSpeed = 0f;

        [Tooltip("Seconds after breaking before it is whole again where it started. 0: it stays broken (Rebuild brings it back).")]
        [Min(0f)] public float respawnSeconds = 0f;

        [Tooltip("Hits knock off the pieces where they land, as much of it as the health they take, and pieces left with nothing under them fall. For things that stand still: not with a moving Rigidbody or a Broken Prefab.")]
        public bool crumble = true;
    }

    /// <summary>What it breaks into.</summary>
    [Serializable]
    [StrandSection(Icon = "boxes", Title = "Pieces")]
    public sealed class DestructiblePieces
    {
        [Tooltip("How many chunks its meshes are cut into.")]
        [Range(2, 32)] public int count = 8;

        [Tooltip("A prefab of pieces you made (a pre-broken model): each child with a renderer becomes a chunk. Empty: its own meshes are cut.")]
        public GameObject? prefab;

        [Tooltip("The material of the cut faces inside. Empty: its own material, darker.")]
        public Material? inside;

        [Tooltip("Mass of the whole thing, kg, shared among the chunks (its Rigidbody's mass when it has one).")]
        [Min(0.01f)] public float mass = 10f;

        [Tooltip("How hard hits throw the chunks (times the hit's force).")]
        [Min(0f)] public float push = 1f;

        [Tooltip("Seconds the chunks stay before they shrink away. 0: they stay.")]
        [Min(0f)] public float lifetime = 8f;

        [Tooltip("Colour of the dust it raises.")]
        public Color dust = new Color(0.62f, 0.55f, 0.46f);

        [Tooltip("Spawned where it breaks (your own dust, sparks or sound). Empty: only the dust above.")]
        public GameObject? effect;
    }

    /// <summary>An explosive: breaking it blows up around it.</summary>
    [Serializable]
    [StrandSection(Icon = "zap", Title = "Explosion")]
    public sealed class DestructibleExplosion
    {
        [Tooltip("It blows up when it breaks.")]
        public bool enabled = false;

        [Tooltip("How far the blast reaches, meters.")]
        [Min(0.1f)] public float radius = 4f;

        [Tooltip("Damage at its middle (half at the edge), to Strand Stats health, destructibles and limbs.")]
        [Min(0f)] public float damage = 60f;

        [Tooltip("How hard it throws what it reaches (m/s at its middle).")]
        [Min(0f)] public float force = 9f;

        [Tooltip("Spawned where it blows up (your own fireball or sound). Empty: a built-in fireball.")]
        public GameObject? effect;
    }
}
