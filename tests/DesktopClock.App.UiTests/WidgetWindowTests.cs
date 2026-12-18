using System.Runtime.InteropServices;
using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.App.Widget;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// The regression tests for the v1.0.0 start-up failure: creating the widget
/// window, and the extended styles a fix must not have cost.
/// </summary>
/// <remarks>
/// <para>
/// Every test here creates a real HWND, which is only possible on Windows with an
/// interactive window station. The project therefore lives on the Windows runner of
/// the workflow and is excluded from the Linux test job (see the workflow file).
/// Running it needs a Windows desktop session; a headless service session has no
/// window station and the tests fail with a creation error rather than a false pass.
/// </para>
/// <para>
/// Each test runs its body on an STA thread, because WinForms requires one and
/// xUnit's own threads are not STA.
/// </para>
/// </remarks>
[Collection(WinFormsCollection.Name)]
public sealed class WidgetWindowTests
{
    private const int GWL_EXSTYLE = -20;

    private const long WS_EX_TOOLWINDOW = 0x00000080;
    private const long WS_EX_LAYERED = 0x00080000;
    private const long WS_EX_NOACTIVATE = 0x08000000;
    private const long WS_EX_APPWINDOW = 0x00040000;
    private const long WS_EX_TRANSPARENT = 0x00000020;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    /// <summary>
    /// The exact failure that shipped in v1.0.0: <c>CreateParams.ClassName</c> was
    /// set to an unregistered name, so <c>Form.CreateHandle</c> threw
    /// <c>Win32Exception "Window class name is not valid"</c> during start-up.
    /// </summary>
    [Fact]
    public void CreatingTheWidgetWindowDoesNotThrow()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();

            // Touching Handle is what runs Form.CreateHandle, i.e. the crashing line.
            IntPtr handle = session.Widget.Handle;

