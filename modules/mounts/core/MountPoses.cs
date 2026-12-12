using System;

namespace Strand.Modules.Mounts
{
    /// <summary>The timings a mount's animation is shown with: jump windows measured from its clips and the gestures.</summary>
    public sealed class MountAnimationSettings
    {
        /// <summary>A jump at speed: where its clip takes off and lands, and how long it is.</summary>
        public JumpWindow Jump { get; set; } = new JumpWindow(0.18, 0.62, 1.45);

        /// <summary>A jump from a stand or a walk.</summary>
        public JumpWindow JumpSlow { get; set; } = new JumpWindow(0.2, 0.65, 1.33);

        /// <summary>Slower than this at take-off (m/s) it jumps from a stand.</summary>
        public double SlowJumpBelow { get; set; } = 2.5;

        /// <summary>Seconds of the landing after a fall.</summary>
        public double LandSeconds { get; set; } = 0.6;

        /// <summary>Falls shorter than this are not shown (a kerb).</summary>
        public double FallAfter { get; set; } = 0.18;

        public double NeighSeconds { get; set; } = 1.7;
        public double ShakeSeconds { get; set; } = 2.6;

        /// <summary>Standing this long with nobody on it, it grazes (0 = never).</summary>
        public double GrazeAfter { get; set; } = 9;

        public MountAnimationSettings Clone() => (MountAnimationSettings)MemberwiseClone();
    }

    /// <summary>
    /// What a mount's animation shows, decided from its model: the moving blend, the jumps (kept on the arc of the
    /// real jump: the clip takes off and lands when the body does), falls, landings and a few gestures while it
    /// stands. Engines play <see cref="Pose"/> and put the jump clips at <see cref="JumpTime"/>.
    /// </summary>
    public sealed class MountPoses
    {
        JumpWindow window;
        double timer, still;

        public MountPoses(MountAnimationSettings? settings = null) => Settings = settings ?? new MountAnimationSettings();

        public MountAnimationSettings Settings { get; set; }

        public MountPose Pose { get; private set; }

        /// <summary>Where the jump clips are, 0 .. 1 of their length.</summary>
        public double JumpTime { get; private set; }

        /// <summary>Off while someone rides it or it has somewhere to go.</summary>
        public bool AllowGraze { get; set; } = true;

        /// <summary>In the middle of a neigh or a shake of the head: it stands until it ends.</summary>
        public bool Gesturing => Pose == MountPose.Neigh || Pose == MountPose.Shake;

        public bool InJump => Pose == MountPose.Jump || Pose == MountPose.JumpSlow;

        /// <summary>A neigh or a shake of the head, if it stands with nothing else to show. True when it plays.</summary>
        public bool Gesture(MountPose pose, MountLocomotion model)
        {
            if (pose != MountPose.Neigh && pose != MountPose.Shake) return false;
            if (model.Airborne || Math.Abs(model.Speed) > MountProfile.StandingSpeed) return false;
            if (Pose != MountPose.Move && Pose != MountPose.Graze) return false;
            Pose = pose;
            timer = pose == MountPose.Neigh ? Settings.NeighSeconds : Settings.ShakeSeconds;
            return true;
        }

        /// <summary>Call when the model jumps.</summary>
        public void OnJumped(MountLocomotion model)
        {
            bool slow = Math.Abs(model.Speed) < Settings.SlowJumpBelow;
            Pose = slow ? MountPose.JumpSlow : MountPose.Jump;
            window = slow ? Settings.JumpSlow : Settings.Jump;
            JumpTime = window.TakeOff;
            timer = 0;
        }

        /// <summary>Call when the model lands.</summary>
        public void OnLanded()
        {
            if (InJump)
            {
                // The rest of the jump clip is the landing: it plays out from where the flight left it.
                timer = window.Recovery;
                return;
            }
            if (Pose != MountPose.Fall) return;
            Pose = MountPose.Land;
            timer = Settings.LandSeconds;
        }

        /// <summary>Decides this step's pose.</summary>
        public void Tick(MountLocomotion model, double dt)
        {
            bool jumpPose = InJump;
            if (model.Jumping && jumpPose)
            {
                JumpTime = window.InFlight(model.JumpProgress);
                return;
            }
            if (model.Airborne)
            {
                // Still in the air past the end of the jump (it landed lower), or the ground ended under it.
                if (jumpPose || model.AirTime >= Settings.FallAfter) Pose = MountPose.Fall;
                return;
            }
            if (jumpPose || Pose == MountPose.Land || Gesturing)
            {
                timer -= dt;
                if (jumpPose) JumpTime = MountMath.MoveTowards(JumpTime, 1, dt / Math.Max(0.05, window.Seconds));
                // A gesture ends when it is asked to go.
                bool leave = Gesturing && Math.Abs(model.Speed) > MountProfile.StandingSpeed;
                if (timer > 0 && !leave) return;
                Pose = MountPose.Move;
            }
            if (Pose == MountPose.Fall) Pose = MountPose.Move;

            bool standing = Math.Abs(model.Speed) <= MountProfile.StandingSpeed && Math.Abs(model.Lean) < 0.05;
            still = standing ? still + dt : 0;
            bool graze = AllowGraze && Settings.GrazeAfter > 0 && still >= Settings.GrazeAfter;
            if (Pose == MountPose.Move && graze) Pose = MountPose.Graze;
            else if (Pose == MountPose.Graze && !graze) Pose = MountPose.Move;
        }
    }
}
