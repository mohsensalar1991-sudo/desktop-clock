namespace DesktopClock.Core.Localization;

/// <summary>The language of the settings window, the tray and the clock's menus.</summary>
/// <remarks>
/// The interface language is independent of the clock and calendar settings: it
/// only changes the wording and the direction of the interface (see
/// <c>Strings</c>), never the clock's digits, dates or appearance.
/// </remarks>
public enum Language
{
    /// <summary>English, left to right.</summary>
    English = 0,

    /// <summary>Persian (فارسی), right to left.</summary>
    Persian = 1,
}
