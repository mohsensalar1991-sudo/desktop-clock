using System.Text.Json.Serialization;

namespace DesktopClock.Core.Settings;

// Every enum in this file is persisted by name (JsonStringEnumConverter is
// registered in SettingsSerializer), so a value can never be silently shifted
// by reordering in a future version, and a hand-edited file stays readable.

/// <summary>Horizontal alignment of the text lines inside the card.</summary>
public enum TextAlignment
{
    Left = 0,
    Center = 1,
    Right = 2,
}

public enum TimeDesignatorMode
{
    None = 0,
    Latin = 1,
    Persian = 2,
}

public enum PersianDateFormat
{
    WeekdayDayMonthYear = 0,
    DayMonthYear = 1,
    DayMonth = 2,
    Numeric = 3,
}

public enum GregorianDateFormat
{
    WeekdayMonthDayYear = 0,
    MonthDayYear = 1,
    DayMonthWeekday = 2,
    DayMonth = 3,
    Numeric = 4,
    Iso = 5,
}

public enum BackgroundMode
{
    /// <summary>Nothing painted: the desktop shows through.</summary>
    Transparent = 0,

    /// <summary>Opaque fill in <see cref="AppearanceSettings.BackgroundColor"/>.</summary>
    Solid = 1,

    /// <summary>Fill in the background colour, scaled by <see cref="AppearanceSettings.BackgroundOpacity"/>.</summary>
    SemiTransparent = 2,
}

public enum TextStyle
{
    Normal = 0,
    Outline = 1,

    /// <summary>A soft drop shadow, for legibility over bright video.</summary>
    Shadow = 2,
}

/// <summary>Which display the widget follows.</summary>
public enum MonitorTarget
{
    /// <summary>Follow whichever monitor holds the remembered position.</summary>
    Automatic = 0,

    /// <summary>Always follow the Windows primary display.</summary>
    Primary = 1,

    /// <summary>A specific monitor, identified by device name ("\\.\DISPLAY2").</summary>
    Specific = 2,
}

public enum StackOrder
{
    TimeFirst = 0,
    PersianFirst = 1,
    GregorianFirst = 2,
}

public enum HotkeyActions
{
    ShowHide = 0,
    ClickThrough = 1,
    Settings = 2,
}