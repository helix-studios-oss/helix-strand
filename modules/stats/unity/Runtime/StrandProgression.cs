#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// A progression table asset: the experience each level needs. Give it to a Strand Stats (or a class)
    /// and Add experience raises its level stat.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Stats/Progression Table", fileName = "Progression")]
    public sealed class StrandProgression : ScriptableObject
    {
        [Tooltip("Constant: every level needs the same. Linear: each needs a fixed amount more. Geometric: each needs a percent more. Manual: a list.")]
        [SerializeField] ProgressionKind kind = ProgressionKind.Linear;

        [Tooltip("Experience from level 1 to level 2.")]
        [SerializeField, Min(0.001f)] float first = 100f;

        [Tooltip("Linear: how much more each next level needs.")]
        [SerializeField] float increase = 50f;

        [Tooltip("Geometric: each next level needs this many times more (1.5 is 50% more).")]
        [SerializeField, Min(1f)] float rate = 1.5f;

        [Tooltip("Manual: the experience each level needs to reach the next, starting at level 1.")]
        [SerializeField] List<float> steps = new List<float> { 100f, 200f, 400f };

        [Tooltip("The highest level. 0: no limit.")]
        [SerializeField, Min(0)] int maxLevel = 10;

        [Tooltip("The stat that holds the level. Made at 1 when the Strand Stats does not list it.")]
        [SerializeField] string levelStat = "level";

        [Tooltip("The stat that holds the total experience. Made at 0 when the Strand Stats does not list it.")]
        [SerializeField] string xpStat = "xp";

        public string LevelStat => string.IsNullOrEmpty(levelStat) ? "level" : levelStat;
        public string XpStat => string.IsNullOrEmpty(xpStat) ? "xp" : xpStat;

        public void Set(ProgressionKind kind, float first, float increase, float rate, int maxLevel)
        {
            this.kind = kind;
            this.first = first;
            this.increase = increase;
            this.rate = rate;
            this.maxLevel = maxLevel;
        }

        public Progression ToProgression()
        {
            var p = new Progression { Kind = kind, First = first, Increase = increase, Rate = rate, MaxLevel = maxLevel };
            foreach (var s in steps) p.Steps.Add(s);
            return p;
        }
    }
}
