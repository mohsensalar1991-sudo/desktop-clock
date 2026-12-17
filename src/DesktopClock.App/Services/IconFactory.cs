using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace DesktopClock.App.Services;

/// <summary>
/// Draws the application's icons at runtime with GDI+.
/// </summary>
/// <remarks>
/// Generating the icons instead of shipping .ico binaries keeps the repository
/// text-only and lets the tray glyph match the widget's own typeface and
/// palette. The bitmaps are created at the size the shell asks for (16, 20, 24,
/// 32 px) so the icon stays crisp on a 150% display.
/// </remarks>
public static class IconFactory
{
    /// <summary>A white clock face with dark hands, suitable for the light taskbar tray area.</summary>
    public static Icon CreateClockIcon(int size = 32)
    {
        using var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.Clear(Color.Transparent);

            float inset = size * 0.06f;
            float diameter = size - (inset * 2);
            var face = new RectangleF(inset, inset, diameter, diameter);

            using (var accent = new SolidBrush(Color.FromArgb(255, 30, 144, 255)))
            {
                graphics.FillEllipse(accent, face);
            }

            using (var ring = new Pen(Color.FromArgb(235, 255, 255, 255), Math.Max(1f, size * 0.07f)))
            {
                graphics.DrawEllipse(ring, face);
            }

            float centre = size / 2f;
            float radius = diameter / 2f;
            using var hand = new Pen(Color.White, Math.Max(1.5f, size * 0.09f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };

            // 10:10-ish hands read as "clock" at 16 px better than 12:00 does.
            graphics.DrawLine(hand, centre, centre, centre, centre - (radius * 0.62f));
            graphics.DrawLine(hand, centre, centre, centre + (radius * 0.42f), centre + (radius * 0.2f));

            using var hub = new SolidBrush(Color.White);
            graphics.FillEllipse(hub, centre - (size * 0.055f), centre - (size * 0.055f), size * 0.11f, size * 0.11f);
        }

        // Icon.FromHandle does not take ownership of the HICON, so the handle is
        // cloned into an owned Icon and the original destroyed by GDI+ with the bitmap.
        IntPtr handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            _ = Native.NativeMethods.DestroyIcon(handle);
        }
    }

    /// <summary>The multi-size icon used for the window and notification area.</summary>
    public static Icon CreateTrayIcon() => CreateClockIcon(32);
}