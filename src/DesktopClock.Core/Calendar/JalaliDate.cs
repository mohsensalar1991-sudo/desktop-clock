using System.Globalization;

namespace DesktopClock.Core.Calendar;

/// <summary>
/// A date in the Persian Solar Hijri (Jalali) calendar.
/// </summary>
/// <remarks>
/// Values are validated against <see cref="JalaliCalendar"/>; constructing an
/// impossible date throws <see cref="ArgumentOutOfRangeException"/> rather than
/// producing a silently wrong calendar line.
/// </remarks>
public readonly record struct JalaliDate : IComparable<JalaliDate>, IFormattable
{
    public static readonly IReadOnlyList<string> MonthNames =
    [
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند",
    ];

    /// <summary>Persian weekdays indexed by <see cref="DayOfWeek"/> (Sunday = 0).</summary>
    public static readonly IReadOnlyList<string> WeekdayNamesByDayOfWeek =
    [
        "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه",
    ];

    public JalaliDate(int year, int month, int day)
    {
        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Persian month must be between 1 and 12.");
        }

        if (year is < JalaliCalendar.MinSupportedYear or > JalaliCalendar.MaxSupportedYear)
        {
            throw new ArgumentOutOfRangeException(
                nameof(year),
                year,
                $"Persian year must be between {JalaliCalendar.MinSupportedYear} and {JalaliCalendar.MaxSupportedYear}.");
        }

        int maxDay = JalaliCalendar.DaysInMonth(year, month);
        if (day < 1 || day > maxDay)
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, $"Day must be between 1 and {maxDay} for {year}/{month}.");
        }

        Year = year;
        Month = month;
        Day = day;
    }

    public int Year { get; }

    public int Month { get; }

    public int Day { get; }

    public string MonthName => MonthNames[Month - 1];

    /// <summary>Farvardin = 1 ... Esfand = 12.</summary>
    public bool IsLeapYear => JalaliCalendar.IsLeapYear(Year);

    public DateOnly ToGregorian() => JalaliCalendar.ToGregorian(this);

    /// <summary>
    /// Persian weekday name, using the Iranian week that starts on Saturday.
    /// </summary>
    public string WeekdayName => WeekdayNamesByDayOfWeek[(int)ToGregorian().DayOfWeek];

    public static JalaliDate FromGregorian(DateOnly date) => JalaliCalendar.FromGregorian(date);

    public static JalaliDate FromDateTime(DateTime dateTime) => JalaliCalendar.FromGregorian(DateOnly.FromDateTime(dateTime));

    /// <summary>Days since Farvardin 1st of year 1 (proleptic), used for range checks and tests.</summary>
    public int DayOfYear
    {
        get
        {
            int days = Day;
            for (int month = 1; month < Month; month++)
            {
                days += JalaliCalendar.DaysInMonth(Year, month);
            }

            return days;
        }
    }

    public int CompareTo(JalaliDate other)
    {
        int result = Year.CompareTo(other.Year);
        if (result != 0)
        {
            return result;
        }

        result = Month.CompareTo(other.Month);
        return result != 0 ? result : Day.CompareTo(other.Day);
    }

    public static bool operator <(JalaliDate left, JalaliDate right) => left.CompareTo(right) < 0;

    public static bool operator >(JalaliDate left, JalaliDate right) => left.CompareTo(right) > 0;

    public static bool operator <=(JalaliDate left, JalaliDate right) => left.CompareTo(right) <= 0;

    public static bool operator >=(JalaliDate left, JalaliDate right) => left.CompareTo(right) >= 0;

    /// <summary>Invariant textual form: <c>yyyy/MM/dd</c> with Latin digits (for logs and tests).</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Year:D4}/{Month:D2}/{Day:D2}");

    public string ToString(string? format, IFormatProvider? formatProvider) =>
        string.IsNullOrEmpty(format) ? ToString() : ToString();
}
