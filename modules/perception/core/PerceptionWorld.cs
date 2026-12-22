using System.Collections.Generic;
using Strand.Modules.Behavior;

namespace Strand.Modules.Perception
{
    /// <summary>How a perceiver senses. Engines read it from the object (a Strand Perception component).</summary>
    public sealed class PerceiverSettings
    {
        /// <summary>Objects with this tag are the targets it watches.</summary>
        public string Watch { get; set; } = "Player";

        public bool Sight { get; set; } = true;
        public double SightRange { get; set; } = 15;

        /// <summary>Degrees of the sharp middle of its view.</summary>
        public double PrimaryAngle { get; set; } = 70;

        /// <summary>Degrees of its whole view: outside the primary cone it notices at a third of the speed.</summary>
        public double PeripheralAngle { get; set; } = 160;

        public double EyeHeight { get; set; } = 1.6;

        /// <summary>Awareness per second for a target in plain view, close and well lit; times the visibility squared otherwise.</summary>
        public double SightSpeed { get; set; } = 1.5;

        /// <summary>Light (0 to 1) it needs to see at full speed; darker targets are seen slower. 0 sees in the dark.</summary>
        public double LightNeeded { get; set; } = 0.4;

        public bool Hearing { get; set; } = true;

        /// <summary>Multiplies how far it hears each noise.</summary>
        public double HearingFactor { get; set; } = 1;

        public bool Smell { get; set; }
        public double SmellRange { get; set; } = 5;

        public bool Feel { get; set; } = true;

        /// <summary>Meters: a target this close is felt, seen or not.</summary>
        public double FeelRadius { get; set; } = 1;

        /// <summary>Seconds it keeps its awareness after it loses track of a target.</summary>
        public double ForgetDelay { get; set; } = 5;

        /// <summary>Awareness lost per second after the delay.</summary>
        public double ForgetSpeed { get; set; } = 0.12;
    }

    /// <summary>A trail a target leaves: a point every <see cref="Interval"/> seconds that fades in <see cref="Lifetime"/>.</summary>
    public readonly struct ScentSettings
    {
        public ScentSettings(double interval, double lifetime)
        {
            Interval = interval;
            Lifetime = lifetime;
        }

        public double Interval { get; }
        public double Lifetime { get; }
    }

    /// <summary>What the Perception module needs from an engine.</summary>
    public interface IPerceptionWorld
    {
        bool Exists(object obj);

        /// <summary>Exists and is active: hidden objects are not sensed.</summary>
        bool IsPresent(object obj);

        bool TryGetPosition(object obj, out Point3 position);
        Point3 Forward(object obj);

        /// <summary>The point sight lines aim at (the middle of the body).</summary>
        Point3 AimPoint(object obj);

        PerceiverSettings SettingsOf(object perceiver);

        /// <summary>Active objects with a tag.</summary>
        IEnumerable<object> Tagged(string tag);

        bool HasTag(object obj, string tag);

        /// <summary>How much of a sight line gets through, 0 (a wall) to 1 (nothing in between). Glass or leaves let part through.</summary>
        double SightThrough(object viewer, Point3 eyes, object target);

        /// <summary>How much of a sound gets from one point to another, 0 to 1: walls muffle it.</summary>
        double SoundThrough(object? source, Point3 from, object listener, Point3 to);

        /// <summary>Light that reaches a point from the scene's lights, 0 to 1, without the ambient light.</summary>
        double LightAt(Point3 at, object? ignore);

        /// <summary>The din of loud places at a point (machines, a waterfall), 0 to 1, without the background din.</summary>
        double DinAt(Point3 at);

        /// <summary>How easy the target is to see right now: crouching, standing still and camouflage lower it. 1 is normal.</summary>
        double VisibilityOf(object target);

        /// <summary>How far its footsteps are heard right now, in meters (0 when it makes no sound).</summary>
        double StepNoise(object target);

        /// <summary>The scent trail it leaves, or null.</summary>
        ScentSettings? ScentOf(object target);
    }

    /// <summary>
    /// A world without an engine, for tests: bodies with a position, a forward, a tag and their settings.
    /// Sight and sound pass everywhere and light is <see cref="Light"/> unless set.
    /// </summary>
    public sealed class SimplePerceptionWorld : IPerceptionWorld
    {
        public sealed class Body
        {
            public Point3 Position { get; set; }
            public Point3 Forward { get; set; } = Point3.Forward;
            public string Tag { get; set; } = "Untagged";
            public bool Present { get; set; } = true;
            public PerceiverSettings Settings { get; set; } = new PerceiverSettings();
            public double Visibility { get; set; } = 1;
            public double StepNoise { get; set; }
            public ScentSettings? Scent { get; set; }
        }

        readonly Dictionary<object, Body> bodies = new Dictionary<object, Body>();

        public Body this[object obj]
        {
            get
            {
                if (!bodies.TryGetValue(obj, out var b)) bodies[obj] = b = new Body();
                return b;
            }
        }

        public double Light { get; set; } = 1;
        public double Din { get; set; }
        public double Sight { get; set; } = 1;
        public double Sound { get; set; } = 1;

        public bool Exists(object obj) => bodies.ContainsKey(obj);
        public bool IsPresent(object obj) => bodies.TryGetValue(obj, out var b) && b.Present;
        public bool TryGetPosition(object obj, out Point3 position)
        {
            position = bodies.TryGetValue(obj, out var b) ? b.Position : Point3.Zero;
            return b != null;
        }
        public Point3 Forward(object obj) => this[obj].Forward;
        public Point3 AimPoint(object obj) => this[obj].Position + Point3.Up;
        public PerceiverSettings SettingsOf(object perceiver) => this[perceiver].Settings;
        public IEnumerable<object> Tagged(string tag)
        {
            foreach (var pair in bodies)
                if (pair.Value.Present && pair.Value.Tag == tag) yield return pair.Key;
        }
        public bool HasTag(object obj, string tag) => bodies.TryGetValue(obj, out var b) && b.Tag == tag;
        public double SightThrough(object viewer, Point3 eyes, object target) => Sight;
        public double SoundThrough(object? source, Point3 from, object listener, Point3 to) => Sound;
        public double LightAt(Point3 at, object? ignore) => Light;
        public double DinAt(Point3 at) => Din;
        public double VisibilityOf(object target) => this[target].Visibility;
        public double StepNoise(object target) => this[target].StepNoise;
        public ScentSettings? ScentOf(object target) => this[target].Scent;
    }
}
