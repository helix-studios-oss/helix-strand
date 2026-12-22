#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Vfx
{
    /// <summary>What a death effect starts from: the body as it is at this moment.</summary>
    public sealed class DeathEffectSource
    {
        public DeathEffectSource(GameObject body, IReadOnlyList<Renderer> renderers, int seed)
        {
            Body = body;
            Renderers = renderers;
            Seed = seed;
        }

        /// <summary>The object with the Strand Death Effect.</summary>
        public GameObject Body { get; }

        /// <summary>The renderers that show the body right now (before the effect hides them).</summary>
        public IReadOnlyList<Renderer> Renderers { get; }

        /// <summary>A number that changes with every play, for effects that should not repeat themselves.</summary>
        public int Seed { get; }
    }

    /// <summary>
    /// A kind of death effect, picked in the Strand Death Effect's Inspector. To add your own, derive from it with
    /// <c>[Serializable]</c> and <c>[StrandType]</c>, keep the settings in public fields (classes with
    /// <c>[StrandSection]</c> become foldout sections), and return a <see cref="DeathEffectRun"/> from <see cref="Begin"/>.
    /// </summary>
    [Serializable]
    public abstract class DeathEffectType
    {
        /// <summary>Starts the effect over the body as it is now. Null: there is nothing to show.</summary>
        public abstract DeathEffectRun? Begin(DeathEffectSource source);
    }

    /// <summary>One death effect while it plays.</summary>
    public abstract class DeathEffectRun : IDisposable
    {
        /// <summary>Seconds from start to end.</summary>
        public abstract float Duration { get; }

        /// <summary>Seconds played so far.</summary>
        public abstract float Time { get; }

        public bool Finished => Time >= Duration;

        /// <summary>Moves the effect on by some seconds.</summary>
        public abstract void Advance(float seconds);

        /// <summary>Draws this frame. Camera null: every camera.</summary>
        public abstract void Draw(Camera? camera, int layer);

        /// <summary>A line about how it is going, for the Inspector while it plays.</summary>
        public virtual string Status => $"{Time:0.0} / {Duration:0.0} s";

        public virtual void Dispose() { }
    }
}
