namespace DesktopClock.Core.Formatting;

/// <summary>
/// Fixed English name tables for the Gregorian side of the display.
/// </summary>
/// <remarks>
/// Deliberately independent of <see cref="System.Globalization.CultureInfo"/>:
/// the widget must render "Thursday, December 17, 2026" identically on an
/// English, a Persian or a neutral Windows installation, and the values must be
/// stable in tests and in Native AOT builds where culture data may be trimmed.
/// </remarks>
public static class GregorianNames
{
    public static readonly IReadOnlyList<string> MonthNames =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ];

    /// <summary>English weekday names indexed by <see cref="DayOfWeek"/> (Sunday = 0).</summary>
    public static readonly IReadOnlyList<string> WeekdayNames =
    [
        "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday",
    ];

    public static string MonthName(int month) => MonthNames[Check(month) - 1];

    public static string WeekdayName(DayOfWeek dayOfWeek) => WeekdayNames[(int)dayOfWeek];

    private static int Check(int month) =>
        month is >= 1 and <= 12 ? month : throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be 1..12.");
}
