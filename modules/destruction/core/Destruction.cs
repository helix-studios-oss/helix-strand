using System;
using System.Collections.Generic;

namespace Strand.Modules.Destruction
{
    /// <summary>The limbs a humanoid can lose. Arm and Leg take the forearm or shin below them along.</summary>
    public enum Limb
    {
        Head,
        LeftArm,
        LeftForearm,
        RightArm,
        RightForearm,
        LeftLeg,
        LeftShin,
        RightLeg,
        RightShin,
    }

    /// <summary>A set of limbs (Inspector masks, rules).</summary>
    [Flags]
    public enum Limbs
    {
        None = 0,
        Head = 1 << Limb.Head,
        LeftArm = 1 << Limb.LeftArm,
        LeftForearm = 1 << Limb.LeftForearm,
        RightArm = 1 << Limb.RightArm,
        RightForearm = 1 << Limb.RightForearm,
        LeftLeg = 1 << Limb.LeftLeg,
        LeftShin = 1 << Limb.LeftShin,
        RightLeg = 1 << Limb.RightLeg,
        RightShin = 1 << Limb.RightShin,
        All = (1 << 9) - 1,
    }

    /// <summary>Names, sets and the limb below each one.</summary>
    public static class LimbInfo
    {
        public const int Count = 9;

        static readonly string[] Ids =
        {
            "head", "left-arm", "left-forearm", "right-arm", "right-forearm", "left-leg", "left-shin", "right-leg", "right-shin",
        };

        public static string Id(Limb limb) => Ids[(int)limb];

        public static Limb? Parse(string id)
        {
            int i = Array.IndexOf(Ids, id);
            return i >= 0 ? (Limb)i : (Limb?)null;
        }

        public static IReadOnlyList<string> All => Ids;

        public static Limbs Bit(Limb limb) => (Limbs)(1 << (int)limb);

        public static bool Has(Limbs set, Limb limb) => (set & Bit(limb)) != 0;

        /// <summary>The limb with the ones below it (an arm and its forearm).</summary>
        public static Limbs WithBelow(Limb limb) => limb switch
        {
            Limb.LeftArm => Limbs.LeftArm | Limbs.LeftForearm,
            Limb.RightArm => Limbs.RightArm | Limbs.RightForearm,
            Limb.LeftLeg => Limbs.LeftLeg | Limbs.LeftShin,
            Limb.RightLeg => Limbs.RightLeg | Limbs.RightShin,
            _ => Bit(limb),
        };

        /// <summary>The limb it hangs from (a forearm's arm), or null.</summary>
        public static Limb? Above(Limb limb) => limb switch
        {
            Limb.LeftForearm => Limb.LeftArm,
            Limb.RightForearm => Limb.RightArm,
            Limb.LeftShin => Limb.LeftLeg,
            Limb.RightShin => Limb.RightLeg,
            _ => null,
        };
    }

    /// <summary>When hits sever limbs.</summary>
    public enum SeverWhen
    {
        /// <summary>Damage a limb takes adds up; at its Limb Health it comes off.</summary>
        Wounds,
        /// <summary>Only the hit that empties its health (or any hit on the dead body) severs the limb it hits.</summary>
        KillingBlow,
        /// <summary>Hits never do; only the Sever limb Instruction.</summary>
        Never,
    }

    /// <summary>A character's dismemberment rules.</summary>
    public sealed class DismemberRules
    {
        /// <summary>The limbs that can come off.</summary>
        public Limbs Allowed = Limbs.All;

        /// <summary>Losing one of these kills it (its health drops to 0).</summary>
        public Limbs Lethal = Limbs.Head | Limbs.LeftLeg | Limbs.LeftShin | Limbs.RightLeg | Limbs.RightShin;

        public SeverWhen When = SeverWhen.Wounds;

        /// <summary>Damage a limb takes before it comes off (Wounds).</summary>
        public double LimbHealth = 40;

        /// <summary>0..1: the chance a hit that could sever does.</summary>
        public double Chance = 1;
    }

    /// <summary>A destructible object's rules.</summary>
    public sealed class DestructibleRules
    {
        /// <summary>Damage it takes before it breaks.</summary>
        public double Health = 30;

        /// <summary>Seconds after breaking before it is whole again. 0: it stays broken.</summary>
        public double Respawn = 0;
    }

