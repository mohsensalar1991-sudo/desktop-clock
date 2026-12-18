namespace DesktopClock.Core.Calendar;

/// <summary>
/// Conversion between the Persian Solar Hijri (Jalali) and Gregorian calendars.
/// </summary>
/// <remarks>
/// <para>
/// This is the 33-year "break" algorithm published by Kazimierz M. Borkowski
/// ("The Persian calendar for 3000 years", Earth, Moon and Planets 74, 1996) in
/// the form used by the widely deployed <c>jalaali-js</c> implementation and by
/// the Iranian calendar tables it is validated against. It is an exact rule for
/// the supported year range, not an arithmetic approximation of the equinox:
/// the break points encode every exception of the official calendar between
/// 1178 and 1633 Jalali (1799-2254 Gregorian), which comfortably covers any
/// date the clock will display.
/// </para>
/// <para>
/// All conversions go through the astronomical Julian Day Number, so the
/// Gregorian side is exact for every year and the Persian side never drifts.
/// </para>
/// </remarks>
public static class JalaliCalendar
{
    /// <summary>Lowest Persian year this implementation guarantees (Gregorian 1799).</summary>
    public const int MinSupportedYear = 1178;

    /// <summary>Highest Persian year this implementation guarantees (Gregorian 2254).</summary>
    public const int MaxSupportedYear = 1633;

    /// <summary>
    /// Years in which the 33-year leap cycle is interrupted. Each value is the
    /// first Jalali year of a new cycle segment.
    /// </summary>
    private static readonly int[] Breaks =
    [
        -61, 9, 38, 199, 426, 686, 756, 818, 1111, 1181, 1210, 1635, 2060, 2097,
        2192, 2262, 2324, 2394, 2456, 3178,
    ];

    /// <summary>True when Esfand has 30 days in the given Persian year.</summary>
    public static bool IsLeapYear(int year)
    {
        return JalCal(year).Leap == 0;
    }

    /// <summary>Number of days in a Persian month (1-6: 31, 7-11: 30, 12: 29 or 30).</summary>
    public static int DaysInMonth(int year, int month)
    {
        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Persian month must be between 1 and 12.");
        }

        if (month <= 6)
        {
            return 31;
        }

        if (month <= 11)
        {
            return 30;
        }

