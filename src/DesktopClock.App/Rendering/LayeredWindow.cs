using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopClock.App.Rendering;

/// <summary>
/// Pushes an ARGB bitmap into a layered window with full per-pixel alpha.
/// </summary>
/// <remarks>
/// <para>
/// This is the mechanism behind the widget's transparency: the window keeps
/// <c>WS_EX_LAYERED</c>, GDI+ paints the frame into a 32bpp premultiplied
/// bitmap, and <c>UpdateLayeredWindow</c> composites it onto the desktop. The
/// alternative, a chroma-key window, cannot express a semi-transparent card and
/// leaves anti-aliased corners jagged, so it is not used.
/// </para>
/// <para>
/// Pixels with zero alpha are click-transparent by Windows' own hit testing,
/// which is a useful side effect: clicking the empty space around a transparent
/// clock already reaches the window behind it.
/// </para>
/// </remarks>
internal static class LayeredWindow
{
    internal const int ULW_ALPHA = 0x00000002;
    private const byte AC_SRC_OVER = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    private struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(
        IntPtr hwnd,
        IntPtr hdcDst,
        ref POINT pptDst,
        ref SIZE psize,
        IntPtr hdcSrc,
        ref POINT pptSrc,
        int crKey,
        ref BLENDFUNCTION pblend,
        int dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    /// <summary>
    /// Applies a premultiplied ARGB bitmap at the given screen position and size.
    /// </summary>
    /// <param name="handle">A layered window handle.</param>
    /// <param name="bitmap">32bpp ARGB bitmap, already the size the window will take.</param>
    /// <param name="screenX">Top-left X in physical screen coordinates.</param>
    /// <param name="screenY">Top-left Y in physical screen coordinates.</param>
    /// <param name="opacity">Window opacity, 1-255.</param>
    public static bool Apply(IntPtr handle, Bitmap bitmap, int screenX, int screenY, byte opacity)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        if (bitmap.PixelFormat != PixelFormat.Format32bppArgb)
        {
            throw new ArgumentException("The window bitmap must be 32bpp ARGB.", nameof(bitmap));
        }

        IntPtr screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            return false;
        }

        IntPtr memoryDc = IntPtr.Zero;
        IntPtr previous = IntPtr.Zero;

        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
            {
                return false;
            }

            previous = SelectObject(memoryDc, bitmap.GetHbitmap(Color.FromArgb(0)));
            if (previous == IntPtr.Zero)
            {
                return false;
            }

            var destination = new POINT { X = screenX, Y = screenY };
            var source = new POINT { X = 0, Y = 0 };
            var size = new SIZE { cx = bitmap.Width, cy = bitmap.Height };
            var blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = opacity,
                AlphaFormat = AC_SRC_ALPHA,
            };

            return UpdateLayeredWindow(
                handle,
                screenDc,
                ref destination,
                ref size,
                memoryDc,
                ref source,
                0,
                ref blend,
                ULW_ALPHA);
        }
        finally
        {
            if (previous != IntPtr.Zero)
            {
                _ = DeleteObject(previous);
            }

            if (memoryDc != IntPtr.Zero)
            {
                _ = DeleteDC(memoryDc);
            }

            _ = ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);
}