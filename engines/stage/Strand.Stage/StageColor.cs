using System;
using System.Globalization;
using Strand.Catalog;

namespace Strand.Stage
{
    /// <summary>An RGBA color, each channel 0 to 1, written as "#RRGGBB" or "#RRGGBBAA".</summary>
    public readonly struct StageColor : IEquatable<StageColor>
    {
        public StageColor(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        public float R { get; }
        public float G { get; }
        public float B { get; }
        public float A { get; }

        public static readonly StageColor White = new StageColor(1, 1, 1);
        public static readonly StageColor Black = new StageColor(0, 0, 0);

        public static bool TryParse(string? text, out StageColor color)
        {
            if (text != null && ColorText.TryParse(text, out var r, out var g, out var b, out var a))
            {
                color = new StageColor((float)r, (float)g, (float)b, (float)a);
                return true;
            }
            color = White;
            return false;
        }

        public static StageColor Parse(string? text, StageColor fallback) => TryParse(text, out var c) ? c : fallback;

        public StageColor WithAlpha(float a) => new StageColor(R, G, B, a);

        public static StageColor Lerp(StageColor a, StageColor b, float k) =>
            new StageColor(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k, a.A + (b.A - a.A) * k);

        public string ToHex()
        {
            static string C(float v) => ((int)Math.Round(Math.Max(0, Math.Min(1, v)) * 255)).ToString("X2", CultureInfo.InvariantCulture);
            return "#" + C(R) + C(G) + C(B) + (A >= 0.999f ? "" : C(A));
        }

        public bool Equals(StageColor other) => R == other.R && G == other.G && B == other.B && A == other.A;
        public override bool Equals(object? obj) => obj is StageColor c && Equals(c);
        public override int GetHashCode() => (R, G, B, A).GetHashCode();
        public override string ToString() => ToHex();
    }
}
