using System.Collections.Generic;
using Strand.Modules.Character;

namespace Strand.Modules.Ragdoll
{
    /// <summary>
    /// What the ragdoll module needs from the engine: which characters have a ragdoll, their settings, how fast the
    /// fallen body moves, and swinging a part or pushing the fallen body. Going limp and standing up go through the
    /// Character module (<see cref="ICharacterWorld.SetRagdoll"/>).
    /// </summary>
    public interface IRagdollWorld
    {
        /// <summary>The character has a ragdoll this module runs.</summary>
        bool HasRagdoll(object character);

        /// <summary>Its settings (null: the defaults).</summary>
        RagdollSettings? SettingsOf(object character);

        /// <summary>Speed of the fallen body's centre (m/s).</summary>
        double BodySpeed(object character);

        /// <summary>The fallen body lies face up (it gets up from its back).</summary>
        bool FaceUp(object character);

        /// <summary>
        /// Leaves a part of the body to physics, pushed by <paramref name="impulse"/> at <paramref name="point"/>.
        /// <paramref name="chain"/> null: the part nearest the point (a hit).
        /// </summary>
        void Swing(object character, RagdollChain? chain, Vec3 point, Vec3 impulse);

        /// <summary>The swinging part goes back to the animation, blending from where physics left it.</summary>
        void EndSwing(object character);

        /// <summary>Pushes the limp body at a point (a hit that knocks it down, an explosion).</summary>
        void Push(object character, Vec3 impulse, Vec3 point);
    }

    /// <summary>An <see cref="IRagdollWorld"/> without physics, for tests and the MCP simulation.</summary>
    public sealed class SimpleRagdollWorld : IRagdollWorld
    {
        public sealed class Body
        {
            public bool Has { get; set; } = true;
            public RagdollSettings? Settings { get; set; }
            /// <summary>Speed of the fallen body; a push sets it to impulse / mass.</summary>
            public double Speed { get; set; }
            public bool FaceUp { get; set; } = true;
            public double Mass { get; set; } = 78;
            /// <summary>The part that swings now, or null.</summary>
            public RagdollChain? Swinging { get; set; }
            public List<Vec3> Pushes { get; } = new List<Vec3>();
        }

        readonly Dictionary<object, Body> bodies = new Dictionary<object, Body>();

        /// <summary>Characters not added here have no ragdoll.</summary>
        public Body Add(object character, RagdollSettings? settings = null)
        {
            var b = new Body { Settings = settings };
            bodies[character] = b;
            return b;
        }

        public Body? Find(object character) => bodies.TryGetValue(character, out var b) ? b : null;

        public IEnumerable<object> Characters => bodies.Keys;

        public bool HasRagdoll(object character) => Find(character)?.Has == true;
        public RagdollSettings? SettingsOf(object character) => Find(character)?.Settings;
        public double BodySpeed(object character) => Find(character)?.Speed ?? 0;
        public bool FaceUp(object character) => Find(character)?.FaceUp ?? true;

        public void Swing(object character, RagdollChain? chain, Vec3 point, Vec3 impulse)
        {
            if (Find(character) is Body b) b.Swinging = chain ?? RagdollChain.UpperBody;
        }

        public void EndSwing(object character)
        {
            if (Find(character) is Body b) b.Swinging = null;
        }

        public void Push(object character, Vec3 impulse, Vec3 point)
        {
            if (Find(character) is not Body b) return;
            b.Pushes.Add(impulse);
            b.Speed = impulse.Length / (b.Mass > 0 ? b.Mass : 78);
        }
    }
}
