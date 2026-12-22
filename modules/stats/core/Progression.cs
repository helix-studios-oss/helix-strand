using System;
using System.Collections.Generic;

namespace Strand.Modules.Stats
{
    /// <summary>How the experience needed for each level grows.</summary>
    public enum ProgressionKind
    {
        /// <summary>Every level needs the same experience.</summary>
        Constant,
        /// <summary>Each level needs a fixed amount more than the one before.</summary>
        Linear,
        /// <summary>Each level needs a fixed percent more than the one before.</summary>
        Geometric,
        /// <summary>A list: the experience each level needs, one by one.</summary>
        Manual,
    }

    /// <summary>
    /// A progression table: the experience needed to go from each level to the next. Level 1 needs no
    /// experience; level 2 needs <see cref="First"/>.
    /// </summary>
    public sealed class Progression
    {
        public ProgressionKind Kind { get; set; } = ProgressionKind.Linear;

        /// <summary>Experience from level 1 to level 2.</summary>
        public double First { get; set; } = 100;

        /// <summary>Linear: how much more each next level needs.</summary>
        public double Increase { get; set; } = 50;

        /// <summary>Geometric: each next level needs this many times more (1.5 is 50% more).</summary>
        public double Rate { get; set; } = 1.5;

        /// <summary>Manual: the experience each level needs to reach the next, from level 1.</summary>
        public List<double> Steps { get; } = new List<double>();

        /// <summary>The highest level. 0: no limit (Manual stops at the end of its list).</summary>
        public int MaxLevel { get; set; } = 0;

        int Cap => Kind == ProgressionKind.Manual ? (MaxLevel > 0 ? Math.Min(MaxLevel, Steps.Count + 1) : Steps.Count + 1) : MaxLevel > 0 ? MaxLevel : 9999;

        /// <summary>Experience to go from <paramref name="level"/> to the next one; infinity at the highest level.</summary>
        public double ToNext(int level)
        {
            if (level < 1) level = 1;
            if (level >= Cap) return double.PositiveInfinity;
            double need;
            switch (Kind)
            {
                case ProgressionKind.Constant: need = First; break;
                case ProgressionKind.Linear: need = First + Increase * (level - 1); break;
                case ProgressionKind.Geometric: need = First * Math.Pow(Rate, level - 1); break;
                default: need = Steps[level - 1]; break;
            }
            return Math.Max(1e-6, need);
        }

        /// <summary>Total experience to reach a level from level 1.</summary>
        public double TotalFor(int level)
        {
            double total = 0;
            for (int l = 1; l < Math.Min(level, Cap); l++) total += ToNext(l);
            return total;
        }

        /// <summary>The level a total experience reaches.</summary>
        public int LevelFor(double experience)
        {
            int level = 1;
            double total = 0;
            while (level < Cap)
            {
                double next = ToNext(level);
                if (total + next > experience + 1e-9) break;
                total += next;
                level++;
            }
            return level;
        }
    }
}
