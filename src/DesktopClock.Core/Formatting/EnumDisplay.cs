namespace DesktopClock.Core.Formatting;

/// <summary>
/// Caption text for the enum values that appear in combo boxes, so the settings
/// window needs no resource dictionary and the wording stays in one place.
/// </summary>
public static class EnumDisplay
{
    public static string Describe(Settings.PersianDateFormat value) => value switch
    {
        Settings.PersianDateFormat.WeekdayDayMonthYear => "Weekday, day month year — پنجشنبه، ۲۶ آذر ۱۴۰۵",
        Settings.PersianDateFormat.DayMonthYear => "Day month year — ۲۶ آذر ۱۴۰۵",
        Settings.PersianDateFormat.DayMonth => "Day and month — ۲۶ آذر",
        Settings.PersianDateFormat.Numeric => "Numeric — ۱۴۰۵/۰۹/۲۶",
        _ => value.ToString(),
    };

    public static string Describe(Settings.GregorianDateFormat value) => value switch
    {
        Settings.GregorianDateFormat.WeekdayMonthDayYear => "Weekday, month day, year — Thursday, December 17, 2026",
        Settings.GregorianDateFormat.MonthDayYear => "Month day, year — December 17, 2026",
        Settings.GregorianDateFormat.DayMonthWeekday => "Weekday, month day — Thursday, December 17",
        Settings.GregorianDateFormat.DayMonth => "Month and day — December 17",
        Settings.GregorianDateFormat.Numeric => "Numeric — 12/17/2026",
        Settings.GregorianDateFormat.Iso => "ISO 8601 — 2026-12-17",
        _ => value.ToString(),
    };

    public static string Describe(Settings.TimeDesignatorMode value) => value switch
    {
        Settings.TimeDesignatorMode.None => "None",
        Settings.TimeDesignatorMode.Latin => "AM / PM",
        Settings.TimeDesignatorMode.Persian => "ق.ظ / ب.ظ",
        _ => value.ToString(),
    };

    public static string Describe(NumeralSystem value) => value switch
    {
        NumeralSystem.Latin => "English — 0123456789",
        NumeralSystem.Persian => "Persian — ۰۱۲۳۴۵۶۷۸۹",
        _ => value.ToString(),
    };

    public static string Describe(Settings.BackgroundMode value) => value switch
    {
        Settings.BackgroundMode.Transparent => "Transparent",
        Settings.BackgroundMode.Solid => "Solid",
        Settings.BackgroundMode.SemiTransparent => "Semi-transparent",
        _ => value.ToString(),
    };

    public static string Describe(Settings.TextStyle value) => value switch
    {
        Settings.TextStyle.Normal => "Plain",
        Settings.TextStyle.Outline => "Outline (best over bright video)",
        Settings.TextStyle.Shadow => "Soft shadow",
        _ => value.ToString(),
    };

    public static string Describe(Settings.TextAlignment value) => value switch
    {
        Settings.TextAlignment.Left => "Left",
        Settings.TextAlignment.Center => "Centre",
        Settings.TextAlignment.Right => "Right",
        _ => value.ToString(),
    };

    public static string Describe(Settings.MonitorTarget value) => value switch
    {
        Settings.MonitorTarget.Automatic => "Remember position (recommended)",
        Settings.MonitorTarget.Primary => "Always on the primary display",
        Settings.MonitorTarget.Specific => "Always on a specific display",
        _ => value.ToString(),
    };

    public static string Describe(Settings.StackOrder value) => value switch
    {
        Settings.StackOrder.TimeFirst => "Time, then Persian, then Gregorian",
        Settings.StackOrder.PersianFirst => "Persian, time, Gregorian",
        Settings.StackOrder.GregorianFirst => "Gregorian, time, Persian",
        _ => value.ToString(),
    };
}