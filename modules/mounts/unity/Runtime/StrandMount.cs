#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// Something a character rides (a horse, a wolf, a lizard). Its body keeps its feet on the ground under its chest
    /// and its rump (tilting on slopes), stops at walls head on and brushes along glancing ones, and rises and falls
    /// with its jumps; a Strand Rider gets on from the nearest free side, puts its feet in the stirrups and its hands
    /// on the reins, and drives it. With nobody on it, it comes when called. Set up in sections: Gaits, Turning,
    /// Jump &amp; Breath, Ground &amp; Walls, Seat, Getting On &amp; Off, Called, Animation and Sounds.
    /// </summary>
    [AddComponentMenu("Strand/Mount")]
    [Icon("Packages/com.helixstudios.strand.mounts/Editor/StrandIcons/strand-mounts.png")]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)]
    public sealed class StrandMount : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandMount> active = new List<StrandMount>();

        public static IReadOnlyList<StrandMount> Active => active;

        [SerializeField] MountGaitsSection gaits = new MountGaitsSection();
        [SerializeField] MountTurningSection turning = new MountTurningSection();
        [SerializeField] MountJumpSection jump = new MountJumpSection();
        [SerializeField] MountGroundSection ground = new MountGroundSection();
        [SerializeField] MountSeatSection seat = new MountSeatSection();
        [SerializeField] MountBoardingSection boarding = new MountBoardingSection();
        [SerializeField] MountCallSection called = new MountCallSection();
        [SerializeField] MountAnimationSection animations = new MountAnimationSection();
        [SerializeField] MountSoundsSection sounds = new MountSoundsSection();

        public MountGaitsSection Gaits => gaits;
        public MountTurningSection Turning => turning;
        public MountJumpSection Jump => jump;
        public MountGroundSection Ground => ground;
        public MountSeatSection Seat => seat;
        public MountBoardingSection Boarding => boarding;
        public MountCallSection Called => called;
        public MountAnimationSection Animation => animations;
        public MountSoundsSection Sounds => sounds;

        static readonly RaycastHit[] hits = new RaycastHit[24];
        static readonly Collider[] overlaps = new Collider[16];

        MountSettings? settings;
        float heading, pitch;
        bool placed;
        Transform? ignore;
        Animator? cachedAnimator;

        // animation
        readonly int[] states = new int[8];
        int speedHash, turnHash, rateHash, jumpTimeHash;
        bool hasSpeed, hasTurn, hasRate, hasJumpTime;
        string hashedPrefix = "\0";
        MountPose showing = (MountPose)(-1);
        Animator? hashedFor;

        // sounds
        int beat = -1;
        MountPose heard;
        bool wired;

        /// <summary>The module's state of this mount (speed, gait, breath, ride, call), or null while not playing.</summary>
        public MountState? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null && MountsService.Of(host).TryGetMount(gameObject, out var s) ? s : null;
            }
        }

        /// <summary>Where its moving blend is in its stride, 0 .. 1 (riders keep in step with it).</summary>
        public float Cycle { get; private set; }

        /// <summary>The settings the Mounts module runs, from the Inspector (made again when it changes).</summary>
        public MountSettings Settings => settings ??= BuildSettings();

        public Animator? FindAnimator()
        {
            if (animations.animator != null) return animations.animator;
            if (cachedAnimator == null) cachedAnimator = GetComponentInChildren<Animator>();
            return cachedAnimator;
        }

        public MountSettings BuildSettings() => new MountSettings
        {
            Profile = new MountProfile
            {
                WalkSpeed = gaits.walkSpeed, TrotSpeed = gaits.trotSpeed, CanterSpeed = gaits.canterSpeed, GallopSpeed = gaits.gallopSpeed,
                BackSpeed = gaits.backSpeed, Acceleration = gaits.acceleration, Braking = gaits.braking, Control = gaits.control,
                TurnInPlaceRate = turning.turnInPlace, TurnRateSlow = turning.turnSlow, TurnRateFast = turning.turnFast,
                AirControl = turning.airControl, LeanTime = turning.leanTime,
                JumpHeight = jump.jumpHeight, Gravity = jump.gravity, JumpCooldown = jump.jumpCooldown,
                StaminaMax = jump.breath, GallopCost = jump.gallopCost, StaminaRegen = jump.regen, RegenDelay = jump.regenDelay, RecoverTo = jump.recoverTo,
            },
            Animation = new MountAnimationSettings
            {
                Jump = animations.jump.Build(), JumpSlow = animations.jumpSlow.Build(), SlowJumpBelow = animations.slowJumpBelow,
                LandSeconds = animations.landSeconds, FallAfter = animations.fallAfter,
                NeighSeconds = animations.neighSeconds, ShakeSeconds = animations.shakeSeconds, GrazeAfter = animations.grazeAfter,
            },
            FromLeft = boarding.fromLeft, FromRight = boarding.fromRight, FromBack = boarding.fromBack,
            Reach = boarding.reach, StillSpeed = boarding.stillSpeed, Settle = boarding.settle, BodyHalfWidth = boarding.bodyHalfWidth,
            Callable = called.callable, ArriveRadius = called.arriveRadius, SlowRadius = called.slowRadius,
            Patience = called.patience, StuckSeconds = called.stuckSeconds,
        };

        void OnValidate() => settings = null;

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            heading = transform.eulerAngles.y;
            if (!Application.isPlaying) return;
            StrandRunner.EnsureHost();
            var a = FindAnimator();
            if (a != null)
            {
                // The clips carry the body forward; here the motor does. Root motion is handed to a script that drops it.
                a.applyRootMotion = true;
                if (!a.TryGetComponent<StrandMountRootSink>(out _))
                    a.gameObject.AddComponent<StrandMountRootSink>().hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
            }
            if (sounds.source == null && (sounds.steps.Length > 0 || sounds.neighs.Length > 0 || sounds.snort != null))
            {
                sounds.source = gameObject.AddComponent<AudioSource>();
                sounds.source.playOnAwake = false;
                sounds.source.spatialBlend = 1f;
                sounds.source.minDistance = 2.5f;
                sounds.source.maxDistance = 35f;
                sounds.source.rolloffMode = AudioRolloffMode.Linear;
                sounds.source.hideFlags = HideFlags.DontSave;
            }
        }

        void OnDisable()
        {
            active.Remove(this);
            Unwire();
        }

        // ---------------------------------------------------------------- body

        float Heading => placed ? heading : transform.eulerAngles.y;

        /// <summary>True when there is ground right under it (within a step on the ground; touching it in the air).</summary>
        internal bool IsGrounded(bool airborne)
        {
            var position = transform.position;
            var forward = Quaternion.Euler(0f, Heading, 0f) * Vector3.forward;
            if (!GroundUnder(position, forward, out float height, out _)) return false;
            float above = position.y - height;
            return airborne ? above <= 0.02f : above <= ground.stepHeight;
        }

        /// <summary>Moves by a step of the model: walls, ground, slope, air.</summary>
        internal MountMoveResult Move(MountStep step, double fromHeading, bool airborne, float dt)
        {
            if (dt <= 0f) return default;
            var position = transform.position;
            var forward = Quaternion.Euler(0f, (float)fromHeading, 0f) * Vector3.forward;
            bool hasGround = GroundUnder(position, forward, out float groundHeight, out float slope);

            var move = forward * (float)step.Forward;
            bool blocked = false, glancing = false;
            if (Mathf.Abs((float)step.Forward) > 1e-5f) move = Blocked(position, forward, move, ref blocked, ref glancing);
            var next = position + move;
            if (airborne)
            {
                next.y += (float)step.Vertical;
                if (hasGround && next.y < groundHeight) next.y = groundHeight;
            }
            else if (hasGround) next.y = ground.heightTime > 0f ? Mathf.Lerp(next.y, groundHeight, 1f - Mathf.Exp(-dt / ground.heightTime)) : groundHeight;

            float wantPitch = hasGround && !airborne ? Mathf.Clamp(slope, -ground.maxPitch, ground.maxPitch) : 0f;
            pitch = ground.pitchTime > 0f ? Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-dt / ground.pitchTime)) : wantPitch;
            heading = Mathf.Repeat((float)(fromHeading + step.Yaw), 360f);
            placed = true;
            transform.SetPositionAndRotation(next, Quaternion.Euler(0f, heading, 0f) * Quaternion.Euler(pitch, 0f, 0f));
            return new MountMoveResult(blocked, glancing);
        }

        internal void Teleport(Vector3 position, float yaw)
        {
            heading = yaw;
            pitch = 0f;
            placed = true;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Physics.SyncTransforms();
        }

        // The ground under its front and hind feet: its height under the root and the slope between them (degrees, positive nose down).
        bool GroundUnder(Vector3 position, Vector3 forward, out float height, out float slope)
        {
            bool front = Probe(position + forward * ground.frontProbe, out float frontHeight);
            bool rear = Probe(position - forward * ground.rearProbe, out float rearHeight);
            slope = 0f;
            if (front && rear)
            {
                float span = ground.frontProbe + ground.rearProbe;
                height = Mathf.Lerp(rearHeight, frontHeight, ground.rearProbe / span);
                slope = -Mathf.Atan2(frontHeight - rearHeight, span) * Mathf.Rad2Deg;
                return true;
            }
            height = front ? frontHeight : rearHeight;
            return front || rear;
        }

        bool Probe(Vector3 at, out float height)
        {
            float up = ground.stepHeight + 0.6f;
            height = 0f;
            if (!Cast(new Ray(at + Vector3.up * up, Vector3.down), 0f, up + 30f, ground.solid, out var hit)) return false;
            height = hit.point.y;
            return true;
        }

        // What is in the way of this step. Head on: it stops. A glancing wall: it goes along it, slower.
        Vector3 Blocked(Vector3 position, Vector3 forward, Vector3 move, ref bool blocked, ref bool glancing)
        {
            bool ahead = Vector3.Dot(move, forward) >= 0f;
            var direction = move.normalized;
            var origin = position + Vector3.up * ground.chestHeight + forward * (ahead ? ground.chestAhead - ground.bodyRadius : -(ground.rumpBehind - ground.bodyRadius));
            if (!Cast(new Ray(origin, direction), ground.bodyRadius, move.magnitude + ground.skin, ground.solid, out var wall)) return move;
            if (wall.normal.y > 0.55f) return move; // a slope: the ground probes deal with it
            var normal = wall.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-6f) return move;
            normal.Normalize();
            float into = -Vector3.Dot(direction, normal);
            if (into > 0.75f)
            {
                blocked = true;
                return Vector3.zero;
            }
            glancing = true;
            var along = move + normal * (into * move.magnitude);
            // Not through a second wall (a corner).
            if (along.sqrMagnitude > 1e-8f && Cast(new Ray(origin, along.normalized), ground.bodyRadius, along.magnitude + ground.skin * 0.5f, ground.solid, out var corner) && corner.normal.y <= 0.55f)
            {
                blocked = true;
                return Vector3.zero;
            }
            return along;
        }

        // The nearest solid thing that is not itself nor its rider.
        bool Cast(Ray ray, float radius, float distance, LayerMask mask, out RaycastHit nearest)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(ray, radius, hits, distance, mask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(ray, hits, distance, mask, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var t = hits[i].collider.transform;
                if (t.IsChildOf(transform) || (ignore != null && t.IsChildOf(ignore))) continue;
                // A sphere already touching something reports it at distance 0 with no real point: not a wall ahead.
                if (radius > 0f && hits[i].distance <= 0f) continue;
                if (hits[i].distance >= best) continue;
                best = hits[i].distance;
                nearest = hits[i];
            }
            return best < float.MaxValue;
        }

        // ---------------------------------------------------------------- seat

        Vector3 SeatPosition => seat.seat != null ? seat.seat.position : transform.TransformPoint(new Vector3(0f, 1.5f, 0.5f));
        Quaternion SeatRotation => seat.seat != null ? seat.seat.rotation : transform.rotation;

        /// <summary>The origin of the seat's frame for a rider: where its feet are once seated, as if the mount stood level.</summary>
        internal Vector3 SeatRoot(Vector3 hips) => SeatPosition - Quaternion.Euler(0f, Heading, 0f) * hips;

        /// <summary>The ground under a point (the point's own height where there is none): not the mount nor the rider.</summary>
        internal float GroundAt(Vector3 point, Transform? rider)
        {
            int count = Physics.RaycastNonAlloc(new Ray(point + Vector3.up * 1.2f, Vector3.down), hits, 4f, boarding.obstacles, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, height = point.y;
            for (int i = 0; i < count; i++)
            {
                if (Own(hits[i].collider.transform, rider) || hits[i].distance >= best) continue;
                best = hits[i].distance;
                height = hits[i].point.y;
            }
            return height;
        }

        /// <summary>True when a rider of this height and radius fits standing with its feet there.</summary>
        internal bool IsClear(Vector3 feet, Transform? rider, float radius, float height)
        {
            var low = feet + Vector3.up * (radius + 0.2f);
            var high = feet + Vector3.up * Mathf.Max(radius + 0.25f, height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(low, high, radius, overlaps, boarding.obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Own(overlaps[i].transform, rider)) return false;
            return true;
        }

        bool Own(Transform hit, Transform? rider) => hit.IsChildOf(transform) || (rider != null && hit.IsChildOf(rider));

        /// <summary>Puts a rider's body where the ride has it this step.</summary>
        internal void PlaceRider(Transform rider, Vector3 hips, in RiderPlacement p)
        {
            var flat = Quaternion.Euler(0f, Heading, 0f);
            var seatPosition = SeatPosition;
            var seatRotation = SeatRotation;
            var local = StrandCharacter.V(p.Local);
            var level = seatPosition - flat * hips + flat * local;
            var seated = seatPosition - seatRotation * hips + flat * local;
            var world = Vector3.Lerp(level, seated, (float)p.SeatedPosition);
            if (p.Land > 0) world.y = Mathf.Lerp(world.y, GroundAt(world, rider), (float)p.Land);
            var rotation = Quaternion.Slerp(flat * Quaternion.Euler(0f, (float)p.Yaw, 0f), seatRotation, (float)p.SeatedRotation);
            rider.SetPositionAndRotation(world, rotation);
        }

        /// <summary>A rider started getting on (or ended): its colliders are not ground nor walls to the mount meanwhile.</summary>
        internal void Carry(Transform? rider) => ignore = rider;

        // ---------------------------------------------------------------- animation and sounds

        void Update()
        {
            var state = State;
            if (state == null) return;
            Wire(state);
            Animate(state);
            Hooves(state);
        }

        void Hash(Animator a)
        {
            if (hashedFor == a && hashedPrefix == animations.prefix) return;
            hashedFor = a;
            hashedPrefix = animations.prefix;
            for (int i = 0; i < states.Length; i++) states[i] = UnityEngine.Animator.StringToHash(animations.prefix + (MountPose)i);
            speedHash = Param(a, "Speed", out hasSpeed);
            turnHash = Param(a, "Turn", out hasTurn);
            rateHash = Param(a, "Rate", out hasRate);
            jumpTimeHash = Param(a, "JumpTime", out hasJumpTime);
            showing = (MountPose)(-1);
        }

        int Param(Animator a, string name, out bool has)
        {
            int hash = UnityEngine.Animator.StringToHash(animations.prefix + name);
            has = false;
            foreach (var p in a.parameters)
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Float) has = true;
            return hash;
        }

        void Animate(MountState state)
        {
            var a = FindAnimator();
            if (a == null || a.runtimeAnimatorController == null || !a.isActiveAndEnabled) return;
            Hash(a);
            var model = state.Model;
            if (hasSpeed) a.SetFloat(speedHash, (float)model.Speed);
            if (hasTurn) a.SetFloat(turnHash, (float)model.Lean);
            if (hasRate) a.SetFloat(rateHash, 1f);
            if (hasJumpTime) a.SetFloat(jumpTimeHash, (float)state.Poses.JumpTime);
            var pose = state.Poses.Pose;
            if (pose != showing)
            {
                int hash = states[(int)pose];
                if (!a.HasState(0, hash)) hash = states[(int)MountPose.Move];
                showing = pose;
                if (a.HasState(0, hash)) a.CrossFadeInFixedTime(hash, animations.blend, 0, 0f);
            }
            var info = a.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == states[(int)MountPose.Move]) Cycle = Mathf.Repeat(info.normalizedTime, 1f);
        }

        void Wire(MountState state)
        {
            if (wired) return;
            wired = true;
            state.Model.Landed += OnLanded;
        }

        void Unwire()
        {
            if (!wired) return;
            wired = false;
            if (State is MountState s) s.Model.Landed -= OnLanded;
        }

        void OnLanded(double impact)
        {
            if (impact < 1.5) return;
            Step(1f);
            Step(0.8f);
        }

        /// <summary>Called when a rider gets on (a snort).</summary>
        internal void OnSeated() => Play(sounds.snort, sounds.voiceVolume * 0.7f);

        void Hooves(MountState state)
        {
            var pose = state.Poses.Pose;
            if (pose == MountPose.Neigh && heard != MountPose.Neigh && sounds.neighs.Length > 0)
                Play(sounds.neighs[Random.Range(0, sounds.neighs.Length)], sounds.voiceVolume);
            heard = pose;
            int beats = Beats(state.Model.Gait);
            if (pose != MountPose.Move || beats == 0)
            {
                beat = -1;
                return;
            }
            int now = Mathf.FloorToInt(Cycle * beats) % beats;
            if (now == beat) return;
            bool first = beat < 0;
            beat = now;
            if (!first) Step(Mathf.Lerp(0.55f, 1f, (int)state.Model.Gait / (float)(int)Gait.Gallop));
        }

        static int Beats(Gait gait) => gait switch
        {
            Gait.Walk => 4,
            Gait.Trot => 2,
            Gait.Canter => 3,
            Gait.Gallop => 4,
            _ => 0,
        };

        void Step(float loudness)
        {
            if (sounds.steps.Length > 0) Play(sounds.steps[Random.Range(0, sounds.steps.Length)], sounds.stepVolume * loudness);
        }

        void Play(AudioClip? clip, float volume)
        {
            if (clip != null && sounds.source != null) sounds.source.PlayOneShot(clip, volume);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + transform.forward * ground.frontProbe, 0.08f);
            Gizmos.DrawWireSphere(transform.position - transform.forward * ground.rearProbe, 0.08f);
            Gizmos.color = new Color(1f, 0.6f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * ground.chestHeight + transform.forward * (ground.chestAhead - ground.bodyRadius), ground.bodyRadius);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * ground.chestHeight - transform.forward * (ground.rumpBehind - ground.bodyRadius), ground.bodyRadius);
            Gizmos.color = new Color(1f, 0.85f, 0.3f);
            Gizmos.DrawWireSphere(SeatPosition, 0.08f);
            Gizmos.DrawLine(SeatPosition, SeatPosition + SeatRotation * Vector3.forward * 0.4f);
        }
    }
}
