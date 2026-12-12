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
        Description = "Feeds the movement to an Animator Controller: speeds for blend trees, bools for ground and crouch, triggers for jumps and landings. Parameters the controller does not have are skipped.")]
    public sealed class AnimationAnimator : CharacterAnimation
    {
        public enum SpeedUnit { MetersPerSecond, WalkIsOneRunIsTwo, ZeroToOne }

        [Tooltip("The Animator to drive. Empty: the first one on the character or its children.")]
        public Animator? animator;

        [Tooltip("How the Speed parameter counts.")]
        public SpeedUnit speedAs = SpeedUnit.MetersPerSecond;

        [Tooltip("Seconds the float parameters take to follow (smoother blends).")]
        [Min(0f)] public float damping = 0.1f;

        public AnimatorParameterNames parameters = new AnimatorParameterNames();

        Animator? found;
        HashSet<int>? has;
        int hashSpeed, hashMoveX, hashMoveZ, hashVertical, hashGrounded, hashCrouching, hashJump, hashLand, hashRagdoll;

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
                has = new HashSet<int>();
                foreach (var p in a.parameters) has.Add(p.nameHash);
                hashSpeed = Animator.StringToHash(parameters.speed);
                hashMoveX = Animator.StringToHash(parameters.moveX);
                hashMoveZ = Animator.StringToHash(parameters.moveZ);
                hashVertical = Animator.StringToHash(parameters.verticalSpeed);
                hashGrounded = Animator.StringToHash(parameters.grounded);
                hashCrouching = Animator.StringToHash(parameters.crouching);
                hashJump = Animator.StringToHash(parameters.jump);
                hashLand = Animator.StringToHash(parameters.land);
                hashRagdoll = Animator.StringToHash(parameters.ragdoll);
            }
            return true;
        }

        void Float(Animator a, int hash, float value, float dt)
        {
            if (!has!.Contains(hash)) return;
            if (damping > 0) a.SetFloat(hash, value, damping, Mathf.Max(dt, 1e-4f));
            else a.SetFloat(hash, value);
        }

        void Bool(Animator a, int hash, bool value)
        {
            if (has!.Contains(hash)) a.SetBool(hash, value);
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
            if (has!.Contains(hashVertical)) a.SetFloat(hashVertical, v.y);
            Bool(a, hashGrounded, state.Grounded || state.Controller != null);
            Bool(a, hashCrouching, state.Crouching);
            Bool(a, hashRagdoll, state.Ragdoll);
        }

        public override void OnEvent(StrandCharacter character, CharacterState state, CharacterEvent e)
        {
            if (!Ready(character, out var a)) return;
            if (e.Kind == CharacterEventKind.Jumped && has!.Contains(hashJump)) a.SetTrigger(hashJump);
            else if (e.Kind == CharacterEventKind.Landed && has!.Contains(hashLand)) a.SetTrigger(hashLand);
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

        [Tooltip("Float: up/down speed in meters per second (jump and fall poses).")]
        public string verticalSpeed = "VerticalSpeed";

        [Tooltip("Bool: on the ground.")]
        public string grounded = "Grounded";

        [Tooltip("Bool: crouching.")]
        public string crouching = "Crouching";

        [Tooltip("Trigger: it jumped.")]
        public string jump = "Jump";

        [Tooltip("Trigger: it landed.")]
        public string land = "Land";

        [Tooltip("Bool: its ragdoll is on.")]
        public string ragdoll = "Ragdoll";
    }
}
