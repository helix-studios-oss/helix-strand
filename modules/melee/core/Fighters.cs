using System;
using System.Collections.Generic;

namespace Strand.Modules.Melee
{
    /// <summary>One attack of a fighter: how long each phase lasts, what it reaches and how hard it hits.</summary>
    [Serializable]
    public sealed class MeleeAttack
    {
        /// <summary>Its name, for the Attack Instruction and the Triggers' args ("Slash", "Heavy").</summary>
        public string Name = "Slash";

        /// <summary>Damage of a hit, before the target's defense.</summary>
        public double Damage = 10;

        /// <summary>Seconds before the strike: the wind-up, when it can still be interrupted.</summary>
        public double Windup = 0.15;

        /// <summary>Seconds the strike hits things.</summary>
        public double Active = 0.12;

        /// <summary>Seconds after the strike before the fighter can act again (the next combo attack skips it).</summary>
        public double Recovery = 0.3;

        /// <summary>How far it reaches, in meters, from the fighter's middle.</summary>
        public double Reach = 1.8;

        /// <summary>The angle in front of the fighter it covers, in degrees (360: all around).</summary>
        public double Arc = 100;

        /// <summary>Push on physics objects it hits, as an impulse.</summary>
        public double Force = 2;

        /// <summary>Seconds a fighter it hits is staggered (its attack is interrupted). 0: none.</summary>
        public double Stagger = 0.25;

        /// <summary>It cannot be blocked or parried: it must be dodged.</summary>
        public bool Unblockable;

        public MeleeAttack Clone() => (MeleeAttack)MemberwiseClone();

        /// <summary>A three-hit combo: two slashes and a slower, stronger finisher.</summary>
        public static List<MeleeAttack> DefaultCombo() => new List<MeleeAttack>
        {
            new MeleeAttack { Name = "Slash", Damage = 10 },
            new MeleeAttack { Name = "Slash 2", Damage = 12, Windup = 0.12 },
            new MeleeAttack { Name = "Finisher", Damage = 20, Windup = 0.3, Active = 0.15, Recovery = 0.55, Reach = 2.2, Arc = 140, Force = 6, Stagger = 0.6 },
        };
    }

    /// <summary>
    /// A weapon a fighter can draw, put away and switch to, with its own combo. Drawing and putting it away take a
    /// moment (the hand goes to the hilt).
    /// </summary>
    [Serializable]
    public sealed class MeleeWeapon
    {
        /// <summary>Its name, for Switch weapon and the Triggers' args ("Sword", "Axe").</summary>
        public string Name = "Sword";

        /// <summary>Its combo. Empty: the fighter's own attacks.</summary>
        public List<MeleeAttack> Attacks = new List<MeleeAttack>();

        /// <summary>Seconds drawing it takes.</summary>
        public double DrawSeconds = 0.26;

        /// <summary>Seconds putting it away takes.</summary>
        public double SheatheSeconds = 0.55;

        /// <summary>How far into drawing it (0 to 1) it moves from its holster to the hand. 0: at once.</summary>
        public double GrabAt = 0;

        /// <summary>How far into putting it away (0 to 1) it leaves the hand for its holster.</summary>
        public double ReleaseAt = 0.55;

        public MeleeWeapon Clone()
        {
            var copy = (MeleeWeapon)MemberwiseClone();
            copy.Attacks = new List<MeleeAttack>();
            foreach (var a in Attacks) copy.Attacks.Add(a.Clone());
            return copy;
        }
    }

    /// <summary>How a fighter attacks and defends. Engines fill it from their melee component.</summary>
    [Serializable]
    public sealed class MeleeSettings
    {
        /// <summary>The combo: pressing attack again during an attack goes on to the next one, and after the last back to the first.</summary>
        public List<MeleeAttack> Attacks = MeleeAttack.DefaultCombo();

        /// <summary>Seconds after an attack ends in which the next press still continues the combo.</summary>
        public double ComboWindow = 0.5;

        /// <summary>Multiplies the damage of every attack (upgrades, power-ups).</summary>
        public double DamageMultiplier = 1;

        /// <summary>Percent of a blocked hit's damage it stops (100: all).</summary>
        public double BlockReduction = 80;

        /// <summary>The angle in front of the fighter its block covers, in degrees.</summary>
        public double BlockArc = 120;

        /// <summary>Seconds after raising the guard in which a hit is parried: no damage and the attacker is staggered.</summary>
        public double ParryWindow = 0.2;

        /// <summary>Seconds an attacker that gets parried is staggered.</summary>
        public double ParryStagger = 1;

        /// <summary>The kind of damage it deals (When it is damaged can filter by it).</summary>
        public string Kind = "melee";

        /// <summary>
        /// Seconds after a Parry press in which it catches nothing and cannot attack or block (lowering the guard).
        /// A parry that catches a hit has no such wait.
        /// </summary>
        public double ParryRecovery = 0.35;

