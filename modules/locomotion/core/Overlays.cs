using System;

namespace Strand.Modules.Locomotion
{
    /// <summary>The parts of the body an overlay is laid on, each with its own weight.</summary>
    public enum OverlayRegion
    {
        Head = 0,
        ArmLeft = 1,
        ArmRight = 2,
        HandLeft = 3,
        HandRight = 4,
        Spine = 5,
        Pelvis = 6,
        Legs = 7,
    }

    /// <summary>How much of an overlay each part of the body takes, 0 to 1.</summary>
    [Serializable]
    public struct RegionWeights
    {
        public const int Count = 8;

        public float Head, ArmLeft, ArmRight, HandLeft, HandRight, Spine, Pelvis, Legs;

        public RegionWeights(float head, float armLeft, float armRight, float handLeft, float handRight, float spine, float pelvis = 0f, float legs = 0f)
        {
            Head = head;
            ArmLeft = armLeft;
            ArmRight = armRight;
            HandLeft = handLeft;
            HandRight = handRight;
            Spine = spine;
            Pelvis = pelvis;
            Legs = legs;
        }

        /// <summary>The upper body: arms and hands whole, a share of the spine and of the head.</summary>
        public static RegionWeights UpperBody(float spine = 0.5f, float head = 0f) => new RegionWeights(head, 1f, 1f, 1f, 1f, spine);

        public float this[OverlayRegion region]
        {
            get
            {
                switch (region)
                {
                    case OverlayRegion.Head: return Head;
                    case OverlayRegion.ArmLeft: return ArmLeft;
                    case OverlayRegion.ArmRight: return ArmRight;
                    case OverlayRegion.HandLeft: return HandLeft;
                    case OverlayRegion.HandRight: return HandRight;
                    case OverlayRegion.Spine: return Spine;
                    case OverlayRegion.Pelvis: return Pelvis;
                    default: return Legs;
                }
            }
        }

        public bool IsZero => Head <= 0f && ArmLeft <= 0f && ArmRight <= 0f && HandLeft <= 0f && HandRight <= 0f && Spine <= 0f && Pelvis <= 0f && Legs <= 0f;

        public RegionWeights Scaled(float by) => new RegionWeights(Head * by, ArmLeft * by, ArmRight * by, HandLeft * by, HandRight * by, Spine * by, Pelvis * by, Legs * by);

        public static RegionWeights Lerp(in RegionWeights a, in RegionWeights b, float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return new RegionWeights(a.Head + (b.Head - a.Head) * t, a.ArmLeft + (b.ArmLeft - a.ArmLeft) * t, a.ArmRight + (b.ArmRight - a.ArmRight) * t,
                a.HandLeft + (b.HandLeft - a.HandLeft) * t, a.HandRight + (b.HandRight - a.HandRight) * t, a.Spine + (b.Spine - a.Spine) * t,
                a.Pelvis + (b.Pelvis - a.Pelvis) * t, a.Legs + (b.Legs - a.Legs) * t);
        }
    }

    /// <summary>The weights of one overlay: standing still, standing and moving, and crouched.</summary>
    [Serializable]
    public struct OverlayWeights
    {
        public RegionWeights Idle, Moving, Crouching;

        public static OverlayWeights Same(RegionWeights weights) => new OverlayWeights { Idle = weights, Moving = weights, Crouching = weights };
    }

    /// <summary>What the rules need to know of an overlay. Engines keep its pose (a clip, hand targets, a prop) next to it.</summary>
    [Serializable]
    public sealed class OverlaySpec
    {
        public string Name = "";
        /// <summary>With this overlay the character does not sprint (both hands full, hurt).</summary>
        public bool NoSprint;
        /// <summary>With this overlay the character walks.</summary>
        public bool WalkOnly;
        public OverlayWeights Weights = OverlayWeights.Same(RegionWeights.UpperBody());

        public OverlaySpec Clone() => (OverlaySpec)MemberwiseClone();
    }

    /// <summary>
    /// Which overlay is shown and how much, changing little by little. An overlay is a pose laid over the
    /// locomotion (a rifle held, a box carried, an injured walk): when another is asked for, the one shown goes
    /// out, they swap at nothing and the new one comes in, so two are never mixed. While something has the whole
    /// body (a roll, a climb) or the character lies down, the overlay is let go and comes back afterwards.
    /// </summary>
    public sealed class OverlayBlend
    {
        /// <summary>Seconds an overlay takes to come in and to go out.</summary>
        public double BlendIn = 0.25, BlendOut = 0.2;
        /// <summary>Seconds the weights take to follow the character from standing still to moving, and to crouching.</summary>
        public double StateBlend = 0.2;
        /// <summary>Seconds the body has to be free before a let-go overlay comes back: between the moves of a combo it stays away.</summary>
        public double ReturnDelay = 0.45;

        bool away;
        double free;

        /// <summary>The overlay that is shown (or going out). -1: none.</summary>
        public int Shown { get; private set; } = -1;
        /// <summary>The overlay that was asked for. -1: none.</summary>
        public int Wanted { get; private set; } = -1;
        /// <summary>How much of the shown overlay there is, 0 to 1.</summary>
        public double Amount { get; private set; }
        /// <summary>The shown overlay changed this tick: whoever shows it swaps what is carried in the hands.</summary>
        public bool Swapped { get; private set; }
        public double MovingAmount { get; private set; }
        public double CrouchingAmount { get; private set; }
        /// <summary>The overlay is let go (an action has the body) or waiting to come back.</summary>
        public bool Away => away;

        public void Request(int overlay) => Wanted = overlay < 0 ? -1 : overlay;

        public void Tick(double deltaTime, bool letGo, bool moving, bool crouching)
        {
            Swapped = false;
            double dt = Math.Max(0, deltaTime);
            if (letGo)
            {
                away = ReturnDelay > 0;
                free = 0;
            }
            else if (away)
            {
                free += dt;
                if (free >= ReturnDelay) away = false;
            }

            bool leaving = letGo || away || Shown != Wanted;
            if (leaving)
            {
                Amount = BlendOut > 0 ? LocomotionMath.MoveTowards(Amount, 0, dt / BlendOut) : 0;
                if (Amount <= 0 && Shown != Wanted)
                {
                    Shown = Wanted;
                    Swapped = true;
                }
            }
            else if (Shown >= 0)
            {
                Amount = BlendIn > 0 ? LocomotionMath.MoveTowards(Amount, 1, dt / BlendIn) : 1;
            }

            double step = StateBlend > 0 ? dt / StateBlend : 1;
            MovingAmount = LocomotionMath.MoveTowards(MovingAmount, moving ? 1 : 0, step);
            CrouchingAmount = LocomotionMath.MoveTowards(CrouchingAmount, crouching ? 1 : 0, step);
        }

        /// <summary>The amount eased in and out (smoothstep), so it never snaps.</summary>
        public float Eased => (float)(Amount * Amount * (3 - 2 * Amount));

        /// <summary>The weights to lay the shown overlay with right now.</summary>
        public RegionWeights Weights(in OverlayWeights overlay)
        {
            if (Shown < 0 || Amount <= 0) return default;
            RegionWeights standing = RegionWeights.Lerp(overlay.Idle, overlay.Moving, (float)MovingAmount);
            RegionWeights now = RegionWeights.Lerp(standing, overlay.Crouching, (float)CrouchingAmount);
            return now.Scaled(Eased);
        }
    }
}
