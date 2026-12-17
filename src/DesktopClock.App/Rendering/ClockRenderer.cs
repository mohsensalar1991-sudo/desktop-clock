using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Settings;

namespace DesktopClock.App.Rendering;

/// <summary>
/// Measures and paints the widget: one rounded card plus up to three lines of
/// text, at the current DPI, into an ARGB surface.
/// </summary>
/// <remarks>
/// <para>
/// The widget is a layered window updated with <c>UpdateLayeredWindow</c>, which
/// is the only Win32 way to get per-pixel alpha. That is what makes a genuinely
/// transparent background, a truly 0-100% translucent card and clean
/// anti-aliased rounded corners possible in one window; a chroma-key
/// (<c>TransparencyKey</c>) window would leave the card's corners jagged and
/// could not be semi-transparent at all.
/// </para>
/// <para>
/// The renderer owns no window and no timer. The widget asks it for a
/// <see cref="WidgetFrame"/>, compares the frame's signature with the previous
/// one, and repaints only when it changed. With seconds hidden the clock costs
/// exactly one paint per minute; while the clock is hidden it costs nothing.
/// </para>
/// </remarks>
public sealed class ClockRenderer : IDisposable
{
    private readonly FontCache _fonts = new();
    private readonly StringFormat _centred;
    private readonly StringFormat _centredRtl;
    private readonly Bitmap _measureSurface = new(1, 1);
    private readonly Graphics _measureGraphics;

    public ClockRenderer()
    {
        _centred = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.None,
        };

        _centredRtl = (StringFormat)_centred.Clone();
        _centredRtl.FormatFlags |= StringFormatFlags.DirectionRightToLeft;

        _measureGraphics = Graphics.FromImage(_measureSurface);
        _measureGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    /// <summary>Installed font family names for the settings picker.</summary>
    public static string[] InstalledFonts => FontCache.GetInstalledFamilies();

    /// <summary>Family that will actually be used for a configured name.</summary>
    public string ResolveFamily(string? family) => _fonts.ResolveFamily(family);

    /// <summary>Builds the frame for one instant at the given DPI scale.</summary>
    /// <param name="now">Instant to display.</param>
    /// <param name="settings">Current configuration.</param>
    /// <param name="scale">DPI scale (1.0 at 96 DPI).</param>
    /// <param name="maxWidth">
    /// Width the widget must not exceed, in physical pixels (the monitor work
    /// area). Only extreme font sizes reach it.
    /// </param>
    public WidgetFrame Build(DateTime now, AppSettings settings, float scale, int maxWidth = 0)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var lines = ClockTextFormatter.Build(now, settings);
        var appearance = settings.Appearance;

        int padding = (int)Math.Round(appearance.Padding * scale);
        int cornerRadius = (int)Math.Round(appearance.CornerRadius * scale);
        int borderThickness = appearance.ShowBorder ? Math.Max(1, (int)Math.Round(appearance.BorderThickness * scale)) : 0;
        int gap = (int)Math.Round(appearance.LineGap * scale);

        var measured = BuildLines(lines, settings, scale);
        var (contentWidth, contentHeight) = MeasureContent(measured, gap);

        int width = contentWidth + (padding * 2) + (borderThickness * 2);
        int height = contentHeight + (padding * 2) + (borderThickness * 2);
        width = Math.Max(width, (int)Math.Round(appearance.MinWidth * scale));
        height = Math.Max(height, (int)Math.Round(appearance.MinHeight * scale));

        if (maxWidth > 0)
        {
            width = Math.Min(width, maxWidth);
        }

        width = Math.Max(1, width);
        height = Math.Max(1, height);

        var cardBounds = new Rectangle(0, 0, width, height);
        int inset = padding + borderThickness;
        var placed = PlaceLines(measured, cardBounds, inset, gap);

        uint background = ColorUtil.ParseOr(appearance.BackgroundColor, 0xFF16181D);
        int alpha = appearance.BackgroundMode switch
        {
            BackgroundMode.Transparent => 0,
            BackgroundMode.Solid => 255,
            _ => (int)Math.Round(appearance.BackgroundOpacity * 2.55),
        };

