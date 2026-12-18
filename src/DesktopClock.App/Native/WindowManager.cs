using System.Drawing;
using System.Runtime.InteropServices;

namespace DesktopClock.App.Native;

/// <summary>Borderless-window shape used by the widget.</summary>
public enum FrameResult
{
    /// <summary>A client-area hit: the user can pick the widget up.</summary>
    Client = 1,

    /// <summary>Nothing at all: the point belongs to whatever is behind us.</summary>
    Transparent = -1,

    /// <summary>Captions and system boxes stay inert so the widget cannot be moved by accident.</summary>
    Inert = 0,
}

/// <summary>
/// Native window and monitor services used by the widget.
/// </summary>
/// <remarks>
/// Everything here is written against Windows 10 1703+ APIs and degrades
/// gracefully: a failing DWM or shcore call never propagates an exception into
/// the message loop.
/// </remarks>
public sealed class WindowManager
{
    private readonly IntPtr _handle;

    public WindowManager(IntPtr handle)
    {
        _handle = handle;
    }

    /// <summary>Adds or removes WS_EX_TRANSPARENT + WS_EX_LAYERED so clicks fall through.</summary>
    public void SetClickThrough(bool enabled)
    {
        long style = NativeMethods.GetWindowLongPtr(_handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        long updated = enabled
            ? style | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED
            : style & ~NativeMethods.WS_EX_TRANSPARENT;

        if (updated != style)
        {
            NativeMethods.SetWindowLongPtr(_handle, NativeMethods.GWL_EXSTYLE, new IntPtr(updated));
        }
    }

    /// <summary>
    /// Keeps the widget out of the taskbar and Alt+Tab, and refuses activation so
    /// clicking the clock never steals focus from the video the user is watching.
    /// </summary>
    public void ApplyWidgetStyles(bool noActivate)
    {
        long style = NativeMethods.GetWindowLongPtr(_handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        style |= NativeMethods.WS_EX_TOOLWINDOW;
        style &= ~NativeMethods.WS_EX_APPWINDOW;

        if (noActivate)
        {
            style |= NativeMethods.WS_EX_NOACTIVATE;
        }
        else
        {
            style &= ~NativeMethods.WS_EX_NOACTIVATE;
        }

        NativeMethods.SetWindowLongPtr(_handle, NativeMethods.GWL_EXSTYLE, new IntPtr(style));
    }

    /// <summary>Moves the widget to the top of the topmost band without activating it.</summary>
    public void RaiseTopmost()
    {
        // A topmost window can end up below another topmost window (a player's
        // fullscreen overlay is one). Re-inserting it at HWND_TOPMOST with
        // SWP_NOACTIVATE restores the order without touching keyboard focus.
        SetTopmost(true);
    }

    /// <summary>Sets or clears WS_EX_TOPMOST from the window styles.</summary>
    /// <remarks>
    /// SetWindowPos is subject to the foreground lock: from a process that is
    /// not the foreground one it returns true and does nothing (measured on the
    /// CI Windows runner: the style keeps lacking WS_EX_TOPMOST, and another
    /// SetWindowPos does not help). While a fullscreen player is the foreground
    /// window this is exactly the situation, which is why the clock fell behind
    /// video. Attaching to the foreground window's input queue grants the
    /// permission for this call without activating or focusing anything, and is
    /// released straight away.
    /// </remarks>
    public void SetTopmost(bool topmost)
    {
        bool attached = AttachToForegroundThread(out uint foregroundThread);

        try
        {
            _ = NativeMethods.SetWindowPos(
                _handle,
                topmost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }
        finally
        {
            DetachFromForegroundThread(foregroundThread);
        }
    }

    private static bool AttachToForegroundThread(out uint foregroundThread)
    {
        foregroundThread = 0;
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        foregroundThread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
        uint currentThread = NativeMethods.GetCurrentThreadId();
        if (foregroundThread == 0 || foregroundThread == currentThread)
        {
            // Already the foreground thread: it has the permission already.
            foregroundThread = 0;
            return false;
        }

        if (!NativeMethods.AttachThreadInput(currentThread, foregroundThread, true))
        {
            foregroundThread = 0;
            return false;
        }

        return true;
    }

    private static void DetachFromForegroundThread(uint foregroundThread)
    {
        if (foregroundThread != 0)
        {
            _ = NativeMethods.AttachThreadInput(NativeMethods.GetCurrentThreadId(), foregroundThread, false);
        }
    }

    /// <summary>
    /// True when a visible window is in front of this one in the Z-order and
    /// overlaps <paramref name="bounds"/>, so the topmost band has to be
    /// re-asserted.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The walk starts at the top of the Z-order and stops at this window, so
    /// every window visited is in front of it. The clock is topmost, so
    /// anything in front of it is either in the topmost band (a player's
    /// "Stay on Top" window, or its borderless fullscreen window promoted to
    /// topmost) or has just been put above it; re-asserting is right either
    /// way.
    /// </para>
    /// <para>
    /// The <c>WS_EX_TOPMOST</c> bit is deliberately not consulted: the
    /// position in the Z-order is what decides whether the clock is covered,
    /// and the bit is maintained by the window manager rather than readable
    /// from the extended style in every session.
    /// </para>
    /// </remarks>
    public bool IsCoveredByTopmostWindow(Rectangle bounds)
    {
        IntPtr window = NativeMethods.GetTopWindow(IntPtr.Zero);
        int guard = 0;

        while (window != IntPtr.Zero && window != _handle && guard++ < 512)
        {
            if (NativeMethods.IsWindowVisible(window)
                && !NativeMethods.IsIconic(window)
                && NativeMethods.GetWindowRect(window, out NativeMethods.RECT rect))
            {
                var other = new Rectangle(rect.Left, rect.Top, rect.Width, rect.Height);
                if (other.IntersectsWith(bounds))
                {
                    return true;
                }
            }

            window = NativeMethods.GetWindow(window, (uint)NativeMethods.GW_HWNDNEXT);
        }

        return false;
    }

    /// <summary>Hides or shows the window without activating it.</summary>
    public void SetVisible(bool visible)
    {
        if (visible)
        {
            _ = NativeMethods.ShowWindow(_handle, NativeMethods.SW_SHOWNOACTIVATE);
        }
        else
        {
            _ = NativeMethods.ShowWindow(_handle, NativeMethods.SW_HIDE);
        }
    }

    public bool IsVisible => NativeMethods.IsWindowVisible(_handle);

    /// <summary>Moves and sizes the window in physical pixels, keeping activation alone.</summary>
    public void SetBounds(int x, int y, int width, int height)
    {
        _ = NativeMethods.SetWindowPos(
            _handle,
            IntPtr.Zero,
            x, y, Math.Max(1, width), Math.Max(1, height),
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>DWM's rounded frame, which matches the card the widget paints.</summary>
    public void ApplyWindowCorners(bool rounded)
    {
        NativeMethods.SetRoundedWindowCorners(_handle, rounded);
    }

    /// <summary>Effective DPI of the monitor this window is currently on.</summary>
    public uint GetCurrentMonitorDpi()
    {
        IntPtr monitor = NativeMethods.MonitorFromWindow(_handle, NativeMethods.MONITOR_DEFAULTTONEAREST);
        return NativeMethods.GetMonitorDpi(monitor);
    }

    /// <summary>
    /// WinEvent hook on the foreground window, used by the auto-hide feature.
    /// The caller must keep a reference to the delegate alive for the hook's lifetime.
    /// </summary>
    internal static IntPtr HookForegroundChanges(NativeMethods.WinEventDelegate callback)
    {
        return NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            callback,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
    }

    public static void Unhook(IntPtr hook)
    {
        if (hook != IntPtr.Zero)
        {
            _ = NativeMethods.UnhookWinEvent(hook);
        }
    }

    /// <summary>Process id that owns the current foreground window, or 0 when none.</summary>
    public static uint GetForegroundProcessId()
    {
        IntPtr window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero)
        {
            return 0;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out uint processId);
        return processId;
    }

    /// <summary>Current mouse position in physical screen pixels.</summary>
    public static (int X, int Y) GetCursorPosition() =>
        NativeMethods.GetCursorPos(out NativeMethods.POINT point) ? (point.X, point.Y) : (0, 0);

    /// <summary>Monitor handle covering a physical screen point.</summary>
    public static IntPtr MonitorFromPoint(int x, int y) =>
        NativeMethods.MonitorFromPoint(new NativeMethods.POINT { X = x, Y = y }, NativeMethods.MONITOR_DEFAULTTONEAREST);
}