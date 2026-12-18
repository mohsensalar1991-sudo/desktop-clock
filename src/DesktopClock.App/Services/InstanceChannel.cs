using System.Runtime.InteropServices;

namespace DesktopClock.App.Services;

/// <summary>
/// How a second launch reaches the running instance, once a named mutex has told
/// it that one exists.
/// </summary>
/// <remarks>
/// <para>
/// The previous implementation called <c>FindWindow("DesktopClockWidgetWindow")</c>
/// after assigning that string to <c>CreateParams.ClassName</c>. That assignment is
/// what crashed the program on startup: WinForms treats the value as the name of an
/// <em>already registered</em> class to derive from and fails with "Window class
/// name is not valid". Since the class was never registered, <c>FindWindow</c> would
/// also have found nothing, so the hand-over never worked either.
/// </para>
/// <para>
/// The two responsibilities are now separate. Single-instance exclusion is the
/// caller's <see cref="SingleInstanceGuard"/> (a named mutex, the only mechanism
/// Windows guarantees is atomic at process start). Delivery is a message the OS
/// registers for us by name with <c>RegisterWindowMessage</c>; the same name yields
/// the same id in every process of the session, with no window class and no
/// fixed numeric constant to collide with another program's messages.
/// </para>
/// </remarks>
public static class InstanceChannel
{
    /// <summary>
    /// Name the OS maps to one message id per session. The prefix follows the
    /// "company.product.action" convention Microsoft recommends for registered
    /// messages, which keeps the id unique across the whole desktop.
    /// </summary>
    public const string ShowMessageName = "DesktopClock.Application.ShowSettings";

    /// <summary>
    /// The registered message a second launch posts to ask for the clock and the
    /// settings window, or 0 when registration failed.
    /// </summary>
    public static int RegisterShowMessage()
    {
        try
        {
            return (int)Native.NativeMethods.RegisterWindowMessage(ShowMessageName);
        }
        catch (DllNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Finds this installation's running widget and asks it to show itself.
    /// </summary>
    /// <param name="title">Caption the widget is created with.</param>
    /// <param name="log">Where to record why nothing was found.</param>
    /// <returns>True when a running instance accepted the request.</returns>
    public static bool SignalRunningInstance(string title, Core.Logging.ILog? log)
    {
        int message = RegisterShowMessage();
        if (message == 0)
        {
            log?.Warn("The hand-over message could not be registered; the running instance was not notified.");
            return false;
        }

        IntPtr widget = FindWidgetWindow(title);
        if (widget == IntPtr.Zero)
        {
            // The mutex says an instance exists but its window is not up yet (it is
            // still starting) or is hidden in a way FindWindow cannot see. Nothing
            // more to do than say so: the caller retries for a short while.
            log?.Info("An instance is running but its widget window is not available yet.");
            return false;
        }

        return Native.NativeMethods.PostMessage(widget, message, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>
    /// The widget window of this process's own login session and installation,
    /// found by its caption rather than by a window class.
    /// </summary>
    /// <remarks>
    /// <c>FindWindow</c> with a title matches any window of the session carrying that
    /// caption. The title is the application's own ("Desktop Clock"), and the mutex
    /// has already established that only one instance of this installation runs, so
    /// a stale match is not possible in practice. The class-name argument is
    /// deliberately left null: the widget uses WinForms' registered class, which is
    /// an implementation detail that must not be depended on.
    /// </remarks>
    private static IntPtr FindWidgetWindow(string title)
    {
        try
        {
            return Native.NativeMethods.FindWindow(null, title);
        }
        catch (DllNotFoundException)
        {
            return IntPtr.Zero;
        }
    }
}
