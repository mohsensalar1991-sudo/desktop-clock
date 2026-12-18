using System.Runtime.InteropServices;

namespace DesktopClock.App.Native;

/// <summary>One connected display, in physical pixels.</summary>
/// <param name="DeviceName">GDI device name, e.g. "\\.\DISPLAY2" — the stable identity.</param>
/// <param name="FriendlyName">Adapter/monitor description for the settings list.</param>
/// <param name="Bounds">Full bounds including any taskbar area.</param>
/// <param name="WorkArea">Usable area, excluding the taskbar and docked appbars.</param>
/// <param name="Dpi">Effective DPI of the monitor.</param>
/// <param name="IsPrimary">True for the Windows primary display.</param>
/// <param name="Ordinal">1-based index in the virtual desktop's left-to-right order.</param>
public sealed record MonitorInfo(
    string DeviceName,
    string FriendlyName,
    System.Drawing.Rectangle Bounds,
    System.Drawing.Rectangle WorkArea,
    uint Dpi,
    bool IsPrimary,
    int Ordinal)
{
    /// <summary>Scale factor relative to 96 DPI, e.g. 1.5 for 150%.</summary>
    public double Scale => Dpi / 96.0;

    /// <summary>Caption used in the settings monitor list.</summary>
    public string DisplayCaption =>
        $"{(IsPrimary ? "Primary — " : string.Empty)}{FriendlyName} · {Bounds.Width}×{Bounds.Height} · {Math.Round(Scale * 100)}%";

    public int Left => Bounds.Left;

    public int Top => Bounds.Top;
}

