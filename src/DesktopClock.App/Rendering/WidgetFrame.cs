using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Settings;

namespace DesktopClock.App.Rendering;

/// <summary>One measured, positioned line of the widget, in physical pixels.</summary>
/// <param name="Text">What to draw.</param>
/// <param name="Font">The already-scaled font (pixel size, not points).</param>
/// <param name="Color">Foreground colour.</param>
/// <param name="Style">Plain, outline or shadow.</param>
/// <param name="Bounds">Where the text goes, relative to the bitmap's top-left.</param>
/// <param name="RightToLeft">True for the Persian line, which must lay out right-to-left.</param>
public sealed record WidgetLine(string Text, Font Font, Color Color, TextStyle Style, Rectangle Bounds, bool RightToLeft);

/// <summary>
/// Everything needed to draw one frame of the widget, computed once per change
/// and reused by the painter.
/// </summary>
/// <param name="Width">Window width in physical pixels.</param>
/// <param name="Height">Window height in physical pixels.</param>
/// <param name="Scale">DPI scale factor (1.0 at 96 DPI).</param>
/// <param name="CardBounds">The rounded card, filling the bitmap.</param>
/// <param name="CornerRadius">Corner radius in physical pixels.</param>
/// <param name="BackgroundMode">How to fill the card.</param>
/// <param name="BackgroundColor">Card fill colour, alpha already applied.</param>
/// <param name="ShowBorder">Whether to stroke <paramref name="CardBounds"/>.</param>
/// <param name="BorderColor">Border colour.</param>
/// <param name="BorderThickness">Border width in physical pixels.</param>
/// <param name="Lines">The text lines to draw, top to bottom.</param>
/// <param name="ShadowOpacity">Shadow strength for shadowed text, 0-100.</param>
public sealed record WidgetFrame(
    int Width,
    int Height,
    float Scale,
    Rectangle CardBounds,
    int CornerRadius,
    BackgroundMode BackgroundMode,
    Color BackgroundColor,
    bool ShowBorder,
    Color BorderColor,
    int BorderThickness,
    IReadOnlyList<WidgetLine> Lines,
    int ShadowOpacity)
{
    /// <summary>
    /// Identifies the frame's content, so an unchanged second can be skipped.
    /// Deliberately excludes position: moving the window repaints without re-rendering.
    /// </summary>
    public string Signature =>
        $"{Width}x{Height}|{BackgroundColor.ToArgb():X8}|{CornerRadius}|{ShowBorder}|{BorderThickness}|" +
        string.Join('\u0001', Lines.Select(line => line.Text + ':' + line.Color.ToArgb().ToString("X8")));
}