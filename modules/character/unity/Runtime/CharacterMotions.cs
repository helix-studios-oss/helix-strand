#nullable enable
using System;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Character
{
    [Serializable]
    [StrandType("Motion Controller", Icon = "footprints", Order = 0,
        Description = "Walks, runs and crouches with acceleration (steady or smooth), turns (steady or eased) and jumps with gravity, coyote time and a jump buffer. Any number can read a variable.")]
    public sealed class MotionController : CharacterMotion
    {
        public MotionSpeeds speeds = new MotionSpeeds();
        public MotionJump jump = new MotionJump();
        public MotionGravity gravity = new MotionGravity();
        public MotionBody body = new MotionBody();

        public override CharacterSettings Build(GameObject self)
        {
            var s = new CharacterSettings();
            Write(s, self, true);
            return s;
        }

        public override void Sync(CharacterSettings settings, GameObject self) => Write(settings, self, false);

        void Write(CharacterSettings s, GameObject self, bool full)
        {
            Number(speeds.walk, ref s.WalkSpeed, self, full, 0);
            Number(speeds.run, ref s.RunSpeed, self, full, 0);
            Number(speeds.crouch, ref s.CrouchSpeed, self, full, 0);
            Number(speeds.prone, ref s.ProneSpeed, self, full, 0);
            Number(speeds.acceleration, ref s.Acceleration, self, full, 0);
            Number(speeds.deceleration, ref s.Deceleration, self, full, 0);
            Number(speeds.airControl, ref s.AirControl, self, full, 0);
            Number(speeds.turnSpeed, ref s.TurnSpeed, self, full, 0);
            Number(speeds.turnSmoothing, ref s.TurnSmoothing, self, full, 0);
            if (full)
            {
                s.SmoothSpeed = speeds.smooth;
                s.FaceVelocity = speeds.faceVelocity;
                s.VariableJumpHeight = jump.variableHeight;
            }
            Number(jump.height, ref s.JumpHeight, self, full, 0);
            double air = s.AirJumps;
            Number(jump.airJumps, ref air, self, full, 0);
            s.AirJumps = (int)Math.Round(Math.Min(100, air));
            Number(jump.coyoteTime, ref s.CoyoteTime, self, full, 0);
            Number(jump.jumpBuffer, ref s.JumpBuffer, self, full, 0);
            Number(jump.cooldown, ref s.JumpCooldown, self, full, 0);
            Number(gravity.gravity, ref s.Gravity, self, full, 0);
            Number(gravity.fallMultiplier, ref s.FallMultiplier, self, full, 1);
            Number(gravity.maxFallSpeed, ref s.MaxFallSpeed, self, full, 0.1);
            Number(body.height, ref s.Height, self, full, 0.2);
            Number(body.crouchHeight, ref s.CrouchHeight, self, full, 0.2);
            Number(body.radius, ref s.Radius, self, full, 0.05);
            Number(body.stepLength, ref s.StepLength, self, full, 0);
            Number(body.runStepLength, ref s.RunStepLength, self, full, 0);
        }

        /// <summary>Writes a number: always when <paramref name="full"/>, else only when it reads a variable.</summary>
        static void Number(StrandNumber n, ref double field, GameObject self, bool full, double min)
        {
            if (full || n.IsBound) field = Math.Max(min, n.Get(self));
        }
    }

    [Serializable]
    [StrandSection(Icon = "gauge", Title = "Speeds")]
    public sealed class MotionSpeeds
    {
        [Tooltip("Meters per second.")]
        public StrandNumber walk = new StrandNumber(4.5f);

        [Tooltip("Meters per second while the run input is held.")]
        public StrandNumber run = new StrandNumber(7.5f);

        [Tooltip("Meters per second while crouching.")]
        public StrandNumber crouch = new StrandNumber(2f);

        [Tooltip("Meters per second while lying prone (crawling). 0: it stays put.")]
        public StrandNumber prone = new StrandNumber(1f);

        [Tooltip("Off: speeds change at a steady rate. On: like a spring, fast at first and gentle near the target speed, and a new direction eases round too; Acceleration and Deceleration are then how quickly, per second (about 10 and 4).")]
        public bool smooth = false;

        [Tooltip("How fast it speeds up: meters per second per second, or per second with Smooth.")]
        public StrandNumber acceleration = new StrandNumber(50f);

        [Tooltip("How fast it slows down without input: meters per second per second, or per second with Smooth.")]
        public StrandNumber deceleration = new StrandNumber(60f);

        [Tooltip("Steering in the air: 0 none, 1 as on the ground.")]
        public StrandNumber airControl = new StrandNumber(0.4f);

        [Tooltip("Degrees per second it turns. 0 never turns.")]
        public StrandNumber turnSpeed = new StrandNumber(720f);

        [Tooltip("Seconds to ease into and out of a turn (about how long a turn takes). 0 turns at a steady Turn Speed.")]
        public StrandNumber turnSmoothing = new StrandNumber(0f);

        [Tooltip("Turn toward where it actually goes (its speed, which eases into a new direction) instead of where the input points.")]
        public bool faceVelocity = false;
    }

    [Serializable]
    [StrandSection(Icon = "arrow-big-up", Title = "Jump")]
    public sealed class MotionJump
    {
        [Tooltip("Meters, holding the jump input (a tap goes about half with Variable Height).")]
        public StrandNumber height = new StrandNumber(1.5f);

        [Tooltip("Letting go of the jump input early cuts the jump short. Off: every jump goes the full height.")]
        public bool variableHeight = true;

        [Tooltip("Jumps in the air before landing: 1 is a double jump.")]
        public StrandNumber airJumps = new StrandNumber(0f);

        [Tooltip("Seconds after walking off a ledge during which it can still jump.")]
        public StrandNumber coyoteTime = new StrandNumber(0.12f);

        [Tooltip("Seconds a jump press is remembered before landing.")]
        public StrandNumber jumpBuffer = new StrandNumber(0.12f);

        [Tooltip("Seconds after a jump before it can jump again (an air jump too).")]
        public StrandNumber cooldown = new StrandNumber(0f);
    }

    [Serializable]
    [StrandSection(Icon = "weight", Title = "Gravity")]
    public sealed class MotionGravity
    {
        [Tooltip("Meters per second per second, down. Earth is about 9.8; games feel better higher.")]
        public StrandNumber gravity = new StrandNumber(25f);

        [Tooltip("Gravity is multiplied by this while falling, for snappier jumps.")]
        public StrandNumber fallMultiplier = new StrandNumber(1.5f);

        [Tooltip("The fastest it falls, in meters per second.")]
        public StrandNumber maxFallSpeed = new StrandNumber(30f);
    }

    [Serializable]
    [StrandSection(Icon = "person-standing", Title = "Body")]
    public sealed class MotionBody
    {
        [Tooltip("Standing height, in meters.")]
        public StrandNumber height = new StrandNumber(1.8f);

        [Tooltip("Crouching height, in meters.")]
        public StrandNumber crouchHeight = new StrandNumber(1.1f);

        [Tooltip("Radius, in meters.")]
        public StrandNumber radius = new StrandNumber(0.35f);

        [Tooltip("Meters between footsteps.")]
        public StrandNumber stepLength = new StrandNumber(1.6f);

        [Tooltip("Meters between footsteps at run speed; between walk and run speed it blends, so steps keep time with longer strides. 0: Step Length at any speed.")]
        public StrandNumber runStepLength = new StrandNumber(0f);
    }
}
