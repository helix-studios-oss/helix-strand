#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
#if STRAND_AI
using UnityEngine.AI;
#endif
#if STRAND_CHARACTER
using Strand.Modules.Character;
using Strand.Unity;
#endif

namespace Strand.Modules.Behavior
{
    /// <summary>
    /// The Behavior module's world in Unity. Positions are transforms; sight lines are physics rays
    /// (trigger colliders and the Ignore Raycast layer do not block them); agents walk with their NavMesh
    /// Agent when they have one on a NavMesh, else with their Character Controller (sliding along walls),
    /// their Rigidbody or their transform. A Strand Character walks (or runs, from its walk speed up) with its own
    /// animated movement instead.
    /// </summary>
    public sealed class UnityBehaviorWorld : IBehaviorWorld
    {
        const float TurnSpeed = 720f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Dictionary<GameObject, float> fallSpeed = new Dictionary<GameObject, float>();
        readonly List<object> tagged = new List<object>();
        readonly List<Point3> stops = new List<Point3>();
#if STRAND_AI
        readonly Dictionary<GameObject, Vector3> requested = new Dictionary<GameObject, Vector3>();
#endif
#if STRAND_CHARACTER
        readonly Dictionary<GameObject, WalkOrder> walks = new Dictionary<GameObject, WalkOrder>();
        readonly Dictionary<GameObject, Vector3> walkTo = new Dictionary<GameObject, Vector3>();
#endif

        /// <summary>The GameObject of an engine object (a GameObject or a component), or null when destroyed.</summary>
        public static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        public static Point3 P(Vector3 v) => new Point3(v.x, v.y, v.z);
        public static Vector3 V(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        public bool Exists(object obj) => GameObjectOf(obj) != null;

        /// <summary>A child object with Events and no agent of its own acts for the nearest Strand Agent above it.</summary>
        public object AgentFor(object obj)
        {
            var go = GameObjectOf(obj);
            if (go == null || go.GetComponent<StrandAgent>() != null || go.transform.parent == null) return obj;
            var above = go.transform.parent.GetComponentInParent<StrandAgent>(true);
            return above != null ? above.gameObject : obj;
        }

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        public bool TryGetPosition(object obj, out Point3 position)
        {
            var go = GameObjectOf(obj);
            position = go != null ? P(go.transform.position) : Point3.Zero;
            return go != null;
        }

        public Point3 Forward(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null ? P(go.transform.forward) : Point3.Forward;
        }

        public AgentSenses SensesOf(object agent)
        {
            var go = GameObjectOf(agent);
            return go != null && go.TryGetComponent<StrandAgent>(out var a) ? a.Senses : AgentSenses.Default;
        }

        public Point3 AimPoint(object target)
        {
            var go = GameObjectOf(target);
            if (go == null) return Point3.Zero;
            var collider = go.GetComponent<Collider>();
            if (collider != null && collider.enabled && !collider.isTrigger) return P(collider.bounds.center);
            var renderer = go.GetComponentInChildren<Renderer>();
            if (renderer != null) return P(renderer.bounds.center);
            return P(go.transform.position + Vector3.up);
        }

        public bool HasLineOfSight(object viewer, Point3 eyes, object target)
        {
            var from = V(eyes);
            var direction = V(AimPoint(target)) - from;
            float distance = direction.magnitude;
            if (distance < 0.001f) return true;
            int count = Physics.RaycastNonAlloc(from, direction / distance, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var viewerTransform = GameObjectOf(viewer)?.transform;
            var targetTransform = GameObjectOf(target)?.transform;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i].transform;
                if (viewerTransform != null && hit.IsChildOf(viewerTransform)) continue;
                if (targetTransform != null && hit.IsChildOf(targetTransform)) continue;
                return false;
            }
            return true;
        }

        public IEnumerable<object> Tagged(string tag)
        {
            tagged.Clear();
            if (string.IsNullOrEmpty(tag)) return tagged;
            GameObject[] found;
            try { found = GameObject.FindGameObjectsWithTag(tag); }
            catch (UnityException) { return tagged; } // the tag is not defined in this project
            foreach (var go in found)
                if (go.activeInHierarchy) tagged.Add(go);
            return tagged;
        }

        public IReadOnlyList<Point3> Stops(object route)
        {
            stops.Clear();
            var go = GameObjectOf(route);
            if (go == null) return stops;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++) stops.Add(P(t.GetChild(i).position));
            if (stops.Count == 0) stops.Add(P(t.position));
            return stops.ToArray();
        }

