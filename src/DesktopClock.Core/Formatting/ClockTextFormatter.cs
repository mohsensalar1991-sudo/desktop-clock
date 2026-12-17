using System.Globalization;
using DesktopClock.Core.Calendar;
using DesktopClock.Core.Settings;

namespace DesktopClock.Core.Formatting;

/// <summary>
/// The three text lines the widget can show for one instant, already in the
/// requested numeral systems and formats. <see langword="null"/> means "this
/// line is switched off".
/// </summary>
/// <param name="Time">The clock line, e.g. <c>12:45:32</c> or <c>۱۲:۴۵</c>.</param>
/// <param name="PersianDate">Jalali line, e.g. <c>پنجشنبه، ۲۶ آذر ۱۴۰۵</c>.</param>
/// <param name="GregorianDate">Gregorian line, e.g. <c>Thursday, December 17, 2026</c>.</param>
/// <param name="UnicodeBidiIsolated">True when <see cref="PersianDate"/> mixes scripts and needs isolation.</param>
public readonly record struct ClockLines(string? Time, string? PersianDate, string? GregorianDate, bool UnicodeBidiIsolated)
{
    public bool IsEmpty => Time is null && PersianDate is null && GregorianDate is null;
}

/// <summary>
/// Turns an instant plus the current settings into the widget's text.
/// </summary>
/// <remarks>
/// Pure and allocation-conscious: the widget calls this at most once per
/// second, and only redraws when the produced text differs from the previous
/// frame (see <see cref="ClockRenderer"/>), so a minute-only clock renders once
/// per minute.
/// </remarks>
public static class ClockTextFormatter
{
    public const string PersianDateSeparator = "، ";

    /// <summary>Builds every enabled line for <paramref name="now"/>.</summary>
    public static ClockLines Build(DateTime now, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string? time = settings.Clock.ShowClock ? FormatTime(now, settings.Clock) : null;
        string? persian = settings.Dates.Persian.Visible ? FormatPersianDate(now, settings.Dates.Persian) : null;
        string? gregorian = settings.Dates.Gregorian.Visible ? FormatGregorianDate(now, settings.Dates.Gregorian) : null;

        // A Persian date and a Gregorian date on adjacent lines are independent
        // paragraphs; no isolation needed. Kept as a hook for RTL layout hosts.
        bool isolated = persian is not null && gregorian is not null;
        return new ClockLines(time, persian, gregorian, isolated);
    }

    /// <summary>Formats only the clock line (exposed for tests and the tray tooltip).</summary>
    public static string FormatTime(DateTime now, ClockSettings clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        int hour = now.Hour;
        string designator = string.Empty;

        if (!clock.Use24Hour)
        {
            int twelve = hour % 12;
            hour = twelve == 0 ? 12 : twelve;

            designator = clock.Designator switch
            {
                TimeDesignatorMode.Latin => now.Hour < 12 ? "AM" : "PM",
                TimeDesignatorMode.Persian => now.Hour < 12 ? "ق.ظ" : "ب.ظ",
                _ => string.Empty,
            };

            if (designator.Length > 0)
            {
                designator = " " + NumeralConverter.Convert(designator, clock.Numerals);
            }
        }

        string separator = clock.ColonBlink && now.Second % 2 == 1 ? " " : ":";

        // 24-hour mode zero-pads (07:05); 12-hour mode reads like a wall clock (7:05 PM).
        string hourText = clock.Use24Hour ? hour.ToString("00", CultureInfo.InvariantCulture) : hour.ToString(CultureInfo.InvariantCulture);
        string text = clock.ShowSeconds
            ? $"{hourText}{separator}{now.Minute:00}{separator}{now.Second:00}"
            : $"{hourText}{separator}{now.Minute:00}";

        return NumeralConverter.Convert(text, clock.Numerals) + designator;
    }

    /// <summary>Formats the Jalali line according to the configured format.</summary>
    public static string FormatPersianDate(DateTime now, PersianDateSettings date)
    {
        ArgumentNullException.ThrowIfNull(date);

        var gregorianDate = DateOnly.FromDateTime(now);
        JalaliDate jalali;
        try
        {
            jalali = JalaliCalendar.FromGregorian(gregorianDate);
        }
        catch (ArgumentOutOfRangeException)
        {
            // Outside the guaranteed range (before 1799 or after 2254): show
            // the Gregorian date rather than a wrong Persian one.
            return NumeralConverter.Convert(gregorianDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture), date.Numerals);
        }

        var system = date.Numerals;
        string day = NumeralConverter.Digits(jalali.Day, 1, system);
        string month = jalali.MonthName;
        string year = NumeralConverter.Digits(jalali.Year, 1, system);

        return date.Format switch
        {
            PersianDateFormat.DayMonth => $"{day} {month}",
            PersianDateFormat.DayMonthYear => $"{day} {month} {year}",
            PersianDateFormat.Numeric => NumeralConverter.Convert(
                string.Create(CultureInfo.InvariantCulture, $"{jalali.Year:0000}/{jalali.Month:00}/{jalali.Day:00}"),
                system),
            // Default: weekday + day + month + year, the wording of the spec example.
            _ => $"{jalali.WeekdayName}{PersianDateSeparator}{day} {month} {year}",
        };
    }

    /// <summary>Formats the Gregorian line according to the configured format.</summary>
    public static string FormatGregorianDate(DateTime now, GregorianDateSettings date)
    {
        ArgumentNullException.ThrowIfNull(date);

        var value = DateOnly.FromDateTime(now);
        var system = date.Numerals;
        string day = NumeralConverter.Digits(value.Day, 1, system);
        string month = GregorianNames.MonthName(value.Month);
        string year = NumeralConverter.Digits(value.Year, 4, system);
        string weekday = GregorianNames.WeekdayName(value.DayOfWeek);

        return date.Format switch
        {
            GregorianDateFormat.DayMonth => $"{month} {day}",
            GregorianDateFormat.DayMonthYear => $"{month} {day}, {year}",
            GregorianDateFormat.Numeric => NumeralConverter.Convert(
                string.Create(CultureInfo.InvariantCulture, $"{value.Month:00}/{value.Day:00}/{value.Year:0000}"),
                system),
            GregorianDateFormat.Iso => NumeralConverter.Convert(
                string.Create(CultureInfo.InvariantCulture, $"{value.Year:0000}-{value.Month:00}-{value.Day:00}"),
                system),
            GregorianDateFormat.DayMonthWeekday => $"{weekday}, {month} {day}",
            // Default: "Thursday, December 17, 2026" as in the specification.
            _ => $"{weekday}, {month} {day}, {year}",
        };
    }

    /// <summary>
    /// Milliseconds until the displayed text can next change, so the widget wakes
    /// once per second (seconds shown) or once per minute at the boundary
    /// (seconds hidden) instead of polling at a fixed rate.
    /// </summary>
    public static int NextUpdateDelay(DateTime now, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        int period = settings.Clock.ShowClock && (settings.Clock.ShowSeconds || settings.Clock.ColonBlink) ? 1000 : 60000;
        int millisecond = now.Millisecond;
        int toBoundary = period - (int)((now.Ticks / TimeSpan.TicksPerMillisecond) % period);

        // +1 ms of slack keeps a slow wake-up from rendering the same frame twice.
        int delay = Math.Clamp(toBoundary + 1, 15, period);
        return delay == period && millisecond > period - 2 ? period : delay;
    }
}
