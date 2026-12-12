#nullable enable
using System;
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    [Serializable]
    [StrandType("None", Icon = "circle-off", Order = 0,
        Description = "No animation: for capsules, or models animated by your own Events.")]
    public sealed class AnimationNone : CharacterAnimation
    {
        public override void Animate(StrandCharacter character, CharacterState state, float dt) { }
    }

    [Serializable]
    [StrandType("Animator Parameters", Icon = "clapperboard", Order = 1,
        Description = "Feeds the movement to an Animator Controller: speeds for blend trees, ground and crouch states, triggers for jumps and landings. Each parameter is written in the type the controller gives it (on the ground as 1 or 0 for a float), and the ones it does not have are skipped.")]
    public sealed class AnimationAnimator : CharacterAnimation
    {
        public enum SpeedUnit { MetersPerSecond, WalkIsOneRunIsTwo, ZeroToOne }

        [Tooltip("The Animator to drive. Empty: the first one on the character or its children.")]
        public Animator? animator;

        [Tooltip("How the Speed parameter counts.")]
        public SpeedUnit speedAs = SpeedUnit.MetersPerSecond;

        [Tooltip("Seconds the float parameters take to follow (smoother blends).")]
        [Min(0f)] public float damping = 0.1f;

        [Tooltip("Vertical Speed counts like Move X and Move Z (divided by the run speed) instead of meters per second.")]
        public bool verticalRelative = false;

        public AnimatorParameterNames parameters = new AnimatorParameterNames();

        Animator? found;
        Dictionary<int, AnimatorControllerParameterType>? has;
        int hashSpeed, hashMoveX, hashMoveZ, hashVertical, hashGrounded, hashCrouching, hashStand, hashJump, hashLand, hashRagdoll;

        public override Animator? FindAnimator(StrandCharacter character)
        {
            if (animator != null) return animator;
            if (found == null) found = character.GetComponentInChildren<Animator>();
            return found;
        }

        bool Ready(StrandCharacter character, out Animator a)
        {
            a = FindAnimator(character)!;
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return false;
            if (has == null)
            {
                has = new Dictionary<int, AnimatorControllerParameterType>();
                foreach (var p in a.parameters) has[p.nameHash] = p.type;
                hashSpeed = Animator.StringToHash(parameters.speed);
                hashMoveX = Animator.StringToHash(parameters.moveX);
                hashMoveZ = Animator.StringToHash(parameters.moveZ);
                hashVertical = Animator.StringToHash(parameters.verticalSpeed);
                hashGrounded = Animator.StringToHash(parameters.grounded);
                hashCrouching = Animator.StringToHash(parameters.crouching);
                hashStand = Animator.StringToHash(parameters.stand);
                hashJump = Animator.StringToHash(parameters.jump);
                hashLand = Animator.StringToHash(parameters.land);
                hashRagdoll = Animator.StringToHash(parameters.ragdoll);
            }
            return true;
        }

        /// <summary>Writes a number in the parameter's own type: a float follows with damping, an int rounds, a bool is on above 0.5.</summary>
        void Float(Animator a, int hash, float value, float dt, bool damp = true)
        {
            if (!has!.TryGetValue(hash, out var type)) return;
            switch (type)
            {
                case AnimatorControllerParameterType.Float:
                    if (damp && damping > 0) a.SetFloat(hash, value, damping, Mathf.Max(dt, 1e-4f));
                    else a.SetFloat(hash, value);
                    break;
                case AnimatorControllerParameterType.Int: a.SetInteger(hash, Mathf.RoundToInt(value)); break;
                case AnimatorControllerParameterType.Bool: a.SetBool(hash, value > 0.5f); break;
            }
        }

        /// <summary>Writes a yes/no in the parameter's own type: a float or int gets 1 or 0 (a float follows with damping).</summary>
        void Bool(Animator a, int hash, bool value, float dt)
        {
            if (!has!.TryGetValue(hash, out var type)) return;
            if (type == AnimatorControllerParameterType.Bool) a.SetBool(hash, value);
            else Float(a, hash, value ? 1f : 0f, dt);
        }

        void Trigger(Animator a, int hash)
        {
            if (has!.TryGetValue(hash, out var type) && type == AnimatorControllerParameterType.Trigger) a.SetTrigger(hash);
        }

        public override void Animate(StrandCharacter character, CharacterState state, float dt)
        {
            if (!Ready(character, out var a)) return;
            var s = state.Settings;
            var v = StrandCharacter.V(state.Velocity);
            var flat = new Vector3(v.x, 0, v.z);
            float speed = flat.magnitude;
            float run = Mathf.Max(0.01f, (float)s.RunSpeed);
            float walk = Mathf.Max(0.01f, (float)s.WalkSpeed);
            float shown = speedAs switch
            {
                SpeedUnit.ZeroToOne => Mathf.Clamp01(speed / run),
                SpeedUnit.WalkIsOneRunIsTwo => speed <= walk ? speed / walk : 1f + Mathf.Clamp01((speed - walk) / Mathf.Max(0.01f, run - walk)),
                _ => speed,
            };
            var local = character.transform.InverseTransformDirection(flat) / run;
            Float(a, hashSpeed, shown, dt);
            Float(a, hashMoveX, local.x, dt);
            Float(a, hashMoveZ, local.z, dt);
            Float(a, hashVertical, verticalRelative ? v.y / run : v.y, dt, damp: verticalRelative);
            Bool(a, hashGrounded, state.Grounded || state.Controller != null, dt);
            Bool(a, hashCrouching, state.Crouching, dt);
            Bool(a, hashStand, !state.Crouching, dt);
            Bool(a, hashRagdoll, state.Ragdoll, dt);
        }

        public override void OnEvent(StrandCharacter character, CharacterState state, CharacterEvent e)
        {
            if (!Ready(character, out var a)) return;
            if (e.Kind == CharacterEventKind.Jumped) Trigger(a, hashJump);
            else if (e.Kind == CharacterEventKind.Landed) Trigger(a, hashLand);
        }
    }

    /// <summary>The Animator parameters the character writes. Empty names are skipped.</summary>
    [Serializable]
    [StrandSection(Icon = "sliders-horizontal", Title = "Parameters")]
    public sealed class AnimatorParameterNames
    {
        [Tooltip("Float: how fast it moves (see Speed As).")]
        public string speed = "Speed";

        [Tooltip("Float: sideways speed relative to where it faces, -1 to 1 at run speed (strafe blend trees).")]
        public string moveX = "MoveX";

        [Tooltip("Float: forward speed relative to where it faces, -1 to 1 at run speed.")]
        public string moveZ = "MoveZ";

        [Tooltip("Float: up/down speed in meters per second, or like Move Z with Vertical Relative (jump and fall poses).")]
        public string verticalSpeed = "VerticalSpeed";

        [Tooltip("Bool (or a float that gets 1 or 0): on the ground.")]
        public string grounded = "Grounded";

        [Tooltip("Bool (or a float that gets 1 or 0): crouching.")]
        public string crouching = "Crouching";

        [Tooltip("Bool (or a float that gets 1 or 0): standing up, the opposite of Crouching. Empty: not written.")]
        public string stand = "";

        [Tooltip("Trigger: it jumped.")]
        public string jump = "Jump";

        [Tooltip("Trigger: it landed.")]
        public string land = "Land";

        [Tooltip("Bool: its ragdoll is on.")]
        public string ragdoll = "Ragdoll";
    }
}
