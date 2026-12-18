using DesktopClock.Core.Localization;

namespace DesktopClock.Core.Formatting;

/// <summary>
/// Caption text for the enum values that appear in combo boxes, so the settings
/// window needs no resource dictionary and the wording stays in one place.
/// </summary>
/// <remarks>
/// Every caption is a key in <see cref="Strings"/>: the same combo box shows
/// English or Persian by passing the language, with no condition at the call
/// site. The language is optional so a caller with no opinion gets English.
/// </remarks>
public static class EnumDisplay
{
    public static string Describe(Settings.PersianDateFormat value, Language language = Language.English) => value switch
    {
        Settings.PersianDateFormat.WeekdayDayMonthYear => Strings.Get(language, "enum.persianFormat.weekdayDayMonthYear"),
        Settings.PersianDateFormat.DayMonthYear => Strings.Get(language, "enum.persianFormat.dayMonthYear"),
        Settings.PersianDateFormat.DayMonth => Strings.Get(language, "enum.persianFormat.dayMonth"),
        Settings.PersianDateFormat.Numeric => Strings.Get(language, "enum.persianFormat.numeric"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.GregorianDateFormat value, Language language = Language.English) => value switch
    {
        Settings.GregorianDateFormat.WeekdayMonthDayYear => Strings.Get(language, "enum.gregorianFormat.weekdayMonthDayYear"),
        Settings.GregorianDateFormat.MonthDayYear => Strings.Get(language, "enum.gregorianFormat.monthDayYear"),
        Settings.GregorianDateFormat.DayMonthWeekday => Strings.Get(language, "enum.gregorianFormat.dayMonthWeekday"),
        Settings.GregorianDateFormat.DayMonth => Strings.Get(language, "enum.gregorianFormat.dayMonth"),
        Settings.GregorianDateFormat.Numeric => Strings.Get(language, "enum.gregorianFormat.numeric"),
        Settings.GregorianDateFormat.Iso => Strings.Get(language, "enum.gregorianFormat.iso"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.TimeDesignatorMode value, Language language = Language.English) => value switch
    {
        Settings.TimeDesignatorMode.None => Strings.Get(language, "enum.designator.none"),
        Settings.TimeDesignatorMode.Latin => Strings.Get(language, "enum.designator.latin"),
        Settings.TimeDesignatorMode.Persian => Strings.Get(language, "enum.designator.persian"),
        _ => value.ToString(),
    };

    public static string Describe(NumeralSystem value, Language language = Language.English) => value switch
    {
        NumeralSystem.Latin => Strings.Get(language, "enum.numerals.english"),
        NumeralSystem.Persian => Strings.Get(language, "enum.numerals.persian"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.BackgroundMode value, Language language = Language.English) => value switch
    {
        Settings.BackgroundMode.Transparent => Strings.Get(language, "enum.background.transparent"),
        Settings.BackgroundMode.Solid => Strings.Get(language, "enum.background.solid"),
        Settings.BackgroundMode.SemiTransparent => Strings.Get(language, "enum.background.semiTransparent"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.TextStyle value, Language language = Language.English) => value switch
    {
        Settings.TextStyle.Normal => Strings.Get(language, "enum.textStyle.plain"),
        Settings.TextStyle.Outline => Strings.Get(language, "enum.textStyle.outline"),
        Settings.TextStyle.Shadow => Strings.Get(language, "enum.textStyle.shadow"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.TextAlignment value, Language language = Language.English) => value switch
    {
        Settings.TextAlignment.Left => Strings.Get(language, "enum.alignment.left"),
        Settings.TextAlignment.Center => Strings.Get(language, "enum.alignment.center"),
        Settings.TextAlignment.Right => Strings.Get(language, "enum.alignment.right"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.MonitorTarget value, Language language = Language.English) => value switch
    {
        Settings.MonitorTarget.Automatic => Strings.Get(language, "enum.monitorTarget.automatic"),
        Settings.MonitorTarget.Primary => Strings.Get(language, "enum.monitorTarget.primary"),
        Settings.MonitorTarget.Specific => Strings.Get(language, "enum.monitorTarget.specific"),
        _ => value.ToString(),
    };

    public static string Describe(Settings.StackOrder value, Language language = Language.English) => value switch
    {
        Settings.StackOrder.TimeFirst => Strings.Get(language, "enum.order.timeFirst"),
        Settings.StackOrder.PersianFirst => Strings.Get(language, "enum.order.persianFirst"),
        Settings.StackOrder.GregorianFirst => Strings.Get(language, "enum.order.gregorianFirst"),
        _ => value.ToString(),
    };
}