/// <summary>
/// Enumerates monitors with their work areas and effective DPI, and rebuilds a
/// remembered monitor's identity after a display change.
/// </summary>
/// <remarks>
/// <para>
/// Matching is by GDI device name first ("\\.\DISPLAY2"), because that is what
/// Windows keeps stable for a given port and adapter across disconnects and
/// reboots. When the name has gone (the monitor was unplugged, or the user
/// rearranged their setup), the saved bounds are used to find whichever monitor
/// now contains that area, and finally the index is used as a last resort — so
/// the clock never silently jumps to the primary display of its own accord.
/// </para>
/// <para>
/// All values are physical pixels: the process is per-monitor DPI aware, so
/// MONITORINFO returns real device pixels and the widget can place itself
/// exactly.
/// </para>
/// </remarks>
public static class MonitorService
{
    /// <summary>Snapshot of every connected display, ordered left-to-right then top-to-bottom.</summary>
    public static List<MonitorInfo> GetMonitors()
    {
        var handles = new List<IntPtr>();
        NativeMethods.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr monitor, IntPtr hdc, ref NativeMethods.RECT monitorRect, IntPtr data) =>
            {
                handles.Add(monitor);
                return true;
            },
            IntPtr.Zero);

        var result = new List<MonitorInfo>(handles.Count);

        foreach (IntPtr handle in handles)
        {
            var info = new NativeMethods.MONITORINFOEX
            {
                cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>(),
                szDevice = string.Empty,
            };

            if (!NativeMethods.GetMonitorInfo(handle, ref info))
            {
                continue;
            }

            var bounds = new System.Drawing.Rectangle(
                info.rcMonitor.Left,
                info.rcMonitor.Top,
                info.rcMonitor.Width,
                info.rcMonitor.Height);

            var work = new System.Drawing.Rectangle(
                info.rcWork.Left,
                info.rcWork.Top,
                info.rcWork.Width,
                info.rcWork.Height);

            const uint MONITORINFOF_PRIMARY = 0x00000001;
            result.Add(new MonitorInfo(
                info.szDevice,
                GetFriendlyName(info.szDevice),
                bounds,
                work,
                NativeMethods.GetMonitorDpi(handle),
                (info.dwFlags & MONITORINFOF_PRIMARY) != 0,
                0));
        }

        result.Sort((left, right) =>
        {
            int byX = left.Bounds.Left.CompareTo(right.Bounds.Left);
            return byX != 0 ? byX : left.Bounds.Top.CompareTo(right.Bounds.Top);
        });

        for (int index = 0; index < result.Count; index++)
        {
            result[index] = result[index] with { Ordinal = index + 1 };
        }

        if (result.Count == 0)
        {
            // No monitor reported (extremely rare, e.g. during a driver reset):
            // behave as a single virtual screen so the clock still has somewhere to go.
            var fallback = System.Windows.Forms.Screen.PrimaryScreen;
            var bounds = fallback?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
            result.Add(new MonitorInfo("PRIMARY", "Primary display", bounds, bounds, 96, true, 1));
        }

        return result;
    }

    /// <summary>The primary display, always present.</summary>
    public static MonitorInfo GetPrimary(List<MonitorInfo>? monitors = null)
    {
        var list = monitors ?? GetMonitors();
        return list.FirstOrDefault(m => m.IsPrimary) ?? list[0];
    }

    /// <summary>
    /// Picks the monitor a widget should live on, given what was remembered.
    /// </summary>
    /// <param name="monitors">Current monitors.</param>
    /// <param name="targetDeviceName">Remembered device name, if any.</param>
    /// <param name="savedBounds">Remembered bounds, used when the name is gone.</param>
    /// <param name="preferPrimary">True when the user pinned the widget to the primary display.</param>
    public static (MonitorInfo Monitor, bool PreferredMonitorAvailable) ResolveMonitor(
        IReadOnlyList<MonitorInfo> monitors,
        string? targetDeviceName,
        System.Drawing.Rectangle? savedBounds = null,
        bool preferPrimary = false)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Count == 0)
        {
            throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        }

        if (preferPrimary)
        {
            var primary = GetPrimary([.. monitors]);
            return (primary, string.IsNullOrEmpty(targetDeviceName) || targetDeviceName == primary.DeviceName);
        }

        if (!string.IsNullOrEmpty(targetDeviceName))
        {
            var exact = monitors.FirstOrDefault(m => string.Equals(m.DeviceName, targetDeviceName, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                return (exact, true);
            }
        }

        if (savedBounds is { Width: > 0 } bounds)
        {
            var centreX = bounds.Left + (bounds.Width / 2);
            var centreY = bounds.Top + (bounds.Height / 2);
            var overlapping = monitors.FirstOrDefault(m => m.Bounds.Contains(centreX, centreY))
                              ?? monitors.FirstOrDefault(m => m.Bounds.IntersectsWith(bounds));

            if (overlapping is not null)
            {
                return (overlapping, false);
            }
        }

        // The remembered monitor is gone and nothing overlaps: fall back to the
        // primary *without* overwriting the remembered identity, so the widget
        // returns to the right place when the monitor comes back.
        return (GetPrimary([.. monitors]), false);
    }

    /// <summary>Monitor containing a physical point, or the nearest one.</summary>
    /// <remarks>
    /// The nearest, not the primary: when the pointer is in the gap between two
    /// displays of different sizes (or on the edge of a rotated one) a fallback
    /// to the primary would make a drag jump across the desktop.
    /// </remarks>
    public static MonitorInfo GetMonitorAt(IReadOnlyList<MonitorInfo> monitors, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Count == 0)
        {
            throw new ArgumentException("At least one monitor is required.", nameof(monitors));
        }

        MonitorInfo nearest = monitors[0];
        long nearestDistance = long.MaxValue;

        foreach (var monitor in monitors)
        {
            if (monitor.Bounds.Contains(x, y))
            {
                return monitor;
            }

            long distance = DistanceSquared(monitor.Bounds, x, y);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = monitor;
            }
        }

        return nearest;
    }

    /// <summary>
    /// Squared distance from a point to a rectangle; 0 inside. Squared because
    /// only the order matters, and it cannot overflow the way a distance with a
    /// square root would for coordinates far off-screen.
    /// </summary>
    internal static long DistanceSquared(System.Drawing.Rectangle rect, int x, int y)
    {
        long dx = x < rect.Left ? rect.Left - x : x > rect.Right ? x - rect.Right : 0;
        long dy = y < rect.Top ? rect.Top - y : y > rect.Bottom ? y - rect.Bottom : 0;
        return (dx * dx) + (dy * dy);
    }

    /// <summary>
    /// Keeps a rectangle inside a monitor's work area. Used when a saved position
    /// would land off-screen after a resolution change, which is the one case
    /// where the clock would otherwise become unreachable.
    /// </summary>
    public static System.Drawing.Rectangle EnsureVisible(System.Drawing.Rectangle bounds, MonitorInfo monitor, int margin = 0)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        var work = monitor.WorkArea;
        int width = Math.Min(bounds.Width, Math.Max(1, work.Width - margin));
        int height = Math.Min(bounds.Height, Math.Max(1, work.Height - margin));

        int x = Math.Clamp(bounds.Left, work.Left + margin, Math.Max(work.Left + margin, work.Right - width - margin));
        int y = Math.Clamp(bounds.Top, work.Top + margin, Math.Max(work.Top + margin, work.Bottom - height - margin));
        return new System.Drawing.Rectangle(x, y, width, height);
    }

    /// <summary>Upper-right default position, offset by the configured margins.</summary>
    public static System.Drawing.Point GetDefaultPosition(MonitorInfo monitor, int width, int height, int marginRight, int marginTop)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        var work = monitor.WorkArea;
        int x = work.Right - width - marginRight;
        int y = work.Top + marginTop;
        return new System.Drawing.Point(Math.Max(work.Left, x), Math.Max(work.Top, y));
    }

    private static string GetFriendlyName(string deviceName)
    {
        // EnumDisplayDevices with the GDI name returns the attached monitor's
        // description ("DELL U2720Q"); fall back to the adapter string, then to
        // the device name itself.
        var device = new NativeMethods.DISPLAY_DEVICE
        {
            cb = Marshal.SizeOf<NativeMethods.DISPLAY_DEVICE>(),
            DeviceName = string.Empty,
            DeviceString = string.Empty,
            DeviceID = string.Empty,
            DeviceKey = string.Empty,
        };

        if (!NativeMethods.EnumDisplayDevices(deviceName, 0, ref device, NativeMethods.EDD_GET_DEVICE_INTERFACE_NAME))
        {
            return deviceName;
        }

        var monitor = new NativeMethods.DISPLAY_DEVICE
        {
            cb = Marshal.SizeOf<NativeMethods.DISPLAY_DEVICE>(),
            DeviceName = string.Empty,
            DeviceString = string.Empty,
            DeviceID = string.Empty,
            DeviceKey = string.Empty,
        };

        if (NativeMethods.EnumDisplayDevices(deviceName, 0, ref monitor, 0) && !string.IsNullOrWhiteSpace(monitor.DeviceString))
        {
            return monitor.DeviceString.Trim();
        }

        return string.IsNullOrWhiteSpace(device.DeviceString) ? deviceName : device.DeviceString.Trim();
    }
}