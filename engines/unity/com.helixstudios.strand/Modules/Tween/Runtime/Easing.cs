#nullable enable
using System;
using System.Collections.Generic;

namespace Strand.Modules.Tween
{
    /// <summary>
    /// Easing curves by name: <c>linear</c> and <c>in-</c>, <c>out-</c> or <c>in-out-</c> followed by
    /// <c>sine</c>, <c>quad</c>, <c>cubic</c>, <c>quart</c>, <c>expo</c>, <c>back</c>, <c>elastic</c>
    /// or <c>bounce</c>. Each maps progress 0..1 to eased progress (back and elastic overshoot).
    /// </summary>
    public static class Easing
    {
        public const string Default = "out-cubic";

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly string[] Families = { "sine", "quad", "cubic", "quart", "expo", "back", "elastic", "bounce" };

        /// <summary>Every ease name, in menu order.</summary>
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string[] Names = BuildNames();

        static string[] BuildNames()
        {
            var names = new List<string> { "linear" };
            foreach (var f in Families) { names.Add("in-" + f); names.Add("out-" + f); names.Add("in-out-" + f); }
            return names.ToArray();
        }

        /// <summary>"in-out-cubic" → "In Out Cubic".</summary>
        public static string Label(string name)
        {
            var parts = name.Split('-');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join(" ", parts);
        }

        public static double Evaluate(string name, double x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            switch (name)
            {
                case "linear": return x;
                case "in-sine": return 1 - Math.Cos(x * Math.PI / 2);
                case "out-sine": return Math.Sin(x * Math.PI / 2);
                case "in-out-sine": return -(Math.Cos(Math.PI * x) - 1) / 2;
                case "in-quad": return x * x;
                case "out-quad": return 1 - (1 - x) * (1 - x);
                case "in-out-quad": return x < 0.5 ? 2 * x * x : 1 - Math.Pow(-2 * x + 2, 2) / 2;
                case "in-cubic": return x * x * x;
                case "out-cubic": return 1 - Math.Pow(1 - x, 3);
                case "in-out-cubic": return x < 0.5 ? 4 * x * x * x : 1 - Math.Pow(-2 * x + 2, 3) / 2;
                case "in-quart": return x * x * x * x;
                case "out-quart": return 1 - Math.Pow(1 - x, 4);
                case "in-out-quart": return x < 0.5 ? 8 * x * x * x * x : 1 - Math.Pow(-2 * x + 2, 4) / 2;
                case "in-expo": return Math.Pow(2, 10 * x - 10);
                case "out-expo": return 1 - Math.Pow(2, -10 * x);
                case "in-out-expo": return x < 0.5 ? Math.Pow(2, 20 * x - 10) / 2 : (2 - Math.Pow(2, -20 * x + 10)) / 2;
                case "in-back": return BackC3 * x * x * x - BackC1 * x * x;
                case "out-back": return 1 + BackC3 * Math.Pow(x - 1, 3) + BackC1 * Math.Pow(x - 1, 2);
                case "in-out-back":
                    return x < 0.5
                        ? Math.Pow(2 * x, 2) * ((BackC2 + 1) * 2 * x - BackC2) / 2
                        : (Math.Pow(2 * x - 2, 2) * ((BackC2 + 1) * (x * 2 - 2) + BackC2) + 2) / 2;
                case "in-elastic": return -Math.Pow(2, 10 * x - 10) * Math.Sin((x * 10 - 10.75) * ElasticC4);
                case "out-elastic": return Math.Pow(2, -10 * x) * Math.Sin((x * 10 - 0.75) * ElasticC4) + 1;
                case "in-out-elastic":
                    return x < 0.5
                        ? -(Math.Pow(2, 20 * x - 10) * Math.Sin((20 * x - 11.125) * ElasticC5)) / 2
                        : Math.Pow(2, -20 * x + 10) * Math.Sin((20 * x - 11.125) * ElasticC5) / 2 + 1;
                case "in-bounce": return 1 - OutBounce(1 - x);
                case "out-bounce": return OutBounce(x);
                case "in-out-bounce": return x < 0.5 ? (1 - OutBounce(1 - 2 * x)) / 2 : (1 + OutBounce(2 * x - 1)) / 2;
                default: return Evaluate(Default, x);
            }
        }

        const double BackC1 = 1.70158;
        const double BackC2 = BackC1 * 1.525;
        const double BackC3 = BackC1 + 1;
        const double ElasticC4 = 2 * Math.PI / 3;
        const double ElasticC5 = 2 * Math.PI / 4.5;

        static double OutBounce(double x)
        {
            const double n = 7.5625, d = 2.75;
            if (x < 1 / d) return n * x * x;
            if (x < 2 / d) { x -= 1.5 / d; return n * x * x + 0.75; }
            if (x < 2.5 / d) { x -= 2.25 / d; return n * x * x + 0.9375; }
            x -= 2.625 / d;
            return n * x * x + 0.984375;
        }
    }
}