        public MoveStatus Steer(object agent, Point3 destination, double speed, double stopDistance, double dt)
        {
            var go = GameObjectOf(agent);
            if (go == null) return MoveStatus.Blocked;
            var t = go.transform;
            var target = V(destination);
            float stop = (float)stopDistance;
#if STRAND_CHARACTER
            if (Walker(go) is CharacterService characters)
            {
                walkTo[go] = target;
                if (Flat(t.position - target) <= stop + 0.05f) return MoveStatus.Arrived;
                var state = characters.Character(go);
                bool run = speed >= state.Settings.WalkSpeed;
                if (!walks.TryGetValue(go, out var order) || order.Ended || order.Run != run || System.Math.Abs(order.Stop - System.Math.Max(0.05, stopDistance)) > 1e-6)
                {
                    var key = go;
                    walks[go] = characters.BeginWalk(go, () => key != null && walkTo.TryGetValue(key, out var p) ? new Vec3(p.x, p.y, p.z) : (Vec3?)null, stopDistance, run);
                }
                return MoveStatus.Moving;
            }
#endif
#if STRAND_AI
            if (go.TryGetComponent<NavMeshAgent>(out var nav) && nav.enabled && nav.isOnNavMesh)
            {
                nav.speed = (float)speed;
                nav.stoppingDistance = stop;
                if (nav.isStopped) nav.isStopped = false;
                if (!requested.TryGetValue(go, out var last) || (last - target).sqrMagnitude > 0.04f || (!nav.hasPath && !nav.pathPending))
                {
                    nav.SetDestination(target);
                    requested[go] = target;
                }
                if (Flat(t.position - target) <= stop + 0.05f) return MoveStatus.Arrived;
                if (nav.pathPending) return MoveStatus.Moving;
                if (nav.pathStatus == NavMeshPathStatus.PathInvalid) return MoveStatus.Blocked;
                if (nav.hasPath && nav.remainingDistance <= stop + 0.05f)
                    return nav.pathStatus == NavMeshPathStatus.PathPartial ? MoveStatus.Blocked : MoveStatus.Arrived;
                return MoveStatus.Moving;
            }
#endif
            var to = target - t.position;
            to.y = 0;
            float distance = to.magnitude;
            if (distance <= stop + 0.001f) return MoveStatus.Arrived;
            if (dt <= 0) return MoveStatus.Moving;
            var direction = to / distance;
            var delta = direction * Mathf.Min((float)(speed * dt), distance - stop);
            if (go.TryGetComponent<CharacterController>(out var controller) && controller.enabled)
            {
                fallSpeed.TryGetValue(go, out float vy);
                vy = controller.isGrounded ? -1f : vy - 9.81f * (float)dt;
                fallSpeed[go] = vy;
                controller.Move(delta + Vector3.up * (vy * (float)dt));
            }
            else if (go.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic) body.MovePosition(body.position + delta);
            else t.position += delta;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(direction), TurnSpeed * (float)dt);
            var left = target - t.position;
            left.y = 0;
            return left.magnitude <= stop + 0.01f ? MoveStatus.Arrived : MoveStatus.Moving;
        }

        public void Halt(object agent)
        {
#if STRAND_CHARACTER
            var walker = GameObjectOf(agent);
            if (walker != null && walks.TryGetValue(walker, out var walk))
            {
                walks.Remove(walker);
                walkTo.Remove(walker);
                if (Walker(walker) is CharacterService characters) characters.EndWalk(walker, walk);
            }
#endif
#if STRAND_AI
            var go = GameObjectOf(agent);
            if (go == null) return;
            requested.Remove(go);
            if (go.TryGetComponent<NavMeshAgent>(out var nav) && nav.enabled && nav.isOnNavMesh) nav.ResetPath();
#endif
        }

        public bool Turn(object agent, Point3 point, double degreesPerSecond, double dt)
        {
            var go = GameObjectOf(agent);
            if (go == null) return true;
            var t = go.transform;
            var to = V(point) - t.position;
            to.y = 0;
            if (to.sqrMagnitude < 0.0001f) return true;
#if STRAND_CHARACTER
            // A Strand Character turns itself, at its own turn speed.
            if (Walker(go) is CharacterService characters)
            {
                var dir = to.normalized;
                characters.Character(go).FaceGoal = new Vec3(dir.x, 0, dir.z);
                return Vector3.Angle(Flat3(t.forward), dir) < 3f;
            }
#endif
            var goal = Quaternion.LookRotation(to.normalized);
            t.rotation = degreesPerSecond <= 0 ? goal : Quaternion.RotateTowards(t.rotation, goal, (float)(degreesPerSecond * dt));
            return Quaternion.Angle(t.rotation, goal) < 1f;
        }

        public Point3 RandomPoint(object agent, Point3 center, double radius, System.Random random)
        {
            double r = radius * Math.Sqrt(random.NextDouble());
            double a = random.NextDouble() * Math.PI * 2;
            var point = new Point3(center.X + r * Math.Cos(a), center.Y, center.Z + r * Math.Sin(a));
#if STRAND_AI
            var go = GameObjectOf(agent);
            if (go != null && go.TryGetComponent<NavMeshAgent>(out var nav) && nav.enabled && nav.isOnNavMesh &&
                NavMesh.SamplePosition(V(point), out var hit, Mathf.Max(1f, (float)radius), nav.areaMask))
                return P(hit.position);
#endif
            return point;
        }

#if STRAND_CHARACTER
        /// <summary>The Character module when the object is a Strand Character it can move, else null.</summary>
        static CharacterService? Walker(GameObject go)
        {
            if (!go.TryGetComponent<StrandCharacter>(out var c) || !c.isActiveAndEnabled || StrandRunner.Host == null) return null;
            var characters = CharacterService.Of(StrandRunner.Host);
            return characters.TryGetCharacter(go, out var state) && state.Controller == null && !state.Ragdoll ? characters : null;
        }
#endif

        static Vector3 Flat3(Vector3 v)
        {
            v.y = 0;
            return v;
        }

        static float Flat(Vector3 v)
        {
            v.y = 0;
            return v.magnitude;
        }
    }
}
