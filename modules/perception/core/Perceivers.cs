using System.Collections.Generic;
using Strand.Modules.Behavior;

namespace Strand.Modules.Perception
{
    /// <summary>How much a perceiver knows about a target.</summary>
    public enum AwarenessStage
    {
        /// <summary>Nothing noticed (awareness below 0.2).</summary>
        None,

        /// <summary>Something is off (from 0.2): look around.</summary>
        Suspicious,

        /// <summary>Sure something is there (from 0.6): go and check.</summary>
        Alert,

        /// <summary>Knows where the target is (1): chase it.</summary>
        Aware,
    }

    /// <summary>A perceiver's awareness of one target.</summary>
    public sealed class Awareness
    {
        internal Awareness(object target) { Target = target; }

        public object Target { get; }

        /// <summary>0 to 1.</summary>
        public double Value { get; internal set; }

        public AwarenessStage Stage { get; internal set; }

        /// <summary>Where the target was when the perceiver last sensed it, or null.</summary>
        public Point3? LastKnown { get; internal set; }

        /// <summary>Game time it last sensed the target.</summary>
        public double SensedAt { get; internal set; }

        /// <summary>The perceiver's sight caught the target on the last tick.</summary>
        public bool Seen { get; internal set; }

        /// <summary>How visible the target was on the last tick, 0 to 1 (view, distance, light, cover).</summary>
        public double Visibility { get; internal set; }
    }

    /// <summary>What the Perception module keeps about one perceiver (a guard).</summary>
    public sealed class Perceiver
    {
        internal Perceiver(object obj) { Object = obj; }

        public object Object { get; }

        /// <summary>Its awareness of each target it sensed.</summary>
        public IReadOnlyDictionary<object, Awareness> Targets => targets;

        /// <summary>Where it last heard a noise, its tag and when, or null.</summary>
        public Point3? LastHeard { get; internal set; }
        public string LastHeardTag { get; internal set; } = "";
        public double LastHeardAt { get; internal set; }

        /// <summary>Senses turned off by "Turn a sense on or off" (sight, hearing, smell, feel).</summary>
        public ISet<string> Off => off;

        /// <summary>Its highest awareness of any target, or null.</summary>
        public Awareness? Highest
        {
            get
            {
                Awareness? best = null;
                foreach (var a in targets.Values)
                    if (best == null || a.Value > best.Value) best = a;
                return best;
            }
        }

        internal readonly Dictionary<object, Awareness> targets = new Dictionary<object, Awareness>();
        internal readonly HashSet<string> off = new HashSet<string>();

        /// <summary>Evidence it noticed, with the tamper count it noticed.</summary>
        internal readonly Dictionary<object, int> noticed = new Dictionary<object, int>();

        internal Awareness Of(object target)
        {
            if (!targets.TryGetValue(target, out var a)) targets[target] = a = new Awareness(target);
            return a;
        }
    }

    /// <summary>An object guards notice when it was tampered with: an open door, a missing painting, a body.</summary>
    public sealed class EvidenceState
    {
        internal EvidenceState(object obj) { Object = obj; }

        public object Object { get; }
        public bool Tampered { get; internal set; }

        /// <summary>Goes up with every tamper, so guards notice it again.</summary>
        public int Count { get; internal set; }
    }

    internal readonly struct ScentPoint
    {
        public ScentPoint(Point3 position, double time, double lifetime)
        {
            Position = position;
            Time = time;
            Lifetime = lifetime;
        }

        public Point3 Position { get; }
        public double Time { get; }
        public double Lifetime { get; }

        public double Strength(double now) => Lifetime <= 0 ? 0 : 1 - (now - Time) / Lifetime;
    }
}
