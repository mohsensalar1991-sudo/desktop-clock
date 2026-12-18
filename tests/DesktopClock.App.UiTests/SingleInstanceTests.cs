using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.App.Widget;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// Single-instance exclusion and the second-launch hand-over.
/// </summary>
/// <remarks>
/// The v1.0.0 build enforced single instance with a mutex but tried to reach the
/// running copy through a window class it never registered, so the hand-over could
/// not work. These tests use a random instance key and a throwaway window, so they
/// never interfere with a real installed copy.
/// </remarks>
[Collection(WinFormsCollection.Name)]
public sealed class SingleInstanceTests
{
    /// <summary>A key unique to one test run, so tests never collide with each other or with the product.</summary>
    private static string UniqueKey() => "Test." + Guid.NewGuid().ToString("N");

    [Fact]
    public void TheFirstInstanceOwnsTheMutex()
    {
        string key = UniqueKey();
        using var first = new SingleInstanceGuard(key);

        Assert.True(first.IsFirstInstance);
    }

    [Fact]
    public void ASecondInstanceWithTheSameKeyIsRejected()
    {
        string key = UniqueKey();
        using var first = new SingleInstanceGuard(key);
        Assert.True(first.IsFirstInstance);

        // A Win32 mutex is owned per thread and is re-entrant: waiting for it on the
        // very thread that owns it succeeds again. Two launches are two *processes*,
        // so the second guard has to be taken on another thread to mean anything.
        SingleInstanceGuard? second = null;
        var thread = new Thread(() => second = new SingleInstanceGuard(key));
        thread.Start();
        thread.Join();

        using var other = second!;
        Assert.False(other.IsFirstInstance);
    }

    [Fact]
    public void ADifferentKeyGetsItsOwnInstance()
    {
        using var first = new SingleInstanceGuard(UniqueKey());
        using var second = new SingleInstanceGuard(UniqueKey());

        Assert.True(first.IsFirstInstance);
        Assert.True(second.IsFirstInstance);
    }

    [Fact]
    public void TheMutexIsReleasedOnExit()
    {
        string key = UniqueKey();

        // Scoped so the guard is disposed, which is what a clean exit does.
        using (var first = new SingleInstanceGuard(key))
        {
            Assert.True(first.IsFirstInstance);
        }

        using var afterRestart = new SingleInstanceGuard(key);
        Assert.True(afterRestart.IsFirstInstance);
    }

    [Fact]
    public void ASecondLaunchAfterACleanExitBecomesTheFirstInstance()
    {
        string key = UniqueKey();

        using (var first = new SingleInstanceGuard(key))
        {
            Assert.True(first.IsFirstInstance);
        }

        // The new process arrives on its own thread, as a real launch would.
        SingleInstanceGuard? restarted = null;
        var thread = new Thread(() => restarted = new SingleInstanceGuard(key));
        thread.Start();
        thread.Join();

        using var instance = restarted!;
        Assert.True(instance.IsFirstInstance);
    }

    [Fact]
    public void AnEmptyKeyIsRejectedRatherThanSilentlySharing()
    {
        Assert.Throws<ArgumentException>(() => new SingleInstanceGuard(string.Empty));
        Assert.Throws<ArgumentNullException>(() => new SingleInstanceGuard(null!));
    }

    /// <summary>
    /// The message the OS registers must be the same everywhere and must not be a
    /// fixed WM_APP value that another program could also use.
    /// </summary>
    [Fact]
    public void TheHandOverMessageRegistersToARealMessageId()
    {
        int first = InstanceChannel.RegisterShowMessage();
        int second = InstanceChannel.RegisterShowMessage();

        Assert.NotEqual(0, first);

        // RegisterWindowMessage returns the same id for the same name in a session.
        Assert.Equal(first, second);

        // RegisterWindowMessage returns a value in the range 0xC000-0xFFFF, not the
        // WM_APP..0xBFFF range: 49492 (0xC154) is what Windows actually hands back,
        // measured on the Windows runner.
        Assert.InRange(first, 0xC000, 0xFFFF);
    }

    [Fact]
    public void SignallingWithNoRunningInstanceReportsFailureInsteadOfThrowing()
    {
        // A title no window carries: FindWindow returns 0 and the caller is told so.
        bool delivered = InstanceChannel.SignalRunningInstance(
            "Desktop Clock test — no such window " + Guid.NewGuid().ToString("N"),
            NullLog.Instance);

        Assert.False(delivered);
    }

    /// <summary>
    /// End to end: a second launch's message reaches the running widget and asks it
    /// to show itself. This is the path that opens the settings window in the real app.
    /// </summary>
    [Fact]
    public void TheRunningWidgetReceivesTheHandOverMessage()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var settings = DefaultSettings.Create();
                using var renderer = new ClockRenderer();
                using var widget = new WidgetForm(settings, renderer, NullLog.Instance);

                int received = 0;
                widget.ShowRequested += () => Interlocked.Increment(ref received);

                // The message arrives on this window's thread, so a message loop has
                // to run while the other thread posts to it.
                widget.Handle.ToString();

