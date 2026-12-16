using System;
using System.Globalization;

namespace HollowKnightTAS.Core.Movie
{
    // Decimal is exact at the input boundary; persistence and the native clock use
    // the reduced integer ratio. Never round unsupported precision silently.
    public static class MovieFrameRate
    {
        public const int MaxFramesPerSecond = 100000;
        public const int Scale = 1000000;
        public const long MaxNumerator = (long)MaxFramesPerSecond * Scale;

        public static bool IsValid(decimal value) => value >= 1 && value <= MaxFramesPerSecond
            && decimal.Truncate(value * Scale) == value * Scale;

        public static bool TryParse(string text, out decimal value)
        {
            value = 0;
            text = text?.Trim() ?? string.Empty;
            if (text.Length == 0 || text.Length > 64) return false;
            var point = text.IndexOf('.');
            if (point >= 0 && text.TrimEnd('0').Length - point - 1 > 6) return false;
            return decimal.TryParse(text, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value) && IsValid(value);
        }

        public static decimal Parse(string text)
        {
            if (!TryParse(text, out var value))
                throw new FormatException("FPS 必须在 1–100000 之间，最多 6 位小数。");
            return value;
        }

        public static void ToRatio(decimal value, out long numerator, out int denominator)
        {
            if (!IsValid(value)) throw new ArgumentOutOfRangeException(nameof(value));
            numerator = (long)(value * Scale);
            long denom = Scale;
            var a = numerator;
            var b = denom;
            while (b != 0) { var r = a % b; a = b; b = r; }
            numerator /= a;
            denominator = (int)(denom / a);
        }

        public static decimal FromRatio(long numerator, int denominator)
        {
            if (numerator <= 0 || numerator > MaxNumerator || denominator <= 0 || denominator > Scale)
                throw new ArgumentOutOfRangeException(nameof(numerator));
            var value = (decimal)numerator / denominator;
            if (!IsValid(value) || value * denominator != numerator)
                throw new ArgumentOutOfRangeException(nameof(numerator));
            return value;
        }
    }
}
