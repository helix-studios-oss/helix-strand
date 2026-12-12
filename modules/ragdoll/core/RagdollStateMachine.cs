using System;

namespace Strand.Modules.Ragdoll
{
    /// <summary>What a character's body physics is doing.</summary>
    public enum RagdollMode
    {
        /// <summary>The animation is in full control.</summary>
        Off = 0,

        /// <summary>One part (an arm, the head and arms) swings with physics; the rest stays animated.</summary>
        Partial = 1,

        /// <summary>The whole body lies limp.</summary>
        Full = 2,

        /// <summary>Back to the animation: a get-up, or a swinging part blending back.</summary>
        Recovering = 3,
    }

    /// <summary>A part of the body that can be left to physics while the rest stays animated.</summary>
    public enum RagdollChain
    {
        LeftArm = 0,
        RightArm = 1,
        BothArms = 2,
        /// <summary>The head and both arms.</summary>
        UpperBody = 3,
    }

    /// <summary>The numbers of a ragdoll: how hard a hit must be, how long the body takes to settle and to get up.</summary>
    public sealed class RagdollSettings
    {
        /// <summary>A hit at least this strong (kg·m/s) knocks the whole body down.</summary>
        public double FullImpulse { get; set; } = 260;

        /// <summary>A hit at least this strong swings a limb.</summary>
        public double PartialImpulse { get; set; } = 40;

        /// <summary>Seconds a limb swings before the animation takes it back.</summary>
        public double PartialSeconds { get; set; } = 0.55;

        /// <summary>Below this speed (m/s) the fallen body counts as still.</summary>
        public double SettleSpeed { get; set; } = 0.35;

        /// <summary>Seconds the body must stay still before it can get up.</summary>
        public double SettleSeconds { get; set; } = 0.9;

        /// <summary>A fall lasts at least this long, even if the body stops at once.</summary>
        public double MinFallSeconds { get; set; } = 1.2;

        /// <summary>After this long on the ground it can get up even if it still slides.</summary>
        public double MaxFallSeconds { get; set; } = 5;

        /// <summary>Seconds of the blend from the fallen pose into the get-up animation.</summary>
        public double RecoverSeconds { get; set; } = 0.6;

        /// <summary>Seconds of the blend that gives a swinging limb back to the animation.</summary>
        public double PartialRecoverSeconds { get; set; } = 0.3;

        /// <summary>Seconds the get-up holds the character still (the length of the get-up animation).</summary>
        public double GetUpSeconds { get; set; } = 1.6;

        /// <summary>A knocked-down body gets up by itself once it is still. Off: only Get up does it.</summary>
        public bool AutoGetUp { get; set; } = true;

        /// <summary>A landing at least this fast (m/s) knocks the character down. 0: landings never do.</summary>
        public double LandingSpeed { get; set; }

        public RagdollSettings Clone() => (RagdollSettings)MemberwiseClone();
    }

    /// <summary>
    /// When the body goes limp and when it comes back. It knows nothing of bones or physics: the engine reports the
    /// hits and how fast the fallen body moves, and follows <see cref="Mode"/>. A body that stays down (dead) never
    /// gets up on its own.
    /// </summary>
    public sealed class RagdollStateMachine
    {
        double still;

        public RagdollStateMachine(RagdollSettings? settings = null) => Settings = settings ?? new RagdollSettings();

        public RagdollSettings Settings { get; set; }
        public RagdollMode Mode { get; private set; }
        public double TimeInMode { get; private set; }

        /// <summary>The recovery after a swing only gives back a limb; after a fall, the whole body.</summary>
        public bool RecoveringLimb { get; private set; }

        /// <summary>A part was left to physics on purpose (<see cref="Hold"/>): it stays so until <see cref="Release"/>.</summary>
        public bool Held { get; private set; }

        /// <summary>Dead: the body stays on the ground, it never gets up by itself.</summary>
        public bool StayDown { get; set; }

        /// <summary>The fallen body is still (or has been down long enough): it can get up now.</summary>
        public bool ReadyToGetUp => Mode == RagdollMode.Full && !StayDown &&
                                    ((still >= Settings.SettleSeconds && TimeInMode >= Settings.MinFallSeconds) || TimeInMode >= Settings.MaxFallSeconds);

        /// <summary>The mode changed (old, new).</summary>
        public event Action<RagdollMode, RagdollMode>? Changed;

