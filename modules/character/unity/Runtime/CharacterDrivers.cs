#nullable enable
using System;
using Strand.Unity;
using UnityEngine;
#if STRAND_AI
using UnityEngine.AI;
#endif

namespace Strand.Modules.Character
{
    [Serializable]
    [StrandType("Character Controller", Icon = "pill", Order = 0,
        Description = "Moves with Unity's Character Controller: collides with walls, climbs steps and slopes, and rides moving platforms.")]
    public sealed class DriverCharacterController : CharacterDriver
    {
        [Tooltip("Steepest slope it walks up, in degrees.")]
        [Range(0f, 90f)] public float slopeLimit = 45f;

        [Tooltip("Highest step it walks up, in meters.")]
        [Min(0f)] public float stepOffset = 0.3f;

        [Tooltip("Follow what it stands on when that moves or turns (lifts, platforms).")]
        public bool rideMovingGround = true;

        [Tooltip("Push rigidbodies it walks into with this much force. 0: no push.")]
        [Min(0f)] public float pushForce = 1f;

        [Tooltip("Walk and run on the spot, like on a treadmill: it turns, animates and jumps, but stays where it is. For showcases.")]
        public bool inPlace = false;

        Transform? ground;
        Vector3 groundPosition;
        Quaternion groundRotation = Quaternion.identity;
        readonly Collider[] overlaps = new Collider[16];

        static CharacterController Controller(StrandCharacter c)
        {
            if (!c.TryGetComponent<CharacterController>(out var cc)) cc = c.gameObject.AddComponent<CharacterController>();
            return cc;
        }

        public override void Setup(StrandCharacter character, CharacterSettings settings)
        {
            bool added = !character.TryGetComponent<CharacterController>(out var cc);
            if (added) cc = character.gameObject.AddComponent<CharacterController>();
            if (added || cc.height <= 0.01f)
            {
                cc.height = (float)settings.Height;
                cc.radius = (float)settings.Radius;
                cc.center = new Vector3(0, (float)settings.Height / 2f, 0);
            }
            cc.slopeLimit = slopeLimit;
            cc.stepOffset = Mathf.Min(stepOffset, cc.height * 0.9f);
            if (character.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic) rb.isKinematic = true;
            ground = null;
        }

        public override MoveResult Move(StrandCharacter c, Vector3 motion, float height)
        {
            var controller = Controller(c);
            var t = c.transform;

            // Ride what it stands on: follow how it moved and turned since the last frame.
            if (rideMovingGround && ground != null)
            {
                var spin = ground.rotation * Quaternion.Inverse(groundRotation);
                var carried = ground.position + spin * (t.position - groundPosition);
                motion += carried - t.position;
                float yaw = spin.eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(0, yaw)) > 0.01f) t.rotation = Quaternion.Euler(0, yaw, 0) * t.rotation;
            }

            float h = Mathf.Max(height, controller.radius * 2f);
            if (!Mathf.Approximately(controller.height, h))
            {
                controller.height = h;
                controller.center = new Vector3(controller.center.x, h / 2f, controller.center.z);
            }

            if (inPlace) motion = new Vector3(0, motion.y, 0);
            // With its time almost stopped (a hit pause) the push down gets too short to feel the floor it stands on.
            if (motion.y < 0) motion.y = Mathf.Min(motion.y, controller.minMoveDistance * -2f);
            ground = null;
            var flags = controller.enabled ? controller.Move(motion) : CollisionFlags.None;
            if (ground != null)
            {
                groundPosition = ground.position;
                groundRotation = ground.rotation;
            }
            return new MoveResult((flags & CollisionFlags.Below) != 0, (flags & CollisionFlags.Above) != 0, (flags & CollisionFlags.Sides) != 0);
        }

        public override void OnControllerHit(StrandCharacter character, ControllerColliderHit hit)
        {
            // Remember what it stands on, to ride it when it moves.
            if (hit.normal.y > 0.6f && hit.moveDirection.y < 0) ground = hit.collider.transform;
            var body = hit.rigidbody;
            if (pushForce > 0 && body != null && !body.isKinematic && hit.moveDirection.y > -0.3f)
                body.AddForceAtPosition(new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z) * pushForce, hit.point, ForceMode.Impulse);
        }

        public override void Teleport(StrandCharacter c, Vector3 position, Quaternion rotation)
        {
            var controller = Controller(c);
            bool was = controller.enabled;
            controller.enabled = false;
            c.transform.SetPositionAndRotation(position, rotation);
            controller.enabled = was;
            ground = null;
            Physics.SyncTransforms();
        }

        public override bool HasRoom(StrandCharacter c, float height)
        {
            var controller = Controller(c);
            float r = controller.radius * 0.95f;
            var feet = c.transform.position;
            var bottom = feet + Vector3.up * (controller.height - r);
            var top = feet + Vector3.up * Mathf.Max(height - r, controller.height - r);
            if (top.y <= bottom.y + 0.001f) return true;
            int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(c.transform) && overlaps[i] != controller) return false;
            return true;
        }

        public override void SetActive(StrandCharacter character, bool on)
        {
            Controller(character).enabled = on;
            ground = null;
        }

        public override Vector3 Center(StrandCharacter character, float height) =>
            character.TryGetComponent<CharacterController>(out var cc) ? character.transform.TransformPoint(cc.center) : base.Center(character, height);
    }