        return IsLeapYear(year) ? 30 : 29;
    }

    /// <summary>Number of days in a Persian year (365 or 366).</summary>
    public static int DaysInYear(int year) => IsLeapYear(year) ? 366 : 365;

    /// <summary>Converts a Persian date to its Gregorian equivalent.</summary>
    public static DateOnly ToGregorian(JalaliDate date)
    {
        int jdn = ToJulianDayNumber(date.Year, date.Month, date.Day);
        var (year, month, day) = JulianDayToGregorian(jdn);
        return new DateOnly(year, month, day);
    }

    /// <summary>Converts a Gregorian date to its Persian equivalent.</summary>
    public static JalaliDate FromGregorian(DateOnly date)
    {
        int jdn = GregorianToJulianDay(date.Year, date.Month, date.Day);
        return FromJulianDayNumber(jdn);
    }

    /// <summary>Gregorian date of Farvardin 1st for the given Persian year (Nowruz).</summary>
    public static DateOnly Nowruz(int jalaliYear)
    {
        var (_, march) = JalCal(jalaliYear);
        return new DateOnly(jalaliYear + 621, 3, march);
    }

    internal static int ToJulianDayNumber(int year, int month, int day)
    {
        var (_, march) = JalCal(year);
        return GregorianToJulianDay(year + 621, 3, march)
               + ((month - 1) * 31)
               - ((month / 7) * (month - 7))
               + day
               - 1;
    }

    internal static JalaliDate FromJulianDayNumber(int jdn)
    {
        var (gregorianYear, _, _) = JulianDayToGregorian(jdn);
        int jalaliYear = gregorianYear - 621;

        // Compute, not JalCal: a date in the last days of Esfand 1633 lies in
        // March 2255, so the Gregorian year minus 621 is 1634 — one past the
        // supported range, whose Nowruz day is still needed to place the date.
        var (leap, march) = Compute(jalaliYear);
        int elapsed = jdn - GregorianToJulianDay(gregorianYear, 3, march);

        if (elapsed >= 0)
        {
            if (elapsed <= 185)
            {
                return new JalaliDate(jalaliYear, 1 + (elapsed / 31), (elapsed % 31) + 1);
            }

            elapsed -= 186;
        }
        else
        {
            // The date falls before this year's Nowruz, so it belongs to the year
            // that started the previous March. `elapsed` is rebased onto 1 Mehr of
            // that year: 186 days of Farvardin..Shahrivar, minus the 7 days from
            // 1 Mehr to 31 Shahrivar gives 179, and the leap flag adds Esfand's
            // 30th day so the position is measured from the same month start.
            jalaliYear -= 1;
            elapsed += 179;
            if (leap == 1)
            {
                elapsed += 1;
            }
        }

        return new JalaliDate(jalaliYear, 7 + (elapsed / 30), (elapsed % 30) + 1);
    }

    /// <summary>
    /// Julian Day Number of a Gregorian date. Valid for every proleptic Gregorian
    /// year, and used only for its ordering and day counting here.
    /// </summary>
    internal static int GregorianToJulianDay(int year, int month, int day)
    {
        int a = (year + 4800 + ((month - 14) / 12)) * 1461 / 4;
        int b = (367 * (month - 2 - (((month - 14) / 12) * 12))) / 12;
        int c = 3 * ((year + 4900 + ((month - 14) / 12)) / 100) / 4;
        return a + b - c + day - 32075;
    }

    /// <summary>Inverse of <see cref="GregorianToJulianDay"/>.</summary>
    internal static (int Year, int Month, int Day) JulianDayToGregorian(int jdn)
    {
        int a = jdn + 32044;
        int b = ((4 * a) + 3) / 146097;
        int c = a - ((146097 * b) / 4);
        int d = ((4 * c) + 3) / 1461;
        int e = c - ((1461 * d) / 4);
        int m = ((5 * e) + 2) / 153;
        int day = e - (((153 * m) + 2) / 5) + 1;
        int month = m + 3 - (12 * (m / 10));
        int year = (100 * b) + d - 4800 + (m / 10);
        return (year, month, day);
    }

    /// <summary>
    /// Core of the algorithm: the leap flag of a Persian year and the Gregorian
    /// day of March on which it starts.
    /// </summary>
    private static (int Leap, int March) JalCal(int jalaliYear)
    {
        if (jalaliYear is < MinSupportedYear or > MaxSupportedYear)
        {
            throw new ArgumentOutOfRangeException(
                nameof(jalaliYear),
                jalaliYear,
                $"Persian year must be between {MinSupportedYear} and {MaxSupportedYear}.");
        }

        return Compute(jalaliYear);
    }

    /// <summary>
    /// The break-cycle computation itself, without the range check: also used for
    /// the year after the last supported one, whose Nowruz day is required to
    /// convert the last supported days (Esfand 29/30 of the final year).
    /// </summary>
    private static (int Leap, int March) Compute(int jalaliYear)
    {
        int leapJ = -14;
        int previousBreak = Breaks[0];
        int jump = 0;

        for (int i = 1; i < Breaks.Length; i++)
        {
            int currentBreak = Breaks[i];
            jump = currentBreak - previousBreak;
            if (jalaliYear < currentBreak)
            {
                break;
            }

            leapJ += ((jump / 33) * 8) + (jump % 33 / 4);
            previousBreak = currentBreak;
        }

        int yearsInSegment = jalaliYear - previousBreak;
        leapJ += ((yearsInSegment / 33) * 8) + (((yearsInSegment % 33) + 3) / 4);
        if ((jump % 33) == 4 && (jump - yearsInSegment) == 4)
        {
            leapJ += 1;
        }

        int gregorianYear = jalaliYear + 621;
        int leapG = (gregorianYear / 4) - ((((gregorianYear / 100) + 1) * 3) / 4) - 150;
        int march = 20 + leapJ - leapG;

        if ((jump - yearsInSegment) < 6)
        {
            yearsInSegment = yearsInSegment - jump + (((jump + 4) / 33) * 33);
        }

        int leap = ((((yearsInSegment + 1) % 33) - 1) % 4);
        if (leap == -1)
        {
            leap = 4;
        }

        return (leap, march);
    }
}
