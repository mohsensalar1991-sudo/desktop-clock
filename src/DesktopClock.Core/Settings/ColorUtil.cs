using System.Globalization;

namespace DesktopClock.Core.Settings;

/// <summary>
/// Parsing and formatting of the "#AARRGGBB"/"#RRGGBB" colours stored in the
/// configuration.
/// </summary>
/// <remarks>
/// Implemented here rather than with <c>System.Drawing.ColorTranslator</c> so
/// the core stays platform-independent and the exact accepted syntax is pinned
/// down by tests. Alpha defaults to fully opaque when omitted.
/// </remarks>
public static class ColorUtil
{
    public const uint OpaqueBlack = 0xFF000000;

    /// <summary>Parses "#RRGGBB", "RRGGBB", "#AARRGGBB" or "AARRGGBB"; empty means transparent.</summary>
    public static bool TryParse(string? text, out uint argb)
    {
        argb = 0;
        if (text is null)
        {
            return false;
        }

        string value = text.Trim();
        if (value.Length == 0)
        {
            return false;
        }

        if (value.StartsWith('#'))
        {
            value = value[1..];
        }

        // Accept Persian digits in hand-edited files, then validate strictly.
        value = Formatting.NumeralConverter.ToLatinDigits(value);

        if (value.Length is not (6 or 8) || !uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint parsed))
        {
            return false;
        }

        argb = value.Length == 6 ? 0xFF000000 | parsed : parsed;
        return true;
    }

    /// <summary>Parses with a fallback instead of failing.</summary>
    public static uint ParseOr(string? text, uint fallback) => TryParse(text, out uint argb) ? argb : fallback;

    /// <summary>Formats as "#AARRGGBB", the form the configuration uses.</summary>
    public static string ToHex(uint argb) => "#" + argb.ToString("X8", CultureInfo.InvariantCulture);

    public static byte Alpha(uint argb) => (byte)(argb >> 24);

    public static byte Red(uint argb) => (byte)(argb >> 16);

    public static byte Green(uint argb) => (byte)(argb >> 8);

    public static byte Blue(uint argb) => (byte)argb;

    public static uint FromArgb(byte alpha, byte red, byte green, byte blue) =>
        ((uint)alpha << 24) | ((uint)red << 16) | ((uint)green << 8) | blue;

    /// <summary>Same colour with a different alpha channel.</summary>
    public static uint WithAlpha(uint argb, byte alpha) => (argb & 0x00FFFFFF) | ((uint)alpha << 24);

    /// <summary>Linear blend towards a target colour, <paramref name="amount"/> 0-1.</summary>
    public static uint Blend(uint from, uint to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        byte Mix(byte a, byte b) => (byte)Math.Round(a + ((b - a) * amount));

        return FromArgb(
            Mix(Alpha(from), Alpha(to)),
            Mix(Red(from), Red(to)),
            Mix(Green(from), Green(to)),
            Mix(Blue(from), Blue(to)));
    }
}