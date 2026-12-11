#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.GodotEngine;

namespace Strand.Modules.Tween
{
    /// <summary>One running animation of a property of an object.</summary>
    public sealed class TweenHandle
    {
        internal GodotObject? Target;
        internal Node? Node;
        internal string Property = "";
        internal double Elapsed;
        internal double Duration;
        internal string Ease = Easing.Default;
        internal bool RealTime;
        internal Action<float>? Apply;

        public bool Done { get; private set; }

        internal bool Alive => GodotObject.IsInstanceValid(Target) && GodotObject.IsInstanceValid(Node);

        /// <summary>Jumps to the end value and finishes.</summary>
        public void Complete()
        {
            if (Done) return;
            if (Alive) Apply?.Invoke(1f);
            Done = true;
        }

        /// <summary>Stops where it is.</summary>
        public void Kill() => Done = true;

        internal void Step(double dt, double realDt)
        {
            if (Done) return;
            if (!Alive) { Done = true; return; } // freed meanwhile
            Elapsed += RealTime ? realDt : dt;
            double k = Duration <= 0 ? 1 : Math.Min(1, Elapsed / Duration);
            Apply?.Invoke((float)Easing.Evaluate(Ease, k));
            if (k >= 1) Done = true;
        }
    }

    /// <summary>
    /// Runs tweens. A new tween on the same object and property replaces the running one. Driven by
    /// the Strand runner's tick, so tweens advance in step with Events.
    /// </summary>
    public static class StrandTweens
    {
        static readonly List<TweenHandle> Active = new List<TweenHandle>();

        internal static void Reset()
        {
            Active.Clear();
            StrandRunner.Ticked += Step;
        }

        /// <summary>
        /// Starts a tween of a property of <paramref name="target"/> (a node, or the material of a
        /// mesh), which belongs to <paramref name="node"/>.
        /// </summary>
        public static TweenHandle Start(GodotObject target, Node node, string property, double duration, string ease, bool realTime, Action<float> apply)
        {
            foreach (var t in Active)
                if (t.Target == target && t.Property == property) t.Kill();
            var handle = new TweenHandle { Target = target, Node = node, Property = property, Duration = duration, Ease = ease, RealTime = realTime, Apply = apply };
            Active.Add(handle);
            if (duration <= 0) handle.Complete();
            return handle;
        }

        /// <summary>Stops every tween of a node, leaving it where it is.</summary>
        public static int Kill(Node node)
        {
            int count = 0;
            foreach (var t in Active)
                if (!t.Done && t.Node == node) { t.Kill(); count++; }
            return count;
        }

        public static bool IsTweening(Node node)
        {
            foreach (var t in Active)
                if (!t.Done && t.Node == node) return true;
            return false;
        }

        static void Step()
        {
            double dt = StrandRunner.DeltaTime, real = StrandRunner.RealDeltaTime;
            for (int i = 0; i < Active.Count; i++)
            {
                try { Active[i].Step(dt, real); }
                catch (Exception e) { Active[i].Kill(); GD.PushError($"[Strand] Tween: {e}"); }
            }
            Active.RemoveAll(t => t.Done);
        }
    }
}