            Assert.NotEqual(IntPtr.Zero, handle);
        });
    }

    /// <summary>The handle the application creates for itself, through its own API.</summary>
    [Fact]
    public void EnsureHandleCreatesANativeWindow()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            session.Widget.EnsureHandle();

            Assert.True(session.Widget.IsHandleCreated);
            Assert.NotEqual(IntPtr.Zero, session.Widget.Handle);
        });
    }

    /// <summary>
    /// The window class must be the one WinForms registered, never an arbitrary
    /// string. If someone reintroduces <c>parameters.ClassName = "..."</c>, this
    /// test and <see cref="CreatingTheWidgetWindowDoesNotThrow"/> both fail.
    /// </summary>
    [Fact]
    public void TheWindowUsesTheFrameworkWindowClass()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            var className = new char[256];

            int length = GetClassName(session.Widget.Handle, className, className.Length);

            Assert.True(length > 0, "GetClassName failed for the widget window.");
            string actual = new(className, 0, length);

            // WinForms names its class after the assembly, the control type and the
            // AppDomain: never a hand-written "DesktopClock" string.
            Assert.Contains("WindowsForms", actual, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DesktopClockWidgetWindow", actual, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TheWidgetKeepsItsToolWindowLayeredAndNoActivateStyles()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            long style = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();

            Assert.True((style & WS_EX_TOOLWINDOW) != 0, "WS_EX_TOOLWINDOW was lost: the clock would get a taskbar button and an Alt+Tab entry.");
            Assert.True((style & WS_EX_LAYERED) != 0, "WS_EX_LAYERED was lost: UpdateLayeredWindow cannot provide per-pixel alpha without it.");
            Assert.True((style & WS_EX_NOACTIVATE) != 0, "WS_EX_NOACTIVATE was lost: clicking the clock would steal focus from the video.");
            Assert.True((style & WS_EX_APPWINDOW) == 0, "WS_EX_APPWINDOW is set: the clock would appear on the taskbar.");
        });
    }

    [Fact]
    public void TheWidgetIsNotShownInTheTaskbar()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();

            Assert.False(session.Widget.ShowInTaskbar);
            Assert.False(session.Widget.ShowIcon);
            Assert.Equal(FormBorderStyle.None, session.Widget.FormBorderStyle);
        });
    }

    /// <summary>Click-through must still be reachable, since the fix may not cost it.</summary>
    [Fact]
    public void ClickThroughTogglesTheTransparentStyle()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            var manager = new WindowManager(session.Widget.Handle);

            manager.SetClickThrough(true);
            long on = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();
            Assert.True((on & WS_EX_TRANSPARENT) != 0);

            manager.SetClickThrough(false);
            long off = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();
            Assert.True((off & WS_EX_TRANSPARENT) == 0);

            // Turning click-through off must not drop the styles that make the
            // window a layered tool window.
            Assert.True((off & WS_EX_LAYERED) != 0);
            Assert.True((off & WS_EX_TOOLWINDOW) != 0);
        });
    }

    [Fact]
    public void FullInitialisationShowsTheClockWithoutThrowing()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            session.Widget.Initialize();

            Assert.True(session.Widget.IsWidgetVisible);
            Assert.NotEqual(IntPtr.Zero, session.Widget.Handle);
        });
    }

    /// <summary>
    /// The clock's right-click menu follows the interface language: built in
    /// Persian it shows Persian captions and reads right to left; switching
    /// back relabels the same menu in place.
    /// </summary>
    [Fact]
    public void TheClockMenuFollowsTheLanguage()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession(Language.Persian);
            session.Widget.EnsureHandle();

            ContextMenuStrip? menu = session.Widget.ContextMenuStrip;
            Assert.NotNull(menu);
            Assert.Equal(RightToLeft.Yes, menu!.RightToLeft);

            List<string> captions = [.. menu.Items.OfType<ToolStripMenuItem>().Select(item => item.Text)];
            foreach (string key in new[]
            {
                "tray.settings", "tray.show", "tray.lock", "tray.alwaysOnTop", "tray.clickThrough", "tray.exit",
            })
            {
                Assert.Contains(Strings.Get(Language.Persian, key), captions);
            }

            session.Widget.SetLanguage(Language.English);

            Assert.Equal(RightToLeft.No, menu.RightToLeft);
            captions = [.. menu.Items.OfType<ToolStripMenuItem>().Select(item => item.Text)];
            Assert.Contains(Strings.Get(Language.English, "tray.settings"), captions);
            Assert.Contains(Strings.Get(Language.English, "tray.show"), captions);
            Assert.Contains(Strings.Get(Language.English, "tray.exit"), captions);
            Assert.DoesNotContain(Strings.Get(Language.Persian, "tray.settings"), captions);
        });
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr hWnd, char[] lpClassName, int nMaxCount);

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
}

/// <summary>
/// Creates and disposes the pieces a widget needs, and disposes them in the reverse
/// order so a failing test cannot leak a window or a GDI object into the next one.
/// </summary>
internal sealed class WidgetSession : IDisposable
{
    private readonly AppSettings _settings;
    private readonly ClockRenderer _renderer;

    public WidgetSession(Language language = Language.English)
    {
        _settings = DefaultSettings.Create();
        _renderer = new ClockRenderer();

        // No log file: these tests must not write into a real user's data folder.
        Widget = new WidgetForm(_settings, _renderer, DesktopClock.Core.Logging.NullLog.Instance, language);
    }

    public WidgetForm Widget { get; }

    public void Dispose()
    {
        Widget.Dispose();
        _renderer.Dispose();
    }
}

/// <summary>
/// Makes the WinForms tests run one at a time: they create real windows and touch
/// thread-wide WinForms state, which is not safe to do concurrently.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
#pragma warning disable CA1711 // xUnit requires the "Collection" suffix on a collection definition.
public sealed class WinFormsCollection
#pragma warning restore CA1711
{
    public const string Name = "WinForms";
}
