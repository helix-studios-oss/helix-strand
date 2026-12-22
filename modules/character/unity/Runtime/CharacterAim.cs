#nullable enable
using System;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// Holds something (a gun, a bow, a torch) in both hands with IK: carried low in front, and raised and pointed where
    /// the main camera looks while it aims, with the body turned that way. In first person it always aims, so the
    /// arms and what they hold show in front of the camera. Needs IK Pass on the Animator layer; with the Animation
    /// hold the controller's gun poses hold it instead, and it is applied after the Animator (see <see cref="hold"/>).
    /// The held object points along its forward (blue) axis; a child named "Grip" is where the right hand holds it
    /// (else its origin), a child named "Support" where the left hand does (else the left hand lets go), a child named
    /// "Stock" the butt of a rifle, which rests against the shoulder while aiming, and a child named "Magazine" where
    /// the left hand changes the magazine in a reload (else under the grip). They can be children at any depth (a
    /// Support on a pump moves with it). Keep it out of the hand bones (a child of the character itself): the hands
    /// follow it, not the other way around.
    /// </summary>
    [Serializable]
    [StrandSection(Icon = "crosshair", Title = "IK: Aim")]
    public sealed class CharacterAim
    {
        /// <summary>Who places the hands: IK alone, the Animator's poses, or the poses with the TPS Kit's aim (see <see cref="hold"/>).</summary>
        public enum HoldMode { IK, Animation, Kit }

        public bool enabled = false;

        [Tooltip("What it holds. Empty: what another module puts in its hands (the Shooter module: the gun in its hands), else nothing.")]
        public Transform? held;

        [Tooltip("IK: the hands hold it in poses of their own, carried low in front and raised to where the camera looks (any controller). " +
                 "Animation: the Animator's poses hold it (a controller with gun animations: idle, walk, aim, shots): it follows the right hand, and its child \"Grip\" is turned like the hand bone that holds it; " +
                 "while it aims the chest and the arm turn it to where the camera looks, and the left hand stays on its Support. Applied after the Animator, without IK Pass. " +
                 "Kit: as the TPS Game Kit holds a gun: the Animator's poses carry it, and while it aims the IK puts the right hand in front of the spine, turned to where the camera looks " +
                 "(Fire Hold), the head and a little of the body look there and the gun points there; a gun with a Stock has its Support in the left hand always, a handgun while it aims. Needs IK Pass.")]
        public HoldMode hold = HoldMode.IK;

        [Tooltip("Held to aim.")]
        [StrandInput] public string input = "<Mouse>/rightButton|<Gamepad>/leftTrigger";

        [Tooltip("Seconds it keeps aiming after letting go, or after a shot.")]
        [Min(0f)] public float stay = 0.6f;

        [Tooltip("While it aims it turns to where the camera looks, and walks sideways and back (strafes).")]
        public bool faceCamera = true;

        [Tooltip("It aims straight ahead of where it faces, not where the camera looks, and doesn't turn to aim (a camera from the side or in front). Its guns should aim along their muzzle.")]
        public bool aimAhead = false;

        [Tooltip("Animation hold, third person: while it aims, how much the upper body is held upright, so the walk (sideways above all) doesn't sway the sights. 0: as the animation has it.")]
        [Range(0f, 1f)] public float steady = 0.75f;

        [Tooltip("Animation hold, third person: while it aims, how much the gun comes up to the eyes at nearly arm's length, the head up behind it, whatever the animation's aim pose. 0: where the animation holds it.")]
        [Range(0f, 1f)] public float sight = 0f;

        [Tooltip("With Sight: where the gun is held from the eyes, in arm lengths: right, up, and forward toward the target.")]
        public Vector3 sightHold = new Vector3(0.08f, -0.07f, 0.9f);

        [Tooltip("While it aims it walks steadily, at this share of its walk speed, and does not run (the player's input). 0: it moves as usual.")]
        [Range(0f, 1f)] public float aimWalk = 0f;

        [Tooltip("Third person, standing while it aims: the feet stay put until the aim is this many degrees to a side, then it steps round to it (a module plays the steps, see Turning). 0: it turns with the aim at once.")]
        [Range(0f, 180f)] public float turnInPlace = 0f;

        [Tooltip("Degrees a second it turns while it steps round (Turn In Place); as fast as its steps.")]
        [Min(1f)] public float turnRate = 360f;

        [Tooltip("Always aim while the main camera is at its head (first person).")]
        public bool firstPerson = true;

        [Tooltip("Kit hold: where the right hand holds a handgun (no Stock) while it aims, from the top of the spine (the bone under the neck), along where the camera looks: right, up and forward, meters (the TPS Game Kit's).")]
        public Vector3 fireHold = new Vector3(0.212f, 0.227f, 0.407f);

        [Tooltip("Kit hold: the same for a gun with a Stock (a rifle).")]
        public Vector3 fireLongHold = new Vector3(0.207f, 0.14f, 0.24f);

        [Tooltip("Where the right hand holds it while aiming, from the right shoulder: right, up and forward along the aim, meters.")]
        public Vector3 aimHold = new Vector3(-0.06f, -0.04f, 0.42f);

        [Tooltip("The same in first person, from the camera (right, up, forward), where it shows in the lower right of the view.")]
        public Vector3 firstPersonHold = new Vector3(0.14f, -0.2f, 0.28f);

        [Tooltip("Where the butt of a rifle (a child named \"Stock\" of what it holds) rests while aiming, from the right shoulder; then the grip goes where the rifle puts it. In third person.")]
        public Vector3 stockHold = new Vector3(-0.07f, -0.03f, 0.06f);

        [Tooltip("Where the right hand carries it lowered, from the right shoulder: right, up, forward in the body's space.")]
        public Vector3 lowHold = new Vector3(-0.1f, -0.3f, 0.32f);

        [Tooltip("Degrees it points down when lowered.")]
        [Range(0f, 90f)] public float lowAngle = 35f;

        [Tooltip("How much the spine turns to the aim (the head always does).")]
        [Range(0f, 1f)] public float body = 0.6f;

        [Tooltip("Seconds it takes to raise and to lower.")]
        [Min(0.01f)] public float raiseTime = 0.12f;

        [Tooltip("Turn of the right hand on the grip, degrees.")]
        public Vector3 rightHandTurn = Vector3.zero;

        [Tooltip("Turn of the left hand on the support, degrees.")]
        public Vector3 leftHandTurn = new Vector3(0f, 0f, 0f);

        [Tooltip("Degrees the body leans out round cover at full lean (the Shooter module's lean buttons). Kit and Animation holds.")]
        [Range(0f, 45f)] public float leanAngle = 22f;

        [Tooltip("First person, aiming down the sights (a Shooter sight): meters in front of the eye the gun's \"Sight\" point comes to.")]
        [Min(0.05f)] public float downSightDistance = 0.24f;

        // Seconds a thing just taken needs to come up from the hip.
        const float DrawTime = 0.3f;
        // When the left hand reaches each stop of a reload (see ReloadHand), as parts of the reload. The new magazine
        // goes in at 0.72: the Shooter module plays its sound a moment before (ShotEffects.ReloadEndAt).
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly float[] ReloadTimes = { 0f, 0.10f, 0.20f, 0.38f, 0.46f, 0.64f, 0.72f, 0.82f, 0.93f };

        float raise;
        float raisedUntil = -1f;
        float kickBack, kickAngle, kickTwist;
        float draw;
        Transform? drawn;
        // Animation hold: the turn from where the animation points it to the aim, in the character's space, and until when a shot's animation kicks it.
        Quaternion aimFix = Quaternion.identity;
        float recoilUntil = -1f;

        /// <summary>What another module puts in its hands when <see cref="held"/> is empty (the Shooter module's gun).</summary>
        public Transform? Holding { get; set; }

        /// <summary>
        /// How far the reload of what it holds is, 0 to 1; negative when it is not reloading. The gun tips up, the left
        /// hand takes the magazine out, goes to the belt for a new one and puts it in. A module sets it every frame (the
        /// Shooter module, from its gun).
        /// </summary>
        public float Reload { get; set; } = -1f;

        /// <summary>
        /// How much an animation of the hands has them now, 0 to 1: a reload or a draw that the Animator plays (the
        /// Shooter module sets it every frame). In third person, with the Animation hold, it leaves them to it: the arms
        /// stop turning to the aim, the left hand lets go of the Support, and its own draw and reload moves are left out.
        /// </summary>
        public float Busy { get; set; }

        /// <summary>Leaning out round cover: -1 left, 1 right, 0 upright (the Shooter module sets it every frame); it eases there.</summary>
        public float Lean { get; set; }

        /// <summary>1 to aim down the sights in first person (the Shooter module, from its gun's sight): its "Sight" point to the eye.</summary>
        public float DownSight { get; set; }

        /// <summary>
        /// Another module's point to aim at instead of what the middle of the screen shows (the Shooter module's guns that aim at
        /// the mouse cursor, top-down or from the side): it faces it while it aims, and points what it holds at it. Null: none.
        /// </summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static Func<StrandCharacter, Vector3?>? Target;

        float lean, downSight;

        /// <summary>What it holds now: the field, else <see cref="Holding"/>; null when that is missing or inactive.</summary>
        public Transform? Current
        {
            get
            {
                var h = held != null ? held : Holding;
                return h != null && h.gameObject.activeInHierarchy ? h : null;
            }
        }

        /// <summary>How raised it is: 0 lowered, 1 aiming.</summary>
        public float Raised => raise;

        /// <summary>True while it aims (the button, first person, or a moment after <see cref="Raise"/>).</summary>
        public bool Aiming { get; private set; }

        /// <summary>The share of its walk speed it moves at, not running: Aim Walk while it aims (not just from being in first person), else 1.</summary>
        public float WalkShare { get; private set; } = 1f;

        /// <summary>While it steps round to the aim (Turn In Place): 1 to the right, -1 to the left, else 0.</summary>
        public int Turning { get; private set; }

        // Where it faces as it steps round (yaw, degrees), turning at the Turn Rate, and how far the aim is from its facing.
        float stepYaw, aimOff;

        // Kit hold: where the top of the spine was on the body after the last frame (the pivot the hand is held from) and since when it is known.
        Vector3 spineLocal;
        bool spineKnown;
        // The TPS Game Kit's turns of the right hand (an IK goal) on its pivot: a handgun's, a rifle's.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Quaternion KitHand = new Quaternion(-0.127205f, 0.029374f, -0.658105f, 0.741522f),
            KitLongHand = new Quaternion(-0.073066f, 0.067055f, -0.733132f, 0.672817f);

        /// <summary>Aims for at least <paramref name="seconds"/> (a module calls it when its gun fires).</summary>
        public void Raise(float seconds) => raisedUntil = Mathf.Max(raisedUntil, Time.time + Mathf.Max(0f, seconds));

        /// <summary>
        /// A shot's animation kicks what it holds for <paramref name="seconds"/> (the Animation hold): meanwhile the aim follows
        /// the target slowly, so the kick shows instead of being held on the target.
        /// </summary>
        public void Recoil(float seconds) => recoilUntil = Mathf.Max(recoilUntil, Time.time + Mathf.Max(0f, seconds));

        /// <summary>Kicks what it holds back (meters) and up (degrees); it eases back by itself.</summary>
        public void Kick(float back, float degrees)
        {
            kickBack = Mathf.Min(0.15f, kickBack + back);
            kickAngle = Mathf.Min(25f, kickAngle + degrees);
            // Never straight up twice: each kick also twists a little to a side.
            kickTwist = Mathf.Clamp(kickTwist + UnityEngine.Random.Range(-0.4f, 0.4f) * degrees, -8f, 8f);
        }

        /// <summary>Where it faces while it aims (with Face Camera), else null for the Rotation slot to decide.</summary>
        internal Vector3? Facing(StrandCharacter character)
        {
            // Aiming at a point another module gives (the cursor): it faces it.
            if (enabled && Aiming && Current != null && Target?.Invoke(character) is Vector3 at)
            {
                Turning = 0;
                var toward = Vector3.ProjectOnPlane(at - character.transform.position, Vector3.up);
                return toward.sqrMagnitude > 0.01f ? toward.normalized : (Vector3?)null;
            }
            var cam = UnityEngine.Camera.main;
            var forward = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.zero;
            if (!enabled || !faceCamera || aimAhead || !Aiming || Current == null || forward.sqrMagnitude < 1e-6f) { Turning = 0; return null; }
            // Turn In Place: standing (not crouched), the feet stay put until the aim is far enough to a side, then it steps round.
            var facing = Vector3.ProjectOnPlane(character.transform.forward, Vector3.up);
            bool standing = character.State is { } s && s.Grounded && !s.IsMoving && !s.Crouching;
            if (turnInPlace <= 0f || !standing || facing.sqrMagnitude < 1e-6f || InFirstPerson(character)) { Turning = 0; return forward; }
            float off = Vector3.SignedAngle(facing, forward, Vector3.up);
            aimOff = Mathf.Abs(off);
            if (Turning == 0)
            {
                if (aimOff < turnInPlace) return facing;
                Turning = off > 0f ? 1 : -1;
                stepYaw = Vector3.SignedAngle(Vector3.forward, facing, Vector3.up);
            }
            if (aimOff < 3f) { Turning = 0; return forward; }
            // A goal that steps round at the Turn Rate on its own (one a step ahead of where the body is would be followed
            // only a fraction of the way each frame, the turn's smoothing, and the turn would crawl), on the side it
            // started to (a 180 has two), unless the aim came back well round the other way.
            float aimYaw = Vector3.SignedAngle(Vector3.forward, forward, Vector3.up);
            float left = Mathf.Repeat(Turning > 0 ? aimYaw - stepYaw : stepYaw - aimYaw, 360f);
            if (left > 240f) { Turning = -Turning; left = 360f - left; }
            stepYaw += Turning * Mathf.Min(left, turnRate * Time.deltaTime);
            return Quaternion.Euler(0f, stepYaw, 0f) * Vector3.forward;
        }

        /// <summary>Reads the button and eases up or down; every frame, before the IK pass.</summary>
        internal void Update(StrandCharacter character, float dt)
        {
            if (!enabled) { raise = 0f; Aiming = false; WalkShare = 1f; Turning = 0; lean = 0f; downSight = 0f; return; }
            bool button = character.PlayerControlled && !string.IsNullOrEmpty(input) && InputBinding.IsHeld(input);
            if (button) Raise(stay);
            bool up = Current != null && (button || Time.time < raisedUntil);
            Aiming = up || (Current != null && firstPerson && InFirstPerson(character));
            if (!Aiming) Turning = 0;
            WalkShare = up && aimWalk > 0f ? aimWalk : 1f;
            // Stepping round to an aim far behind, the gun comes down until it nearly faces it.
            raise = Mathf.MoveTowards(raise, Aiming && !(Turning != 0 && aimOff > 90f) ? 1f : 0f, dt / raiseTime);
            // Kicks spring back fast.
            float keep = Mathf.Exp(-dt * 14f);
            kickBack *= keep;
            kickAngle *= keep;
            kickTwist *= keep;
            // Something new in its hands comes up from the hip.
            var now = Current;
            if (now != drawn)
            {
                drawn = now;
                draw = now != null ? 1f : 0f;
            }
            draw = Mathf.MoveTowards(draw, 0f, dt / DrawTime);
            lean = Mathf.MoveTowards(lean, Current != null ? Mathf.Clamp(Lean, -1f, 1f) : 0f, dt * 4f);
            downSight = Mathf.MoveTowards(downSight, Aiming && Current != null ? Mathf.Clamp01(DownSight) : 0f, dt / 0.15f);
        }

        /// <summary>The upper body leans out (rolled about where it faces), most at the base of the spine; the head stays nearer level.</summary>
        void LeanBody(Animator animator, Transform root)
        {
            if (Mathf.Abs(lean) < 1e-3f) return;
            var axis = Vector3.ProjectOnPlane(root.forward, Vector3.up);
            if (axis.sqrMagnitude < 1e-6f) return;
            axis.Normalize();
            // A positive turn about the forward axis tips the top to the left: a lean to the right is negative.
            float angle = -Mathf.SmoothStep(0f, 1f, Mathf.Abs(lean)) * Mathf.Sign(lean) * leanAngle;
            void Turn(HumanBodyBones bone, float share)
            {
                var t = animator.GetBoneTransform(bone);
                if (t != null) t.rotation = Quaternion.AngleAxis(angle * share, axis) * t.rotation;
            }
            Turn(HumanBodyBones.Spine, 0.45f);
            Turn(HumanBodyBones.Chest, 0.35f);
            Turn(HumanBodyBones.UpperChest, 0.2f);
            Turn(HumanBodyBones.Head, -0.4f);
        }

        /// <summary>
        /// First person, down the sights: where the right hand holds it and how it is turned so its "Sight" point (else a little
        /// above its Muzzle, level with the grip) sits in the middle of the view, Down Sight Distance in front of the eye.
        /// </summary>
        bool SightGrip(Transform item, Transform? gripPoint, UnityEngine.Camera cam, out Vector3 grip, out Quaternion turn)
        {
            grip = default;
            turn = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
            var back = Quaternion.Inverse(item.rotation);
            var gripLocal = back * ((gripPoint != null ? gripPoint.position : item.position) - item.position);
            Vector3 sightLocal;
            if (Part(item, "Sight") is Transform sight) sightLocal = back * (sight.position - item.position);
            else if (Part(item, "Muzzle") is Transform muzzle)
            {
                var m = back * (muzzle.position - item.position);
                sightLocal = new Vector3(m.x, m.y + 0.025f, gripLocal.z);
            }
            else return false;
            var at = cam.transform.position + cam.transform.forward * downSightDistance - turn * sightLocal;
            grip = at + turn * gripLocal;
            return true;
        }

        /// <summary>A child of what it holds by name, at any depth.</summary>
        static Transform? Part(Transform item, string name)
        {
            var direct = item.Find(name);
            if (direct != null) return direct;
            foreach (Transform child in item)
                if (Part(child, name) is Transform found) return found;
            return null;
        }

        /// <summary>
        /// Where the left hand is at a part (0 to 1) of a reload: from the support to the magazine, down with it
        /// (pulled), to the belt for a new one, back under the gun, in, and to the support again.
        /// </summary>
        internal static Vector3 ReloadHand(Vector3 support, Vector3 magazine, Vector3 pulled, Vector3 belt, float part)
        {
            Vector3 Stop(int i) => i == 0 || i == 8 ? support : i == 1 || i == 6 || i == 7 ? magazine : i == 2 || i == 5 ? pulled : belt;
            int next = 1;
            while (next < ReloadTimes.Length - 1 && part > ReloadTimes[next]) next++;
            float k = Mathf.InverseLerp(ReloadTimes[next - 1], ReloadTimes[next], part);
            return Vector3.Lerp(Stop(next - 1), Stop(next), Mathf.SmoothStep(0f, 1f, k));
        }

        static bool InFirstPerson(StrandCharacter character)
        {
            var cam = UnityEngine.Camera.main;
            var animator = character.Animation.FindAnimator(character);
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return cam != null && head != null && (cam.transform.position - head.position).sqrMagnitude < 0.35f * 0.35f;
        }

        internal void Apply(StrandCharacter character, Animator animator, float dt)
        {
            var item = Current;
            if (!enabled || item == null || !animator.isHuman || character.State?.Ragdoll == true) return;
            if (hold == HoldMode.Kit) { Fire(character, animator, item); return; }
            if (hold != HoldMode.IK) return;
            var upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var cam = UnityEngine.Camera.main;
            if (upperArm == null || cam == null) return;

            var root = character.transform;
            var shoulder = upperArm.position;
            var target = AimPoint(character, cam);
            var look = Look(character, cam);

            // Lowered: in front, pointing down along where the body faces.
            var bodyTurn = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized, Vector3.up);
            var lowGrip = shoulder + bodyTurn * lowHold;
            var lowTurn = bodyTurn * Quaternion.Euler(lowAngle, 0f, 0f);

            // Raised: from the shoulder toward what the camera looks at; a rifle with its stock against the shoulder.
            bool fp = firstPerson && InFirstPerson(character);
            if (!fp) target = InFront(target, shoulder, look, root.forward);
            var gripPoint = Part(item, "Grip");
            var stock = fp ? null : Part(item, "Stock");
            var toTarget = target - shoulder;
            var aimTurn = Quaternion.LookRotation(toTarget.sqrMagnitude > 1e-6f ? toTarget : root.forward, Vector3.up);
            var aimGrip = stock != null
                ? shoulder + aimTurn * (stockHold + item.InverseTransformPoint(gripPoint != null ? gripPoint.position : item.position) - item.InverseTransformPoint(stock.position))
                : fp ? cam.transform.position + cam.transform.rotation * firstPersonHold
                : shoulder + aimTurn * aimHold;
            var fromGrip = target - aimGrip;
            if (fromGrip.sqrMagnitude > 0.04f) aimTurn = Quaternion.LookRotation(fromGrip, Vector3.up);

            float r = Mathf.SmoothStep(0f, 1f, raise);
            var turn = Quaternion.Slerp(lowTurn, aimTurn, r);
            var grip = Vector3.Lerp(lowGrip, aimGrip, r);
            float busy = Handle(ref grip, ref turn, bodyTurn, 1f, out float reload);

            // Put the held object so its grip is in the right hand's place.
            item.rotation = turn;
            item.position += grip - (gripPoint != null ? gripPoint.position : item.position);

            // The hands onto it. A hand's IK rotation points its fingers forward with the palm down, like a foot's: the
            // right hand rolls its palm to the left, onto the grip, the left hand its palm to the right.
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKPosition(AvatarIKGoal.RightHand, grip);
            animator.SetIKRotation(AvatarIKGoal.RightHand, turn * Quaternion.Euler(0f, 0f, -90f) * Quaternion.Euler(rightHandTurn));
            var support = Part(item, "Support");
            var leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            float left = support != null ? 1f : 0f;
            if (support != null && leftArm != null && leftElbow != null && leftHand != null)
            {
                // Out of the left arm's reach (a rifle's handguard in first person) the hand lets go instead of reaching.
                float reach = Vector3.Distance(leftArm.position, leftElbow.position) + Vector3.Distance(leftElbow.position, leftHand.position);
                left = Mathf.Clamp01((reach * 1.15f - Vector3.Distance(leftArm.position, support.position)) / (reach * 0.15f));
            }
            var leftAt = support != null ? support.position : grip;
            if (busy > 0f)
            {
                // A hand that was not on it (no Support) comes to the magazine and lets go from there.
                leftAt = ReloadLeft(item, animator, root, bodyTurn, grip, support != null ? leftAt : (Vector3?)null, reload);
                left = Mathf.Max(left, busy);
            }
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, left);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, left);
            if (left > 0f)
            {
                animator.SetIKPosition(AvatarIKGoal.LeftHand, leftAt);
                // Its palm turns up under the magazine while it reloads.
                animator.SetIKRotation(AvatarIKGoal.LeftHand, turn * Quaternion.Euler(0f, 0f, 90f + 50f * busy) * Quaternion.Euler(leftHandTurn));
            }
            // Elbows out and down.
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.5f);
            animator.SetIKHintPosition(AvatarIKHint.RightElbow, shoulder + bodyTurn * new Vector3(0.35f, -0.35f, -0.1f));
            if (left > 0f && leftArm != null)
            {
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0.5f * left);
                animator.SetIKHintPosition(AvatarIKHint.LeftElbow, leftArm.position + bodyTurn * new Vector3(-0.3f, -0.35f, 0.05f));
            }

            // The spine and the head turn to the aim.
            if (r > 0f)
            {
                animator.SetLookAtWeight(r, body * r, 1f, 0f, 0.5f);
                animator.SetLookAtPosition(target);
            }
        }

        /// <summary>
        /// The kick, the draw from the hip and the reload on top of where the right hand holds it (<paramref name="grip"/>,
        /// turned <paramref name="turn"/>); the draw and the reload as much as <paramref name="own"/> (the rest is an
        /// animation's). Returns how busy the reload is (0 to 1).
        /// </summary>
        float Handle(ref Vector3 grip, ref Quaternion turn, Quaternion bodyTurn, float own, out float reload)
        {
            grip -= turn * Vector3.forward * kickBack;
            turn *= Quaternion.Euler(-kickAngle, kickTwist, kickTwist * 0.5f);

            // Just taken: it comes up from the hip, pointing down.
            if (draw > 0f && own > 0f)
            {
                float d = Mathf.SmoothStep(0f, 1f, draw) * own;
                grip += bodyTurn * new Vector3(0.04f, -0.22f, -0.18f) * d;
                turn = Quaternion.Slerp(turn, bodyTurn * Quaternion.Euler(75f, 0f, 0f), d);
            }

            // Reloading: closer to the chest, its muzzle up and its magazine turned to the left hand; a tap as the new one goes in.
            reload = Mathf.Clamp01(Reload);
            float busy = Reload < 0f ? 0f : Mathf.SmoothStep(0f, 1f, reload / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - reload) / 0.14f) * own;
            if (busy > 0f)
            {
                float tap = Mathf.Clamp01(1f - Mathf.Abs(reload - ReloadTimes[6]) / 0.04f);
                grip += turn * new Vector3(-0.03f, -0.04f + 0.015f * tap, -0.07f) * busy;
                turn *= Quaternion.Euler(-22f * busy, 0f, -32f * busy);
            }
            return busy;
        }

        /// <summary>Where the left hand is in a reload, from <paramref name="start"/> (its place on the support; null: it starts at the magazine).</summary>
        static Vector3 ReloadLeft(Transform item, Animator animator, Transform root, Quaternion bodyTurn, Vector3 grip, Vector3? start, float reload)
        {
            var magazine = Part(item, "Magazine") is Transform well ? well.position : grip - item.up * 0.1f;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var belt = (hips != null ? hips.position : root.position + Vector3.up * 0.95f) + bodyTurn * new Vector3(-0.17f, 0.02f, 0.12f);
            return ReloadHand(start ?? magazine, magazine, magazine - item.up * 0.12f, belt, reload);
        }

        /// <summary>
        /// The Animation hold, after the Animator has posed the body (LateUpdate): what it holds follows the right hand as
        /// the animation holds it; while it aims, the chest turns its share (Body) and the right arm the rest, about the
        /// shoulder, so it points where the camera looks; then the kick, draw and reload; the left hand keeps its place on it
        /// (its Support, else where the animation had it).
        /// </summary>
        internal void Hold(StrandCharacter character, float dt)
        {
            var item = Current;
            if (!enabled || item == null || character.State?.Ragdoll == true) return;
            if (hold == HoldMode.Kit) { Carry(character, item); return; }
            if (hold != HoldMode.Animation) return;
            var animator = character.Animation.FindAnimator(character);
            var cam = UnityEngine.Camera.main;
            if (animator == null || !animator.isHuman || cam == null) return;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (hand == null || elbow == null || upperArm == null) return;
            var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);

            LeanBody(animator, character.transform);
            float r = Mathf.SmoothStep(0f, 1f, raise);
            bool fp = firstPerson && InFirstPerson(character);
            // An animation of the hands (a reload, a draw) has them in third person; in first person they keep it in view.
            float hands = fp ? 0f : Mathf.Clamp01(Busy);
            if (!fp) Steady(animator, steady * r * (1f - hands));

            var root = character.transform;
            var bodyTurn = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized, Vector3.up);
            var gripPoint = Part(item, "Grip");
            // How the hand bone sits on it: the Grip's turn in its space.
            var inHand = gripPoint != null ? Quaternion.Inverse(item.rotation) * gripPoint.rotation : Quaternion.identity;
            // As the animation holds it, and the left hand on it then.
            var animTurn = hand.rotation * Quaternion.Inverse(inHand);
            var animGrip = hand.position;
            var leftOn = leftHand != null ? Quaternion.Inverse(animTurn) * (leftHand.position - animGrip) : Vector3.zero;
            var leftTurnOn = leftHand != null ? Quaternion.Inverse(animTurn) * leftHand.rotation : Quaternion.identity;

            var target = AimPoint(character, cam);
            var look = Look(character, cam);
            if (!fp) target = InFront(target, upperArm.position, look, root.forward);
            Quaternion turn;
            Vector3 grip;
            if (fp)
            {
                // At the eyes: in the lower right of the view, as in the IK hold.
                var fpGrip = cam.transform.position + cam.transform.rotation * firstPersonHold;
                var to = target - fpGrip;
                turn = Quaternion.Slerp(animTurn, Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to : look, Vector3.up), r);
                grip = Vector3.Lerp(animGrip, fpGrip, r);
                if (downSight > 0f && SightGrip(item, gripPoint, cam, out var eyeGrip, out var eyeTurn))
                {
                    float k = Mathf.SmoothStep(0f, 1f, downSight) * r;
                    grip = Vector3.Lerp(grip, eyeGrip, k);
                    turn = Quaternion.Slerp(turn, eyeTurn, k);
                }
            }
            else
            {
                // The turn from where the animation points it to the target. While a shot's animation kicks it, followed
                // slowly (in the character's space, so turning still carries it), or the kick would be pulled straight back.
                var to = target - animGrip;
                var now = Toward(animTurn * Vector3.forward, to.sqrMagnitude > 1e-4f ? to : root.forward, 90f);
                var local = Quaternion.Inverse(root.rotation) * now * root.rotation;
                aimFix = Time.time < recoilUntil ? Quaternion.Slerp(aimFix, local, 1f - Mathf.Exp(-dt / 0.25f)) : local;
                var fix = Quaternion.Slerp(Quaternion.identity, root.rotation * aimFix * Quaternion.Inverse(root.rotation), r * (1f - hands));
                TurnSpine(animator, fix, body);
                // The rest about the shoulder (the spine moved the arm), and the head with it.
                var rest = Quaternion.Slerp(Quaternion.identity, fix, 1f - body);
                var shoulder = upperArm.position;
                turn = rest * hand.rotation * Quaternion.Inverse(inHand);
                grip = shoulder + rest * (hand.position - shoulder);
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) head.rotation = Quaternion.Slerp(Quaternion.identity, rest, 0.8f) * head.rotation;
                // Handguns only (the left hand by the right, or none): a long gun keeps its stock at the shoulder.
                var foreHand = Part(item, "Support");
                float s = foreHand != null && gripPoint != null && Vector3.Distance(foreHand.position, gripPoint.position) > 0.2f ? 0f : sight * r * (1f - hands);
                if (s > 0f && head != null) Sight(animator, head, target, s, sightHold, ref grip, ref turn);
            }
            float busy = Handle(ref grip, ref turn, bodyTurn, 1f - hands, out float reload);

            // The right hand there, and what it holds where the hand got (short of a grip out of reach).
            Reach(upperArm, elbow, hand, grip, elbow.position);
            hand.rotation = turn * inHand;
            item.rotation = turn;
            item.position += hand.position - (gripPoint != null ? gripPoint.position : item.position);

            if (leftHand == null || leftElbow == null || leftArm == null) return;
            var support = Part(item, "Support");
            var leftAt = support != null ? support.position : hand.position + turn * leftOn;
            float left = 1f;
            if (support != null)
            {
                // Out of the left arm's reach (a rifle's handguard in first person) the hand lets go instead of reaching.
                float reach = Vector3.Distance(leftArm.position, leftElbow.position) + Vector3.Distance(leftElbow.position, leftHand.position);
                left = Mathf.Clamp01((reach * 1.15f - Vector3.Distance(leftArm.position, support.position)) / (reach * 0.15f));
            }
            if (busy > 0f)
            {
                leftAt = ReloadLeft(item, animator, root, bodyTurn, hand.position, leftAt, reload);
                left = Mathf.Max(left, busy);
            }
            left *= 1f - hands;
            if (left <= 0f) return;
            Reach(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, leftAt, left), leftElbow.position);
            leftHand.rotation = Quaternion.Slerp(leftHand.rotation, turn * leftTurnOn, left);
        }

        /// <summary>How much the Kit hold aims now: raised, unless an animation of the hands (a reload, a draw) has them.</summary>
        float FireWeight => Mathf.SmoothStep(0f, 1f, raise) * (1f - Mathf.Clamp01(Busy));

        /// <summary>
        /// The Kit hold in the IK pass, as the TPS Game Kit aims: the right hand to its place in front of the top of the
        /// spine on a pivot turned as the camera looks (its Weapon Aim Rotation Center and weapon position references),
        /// kicked back by the shots, the elbow out and down, and the head (0.6) and the body (0.3) looking far along the
        /// camera while it faces that way.
        /// </summary>
        void Fire(StrandCharacter character, Animator animator, Transform item)
        {
            float w = FireWeight;
            var cam = UnityEngine.Camera.main;
            if (cam == null || !spineKnown) w = 0f;
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, w);
            if (w <= 0f) return;
            var root = character.transform;
            var pivot = root.TransformPoint(spineLocal);
            var look = Look(character, cam!);
            var target = Target?.Invoke(character) ?? (aimAhead ? pivot : cam!.transform.position) + look * 100f;
            var aim = Quaternion.LookRotation(look, Vector3.up);
            bool longGun = Part(item, "Stock") != null;
            var kick = Quaternion.Euler(-kickAngle, kickTwist, kickTwist * 0.5f);
            animator.SetIKPosition(AvatarIKGoal.RightHand, pivot + aim * (longGun ? fireLongHold : fireHold) - aim * kick * Vector3.forward * kickBack);
            animator.SetIKRotation(AvatarIKGoal.RightHand, aim * kick * (longGun ? KitLongHand : KitHand) * Quaternion.Euler(rightHandTurn));
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w / 1.2f);
            animator.SetIKHintPosition(AvatarIKHint.RightElbow, pivot + aim * new Vector3(2f, -3f, 1f));
            var flat = Vector3.ProjectOnPlane(target - pivot, Vector3.up);
            float facing = flat.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(root.forward, flat.normalized)) : 1f;
            animator.SetLookAtWeight(w * facing, 0.3f, 0.6f, 0f, 0.5f);
            animator.SetLookAtPosition(target);
        }

        /// <summary>
        /// The Kit hold after the Animator (LateUpdate): what it holds sits in the right hand as the hand holds it (the
        /// kit's guns are children of the hand), and while it aims it points at what the camera looks at; the left hand
        /// onto its Support (a gun with a Stock always, a handgun while it aims). Also keeps where the spine is for the IK pass.
        /// </summary>
        void Carry(StrandCharacter character, Transform item)
        {
            var animator = character.Animation.FindAnimator(character);
            if (animator == null || !animator.isHuman) return;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            // The kit's pivot: the last spine bone, under the neck (an Upper Chest or a Chest, or the Spine).
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var spine = head != null && head.parent != null ? head.parent.parent : null;
            if (hand == null || spine == null) return;
            var root = character.transform;
            LeanBody(animator, root);
            spineLocal = root.InverseTransformPoint(spine.position);
            spineKnown = true;

            var gripPoint = Part(item, "Grip");
            var inHand = gripPoint != null ? Quaternion.Inverse(item.rotation) * gripPoint.rotation : Quaternion.identity;
            // The left hand's turn on it as the animation holds it, kept as it is pointed.
            var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var leftOn = leftHand != null ? Quaternion.Inverse(hand.rotation * Quaternion.Inverse(inHand)) * leftHand.rotation : Quaternion.identity;
            float w = FireWeight;
            var cam = UnityEngine.Camera.main;
            if (w > 0f && cam != null)
            {
                // The IK put the hand in its place and nearly turned; the last of the turn here, so it points right at the aim
                // with the grip as the hand holds it (the kit's guns are turned in the hand to point along its pivot).
                var target = InFront(AimPoint(character, cam), hand.position, Look(character, cam), root.forward);
                var to = target - hand.position;
                if (to.sqrMagnitude > 1e-4f)
                    hand.rotation = Quaternion.Slerp(hand.rotation, Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(-kickAngle, kickTwist, kickTwist * 0.5f) * inHand, w);
            }
            var turn = hand.rotation * Quaternion.Inverse(inHand);
            item.rotation = turn;
            item.position += hand.position - (gripPoint != null ? gripPoint.position : item.position);
            // Down the sights in first person: the right arm brings it to the eye.
            if (downSight > 0f && cam != null && firstPerson && InFirstPerson(character) && SightGrip(item, gripPoint, cam, out var eyeGrip, out var eyeTurn)
                && animator.GetBoneTransform(HumanBodyBones.RightUpperArm) is Transform upper && animator.GetBoneTransform(HumanBodyBones.RightLowerArm) is Transform lower)
            {
                float k = Mathf.SmoothStep(0f, 1f, downSight) * (1f - Mathf.Clamp01(Busy));
                Reach(upper, lower, hand, Vector3.Lerp(hand.position, eyeGrip, k), lower.position);
                hand.rotation = Quaternion.Slerp(hand.rotation, eyeTurn * inHand, k);
                turn = hand.rotation * Quaternion.Inverse(inHand);
                item.rotation = turn;
                item.position += hand.position - (gripPoint != null ? gripPoint.position : item.position);
            }

            var support = Part(item, "Support");
            var leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (support == null || leftHand == null || leftElbow == null || leftArm == null) return;
            // Out of reach (a long gun as the feet step round) the hand reaches as far as it can, as the kit's IK does.
            float left = (Part(item, "Stock") != null ? 1f : w) * (1f - Mathf.Clamp01(Busy));
            if (left <= 0f) return;
            var leftTurn = leftHand.rotation;
            Reach(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, support.position, left), leftElbow.position);
            leftHand.rotation = Quaternion.Slerp(leftTurn, turn * leftOn, left);
        }

        /// <summary>
        /// <paramref name="share"/> of the way to the gun at the eyes: the shoulders squarer to the target, the head up over
        /// the neck, and the grip a little under the eye line toward the target, nearly at arm's length. It keeps its turn
        /// (a shot's flip), short of the parallax.
        /// </summary>
        static void Sight(Animator animator, Transform head, Vector3 target, float share, Vector3 hold, ref Vector3 grip, ref Quaternion turn)
        {
            // The shoulders square to the target (both arms out), the head still on it.
            var leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (leftArm != null && rightArm != null)
            {
                var across = Vector3.ProjectOnPlane(rightArm.position - leftArm.position, Vector3.up);
                var square = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(target - head.position, Vector3.up));
                if (across.sqrMagnitude > 1e-6f && square.sqrMagnitude > 1e-6f)
                {
                    var yaw = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(across, square, Vector3.up), -60f, 60f) * share * 0.7f, Vector3.up);
                    TurnSpine(animator, yaw, 1f);
                    head.rotation = Quaternion.Inverse(yaw) * head.rotation;
                }
            }
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (neck != null)
                neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(head.position - neck.position, Vector3.up), share * 0.75f) * neck.rotation;
            var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) return;
            float arm = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            // The head bone is about a tenth of an arm under the eyes.
            var eye = head.position + Vector3.up * (arm * 0.12f);
            var to = target - eye;
            if (to.sqrMagnitude < 1e-4f) return;
            var right = Vector3.Cross(Vector3.up, to).normalized;
            var sights = eye + (to.normalized * hold.z + Vector3.up * hold.y + right * hold.x) * arm;
            // Short of a locked elbow.
            var from = upper.position;
            sights = from + Vector3.ClampMagnitude(sights - from, arm * 0.96f);
            var at = Vector3.Lerp(grip, sights, share);
            turn = Quaternion.FromToRotation(target - grip, target - at) * turn;
            grip = at;
        }

        /// <summary>
        /// Where to point from the shoulder (<paramref name="from"/>): the target, kept in front and at most 50 degrees down
        /// or 60 up. A camera looking down at the feet puts the target on the floor under the gun or behind it, and
        /// reaching for that folds the body over; then it points along the camera (<paramref name="look"/>) instead.
        /// </summary>
        static Vector3 InFront(Vector3 target, Vector3 from, Vector3 look, Vector3 facing)
        {
            var to = target - from;
            var flat = Vector3.ProjectOnPlane(to, Vector3.up);
            var ahead = Vector3.ProjectOnPlane(look, Vector3.up);
            if (ahead.sqrMagnitude < 1e-6f) ahead = Vector3.ProjectOnPlane(facing, Vector3.up);
            if (ahead.sqrMagnitude < 1e-6f) return target;
            bool moved = flat.magnitude < 0.6f || Vector3.Dot(flat, ahead) <= 0f;
            if (moved)
            {
                to = look.normalized * Mathf.Max(to.magnitude, 2f);
                flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.sqrMagnitude < 1e-6f) flat = ahead;
            }
            float rise = Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg;
            float kept = Mathf.Clamp(rise, -50f, 60f);
            if (!moved && kept == rise) return target;
            var dir = flat.normalized * Mathf.Cos(kept * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(kept * Mathf.Deg2Rad);
            // Far along it, so the gun (in front of the shoulder) points the same way.
            return from + dir * Mathf.Max(to.magnitude, 20f);
        }

        /// <summary>
        /// The turn from <paramref name="from"/> to <paramref name="to"/> about the vertical first, at most
        /// <paramref name="maxYaw"/> degrees (a target further round is left to the feet), then up or down: never over the
        /// top or through the ground, as the shortest turn to a target behind the back would be.
        /// </summary>
        static Quaternion Toward(Vector3 from, Vector3 to, float maxYaw)
        {
            var flatFrom = Vector3.ProjectOnPlane(from, Vector3.up);
            var flatTo = Vector3.ProjectOnPlane(to, Vector3.up);
            if (flatFrom.sqrMagnitude < 1e-6f || flatTo.sqrMagnitude < 1e-6f) return Quaternion.FromToRotation(from, to);
            var yaw = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(flatFrom, flatTo, Vector3.up), -maxYaw, maxYaw), Vector3.up);
            var turned = yaw * from;
            float rise = Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f));
            var wanted = Vector3.ProjectOnPlane(turned, Vector3.up).normalized * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
            return Quaternion.FromToRotation(turned, wanted) * yaw;
        }

        /// <summary>Turns the spine <paramref name="share"/> of the way to upright (the spine bone to the neck), so the walk's sway leaves the aim.</summary>
        static void Steady(Animator animator, float share)
        {
            if (share <= 0f) return;
            var spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck) ?? animator.GetBoneTransform(HumanBodyBones.Head);
            if (spine == null || neck == null) return;
            TurnSpine(animator, Quaternion.FromToRotation(neck.position - spine.position, Vector3.up), share);
        }

        /// <summary>Turns the spine bones (Spine, Chest, Upper Chest) so together they turn <paramref name="share"/> of <paramref name="fix"/>.</summary>
        static void TurnSpine(Animator animator, Quaternion fix, float share)
        {
            if (share <= 0f) return;
            var spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            var upper = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            int n = (spine != null ? 1 : 0) + (chest != null ? 1 : 0) + (upper != null ? 1 : 0);
            if (n == 0) return;
            // Each bone carries the ones above it, so each turns an equal step.
            var step = Quaternion.Slerp(Quaternion.identity, fix, share / n);
            if (spine != null) spine.rotation = step * spine.rotation;
            if (chest != null) chest.rotation = step * chest.rotation;
            if (upper != null) upper.rotation = step * upper.rotation;
        }

        /// <summary>
        /// Two-bone IK: turns <paramref name="upper"/> and <paramref name="lower"/> so <paramref name="end"/> reaches
        /// <paramref name="target"/> (or as close as the limb allows), the middle joint bending toward <paramref name="pole"/>.
        /// </summary>
        internal static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            var a = upper.position;
            float l1 = Vector3.Distance(a, lower.position), l2 = Vector3.Distance(lower.position, end.position);
            var to = target - a;
            float d = to.magnitude;
            if (d < 1e-4f || l1 < 1e-4f || l2 < 1e-4f) return;
            var dir = to / d;
            d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-4f);
            var bend = Vector3.ProjectOnPlane(pole - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            var joint = a + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - a, joint - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }

        /// <summary>Where it aims along: where the camera looks, or (Aim Ahead) level along where it faces.</summary>
        Vector3 Look(StrandCharacter character, UnityEngine.Camera cam)
        {
            if (Target?.Invoke(character) is Vector3 given)
            {
                var from = spineKnown ? character.transform.TransformPoint(spineLocal) : character.transform.position + Vector3.up * 1.4f;
                if ((given - from).sqrMagnitude > 1e-4f) return (given - from).normalized;
            }
            if (!aimAhead) return cam.transform.forward;
            var flat = Vector3.ProjectOnPlane(character.transform.forward, Vector3.up);
            return flat.sqrMagnitude > 1e-6f ? flat.normalized : character.transform.forward;
        }

        /// <summary>
        /// What the middle of the screen shows, past the character's own colliders; far away when nothing. With Aim Ahead,
        /// far ahead of where it faces, level with the top of its spine.
        /// </summary>
        Vector3 AimPoint(StrandCharacter character, UnityEngine.Camera cam)
        {
            if (Target?.Invoke(character) is Vector3 given) return given;
            if (aimAhead)
            {
                var from = spineKnown ? character.transform.TransformPoint(spineLocal) : character.transform.position + Vector3.up * 1.4f;
                return from + Look(character, cam) * 60f;
            }
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            int n = Physics.RaycastNonAlloc(ray, hits, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            var point = ray.GetPoint(60f);
            for (int i = 0; i < n; i++)
            {
                // Closer than 1.5 m it is something by the camera (a wall behind the shoulder): aim past it.
                if (hits[i].distance >= best || hits[i].distance < 1.5f || hits[i].transform.IsChildOf(character.transform)) continue;
                best = hits[i].distance;
                point = hits[i].point;
            }
            return point;
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly RaycastHit[] hits = new RaycastHit[16];
    }
}
