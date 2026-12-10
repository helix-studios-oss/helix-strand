using System;
using System.Globalization;
using System.Text;

namespace Strand.Values
{
    /// <summary>
    /// Converts numbers to text with the ECMAScript Number::toString rules required by the spec
    /// (execution §12), so every engine prints numbers the same way: 1, 0.5, 1e+21, 1e-7.
    /// </summary>
    public static class NumberText
    {
        public static string Format(double value)
        {
            if (double.IsNaN(value)) return "NaN";
            if (double.IsPositiveInfinity(value)) return "Infinity";
            if (double.IsNegativeInfinity(value)) return "-Infinity";
            if (value == 0) return "0"; // also -0

            bool negative = value < 0;
            ShortestDigits(Math.Abs(value), out string digits, out int n);
            int k = digits.Length;

            var sb = new StringBuilder(24);
            if (negative) sb.Append('-');
            if (k <= n && n <= 21)
            {
                sb.Append(digits).Append('0', n - k);
            }
            else if (0 < n && n <= 21)
            {
                sb.Append(digits, 0, n).Append('.').Append(digits, n, k - n);
            }
            else if (-6 < n && n <= 0)
            {
                sb.Append("0.").Append('0', -n).Append(digits);
            }
            else
            {
                int e = n - 1;
                sb.Append(digits[0]);
                if (k > 1) sb.Append('.').Append(digits, 1, k - 1);
                sb.Append('e').Append(e < 0 ? '-' : '+').Append(Math.Abs(e).ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Finds the shortest decimal digits that round-trip to <paramref name="value"/> (positive, finite).
        /// The value equals 0.digits × 10^n.
        /// </summary>
        static void ShortestDigits(double value, out string digits, out int n)
        {
            for (int precision = 1; precision <= 17; precision++)
            {
                string e = value.ToString("E" + (precision - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                if (double.Parse(e, NumberStyles.Float, CultureInfo.InvariantCulture) != value && precision < 17) continue;

                int ePos = e.IndexOf('E');
                string mantissa = e.Substring(0, ePos).Replace(".", "");
                int exponent = int.Parse(e.Substring(ePos + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                digits = mantissa.TrimEnd('0');
                if (digits.Length == 0) digits = "0";
                n = exponent + 1;
                return;
            }
            throw new InvalidOperationException("unreachable");
        }
    }
}
