#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// The Camera module's world in Unity: shots are GameObjects with a Strand Shot Camera (or from a registered
    /// <see cref="IStrandShotSource"/>), walls are colliders, and the pose goes to the Strand Main Camera.
    /// </summary>
    public sealed class UnityCameraWorld : ICameraWorld
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<IStrandShotSource> sources = new List<IStrandShotSource>();

        /// <summary>Adds a source of shots (once per type).</summary>
        public static void AddSource(IStrandShotSource source)
        {
            foreach (var s in sources)
                if (s.GetType() == source.GetType()) return;
            sources.Add(source);
        }

        readonly CameraService service;
        readonly List<object> shots = new List<object>();
        readonly List<GameObject> extra = new List<GameObject>();
        readonly RaycastHit[] hits = new RaycastHit[16];
        StrandMainCamera? configured;

        public UnityCameraWorld(CameraService service) => this.service = service;

        public static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        public static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);
        public static Vector3 V(Vec3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
        public static Quaternion Q(Quat q) => new Quaternion((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);

        public IEnumerable<object> Shots
        {
            get
            {
                var brain = StrandMainCamera.Current;
                if (brain != null && brain != configured)
                {
                    configured = brain;
                    brain.Configure(service);
                }
                shots.Clear();
                foreach (var s in StrandShotCamera.Active)
                    if (s != null && s.isActiveAndEnabled) shots.Add(s.gameObject);
                foreach (var source in sources)
                {
                    extra.Clear();
                    source.Collect(extra);
                    foreach (var go in extra)
                    {
                        if (go == null) continue;
                        shots.Add(go);
                        if (service.TryGetShot(go, out _)) source.Sync(go, service);
                    }
                }
                return shots;
            }
        }

        public ShotSettings? Describe(object obj)
        {
            var go = GameObjectOf(obj);
            if (go == null) return null;
            if (go.TryGetComponent<StrandShotCamera>(out var shot)) return shot.Describe();
            foreach (var source in sources)
                if (source.Describe(go) is ShotSettings s) return s;
            return null;
        }

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        public bool TryGetPose(object obj, out Vec3 position, out Quat rotation)
        {
            var go = GameObjectOf(obj);
            if (go == null || !go.activeInHierarchy)
            {
                position = Vec3.Zero;
                rotation = Quat.Identity;
                return false;
            }
            var t = go.transform;
            position = P(t.position);
            var r = t.rotation;
            rotation = new Quat(r.x, r.y, r.z, r.w);
            return true;
        }

        public double? Cast(Vec3 from, Vec3 to, double radius, object? ignore)
        {
            var start = V(from);
            var d = V(to) - start;
            float length = d.magnitude;
            if (length < 1e-4f) return null;
            var skip = GameObjectOf(ignore);
            int mask = StrandMainCamera.Current != null ? StrandMainCamera.Current.WallLayers.value : ~0;
            int n = Physics.SphereCastNonAlloc(start, (float)radius, d / length, hits, length, mask, QueryTriggerInteraction.Ignore);
            double? best = null;
            for (int i = 0; i < n; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.distance <= 0f) continue;
                if (skip != null && hit.transform.IsChildOf(skip.transform)) continue;
                if (hit.collider.GetComponentInParent<CharacterController>() != null) continue;   // somebody in between is not a wall
                if (best == null || hit.distance < best) best = hit.distance;
            }
            return best;
        }

        public LookInput ReadLook(object shot)
        {
            var go = GameObjectOf(shot);
            return go != null && go.TryGetComponent<StrandShotCamera>(out var s) ? s.ReadLook() : LookInput.None;
        }

        public void Sync(object shot, ShotSettings settings)
        {
            var go = GameObjectOf(shot);
            if (go != null && go.TryGetComponent<StrandShotCamera>(out var s)) s.Sync(settings);
        }

        public double Aspect
        {
            get
            {
                var brain = StrandMainCamera.Current;
                return brain != null ? brain.Aspect : 16.0 / 9.0;
            }
        }

        public object? Brain
        {
            get
            {
                var brain = StrandMainCamera.Current;
                return brain != null ? brain.gameObject : null;
            }
        }

        public void Apply(CameraPose pose, Vec3 focus)
        {
            var brain = StrandMainCamera.Current;
            if (brain != null) brain.SetPose(V(pose.Position), Q(pose.Rotation), (float)pose.Fov, V(focus));
        }
    }
}
