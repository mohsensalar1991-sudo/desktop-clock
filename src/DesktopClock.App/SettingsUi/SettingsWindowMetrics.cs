using System.Drawing;

namespace DesktopClock.App.SettingsUi;

/// <summary>
/// The size arithmetic of the settings window, kept free of WinForms so it can be
/// tested at every DPI and work area without creating a window.
/// </summary>
/// <remarks>
/// <para>
/// The numbers below are design numbers in 96-DPI pixels; <see cref="Px"/> scales
/// them to a display. The functions take and return physical pixels.
/// </para>
/// <para>
/// The window must always open with every navigation button visible and entirely
/// on screen: its initial size is the design size clamped to the work area less
/// the window frame, but never below the width of the navigation column plus a
/// usable page and the height of the navigation column plus the footer. When the
/// display is too short for the full-height buttons, the button height shrinks
/// to fit (down to a minimum, below which the navigation column scrolls).
/// </para>
/// </remarks>
internal static class SettingsWindowMetrics
{
    // Design numbers, in 96-DPI pixels.
    public const int NavWidth = 208;
    public const int NavPaddingLeft = 10;
    public const int NavPaddingTop = 12;
    public const int NavPaddingRight = 10;
    public const int NavPaddingBottom = 10;
    public const int NavButtonWidth = 186;
    public const int NavButtonHeight = 38;
    public const int NavButtonMinHeight = 26;
    public const int NavGap = 4;
    public const int FooterHeight = 54;
    public const int PageWidth = 620;
    public const int PageMinWidth = 380;
    public const int DesiredWidth = 980;
    public const int DesiredHeight = 700;

    public static int Px(int dip, int dpi) => (int)Math.Round(dip * dpi / 96.0);

    /// <summary>The client width that shows the navigation column and a usable page.</summary>
    public static int MinimumClientWidth(int dpi) => Px(NavWidth + PageMinWidth, dpi);

    /// <summary>
    /// The client height that shows every navigation button at full height, the
    /// navigation padding and the footer.
    /// </summary>
    public static int RequiredClientHeight(int dpi, int pageCount)
    {
        int buttons = Math.Max(1, pageCount);
        return Px(NavPaddingTop + NavPaddingBottom + FooterHeight, dpi)
             + (buttons * Px(NavButtonHeight, dpi))
             + ((buttons - 1) * Px(NavGap, dpi));
    }

    /// <summary>
    /// The client size the window opens at: <paramref name="requested"/>
    /// (the design size, or the size the user last chose) clamped to the work
    /// area less the frame, and never below the minimum that shows the
    /// navigation column when the display allows it.
    /// </summary>
    public static Size FitClientSize(int dpi, Size requested, Size workArea, Size frame, int pageCount)
    {
        int maxWidth = Math.Max(1, workArea.Width - Math.Max(0, frame.Width));
        int maxHeight = Math.Max(1, workArea.Height - Math.Max(0, frame.Height));
        int minWidth = MinimumClientWidth(dpi);
        int minHeight = RequiredClientHeight(dpi, pageCount);

        int width = Math.Clamp(Math.Max(1, requested.Width), Math.Min(minWidth, maxWidth), maxWidth);
        int height = Math.Clamp(Math.Max(1, requested.Height), Math.Min(minHeight, maxHeight), maxHeight);
        return new Size(width, height);
    }

    /// <summary>
    /// The smallest window size (frame included) that still shows the navigation
    /// column and the footer, capped to the work area so the window can always
    /// be made to fit the display.
    /// </summary>
    public static Size MinimumWindowSize(int dpi, Size workArea, Size frame, int pageCount)
    {
        int width = MinimumClientWidth(dpi) + Math.Max(0, frame.Width);
        int height = RequiredClientHeight(dpi, pageCount) + Math.Max(0, frame.Height);
        return new Size(
            Math.Max(1, Math.Min(width, Math.Max(1, workArea.Width))),
            Math.Max(1, Math.Min(height, Math.Max(1, workArea.Height))));
    }

    /// <summary>
    /// The height of each navigation button for a column (the navigation host's
    /// client height less its padding): the full height when every button fits,
    /// otherwise smaller so they still all fit, down to the minimum — below
    /// which the navigation column scrolls.
    /// </summary>
    public static int NavButtonHeightFor(int columnHeight, int dpi, int pageCount)
    {
        int buttons = Math.Max(1, pageCount);
        int available = columnHeight - ((buttons - 1) * Px(NavGap, dpi));
        int fitted = available / buttons;
        return Math.Clamp(fitted, Px(NavButtonMinHeight, dpi), Px(NavButtonHeight, dpi));
    }
}
