using DesktopClock.Core.Calendar;
using DesktopClock.Core.Settings;

namespace DesktopClock.Core.Formatting;

/// <summary>
/// The widest text each line can produce under the current settings, so the
/// widget can size its background once and keep it still.
/// </summary>
/// <remarks>
/// <para>
/// The card must not change size when the digits do. Measuring today's text is
/// not enough for that: "11:11" is narrower than "20:47", and the Persian
/// weekday and month names differ in width from one day to the next. These
/// candidates are the extremes: the widest digit in each position, every
/// weekday name, every month name, and the widest separator and designator.
/// </para>
/// <para>
/// The caller measures them with the actual font, so the result is exact for
/// whatever proportional font is selected, not an estimate based on a monospace
/// assumption.
/// </para>
/// </remarks>
public static class ClockSamples
{
    /// <summary>
    /// Candidate clock strings: each position filled with <paramref name="widestDigit"/>
    /// (a single digit, already in the configured numeral system).
    /// </summary>
    public static IReadOnlyList<string> TimeSamples(ClockSettings clock, string widestDigit)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentException.ThrowIfNullOrEmpty(widestDigit);

        var samples = new List<string>(4);
        string d = widestDigit[..1];
        string dd = d + d;

        // ":" is the separator; a blinking colon becomes a space on alternate
        // seconds, which is never wider than the colon in a proportional font,
        // except in a font where the space is very wide — measure both.
        foreach (string separator in new[] { ":", " " })
        {
            if (clock.ShowSeconds)
            {
                samples.Add($"{dd}{separator}{dd}{separator}{dd}");
            }
            else
            {
                samples.Add($"{dd}{separator}{dd}");
            }
        }

        if (!clock.Use24Hour)
        {
            // 12-hour readings carry the designator; measure it with the same
            // numerals as the clock.
            foreach (string designator in new[] { "AM", "PM", "ق.ظ", "ب.ظ" })
            {
                string converted = " " + NumeralConverter.Convert(designator, clock.Numerals);
                samples.Add(dd + ":" + dd + converted);
                samples.Add(dd + ":" + dd + ":" + dd + converted);
            }
        }

        // A one-digit 12-hour hour can only be narrower than two digits, so the
        // widest case is always the two-digit one.
        return samples;
    }

    /// <summary>Candidate Persian date strings: every weekday × every month.</summary>
    public static IReadOnlyList<string> PersianDateSamples(PersianDateSettings date, string widestDigit)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentException.ThrowIfNullOrEmpty(widestDigit);

        string d = widestDigit[..1];
        string dd = d + d;
        string dddd = dd + dd;

        if (date.Format == PersianDateFormat.Numeric)
        {
            // Padded to a fixed shape: 0000/00/00.
            return [$"{dddd}/{dd}/{dd}"];
        }

        var samples = new List<string>(7 * 12);
        foreach (string weekday in JalaliDate.WeekdayNamesByDayOfWeek)
        {
            foreach (string month in JalaliDate.MonthNames)
            {
                samples.Add(date.Format switch
                {
                    PersianDateFormat.DayMonth => $"{dd} {month}",
                    PersianDateFormat.DayMonthYear => $"{dd} {month} {dddd}",
                    _ => $"{weekday}{ClockTextFormatter.PersianDateSeparator}{dd} {month} {dddd}",
                });
            }
        }

        return samples;
    }

    /// <summary>Candidate Gregorian date strings: every weekday × every month.</summary>
    public static IReadOnlyList<string> GregorianDateSamples(GregorianDateSettings date, string widestDigit)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentException.ThrowIfNullOrEmpty(widestDigit);

        string d = widestDigit[..1];
        string dd = d + d;
        string dddd = dd + dd;

        return date.Format switch
        {
            GregorianDateFormat.Numeric => [$"{dd}/{dd}/{dddd}"],
            GregorianDateFormat.Iso => [$"{dddd}-{dd}-{dd}"],
            _ => BuildCalendarSamples(date.Format, dd, dddd),
        };
    }

    private static List<string> BuildCalendarSamples(GregorianDateFormat format, string dd, string dddd)
    {
        var samples = new List<string>(7 * 12);

        foreach (string weekday in GregorianNames.WeekdayNames)
        {
            foreach (string month in GregorianNames.MonthNames)
            {
                samples.Add(format switch
                {
                    GregorianDateFormat.DayMonth => $"{month} {dd}",
                    GregorianDateFormat.MonthDayYear => $"{month} {dd}, {dddd}",
                    GregorianDateFormat.DayMonthWeekday => $"{weekday}, {month} {dd}",
                    _ => $"{weekday}, {month} {dd}, {dddd}",
                });
            }
        }

        return samples;
    }

    /// <summary>
    /// The ten digits of a numeral system as strings, so the caller can measure
    /// each and find the widest.
    /// </summary>
    public static string[] Digits(Formatting.NumeralSystem system) =>
        Enumerable.Range(0, 10)
            .Select(digit => NumeralConverter.Digits(digit, 1, system))
            .ToArray();
}