                int message = InstanceChannel.RegisterShowMessage();
                Assert.NotEqual(0, message);

                var timer = new System.Windows.Forms.Timer { Interval = 150 };
                timer.Tick += (_, _) =>
                {
                    if (Volatile.Read(ref received) > 0)
                    {
                        Application.ExitThread();
                    }
                };
                timer.Start();

                // Post from a second thread, exactly as another process would.
                var poster = new Thread(() =>
                {
                    Thread.Sleep(100);
                    _ = PostMessage(widget.Handle, message);
                });
                poster.Start();

                var deadline = DateTime.UtcNow.AddSeconds(10);
                while (DateTime.UtcNow < deadline && Volatile.Read(ref received) == 0)
                {
                    Application.DoEvents();
                    Thread.Sleep(25);
                }

                poster.Join(TimeSpan.FromSeconds(2));
                timer.Stop();

                Assert.True(Volatile.Read(ref received) > 0, "The widget never received the hand-over message.");
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));

        if (failure is not null)
        {
            throw new Xunit.Sdk.XunitException($"The STA thread threw: {failure}");
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool PostMessageToWindow(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private static bool PostMessage(IntPtr hWnd, int msg) => PostMessageToWindow(hWnd, msg, IntPtr.Zero, IntPtr.Zero);
}

/// <summary>
/// The hotkey message plumbing. In v1.0.0 the registration existed but
/// <c>HandleMessage</c> was never called, so no shortcut ever fired.
/// </summary>
[Collection(WinFormsCollection.Name)]
public sealed class HotkeyMessageTests
{
    private const int WM_HOTKEY = 0x0312;

    [Fact]
    public void ARegisteredHotkeyMessageIsReportedAsHandled()
    {
        RunOnSta(() =>
        {
            using var window = new MessageWindow();
            using var hotkeys = new HotkeyManager(window.Handle);
            var settings = DefaultSettings.Create();
            hotkeys.Apply(settings.Hotkeys);

            // The default configuration must bind show/hide, or this test proves
            // nothing; assert the premise rather than assuming it.
            Assert.True(settings.Hotkeys.ShowHide.Enabled);
            Assert.False(settings.Hotkeys.ShowHide.IsEmpty);

            var filter = new HotkeyMessageFilter(hotkeys);
            var message = Message.Create(window.Handle, WM_HOTKEY, new IntPtr(HotkeyManager.HotkeyShowHide), IntPtr.Zero);

            int fired = 0;
            hotkeys.Pressed += _ => Interlocked.Increment(ref fired);

            bool handled = filter.PreFilterMessage(ref message);

            // Whether Windows granted the combination depends on what the runner
            // already owns, so the assertion is conditional on the registration.
            bool registered = hotkeys.Failures.Count == 0;
            if (registered)
            {
                Assert.True(handled, "The filter did not claim a WM_HOTKEY for a registered hotkey.");
                Assert.Equal(1, fired);
            }
            else
            {
                Assert.False(handled, "A hotkey that Windows refused must not be claimed.");
                Assert.Equal(0, fired);
            }
        });
    }

    [Fact]
    public void ANothingRegisteredIsNeverClaimed()
    {
        RunOnSta(() =>
        {
            using var window = new MessageWindow();
            using var hotkeys = new HotkeyManager(window.Handle);

            // No Apply: nothing is registered, so nothing may be claimed.
            var filter = new HotkeyMessageFilter(hotkeys);
            var message = Message.Create(window.Handle, WM_HOTKEY, new IntPtr(HotkeyManager.HotkeyShowHide), IntPtr.Zero);

            Assert.False(filter.PreFilterMessage(ref message));
        });
    }

    [Fact]
    public void AnUnknownHotkeyIdentifierIsNotClaimed()
    {
        RunOnSta(() =>
        {
            using var window = new MessageWindow();
            using var hotkeys = new HotkeyManager(window.Handle);
            var filter = new HotkeyMessageFilter(hotkeys);

            // 12345 is not one of the application's identifiers.
            var message = Message.Create(window.Handle, WM_HOTKEY, new IntPtr(12345), IntPtr.Zero);

            Assert.False(filter.PreFilterMessage(ref message));
        });
    }

    [Fact]
    public void UnrelatedMessagesAreNeverClaimed()
    {
        RunOnSta(() =>
        {
            using var window = new MessageWindow();
            using var hotkeys = new HotkeyManager(window.Handle);
            var filter = new HotkeyMessageFilter(hotkeys);

            var message = Message.Create(window.Handle, 0x0009 /* WM_GETMINMAXINFO */, IntPtr.Zero, IntPtr.Zero);

            Assert.False(filter.PreFilterMessage(ref message));
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw new Xunit.Sdk.XunitException($"The STA thread threw: {failure}");
        }
    }

    /// <summary>A plain native window of the framework's own class, for message tests.</summary>
    private sealed class MessageWindow : NativeWindow, IDisposable
    {
        public MessageWindow() => CreateHandle(new CreateParams { Caption = "DesktopClock.UiTests.MessageWindow" });

        public void Dispose() => DestroyHandle();
    }
}