        /// <summary>A hit of this impulse: returns what it caused (Off = nothing).</summary>
        public RagdollMode Hit(double impulse)
        {
            if (Mode == RagdollMode.Full || (Mode == RagdollMode.Recovering && !RecoveringLimb)) return RagdollMode.Off;
            if (impulse >= Settings.FullImpulse)
            {
                Fall();
                return RagdollMode.Full;
            }

            // A part held limp already swings: a light hit does not start another one.
            if (impulse < Settings.PartialImpulse || Held) return RagdollMode.Off;
            RecoveringLimb = false;
            Set(RagdollMode.Partial);
            return RagdollMode.Partial;
        }

        /// <summary>Leaves part of the body to physics for as long as the game wants. False while the body is down or getting up.</summary>
        public bool Hold()
        {
            if (Mode == RagdollMode.Full || (Mode == RagdollMode.Recovering && !RecoveringLimb)) return false;
            Held = true;
            RecoveringLimb = false;
            Set(RagdollMode.Partial);
            return true;
        }

        /// <summary>Gives the held part back to the animation, with the short blend of a limb.</summary>
        public bool Release()
        {
            if (!Held || Mode != RagdollMode.Partial) return false;
            Held = false;
            RecoveringLimb = true;
            Set(RagdollMode.Recovering);
            return true;
        }

        /// <summary>The whole body falls, whatever the hit (a death, an explosion, a hard landing).</summary>
        public void Fall()
        {
            Held = false;
            still = 0;
            RecoveringLimb = false;
            Set(RagdollMode.Full);
        }

        /// <summary>The get-up starts: the body blends back to the animation.</summary>
        public bool BeginRecovery()
        {
            if (Mode != RagdollMode.Full) return false;
            RecoveringLimb = false;
            Set(RagdollMode.Recovering);
            return true;
        }

        /// <summary>Back to the animation at once (a respawn).</summary>
        public void Reset()
        {
            StayDown = false;
            Held = false;
            RecoveringLimb = false;
            still = 0;
            Set(RagdollMode.Off);
        }

        /// <param name="dt">Seconds since the last tick.</param>
        /// <param name="bodySpeed">Speed of the fallen body's centre (m/s); ignored outside a fall.</param>
        public void Tick(double dt, double bodySpeed)
        {
            if (dt <= 0) return;
            TimeInMode += dt;
            switch (Mode)
            {
                case RagdollMode.Partial:
                    if (!Held && TimeInMode >= Settings.PartialSeconds)
                    {
                        RecoveringLimb = true;
                        Set(RagdollMode.Recovering);
                    }
                    break;
                case RagdollMode.Full:
                    still = bodySpeed < Settings.SettleSpeed ? still + dt : 0;
                    break;
                case RagdollMode.Recovering:
                    double length = RecoveringLimb ? Settings.PartialRecoverSeconds : Settings.RecoverSeconds;
                    if (TimeInMode >= length)
                    {
                        RecoveringLimb = false;
                        Set(RagdollMode.Off);
                    }
                    break;
            }
        }

        /// <summary>How much of the frozen pose is still blended over the animation while recovering (1 to 0, eased).</summary>
        public double RecoveryWeight
        {
            get
            {
                if (Mode != RagdollMode.Recovering) return 0;
                double length = RecoveringLimb ? Settings.PartialRecoverSeconds : Settings.RecoverSeconds;
                double t = length > 0 ? TimeInMode / length : 1;
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                return 1 - t * t * (3 - 2 * t);
            }
        }

        public static string Name(RagdollMode mode) => mode switch
        {
            RagdollMode.Partial => "partial",
            RagdollMode.Full => "full",
            RagdollMode.Recovering => "recovering",
            _ => "off",
        };

        public static string Name(RagdollChain chain) => chain switch
        {
            RagdollChain.LeftArm => "left-arm",
            RagdollChain.RightArm => "right-arm",
            RagdollChain.BothArms => "both-arms",
            _ => "upper-body",
        };

        public static RagdollChain? ParseChain(string name) => name switch
        {
            "left-arm" => RagdollChain.LeftArm,
            "right-arm" => RagdollChain.RightArm,
            "both-arms" => RagdollChain.BothArms,
            "upper-body" => RagdollChain.UpperBody,
            _ => null,
        };

        void Set(RagdollMode mode)
        {
            var old = Mode;
            Mode = mode;
            TimeInMode = 0;
            if (old != mode) Changed?.Invoke(old, mode);
        }
    }
}
