#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>
    /// Gaits, rotation modes, aiming and overlays for the Strand Character next to it, set up in the Inspector.
    /// The Locomotion module shapes the character's movement (top speeds by gait and direction, facing by
    /// rotation mode); this component reads the player's aim, rotation and overlay buttons, writes the Animator
    /// parameters and lays the overlay's pose over the bones after the Animator.
    /// </summary>
    [RequireComponent(typeof(StrandCharacter))]
    [DefaultExecutionOrder(20)]
    [AddComponentMenu("Strand/Strand Locomotion")]
    [Icon("Packages/com.helixstudios.strand.locomotion/Editor/StrandIcons/strand-locomotion.png")]
    public sealed class StrandLocomotion : MonoBehaviour
    {
        [SerializeField] LocomotionGaits gaits = new LocomotionGaits();
        [SerializeField] LocomotionRotation rotation = new LocomotionRotation();
        [SerializeField] LocomotionAiming aiming = new LocomotionAiming();
        [SerializeField] LocomotionOverlays overlays = new LocomotionOverlays();
        [SerializeField] LocomotionAnimator animatorParameters = new LocomotionAnimator();

        LocomotionSettings? settings;
        StrandCharacter? character;
        OverlayLayer? layer;
        Animator? layerAnimator;
        bool toggleHeld, nextHeld;
        readonly Dictionary<int, AnimatorControllerParameterType> parameterTypes = new Dictionary<int, AnimatorControllerParameterType>();
        RuntimeAnimatorController? typesOf;

        public LocomotionGaits Gaits => gaits;
        public LocomotionRotation Rotation => rotation;
        public LocomotionAiming Aiming => aiming;
        public LocomotionOverlays Overlays => overlays;
        public LocomotionAnimator AnimatorParameters => animatorParameters;

        public StrandCharacter Character => character != null ? character : character = GetComponent<StrandCharacter>();

        /// <summary>The module's settings of this character (built from the Inspector once, then kept).</summary>
        public LocomotionSettings Settings
        {
            get
            {
                if (settings == null)
                {
                    settings = new LocomotionSettings();
                    Fill(settings);
                }
                return settings;
            }
        }

        /// <summary>Writes the Inspector's values into the settings the module uses (after editing them while playing).</summary>
        public void Refresh() => Fill(Settings);

        void Fill(LocomotionSettings s)
        {
            s.DefaultGait = gaits.gait == LocomotionGaits.BaseGait.Walk ? Gait.Walking : Gait.Running;
            s.StandingWalk = gaits.walk;
            s.StandingRun = gaits.run;
            s.StandingSprint = gaits.sprint;
            s.CrouchingWalk = gaits.crouchedWalk;
            s.CrouchingRun = gaits.crouchedRun;
            s.Lying = gaits.prone;
            s.MovingSpeedThreshold = gaits.movingAbove;
            s.DefaultRotation = rotation.mode == LocomotionRotation.Mode.WhereTheCameraLooks ? RotationMode.ViewDirection : RotationMode.VelocityDirection;
            s.VelocityTurnRate = rotation.turnWhereItGoes;
            s.ViewTurnRate = rotation.turnWithCamera;
            s.RotateToVelocityWhenSprinting = rotation.sprintTurnsToVelocity;
            s.ViewRelativeAngleForSprint = rotation.sprintAngle;
            s.AimingTurnRate = aiming.turn;
            s.AimingYawLimit = aiming.yawLimit;
            s.AllowAimingInAir = aiming.allowInAir;
            s.SprintHasPriorityOverAiming = aiming.sprintWins;
            s.Overlays.Clear();
            foreach (var o in overlays.list)
                if (o != null) s.Overlays.Add(o.Spec());
            s.StartOverlay = overlays.startWith;
            s.OverlayBlendIn = overlays.blendIn;
            s.OverlayBlendOut = overlays.blendOut;
            s.OverlayStateBlend = overlays.stateBlend;
            s.OverlayReturnDelay = overlays.returnDelay;
        }

        /// <summary>The module's state of this character while playing.</summary>
        public Locomotor? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null && LocomotionService.Of(host).TryGet(gameObject, out var l) ? l : null;
            }
        }

        /// <summary>The overlay asset at a place of the list (the list as the module saw it: empty slots skipped).</summary>
        public StrandOverlay? OverlayAt(int index)
        {
            if (index < 0) return null;
            int i = 0;
            foreach (var o in overlays.list)
            {
                if (o == null) continue;
                if (i++ == index) return o;
            }
            return null;
        }

        void OnEnable()
        {
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable() => layer?.Hide();

        void OnDestroy()
        {
            layer?.Dispose();
            layer = null;
        }

        void Update()
        {
            var host = StrandRunner.Host;
            if (host == null || !Character.PlayerControlled) return;
            var state = Character.State;
            if (state == null || state.Controller != null) return;
            var service = LocomotionService.Of(host);
            if (!service.TryGet(gameObject, out var loco)) return;
            if (Pressed(rotation.toggleInput, ref toggleHeld))
                service.SetRotation(gameObject, loco.Rotation == RotationMode.ViewDirection ? RotationMode.VelocityDirection : RotationMode.ViewDirection);
            if (Pressed(overlays.nextInput, ref nextHeld)) service.StepOverlay(gameObject, 1);
        }

        static bool Pressed(string binding, ref bool held)
        {
            if (string.IsNullOrEmpty(binding)) return false;
            bool now = InputBinding.IsHeld(binding);
            bool pressed = now && !held;
            held = now;
            return pressed;
        }

        void LateUpdate()
        {
            var loco = State;
            if (loco == null) return;
            var animator = overlays.animator != null ? overlays.animator : Character.Animation.FindAnimator(Character);
            if (animatorParameters.enabled && animator != null) WriteParameters(animator, loco);

            if (animator == null || !animator.isHuman) return;
            if (layer == null || layerAnimator != animator)
            {
                layer?.Dispose();
                layer = new OverlayLayer(transform, animator);
                layerAnimator = animator;
            }
            if (!layer.Ready) return;
            layer.AimPitch = (float)loco.AimPitch;
            layer.Apply(OverlayAt(loco.Blend.Shown), loco.Blend, loco.Model.RotationMode == RotationMode.Aiming, aiming.poseBlend, Time.deltaTime);
        }

        void WriteParameters(Animator animator, Locomotor loco)
        {
            if (animator.runtimeAnimatorController != typesOf)
            {
                typesOf = animator.runtimeAnimatorController;
                parameterTypes.Clear();
                foreach (var p in animator.parameters) parameterTypes[p.nameHash] = p.type;
            }
            var p2 = animatorParameters;
            Write(animator, p2.gait, (int)loco.Model.Gait);
            Write(animator, p2.rotationMode, (int)loco.Model.RotationMode);
            Write(animator, p2.aiming, loco.Model.RotationMode == RotationMode.Aiming ? 1 : 0);
            Write(animator, p2.overlay, loco.Blend.Wanted);
            Write(animator, p2.viewYaw, (float)loco.Model.ViewYawOffset);
            Write(animator, p2.aimPitch, (float)loco.AimPitch);
        }

        void Write(Animator animator, string name, float value)
        {
            if (string.IsNullOrEmpty(name)) return;
            int hash = Animator.StringToHash(name);
            if (!parameterTypes.TryGetValue(hash, out var type)) return;
            switch (type)
            {
                case AnimatorControllerParameterType.Float: animator.SetFloat(hash, value); break;
                case AnimatorControllerParameterType.Int: animator.SetInteger(hash, Mathf.RoundToInt(value)); break;
                case AnimatorControllerParameterType.Bool: animator.SetBool(hash, value > 0.5f); break;
            }
        }
    }
}