        /// <summary>
        /// A dodge or a roll (a character action with an invulnerable window) that starts at most this many seconds
        /// before an attack aimed at the fighter strikes, or <see cref="PerfectDodgeAfter"/> after, is a perfect dodge:
        /// the attacker slows down and the next attack is a counter.
        /// </summary>
        public double PerfectDodgeBefore = 0.25;
        public double PerfectDodgeAfter = 0.05;

        /// <summary>Seconds after a perfect dodge before another can be perfect (no mashing).</summary>
        public double PerfectDodgeCooldown = 0.6;

        /// <summary>How fast the attacker's time runs after a perfect dodge (0.15: about a seventh), and for how many seconds.</summary>
        public double SlowScale = 0.15;
        public double SlowSeconds = 1.1;

        /// <summary>Seconds after a parry or a perfect dodge in which its next attack is a counter.</summary>
        public double CounterWindow = 1.1;

        /// <summary>A counter's damage is multiplied by this, it cannot be blocked, and it staggers at least <see cref="CounterStagger"/> seconds.</summary>
        public double CounterMultiplier = 2;
        public double CounterStagger = 1;

        /// <summary>Weapons it can draw and switch between, each with its combo. Empty: <see cref="Attacks"/> is its only weapon, always in hand.</summary>
        public List<MeleeWeapon> Weapons = new List<MeleeWeapon>();

        /// <summary>It starts with its first weapon in hand (only with Weapons). Off: put away.</summary>
        public bool StartDrawn = false;

        /// <summary>Attacking or blocking with the weapon put away draws it first (only with Weapons).</summary>
        public bool AutoDraw = true;

        /// <summary>Seconds without attacking or blocking before the weapon goes back by itself. 0: never.</summary>
        public double SheatheAfter = 1.8;

        /// <summary>The same while another fighter is within <see cref="ThreatRadius"/> meters. 0: never while one is.</summary>
        public double SheatheAfterInCombat = 6;
        public double ThreatRadius = 8;

        public MeleeSettings Clone()
        {
            var copy = (MeleeSettings)MemberwiseClone();
            copy.Attacks = new List<MeleeAttack>();
            foreach (var a in Attacks) copy.Attacks.Add(a.Clone());
            copy.Weapons = new List<MeleeWeapon>();
            foreach (var w in Weapons) copy.Weapons.Add(w.Clone());
            return copy;
        }
    }

    /// <summary>Something an attack can reach: the object that takes damage (the one with stats, if any) and its point closest to the attacker.</summary>
    public readonly struct MeleeTarget
    {
        public MeleeTarget(object obj, Vec3 point)
        {
            Object = obj;
            Point = point;
        }

        public object Object { get; }
        public Vec3 Point { get; }
    }

    /// <summary>The player's buttons for one fighter this tick.</summary>
    public readonly struct MeleeInput
    {
        public MeleeInput(bool attack, bool block, bool draw = false, bool switchWeapon = false)
        {
            Attack = attack;
            Block = block;
            Draw = draw;
            Switch = switchWeapon;
        }

        public bool Attack { get; }
        public bool Block { get; }

        /// <summary>The draw / put away button (a press toggles).</summary>
        public bool Draw { get; }

        /// <summary>The next weapon button.</summary>
        public bool Switch { get; }

        public static readonly MeleeInput None = new MeleeInput(false, false);
    }

    /// <summary>What a fighter is doing.</summary>
    public enum MeleePhase { Idle, Windup, Active, Recovery, Stagger, Draw, Sheathe }

    /// <summary>What happened to a fighter's defense, for <see cref="MeleeService.Happened"/>.</summary>
    public enum MeleeEventKind
    {
        /// <summary>Its guard stopped a hit (some damage may go through).</summary>
        Blocked,
        /// <summary>It parried a hit.</summary>
        Parried,
        /// <summary>A hit missed it while it dodged.</summary>
        Evaded,
        /// <summary>It dodged just before a hit (once per dodge, before the caught attacks' Evaded).</summary>
        PerfectDodge,
    }

    /// <summary>What the Melee module needs from an engine.</summary>
    public interface IMeleeWorld
    {
        /// <summary>True for objects that fight in melee (Unity: they have a Strand Melee).</summary>
        bool IsFighter(object obj);

        MeleeSettings SettingsOf(object fighter);

        /// <summary>The fighters the player controls with buttons right now (their input is read every tick).</summary>
        IEnumerable<object> PlayerFighters { get; }

        /// <summary>False once an object is destroyed or inactive.</summary>
        bool IsPresent(object obj);

        /// <summary>Where an object's middle is and where it faces.</summary>
        bool TryGetPose(object obj, out Vec3 middle, out Vec3 forward);

        /// <summary>Objects that could be within a radius of a point (the attacker excluded): the Melee module checks reach and angle.</summary>
        IEnumerable<MeleeTarget> Nearby(object attacker, Vec3 center, double radius);

        /// <summary>The player's buttons for a fighter the player controls; false for fighters only Instructions move.</summary>
        bool TryReadInput(object fighter, out MeleeInput input);

