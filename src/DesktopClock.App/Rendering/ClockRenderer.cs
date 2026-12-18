using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;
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
/// With <see cref="AppearanceSettings.FixedSize"/> on (the default) the card is
/// sized from the widest text the settings can produce, so it no longer grows
/// and shrinks as the digits change; the text is centred inside it. The widest
/// text is measured from the extreme candidates once per settings change and
/// cached, so the per-second path does no extra measuring.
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
    private readonly StringFormat[,] _formats = new StringFormat[2, 3];
    private readonly Bitmap _measureSurface = new(1, 1);
    private readonly Graphics _measureGraphics;

    private string _fixedKey = string.Empty;
    private Size _fixedContentSize;

    public ClockRenderer()
    {
        for (int rtl = 0; rtl < 2; rtl++)
        {
            for (int alignment = 0; alignment < 3; alignment++)
            {
                var format = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = (StringAlignment)alignment,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.None,
                };

                if (rtl == 1)
                {
                    format.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
                }

                _formats[rtl, alignment] = format;
            }
        }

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
        var (contentWidth, contentHeight) = appearance.FixedSize
            ? MeasureFixedContent(settings, scale, gap)
            : MeasureContent(measured, gap);

        int width = contentWidth + (padding * 2) + (borderThickness * 2);
        int height = contentHeight + (padding * 2) + (borderThickness * 2);
        width = Math.Max(width, (int)Math.Round(appearance.MinWidth * scale));
        height = Math.Max(height, (int)Math.Round(appearance.MinHeight * scale));

        // A card shadow needs room outside the card: the window grows by the
        // spread and the card is inset by it. With no shadow the card fills the
        // window, exactly as before.
        int shadowSpread = appearance.CardShadow > 0 ? Math.Max(2, (int)Math.Round(6 * scale)) : 0;
        width += shadowSpread * 2;
        height += shadowSpread * 2;

        if (maxWidth > 0)
        {
            width = Math.Min(width, maxWidth);
        }

        width = Math.Max(1, width);
        height = Math.Max(1, height);

        var cardBounds = new Rectangle(shadowSpread, shadowSpread, Math.Max(1, width - (shadowSpread * 2)), Math.Max(1, height - (shadowSpread * 2)));
        int inset = padding + borderThickness;
        var placed = PlaceLines(measured, cardBounds, inset, gap, appearance.FixedSize);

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
            appearance.ShadowOpacity,
            appearance.CardShadow,
            shadowSpread);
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

        if (frame.CardShadow > 0 && frame.CardShadowSpread > 0)
        {
            DrawCardShadow(graphics, frame);
        }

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

    /// <summary>
    /// A soft black halo behind the card: concentric rounded outlines that fade
    /// with distance from the card edge. Cheap (a few fills, no blur pass) and it
    /// only runs when the shadow is switched on.
    /// </summary>
    private static void DrawCardShadow(Graphics graphics, WidgetFrame frame)
    {
        int spread = frame.CardShadowSpread;
        byte peak = (byte)Math.Clamp((int)Math.Round(frame.CardShadow * 2.55), 0, 255);

        for (int distance = spread; distance >= 1; distance--)
        {
            double falloff = 1.0 - ((double)distance / (spread + 1));
            int alpha = (int)Math.Round(peak * falloff * 0.45);
            if (alpha <= 0)
            {
                continue;
            }

            var bounds = Rectangle.Inflate(frame.CardBounds, distance, distance);
            using var path = CreateRoundedPath(bounds, frame.CornerRadius + distance);
            using var brush = new SolidBrush(Color.FromArgb(Math.Clamp(alpha, 0, 255), 0, 0, 0));
            graphics.FillPath(brush, path);
        }
    }

    private void DrawLine(Graphics graphics, WidgetLine line, WidgetFrame frame)
    {
        var bounds = (RectangleF)line.Bounds;
        var format = FormatFor(line.RightToLeft, line.Alignment);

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

    private StringFormat FormatFor(bool rightToLeft, TextAlignment alignment) =>
        _formats[rightToLeft ? 1 : 0, (int)alignment];

    private List<(WidgetLine Line, SizeF Size)> BuildLines(ClockLines lines, AppSettings settings, float scale)
    {
        var appearance = settings.Appearance;
        var result = new List<(WidgetLine, SizeF)>(3);

        void Add(string? text, Font font, string colour, bool rightToLeft, TextAlignment alignment)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var format = FormatFor(rightToLeft, alignment);
            var size = _measureGraphics.MeasureString(text, font, PointF.Empty, format);
            result.Add((
                new WidgetLine(
                    text,
                    font,
                    Color.FromArgb((int)ColorUtil.ParseOr(colour, 0xFFFFFFFF)),
                    appearance.TextStyle,
                    Rectangle.Empty,
                    rightToLeft,
                    alignment),
                size));
        }

        Font clockFont = _fonts.Get(settings.Clock.FontFamily, settings.Clock.FontSize, settings.Clock.FontWeight, scale, settings.Clock.Italic);
        Font persianFont = _fonts.Get(settings.Dates.Persian.FontFamily, settings.Dates.Persian.FontSize, settings.Dates.Persian.FontWeight, scale);
        Font gregorianFont = _fonts.Get(settings.Dates.Gregorian.FontFamily, settings.Dates.Gregorian.FontSize, settings.Dates.Gregorian.FontWeight, scale);

        switch (settings.Dates.Order)
        {
            case StackOrder.PersianFirst:
                Add(lines.PersianDate, persianFont, settings.Dates.Persian.Color, true, TextAlignment.Center);
                Add(lines.Time, clockFont, settings.Clock.Color, false, settings.Clock.Alignment);
                Add(lines.GregorianDate, gregorianFont, settings.Dates.Gregorian.Color, false, TextAlignment.Center);
                break;

            case StackOrder.GregorianFirst:
                Add(lines.GregorianDate, gregorianFont, settings.Dates.Gregorian.Color, false, TextAlignment.Center);
                Add(lines.Time, clockFont, settings.Clock.Color, false, settings.Clock.Alignment);
                Add(lines.PersianDate, persianFont, settings.Dates.Persian.Color, true, TextAlignment.Center);
                break;

            default:
                Add(lines.Time, clockFont, settings.Clock.Color, false, settings.Clock.Alignment);
                Add(lines.PersianDate, persianFont, settings.Dates.Persian.Color, true, TextAlignment.Center);
                Add(lines.GregorianDate, gregorianFont, settings.Dates.Gregorian.Color, false, TextAlignment.Center);
                break;
        }

        return result;
    }

    /// <summary>
    /// The content size for a fixed card: the widest and tallest text the
    /// settings can produce, so the card never changes size. Cached against the
    /// settings that decide it, so this runs once per settings change, not once
    /// per frame.
    /// </summary>
    private (int Width, int Height) MeasureFixedContent(AppSettings settings, float scale, int gap)
    {
        string key = FixedKey(settings, scale, gap);
        if (key == _fixedKey)
        {
            return (_fixedContentSize.Width, _fixedContentSize.Height);
        }

        int width = 1;
        int height = 0;
        int lineCount = 0;

        if (settings.Clock.ShowClock)
        {
            Font font = _fonts.Get(settings.Clock.FontFamily, settings.Clock.FontSize, settings.Clock.FontWeight, scale, settings.Clock.Italic);
            string digit = WidestDigit(settings.Clock.Numerals, font);
            var format = FormatFor(false, settings.Clock.Alignment);
            var size = MeasureWidest(ClockSamples.TimeSamples(settings.Clock, digit), font, format);
            width = Math.Max(width, (int)Math.Ceiling(size.Width));
            height += (int)Math.Ceiling(size.Height);
            lineCount++;
        }

        if (settings.Dates.Persian.Visible)
        {
            Font font = _fonts.Get(settings.Dates.Persian.FontFamily, settings.Dates.Persian.FontSize, settings.Dates.Persian.FontWeight, scale);
            string digit = WidestDigit(settings.Dates.Persian.Numerals, font);
            var format = FormatFor(true, TextAlignment.Center);
            var size = MeasureWidest(ClockSamples.PersianDateSamples(settings.Dates.Persian, digit), font, format);
            width = Math.Max(width, (int)Math.Ceiling(size.Width));
            height += (int)Math.Ceiling(size.Height);
            lineCount++;
        }

        if (settings.Dates.Gregorian.Visible)
        {
            Font font = _fonts.Get(settings.Dates.Gregorian.FontFamily, settings.Dates.Gregorian.FontSize, settings.Dates.Gregorian.FontWeight, scale);
            string digit = WidestDigit(settings.Dates.Gregorian.Numerals, font);
            var format = FormatFor(false, TextAlignment.Center);
            var size = MeasureWidest(ClockSamples.GregorianDateSamples(settings.Dates.Gregorian, digit), font, format);
            width = Math.Max(width, (int)Math.Ceiling(size.Width));
            height += (int)Math.Ceiling(size.Height);
            lineCount++;
        }

        height += gap * Math.Max(0, lineCount - 1);

        _fixedKey = key;
        _fixedContentSize = new Size(Math.Max(1, width), Math.Max(1, height));
        return (_fixedContentSize.Width, _fixedContentSize.Height);
    }

    /// <summary>The widest of the ten digits, measured with the actual font.</summary>
    private string WidestDigit(Formatting.NumeralSystem system, Font font)
    {
        string widest = ClockSamples.Digits(system)[0];
        float widestWidth = 0f;

        foreach (string digit in ClockSamples.Digits(system))
        {
            var size = _measureGraphics.MeasureString(digit, font, PointF.Empty, FormatFor(false, TextAlignment.Center));
            if (size.Width > widestWidth)
            {
                widestWidth = size.Width;
                widest = digit;
            }
        }

        return widest;
    }

    private SizeF MeasureWidest(IReadOnlyList<string> samples, Font font, StringFormat format)
    {
        float width = 0f;
        float height = 0f;

        foreach (string sample in samples)
        {
            var size = _measureGraphics.MeasureString(sample, font, PointF.Empty, format);
            width = Math.Max(width, size.Width);
            height = Math.Max(height, size.Height);
        }

        return new SizeF(width, height);
    }

    private static string FixedKey(AppSettings settings, float scale, int gap)
    {
        var builder = new StringBuilder(128);
        builder.Append(settings.Clock.ShowClock).Append('|').Append(settings.Clock.Use24Hour).Append('|')
            .Append(settings.Clock.ShowSeconds).Append('|').Append((int)settings.Clock.Numerals).Append('|')
            .Append(settings.Clock.Designator).Append('|').Append(settings.Clock.FontFamily).Append('|')
            .Append(settings.Clock.FontSize.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(settings.Clock.FontWeight).Append('|').Append(settings.Clock.Italic).Append('|')
            .Append((int)settings.Clock.Alignment).Append('|')
            .Append(settings.Dates.Persian.Visible).Append('|').Append((int)settings.Dates.Persian.Format).Append('|')
            .Append((int)settings.Dates.Persian.Numerals).Append('|').Append(settings.Dates.Persian.FontFamily).Append('|')
            .Append(settings.Dates.Persian.FontSize.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(settings.Dates.Persian.FontWeight).Append('|')
            .Append(settings.Dates.Gregorian.Visible).Append('|').Append((int)settings.Dates.Gregorian.Format).Append('|')
            .Append((int)settings.Dates.Gregorian.Numerals).Append('|').Append(settings.Dates.Gregorian.FontFamily).Append('|')
            .Append(settings.Dates.Gregorian.FontSize.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(settings.Dates.Gregorian.FontWeight).Append('|')
            .Append(settings.Dates.Order).Append('|')
            .Append(scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(gap);
        return builder.ToString();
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
        int gap,
        bool fixedSize)
    {
        if (lines.Count == 0)
        {
            return [];
        }

        // Centre the stack inside the card: with the fixed background the card
        // is bigger than the text of the moment, and the text stays centred.
        int contentHeight = (int)Math.Ceiling(lines.Sum(item => item.Size.Height)) + (gap * (lines.Count - 1));
        int y = card.Top + Math.Max(inset, (card.Height - contentHeight) / 2);
        int boxWidth = Math.Max(1, card.Width - (inset * 2));
        _ = fixedSize;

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

        foreach (var format in _formats)
        {
            format.Dispose();
        }

        _fonts.Dispose();
    }
}