    /// <summary>
    /// What the Destruction module needs from the engine: which objects can lose limbs or break, their rules, which limb is
    /// at a point, and cutting, breaking and mending their models.
    /// </summary>
    public interface IDestructionWorld
    {
        /// <summary>The object that loses limbs for <paramref name="obj"/> (itself or a parent), or null.</summary>
        object? BodyOf(object obj);

        /// <summary>The destructible object <paramref name="obj"/> belongs to (itself or a parent), or null.</summary>
        object? DestructibleOf(object obj);

        DismemberRules RulesOf(object body);

        DestructibleRules RulesOfDestructible(object destructible);

        bool TryGetPosition(object obj, out Vec3 position);

        /// <summary>
        /// The limb at <paramref name="point"/>, among <paramref name="among"/>, or null when the point is on the trunk.
        /// <paramref name="sweep"/> (a blade, a blast): the nearest limb even when the trunk is nearer.
        /// </summary>
        Limb? LimbAt(object body, Vec3 point, Limbs among, bool sweep);

        /// <summary>
        /// Cuts <paramref name="cut"/> (a limb and the ones below it still on) off at <paramref name="root"/>'s joint: one
        /// piece flies away along <paramref name="direction"/> (zero: outward) with <paramref name="force"/>. False when it can't.
        /// </summary>
        bool Sever(object body, Limb root, Limbs cut, Vec3 direction, double force);

        /// <summary>Puts every limb back on.</summary>
        void Mend(object body);

        /// <summary>
        /// Breaks it into pieces, pushed away from <paramref name="point"/> (null: its middle) along <paramref name="direction"/>.
        /// <paramref name="slice"/>: a blade's cutting plane (its normal, through the point): it falls in two along it.
        /// </summary>
        void Shatter(object destructible, Vec3? point, Vec3 direction, double force, Vec3? slice);

        /// <summary>
        /// A hit that didn't break it, with <paramref name="left"/> (0..1) of its health left: one that breaks bit by bit
        /// loses the pieces at <paramref name="point"/> (and those left hanging) until about that much of it stands.
        /// False when nothing of it stands any more (its base was knocked out): it counts as broken then.
        /// </summary>
        bool Chip(object destructible, Vec3? point, Vec3 direction, double force, double left);

        /// <summary>Makes it whole again where it started.</summary>
        void Rebuild(object destructible);
    }

    /// <summary>An <see cref="IDestructionWorld"/> without models, for tests and the MCP simulation.</summary>
    public sealed class SimpleDestructionWorld : IDestructionWorld
    {
        public readonly Dictionary<object, DismemberRules> Bodies = new Dictionary<object, DismemberRules>();
        public readonly Dictionary<object, DestructibleRules> Destructibles = new Dictionary<object, DestructibleRules>();
        /// <summary>The limb every point is on (null: the trunk).</summary>
        public Limb? NextLimb = Limb.LeftArm;
        public readonly List<string> Log = new List<string>();

        public object? BodyOf(object obj) => Bodies.ContainsKey(obj) ? obj : null;
        public object? DestructibleOf(object obj) => Destructibles.ContainsKey(obj) ? obj : null;
        public DismemberRules RulesOf(object body) => Bodies[body];
        public DestructibleRules RulesOfDestructible(object destructible) => Destructibles[destructible];

        public bool TryGetPosition(object obj, out Vec3 position)
        {
            position = Vec3.Zero;
            return false;
        }

        public Limb? LimbAt(object body, Vec3 point, Limbs among, bool sweep) =>
            NextLimb is Limb l && LimbInfo.Has(among, l) ? l : (Limb?)null;

        public bool Sever(object body, Limb root, Limbs cut, Vec3 direction, double force)
        {
            Log.Add($"sever {LimbInfo.Id(root)} {cut}");
            return true;
        }

        public void Mend(object body) => Log.Add("mend");
        public void Shatter(object destructible, Vec3? point, Vec3 direction, double force, Vec3? slice) => Log.Add(slice == null ? "shatter" : "slice");
        public bool Chip(object destructible, Vec3? point, Vec3 direction, double force, double left)
        {
            Log.Add($"chip {left:0.##}");
            return true;
        }
        public void Rebuild(object destructible) => Log.Add("rebuild");
    }
}