#if STRAND_AI
    [Serializable]
    [StrandType("NavMesh Agent", Icon = "map", Order = 1,
        Description = "Keeps the character on the baked NavMesh: Walk to and Point & Click go around obstacles. It still jumps, but never falls off an edge.")]
    public sealed class DriverNavMeshAgent : CharacterDriver
    {
        [Tooltip("Which NavMesh areas it walks on (-1: all).")]
        public int areaMask = NavMesh.AllAreas;

        [Tooltip("Seconds between path updates while walking somewhere.")]
        [Min(0.05f)] public float repath = 0.25f;

        float offset;
        readonly NavMeshPath path = new NavMeshPath();
        Vector3 pathTo = new Vector3(float.NaN, 0, 0);
        float pathTime = -1f;
        int corner;
        readonly Collider[] overlaps = new Collider[16];

        static NavMeshAgent Agent(StrandCharacter c)
        {
            if (!c.TryGetComponent<NavMeshAgent>(out var agent)) agent = c.gameObject.AddComponent<NavMeshAgent>();
            return agent;
        }

        public override void Setup(StrandCharacter character, CharacterSettings settings)
        {
            bool added = !character.TryGetComponent<NavMeshAgent>(out var agent);
            if (added)
            {
                agent = character.gameObject.AddComponent<NavMeshAgent>();
                agent.radius = (float)settings.Radius;
                agent.height = (float)settings.Height;
            }
            // The Character module moves it; the agent only keeps it on the NavMesh.
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.autoBraking = false;
            if (character.TryGetComponent<CharacterController>(out var cc)) cc.enabled = false;
            offset = 0;
        }

        bool Place(NavMeshAgent agent, Vector3 near)
        {
            if (agent.isOnNavMesh) return true;
            if (!agent.enabled || !NavMesh.SamplePosition(near, out var hit, 3f, areaMask)) return false;
            return agent.Warp(hit.position);
        }

        public override MoveResult Move(StrandCharacter c, Vector3 motion, float height)
        {
            var agent = Agent(c);
            var t = c.transform;
            if (!Place(agent, t.position))
            {
                // No NavMesh here: move freely on the flat ground of where it stands.
                t.position += new Vector3(motion.x, 0, motion.z);
                return new MoveResult(true, false, false);
            }
            var before = agent.nextPosition;
            var flat = new Vector3(motion.x, 0, motion.z);
            if (flat.sqrMagnitude > 0) agent.Move(flat);
            var after = agent.nextPosition;
            offset += motion.y;
            bool grounded = offset <= 0;
            if (grounded) offset = 0;
            t.position = after + Vector3.up * offset;
            var moved = after - before;
            moved.y = 0;
            bool wall = flat.magnitude > 1e-4f && moved.magnitude < flat.magnitude * 0.5f;
            return new MoveResult(grounded, false, wall);
        }

        public override Vector3 NextWaypoint(StrandCharacter c, Vector3 from, Vector3 to)
        {
            var agent = Agent(c);
            if (!agent.isOnNavMesh) return to;
            if (float.IsNaN(pathTo.x) || (to - pathTo).sqrMagnitude > 0.04f || Time.time - pathTime >= repath)
            {
                pathTo = to;
                pathTime = Time.time;
                corner = 1;
                var start = agent.nextPosition;
                var end = NavMesh.SamplePosition(to, out var hit, 3f, areaMask) ? hit.position : to;
                if (!NavMesh.CalculatePath(start, end, areaMask, path)) path.ClearCorners();
            }
            var corners = path.corners;
            while (corner < corners.Length)
            {
                var d = corners[corner] - from;
                d.y = 0;
                if (d.magnitude > 0.15f) return corners[corner];
                corner++;
            }
            return to;
        }

        public override void Teleport(StrandCharacter c, Vector3 position, Quaternion rotation)
        {
            var agent = Agent(c);
            c.transform.SetPositionAndRotation(position, rotation);
            if (agent.enabled) agent.Warp(position);
            offset = 0;
            pathTo = new Vector3(float.NaN, 0, 0);
        }

        public override bool HasRoom(StrandCharacter c, float height)
        {
            var agent = Agent(c);
            float r = agent.radius * 0.95f;
            var feet = c.transform.position;
            var bottom = feet + Vector3.up * (r + 0.05f);
            var top = feet + Vector3.up * Mathf.Max(height - r, r + 0.05f);
            int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(c.transform)) return false;
            return true;
        }

        public override void SetActive(StrandCharacter character, bool on)
        {
            var agent = Agent(character);
            agent.enabled = on;
            if (on) agent.Warp(character.transform.position);
            offset = 0;
        }
    }
#endif
}