        return new WidgetFrame(
            width,
            height,
            scale,
            cardBounds,
            cornerRadius,
            appearance.BackgroundMode,
            Color.FromArgb(Math.Clamp(alpha, 0, 255), Color.FromArgb((int)(background & 0x00FFFFFF))),
            appearance.ShowBorder && appearance.BorderThickness > 0,
            Color.FromArgb((int)ColorUtil.ParseOr(appearance.BorderColor, 0x33FFFFFF)),
            borderThickness,
            placed,
            appearance.ShadowOpacity);
    }

    /// <summary>Paints a frame onto an ARGB surface.</summary>
    public void Paint(Graphics graphics, WidgetFrame frame)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(frame);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.CompositingMode = CompositingMode.SourceOver;

        // Text on a translucent card cannot use ClearType without fringing against
        // the desktop behind it; grayscale anti-aliasing is correct here.
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        graphics.Clear(Color.Transparent);

        if (frame.BackgroundMode != BackgroundMode.Transparent || frame.ShowBorder)
        {
            using var path = CreateRoundedPath(frame.CardBounds, frame.CornerRadius);

            if (frame.BackgroundMode != BackgroundMode.Transparent)
            {
                using var fill = new SolidBrush(frame.BackgroundColor);
                graphics.FillPath(fill, path);
            }

            if (frame.ShowBorder)
            {
                using var pen = new Pen(frame.BorderColor, Math.Max(1, frame.BorderThickness));
                graphics.DrawPath(pen, path);
            }
        }

        foreach (var line in frame.Lines)
        {
            DrawLine(graphics, line, frame);
        }
    }

    private void DrawLine(Graphics graphics, WidgetLine line, WidgetFrame frame)
    {
        var bounds = (RectangleF)line.Bounds;
        var format = line.RightToLeft ? _centredRtl : _centred;

        if (line.Style == TextStyle.Outline)
        {
            // A thin dark ring: the cheapest way to keep white digits readable
            // over bright video without a card behind them.
            int spread = Math.Max(1, (int)Math.Round(1.3f * frame.Scale));
            using var outline = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
            for (int dx = -spread; dx <= spread; dx++)
            {
                for (int dy = -spread; dy <= spread; dy++)
                {
                    if ((dx == 0 && dy == 0) || ((dx * dx) + (dy * dy)) > spread * spread)
                    {
                        continue;
                    }

                    graphics.DrawString(
                        line.Text,
                        line.Font,
                        outline,
                        new RectangleF(bounds.X + dx, bounds.Y + dy, bounds.Width, bounds.Height),
                        format);
                }
            }
        }
        else if (line.Style == TextStyle.Shadow)
        {
            byte alpha = (byte)Math.Clamp((int)Math.Round(frame.ShadowOpacity * 2.55), 0, 255);
            using var shadow = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
            float offset = 1.2f * frame.Scale;
            graphics.DrawString(
                line.Text,
                line.Font,
                shadow,
                new RectangleF(bounds.X + offset, bounds.Y + offset, bounds.Width, bounds.Height),
                format);
        }

        using var brush = new SolidBrush(line.Color);
        graphics.DrawString(line.Text, line.Font, brush, bounds, format);
    }

    private List<(WidgetLine Line, SizeF Size)> BuildLines(ClockLines lines, AppSettings settings, float scale)
    {
        var appearance = settings.Appearance;
        var result = new List<(WidgetLine, SizeF)>(3);

        void Add(string? text, Font font, string colour, bool rightToLeft)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var format = rightToLeft ? _centredRtl : _centred;
            var size = _measureGraphics.MeasureString(text, font, PointF.Empty, format);
            result.Add((
                new WidgetLine(
                    text,
                    font,
                    Color.FromArgb((int)ColorUtil.ParseOr(colour, 0xFFFFFFFF)),
                    appearance.TextStyle,
                    Rectangle.Empty,
                    rightToLeft),
                size));
        }

        Font clockFont = _fonts.Get(settings.Clock.FontFamily, settings.Clock.FontSize, settings.Clock.FontWeight, scale, settings.Clock.Italic);
        Font persianFont = _fonts.Get(settings.Dates.Persian.FontFamily, settings.Dates.Persian.FontSize, settings.Dates.Persian.FontWeight, scale);
        Font gregorianFont = _fonts.Get(settings.Dates.Gregorian.FontFamily, settings.Dates.Gregorian.FontSize, settings.Dates.Gregorian.FontWeight, scale);

        switch (settings.Dates.Order)
        {
            case StackOrder.PersianFirst:
                Add(lines.PersianDate, persianFont, settings.Dates.Persian.Color, true);
                Add(lines.Time, clockFont, settings.Clock.Color, false);
                Add(lines.GregorianDate, gregorianFont, settings.Dates.Gregorian.Color, false);
                break;

            case StackOrder.GregorianFirst:
                Add(lines.GregorianDate, gregorianFont, settings.Dates.Gregorian.Color, false);
                Add(lines.Time, clockFont, settings.Clock.Color, false);
                Add(lines.PersianDate, persianFont, settings.Dates.Persian.Color, true);
                break;

            default:
                Add(lines.Time, clockFont, settings.Clock.Color, false);
                Add(lines.PersianDate, persianFont, settings.Dates.Persian.Color, true);
                Add(lines.GregorianDate, gregorianFont, settings.Dates.Gregorian.Color, false);
                break;
        }

        return result;
    }

    private static (int Width, int Height) MeasureContent(List<(WidgetLine Line, SizeF Size)> lines, int gap)
    {
        if (lines.Count == 0)
        {
            return (1, 1);
        }

        int width = (int)Math.Ceiling(lines.Max(item => item.Size.Width));
        int height = (int)Math.Ceiling(lines.Sum(item => item.Size.Height)) + (gap * (lines.Count - 1));
        return (Math.Max(1, width), Math.Max(1, height));
    }

    private static List<WidgetLine> PlaceLines(
        List<(WidgetLine Line, SizeF Size)> lines,
        Rectangle card,
        int inset,
        int gap)
    {
        if (lines.Count == 0)
        {
            return [];
        }

        // Centre the stack vertically inside the card; this only matters when
        // MinHeight makes the card taller than its text.
        int contentHeight = (int)Math.Ceiling(lines.Sum(item => item.Size.Height)) + (gap * (lines.Count - 1));
        int y = card.Top + Math.Max(inset, (card.Height - contentHeight) / 2);
        int boxWidth = Math.Max(1, card.Width - (inset * 2));

        var placed = new List<WidgetLine>(lines.Count);
        foreach (var (line, size) in lines)
        {
            int lineHeight = (int)Math.Ceiling(size.Height);
            placed.Add(line with { Bounds = new Rectangle(inset, y, boxWidth, lineHeight) });
            y += lineHeight + gap;
        }

        return placed;
    }

    /// <summary>Rounded rectangle path, using arcs so corners stay smooth at any radius.</summary>
    public static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));

        if (diameter <= 2)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);

        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);

        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);

        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        _measureGraphics.Dispose();
        _measureSurface.Dispose();
        _centred.Dispose();
        _centredRtl.Dispose();
        _fonts.Dispose();
    }
}