using System.Text;

namespace DesktopClock.Core.Formatting;

/// <summary>Which glyph set the digits of a text fragment are rendered with.</summary>
public enum NumeralSystem
{
    /// <summary>0-9 (U+0030..U+0039).</summary>
    Latin = 0,

    /// <summary>Extended Arabic-Indic digits used by Persian (U+06F0..U+06F9).</summary>
    Persian = 1,
}

/// <summary>
/// Digit substitution for the two numeral systems the clock supports.
/// </summary>
/// <remarks>
/// Only the ASCII digits are replaced. Separators, weekday names and Latin
/// letters stay untouched, so the same formatting code produces both
/// "12:45:32" and "۱۲:۴۵:۳۲" from one string.
/// </remarks>
public static class NumeralConverter
{
    private const char PersianZero = '\u06F0';

    /// <summary>Returns the text with every ASCII digit mapped to the requested system.</summary>
    public static string Convert(string? text, NumeralSystem system)
    {
        if (string.IsNullOrEmpty(text) || system == NumeralSystem.Latin)
        {
            return text ?? string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            builder.Append(c is >= '0' and <= '9' ? (char)(PersianZero + (c - '0')) : c);
        }

        return builder.ToString();
    }

    /// <summary>Left-pads a non-negative number with zeroes, then applies the numeral system.</summary>
    public static string Digits(int value, int minimumLength, NumeralSystem system) =>
        Convert(value.ToString($"D{minimumLength}", System.Globalization.CultureInfo.InvariantCulture), system);

    /// <summary>Maps Persian digits back to ASCII, used when importing hand-edited settings.</summary>
    public static string ToLatinDigits(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            builder.Append(c is >= PersianZero and <= '\u06F9' ? (char)('0' + (c - PersianZero)) : c);
        }

        return builder.ToString();
    }

    public static bool IsPersianDigit(char c) => c is >= PersianZero and <= '\u06F9';
}
