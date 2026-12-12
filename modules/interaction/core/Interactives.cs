using System;
using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Interaction
{
    /// <summary>What an interactive is to the body.</summary>
    public enum InteractionKind
    {
        /// <summary>Reach it and use it (a lock, a terminal, a lid).</summary>
        Use = 0,
        /// <summary>A quick press.</summary>
        Button = 1,
        /// <summary>A lever or switch: each use flips it on or off.</summary>
        Switch = 2,
        /// <summary>A wheel or valve: the hands stay on it while it turns.</summary>
        Wheel = 3,
        /// <summary>Picked up with one hand and carried in it.</summary>
        Pick = 4,
        /// <summary>Lifted with both hands and carried in front.</summary>
        Carry = 5,
        /// <summary>Pushed and pulled along the way the character faces it.</summary>
        Push = 6,
        /// <summary>Sat on until the character stands up.</summary>
        Seat = 7,
        /// <summary>Taken cover behind: the character stays there, hidden.</summary>
        Cover = 8,
    }

    /// <summary>Which hand reaches.</summary>
    public enum InteractionHand
    {
        /// <summary>The one on the side of the interactive.</summary>
        Either = 0,
        Left = 1,
        Right = 2,
        Both = 3,
        /// <summary>No reach (seats, cover).</summary>
        None = 4,
    }

    /// <summary>A part of the body that reaches: the whole body and the four limbs (engines pose them with IK).</summary>
    public enum Effector
    {
        Body = 0,
        LeftHand = 1,
        RightHand = 2,
        LeftFoot = 3,
        RightFoot = 4,
    }

    public static class Effectors
    {
        public const int Count = 5;

        public static bool IsHand(Effector effector) => effector == Effector.LeftHand || effector == Effector.RightHand;
        public static bool IsFoot(Effector effector) => effector == Effector.LeftFoot || effector == Effector.RightFoot;
    }

    /// <summary>
    /// One interactive, as the engine describes it. <see cref="Position"/> is where the hands go (or the seat,
    /// or the cover spot); <see cref="Forward"/> is the way a user faces while using it.
    /// </summary>
    public sealed class Interactive
    {
        public Interactive(object obj, InteractionKind kind, Vec3 position, Vec3 forward)
        {
            Object = obj;
            Kind = kind;
            Position = position;
            AnyFacing = forward.Flat.Length <= 1e-9;
            Forward = AnyFacing ? Vec3.Forward : forward.Flat.Normalized;
            Reach = kind == InteractionKind.Button ? 0.45 : kind == InteractionKind.Pick || kind == InteractionKind.Carry ? 0.55 : 0.5;
            Hold = kind switch
            {
                InteractionKind.Button => 0.15,
                InteractionKind.Switch => 0.45,
                InteractionKind.Wheel => 1.5,
                InteractionKind.Use => 0.3,
                _ => 0,
            };
            Back = 0.45;
            Hand = kind == InteractionKind.Carry || kind == InteractionKind.Push || kind == InteractionKind.Wheel ? InteractionHand.Both
                : kind == InteractionKind.Seat || kind == InteractionKind.Cover ? InteractionHand.None : InteractionHand.Either;
            Approach = kind == InteractionKind.Seat || kind == InteractionKind.Cover ? 0 : kind == InteractionKind.Push ? 0.45 : 0.6;
        }

        public object Object { get; }
        public InteractionKind Kind { get; }
        public Vec3 Position { get; set; }
        public Vec3 Forward { get; set; }
        /// <summary>It is used from any side (a thing on the floor): the user faces it from where it comes.</summary>
        public bool AnyFacing { get; set; }

        /// <summary>The word shown to the player: Press, Pull, Pick up… Empty: the kind's own.</summary>
        public string Verb { get; set; } = "";
        /// <summary>It can be used now.</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>Meters from the character's feet to <see cref="Position"/> (flat) within which it can focus it.</summary>
        public double Range { get; set; } = 1.6;
        /// <summary>Degrees in front of the character within which it can focus it.</summary>
        public double Angle { get; set; } = 140;
        /// <summary>
        /// Meters in front of the interactive (against <see cref="Forward"/>) where the character stands to use it:
        /// it walks there and turns first. 0: it uses it from where it is.
        /// </summary>
        public double Approach { get; set; }
        public InteractionHand Hand { get; set; }
        /// <summary>Seconds the hand takes to reach it, stays on it, and comes back.</summary>
        public double Reach { get; set; }
        public double Hold { get; set; }
        public double Back { get; set; }
        /// <summary>The Animator state (or trigger) the character plays while it reaches. Empty: none (hand IK only).</summary>
        public string Animation { get; set; } = "";
        /// <summary>A switch is on.</summary>
        public bool On { get; set; }
        /// <summary>Cover: the character crouches behind it.</summary>
        public bool Crouch { get; set; }
        /// <summary>Push: meters per second while pushing or pulling.</summary>
        public double PushSpeed { get; set; } = 1.2;

        public string VerbOrDefault => Verb.Length > 0 ? Verb : DefaultVerb(Kind);

        /// <summary>The kind keeps the character there until it lets go.</summary>
        public bool Holds => Kind == InteractionKind.Push || Kind == InteractionKind.Seat || Kind == InteractionKind.Cover;

        public static string DefaultVerb(InteractionKind kind) => kind switch
        {
            InteractionKind.Button => "Press",
            InteractionKind.Switch => "Pull",
            InteractionKind.Wheel => "Turn",
            InteractionKind.Pick => "Pick up",
            InteractionKind.Carry => "Carry",
            InteractionKind.Push => "Push",
            InteractionKind.Seat => "Sit",
            InteractionKind.Cover => "Take cover",
            _ => "Use",
        };

        public static string Name(InteractionKind kind) => kind switch
        {
            InteractionKind.Button => "button",
            InteractionKind.Switch => "switch",
            InteractionKind.Wheel => "wheel",
            InteractionKind.Pick => "pick",
            InteractionKind.Carry => "carry",
            InteractionKind.Push => "push",
            InteractionKind.Seat => "seat",
            InteractionKind.Cover => "cover",
            _ => "use",
        };
    }

    /// <summary>What the Interaction module needs from the engine.</summary>
    public interface IInteractionWorld
    {
        /// <summary>The interactives in the scene, fresh every tick.</summary>
        IEnumerable<Interactive> Interactives { get; }

        /// <summary>The interactive on an object, or null.</summary>
        Interactive? Describe(object obj);

        /// <summary>True when the character can interact (Unity: it has a Strand Interactor).</summary>
        bool IsInteractor(object character);

        /// <summary>
        /// An object is now carried by a character (in a hand, or in front with both hands), or put down at
        /// <paramref name="at"/> facing <paramref name="forward"/> when <paramref name="carrier"/> is null.
        /// </summary>
        void Carry(object obj, object? carrier, InteractionHand hand, Vec3 at, Vec3 forward);

        /// <summary>Moves an object (a pushed crate) by a delta. False when something blocks it (it stays).</summary>
        bool MoveObject(object obj, Vec3 delta);

        /// <summary>A switch flipped: engines show it.</summary>
        void SetOn(object obj, bool on);
    }

    /// <summary>A world kept in memory, for tests and simulations.</summary>
    public sealed class SimpleInteractionWorld : IInteractionWorld
    {
        public List<Interactive> Items { get; } = new List<Interactive>();
        public HashSet<object> Interactors { get; } = new HashSet<object>();
        /// <summary>Who carries what: the object, its carrier (null when put down) and where it was put down.</summary>
        public Dictionary<object, (object? carrier, Vec3 at)> Carried { get; } = new Dictionary<object, (object?, Vec3)>();

        public IEnumerable<Interactive> Interactives => Items;

        public Interactive? Describe(object obj) => Items.Find(i => Equals(i.Object, obj));

        public bool IsInteractor(object character) => Interactors.Contains(character);

        public void Carry(object obj, object? carrier, InteractionHand hand, Vec3 at, Vec3 forward)
        {
            Carried[obj] = (carrier, at);
            var item = Describe(obj);
            if (item != null && carrier == null) item.Position = at;
        }

        /// <summary>Objects that cannot move (a crate against a wall).</summary>
        public HashSet<object> Blocked { get; } = new HashSet<object>();

        public bool MoveObject(object obj, Vec3 delta)
        {
            var item = Describe(obj);
            if (item == null || Blocked.Contains(obj)) return false;
            item.Position += delta;
            return true;
        }

        public void SetOn(object obj, bool on) { }
    }
}
