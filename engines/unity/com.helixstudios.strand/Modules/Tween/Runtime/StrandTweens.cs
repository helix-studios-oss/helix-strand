#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Tween
{
    /// <summary>One running animation of a property of an object.</summary>
    public sealed class TweenHandle
    {
        internal UnityEngine.Object? Target;
        internal string Property = "";
        internal double Elapsed;
        internal double Duration;
        internal string Ease = Easing.Default;
        internal bool RealTime;
        internal Action<float>? Apply;

        public bool Done { get; private set; }

        /// <summary>Jumps to the end value and finishes.</summary>
        public void Complete()
        {
            if (Done) return;
            try { Apply?.Invoke(1f); } catch (MissingReferenceException) { }
            Done = true;
        }

        /// <summary>Stops where it is.</summary>
        public void Kill() => Done = true;

        internal void Step(float dt, float unscaledDt)
        {
            if (Done) return;
            if (Target == null) { Done = true; return; } // destroyed meanwhile
            Elapsed += RealTime ? unscaledDt : dt;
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
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<TweenHandle> Active = new List<TweenHandle>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Active.Clear();
            Strand.Unity.StrandRunner.Ticked += Step;
        }

        public static TweenHandle Start(UnityEngine.Object target, string property, double duration, string ease, bool realTime, Action<float> apply)
        {
            foreach (var t in Active)
                if (t.Target == target && t.Property == property) t.Kill();
            var handle = new TweenHandle { Target = target, Property = property, Duration = duration, Ease = ease, RealTime = realTime, Apply = apply };
            Active.Add(handle);
            if (duration <= 0) handle.Complete();
            return handle;
        }

        /// <summary>Stops every tween of an object, leaving it where it is.</summary>
        public static int Kill(UnityEngine.Object target)
        {
            int count = 0;
            foreach (var t in Active)
                if (!t.Done && (t.Target == target || (t.Target is Component c && c != null && c.gameObject == target))) { t.Kill(); count++; }
            return count;
        }

        public static bool IsTweening(UnityEngine.Object target)
        {
            foreach (var t in Active)
                if (!t.Done && (t.Target == target || (t.Target is Component c && c != null && c.gameObject == target))) return true;
            return false;
        }

        static void Step()
        {
            float dt = Time.deltaTime, unscaled = Time.unscaledDeltaTime;
            for (int i = 0; i < Active.Count; i++)
            {
                try { Active[i].Step(dt, unscaled); }
                catch (Exception e) { Active[i].Kill(); Debug.LogException(e); }
            }
            Active.RemoveAll(t => t.Done);
        }
    }
}