        /// <summary>Pushes a physics object (impulse at a point).</summary>
        void Push(object obj, Vec3 point, Vec3 impulse);

        /// <summary>A fighter changed what it does (show the swing, the guard, the stagger): phase, the attack's place in the combo (from 0; the weapon's place for Draw and Sheathe), seconds the phase lasts, and whether it blocks.</summary>
        void ShowPhase(object fighter, MeleePhase phase, int attack, double seconds, bool blocking);

        /// <summary>A weapon moved: to the hand (<paramref name="inHand"/>) or to its holster. <paramref name="weapon"/> is its place in the weapons list.</summary>
        void ShowWeapon(object fighter, int weapon, bool inHand);

        /// <summary>A fighter's time runs at <paramref name="scale"/> (a perfect dodge against it); 1 when it is back to normal. Slow its animation.</summary>
        void ShowSlow(object fighter, double scale);
    }

    /// <summary>
    /// A world for headless hosts (tests, the MCP simulator): fighters and targets at points, as spheres.
    /// </summary>
    public sealed class SimpleMeleeWorld : IMeleeWorld
    {
        public sealed class Body
        {
            public MeleeSettings? Settings;
            public Vec3 Position;
            public Vec3 Forward = Vec3.Forward;
            public double Radius = 0.4;
            public bool Player;
            public MeleeInput Input = MeleeInput.None;
            public bool Present = true;
        }

        public Dictionary<object, Body> Bodies { get; } = new Dictionary<object, Body>();

        /// <summary>Phases shown, for tests: fighter, phase, attack, blocking.</summary>
        public List<(object Fighter, MeleePhase Phase, int Attack, bool Blocking)> Shown { get; } = new List<(object, MeleePhase, int, bool)>();

        public Dictionary<object, Vec3> Pushes { get; } = new Dictionary<object, Vec3>();

        /// <summary>Weapon moves, for tests: fighter, weapon, in hand.</summary>
        public List<(object Fighter, int Weapon, bool InHand)> Weapons { get; } = new List<(object, int, bool)>();

        /// <summary>Time scales shown, for tests.</summary>
        public Dictionary<object, double> Slow { get; } = new Dictionary<object, double>();

        /// <summary>Adds a fighter (with settings) facing a direction.</summary>
        public Body AddFighter(object obj, Vec3 position, Vec3 forward, MeleeSettings? settings = null, bool player = false)
        {
            var body = new Body { Settings = settings ?? new MeleeSettings(), Position = position, Forward = forward.Flat.Normalized, Player = player };
            Bodies[obj] = body;
            return body;
        }

        /// <summary>Adds something that can be hit but does not fight (a dummy, a barrel).</summary>
        public Body AddTarget(object obj, Vec3 position, double radius = 0.4)
        {
            var body = new Body { Position = position, Radius = radius };
            Bodies[obj] = body;
            return body;
        }

        public bool IsFighter(object obj) => Bodies.TryGetValue(obj, out var b) && b.Settings != null;
        public MeleeSettings SettingsOf(object fighter) => Bodies[fighter].Settings ?? new MeleeSettings();

        public IEnumerable<object> PlayerFighters
        {
            get { foreach (var (obj, b) in Bodies) if (b.Player && b.Present && b.Settings != null) yield return obj; }
        }

        public bool IsPresent(object obj) => !Bodies.TryGetValue(obj, out var b) || b.Present;

        public bool TryGetPose(object obj, out Vec3 middle, out Vec3 forward)
        {
            if (Bodies.TryGetValue(obj, out var b))
            {
                middle = b.Position;
                forward = b.Forward;
                return true;
            }
            middle = Vec3.Zero;
            forward = Vec3.Forward;
            return false;
        }

        public IEnumerable<MeleeTarget> Nearby(object attacker, Vec3 center, double radius)
        {
            foreach (var (obj, b) in Bodies)
            {
                if (!b.Present || Equals(obj, attacker)) continue;
                var toward = center - b.Position;
                double d = toward.Length;
                if (d - b.Radius > radius) continue;
                var point = d < 1e-9 ? b.Position : b.Position + toward * (Math.Min(b.Radius, d) / d);
                yield return new MeleeTarget(obj, point);
            }
        }

        public bool TryReadInput(object fighter, out MeleeInput input)
        {
            var b = Bodies[fighter];
            input = b.Input;
            return b.Player;
        }

        public void Push(object obj, Vec3 point, Vec3 impulse) =>
            Pushes[obj] = (Pushes.TryGetValue(obj, out var p) ? p : Vec3.Zero) + impulse;

        public void ShowPhase(object fighter, MeleePhase phase, int attack, double seconds, bool blocking) =>
            Shown.Add((fighter, phase, attack, blocking));

        public void ShowWeapon(object fighter, int weapon, bool inHand) => Weapons.Add((fighter, weapon, inHand));

        public void ShowSlow(object fighter, double scale) => Slow[fighter] = scale;
    }
}
