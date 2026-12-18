using System.Drawing;
using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Widget;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Settings;
using Xunit;
using ClockTextAlignment = DesktopClock.Core.Settings.TextAlignment;

namespace DesktopClock.App.UiTests;

/// <summary>
/// The fixed background, the card shadow and the clock alignment added in
/// v1.0.2, checked against the real GDI+ text measurements on Windows.
/// </summary>
[Collection(WinFormsCollection.Name)]
public sealed class ClockRendererTests
{
    private static readonly DateTime Morning = new(2026, 12, 17, 7, 5, 1);
    private static readonly DateTime Evening = new(2026, 12, 17, 20, 47, 58);

    [Fact]
    public void TheFixedBackgroundKeepsItsSizeWhenTheTimeChanges()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();
        settings.Appearance.FixedSize = true;

        WidgetFrame morning = renderer.Build(Morning, settings, 1f);
        WidgetFrame evening = renderer.Build(Evening, settings, 1f);

        Assert.Equal(morning.Width, evening.Width);
        Assert.Equal(morning.Height, evening.Height);
        Assert.True(morning.Width > 100, "The fixed card is suspiciously narrow.");
        Assert.True(morning.Height > 50, "The fixed card is suspiciously short.");
    }

    [Fact]
    public void TheFixedBackgroundHoldsForEveryDayOfTheWeek()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();
        settings.Appearance.FixedSize = true;

        WidgetFrame reference = renderer.Build(Morning, settings, 1f);

        for (int day = 0; day < 8; day++)
        {
            WidgetFrame frame = renderer.Build(Morning.AddDays(day), settings, 1f);
            Assert.Equal(reference.Width, frame.Width);
            Assert.Equal(reference.Height, frame.Height);
        }
    }

    [Fact]
    public void TheFixedBackgroundHoldsWithPersianDigitsAndTwelveHourTime()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();
        settings.Appearance.FixedSize = true;
        settings.Clock.Numerals = NumeralSystem.Persian;
        settings.Clock.Use24Hour = false;
        settings.Clock.Designator = TimeDesignatorMode.Persian;
        settings.Dates.Persian.Numerals = NumeralSystem.Persian;
        settings.Dates.Gregorian.Numerals = NumeralSystem.Persian;

        WidgetFrame morning = renderer.Build(Morning, settings, 1f);
        WidgetFrame evening = renderer.Build(Evening, settings, 1f);

        Assert.Equal(morning.Width, evening.Width);
        Assert.Equal(morning.Height, evening.Height);
    }

    [Fact]
    public void TheFixedBackgroundHoldsAtEveryDpiScale()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();
        settings.Appearance.FixedSize = true;

        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            WidgetFrame morning = renderer.Build(Morning, settings, scale);
            WidgetFrame evening = renderer.Build(Evening, settings, scale);

            Assert.Equal(morning.Width, evening.Width);
            Assert.Equal(morning.Height, evening.Height);
        }
    }

    /// <summary>
    /// Without the fixed background the card follows the text of the moment:
    /// the short Persian date makes a noticeably narrower card than the long
    /// one, and the fixed background is at least as wide as either.
    /// </summary>
    [Fact]
    public void WithoutTheFixedBackgroundTheCardFollowsTheTextOfTheMoment()
    {
        using var renderer = new ClockRenderer();

        var dynamic = DefaultSettings.Create();
        dynamic.Clock.ShowClock = false;
        dynamic.Dates.Gregorian.Visible = false;
        dynamic.Appearance.FixedSize = false;
        dynamic.Dates.Persian.Format = PersianDateFormat.DayMonth;

        var longer = dynamic.Clone();
        longer.Dates.Persian.Format = PersianDateFormat.WeekdayDayMonthYear;

        WidgetFrame shortFrame = renderer.Build(Morning, dynamic, 1f);
        WidgetFrame longFrame = renderer.Build(Morning, longer, 1f);

        Assert.True(shortFrame.Width < longFrame.Width, $"A short date ({shortFrame.Width}px) was not narrower than a long one ({longFrame.Width}px).");

        // With the fixed background each card is at least as wide as the day
        // it is showing, and it stays that size for every day of the week.
        dynamic.Appearance.FixedSize = true;
        longer.Appearance.FixedSize = true;

        WidgetFrame fixedShort = renderer.Build(Morning, dynamic, 1f);
        WidgetFrame fixedLong = renderer.Build(Morning, longer, 1f);

        Assert.True(fixedShort.Width >= shortFrame.Width, "The fixed card is narrower than a day it has to hold.");
        Assert.True(fixedLong.Width >= longFrame.Width, "The fixed card is narrower than a day it has to hold.");

        for (int day = 0; day < 8; day++)
        {
            WidgetFrame frame = renderer.Build(Morning.AddDays(day), longer, 1f);
            Assert.Equal(fixedLong.Width, frame.Width);
            Assert.Equal(fixedLong.Height, frame.Height);
        }
    }

    [Fact]
    public void AFlatCardLeavesNoRoomForAShadowAndAShadowedCardGrowsTheWindow()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();

        WidgetFrame flat = renderer.Build(Morning, settings, 1f);
        Assert.Equal(0, flat.CardShadow);
        Assert.Equal(0, flat.CardShadowSpread);
        Assert.Equal(new Rectangle(0, 0, flat.Width, flat.Height), flat.CardBounds);

        settings.Appearance.CardShadow = 70;
        WidgetFrame shadowed = renderer.Build(Morning, settings, 1f);

        Assert.True(shadowed.CardShadowSpread > 0, "A card shadow of 70% left no room outside the card.");
        Assert.Equal(flat.Width + (shadowed.CardShadowSpread * 2), shadowed.Width);
        Assert.Equal(flat.Height + (shadowed.CardShadowSpread * 2), shadowed.Height);
        Assert.Equal(shadowed.CardShadowSpread, shadowed.CardBounds.X);
        Assert.Equal(shadowed.CardShadowSpread, shadowed.CardBounds.Y);
        Assert.Equal(flat.Width, shadowed.CardBounds.Width);
        Assert.Equal(flat.Height, shadowed.CardBounds.Height);
        Assert.NotEqual(flat.Signature, shadowed.Signature);
    }

    [Fact]
    public void TheCardShadowStrengthIsPartOfTheFrameSignature()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();
        settings.Appearance.CardShadow = 20;

        WidgetFrame light = renderer.Build(Morning, settings, 1f);

        settings.Appearance.CardShadow = 80;
        WidgetFrame heavy = renderer.Build(Morning, settings, 1f);

        Assert.Equal(light.Width, heavy.Width);
        Assert.Equal(light.Height, heavy.Height);
        Assert.NotEqual(light.Signature, heavy.Signature);
    }

    [Fact]
    public void TheClockAlignmentReachesTheClockLineOnly()
    {
        using var renderer = new ClockRenderer();

        foreach (ClockTextAlignment alignment in Enum.GetValues<ClockTextAlignment>())
        {
            var settings = DefaultSettings.Create();
            settings.Clock.Alignment = alignment;

            WidgetFrame frame = renderer.Build(Morning, settings, 1f);
            string timeText = ClockTextFormatter.FormatTime(Morning, settings.Clock);

            WidgetLine time = frame.Lines.First(line => string.Equals(line.Text, timeText, StringComparison.Ordinal));
            Assert.Equal(alignment, time.Alignment);
            Assert.All(frame.Lines.Where(line => !string.Equals(line.Text, timeText, StringComparison.Ordinal)), line => Assert.Equal(ClockTextAlignment.Center, line.Alignment));
        }
    }

    [Fact]
    public void TheTextShadowOpacityReachesTheFrame()
    {
        using var renderer = new ClockRenderer();
        var settings = DefaultSettings.Create();
        settings.Appearance.ShadowOpacity = 30;

        WidgetFrame light = renderer.Build(Morning, settings, 1f);

        settings.Appearance.ShadowOpacity = 90;
        WidgetFrame heavy = renderer.Build(Morning, settings, 1f);

        Assert.Equal(30, light.ShadowOpacity);
        Assert.Equal(90, heavy.ShadowOpacity);
        Assert.NotEqual(light.Signature, heavy.Signature);
    }

    [Fact]
    public void ASingleDigitHourMeasuresNoWiderThanTheFixedCard()
    {
        using var renderer = new ClockRenderer();

        foreach (bool use24Hour in new[] { true, false })
        {
            var dynamic = DefaultSettings.Create();
            dynamic.Appearance.FixedSize = false;
            dynamic.Clock.Use24Hour = use24Hour;
            dynamic.Clock.Designator = use24Hour ? TimeDesignatorMode.None : TimeDesignatorMode.Latin;

            var fixedSettings = dynamic.Clone();
            fixedSettings.Appearance.FixedSize = true;
            WidgetFrame fixedFrame = renderer.Build(Morning, fixedSettings, 1f);

            foreach (int hour in new[] { 1, 7, 9, 10, 11, 12, 19, 20, 23 })
            {
                WidgetFrame frame = renderer.Build(new DateTime(2026, 12, 17, hour, 59, 59), dynamic, 1f);
                Assert.True(frame.Width <= fixedFrame.Width, $"The card at {hour}:59 was wider ({frame.Width}px) than the fixed card ({fixedFrame.Width}px).");
                Assert.True(frame.Height <= fixedFrame.Height, $"The card at {hour}:59 was taller than the fixed card.");
            }
        }
    }
}

/// <summary>
/// The topmost band: v1.0.2 keeps the clock above a player that puts itself
/// on top, and re-asserts the band when another topmost window covers it.
/// </summary>
[Collection(WinFormsCollection.Name)]
public sealed class TopmostTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOPMOST = 0x00000008;
    private const uint GW_HWNDNEXT = 2;

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetTopWindow(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private const uint NO_ACTIVATE_MOVE_SIZE = 0x0002 | 0x0001 | 0x0010;

    /// <summary>Temporary probe: which call puts the clock in the topmost band, and does it take focus.</summary>
    [Fact]
    public void TopmostProbe()
    {
        RunOnSta(() =>
        {
            var report = new System.Text.StringBuilder();
            IntPtr foregroundBefore = GetForegroundWindow();

            // A: SetWindowPos with activation allowed (no SWP_NOACTIVATE).
            using (var first = new WidgetSession())
            {
                first.Widget.Initialize();
                IntPtr handle = first.Widget.Handle;
                long before = Style(handle);
                bool ok = SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, 0x0002 | 0x0001);
                long after = Style(handle);
                report.Append($"A before=0x{before:X} ok={ok} after=0x{after:X} fg={GetForegroundWindow() == handle}; ");
            }

            // B: attach to the foreground thread, then SetWindowPos with SWP_NOACTIVATE.
            using (var second = new WidgetSession())
            {
                second.Widget.Initialize();
                IntPtr handle = second.Widget.Handle;
                IntPtr foreground = GetForegroundWindow();
                uint foregroundThread = foreground != IntPtr.Zero ? GetWindowThreadProcessId(foreground, out _) : 0;
                bool attached = foregroundThread != 0 && AttachThreadInput(GetCurrentThreadId(), foregroundThread, true);
                long before = Style(handle);
                bool ok = SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010);
                long after = Style(handle);
                if (attached)
                {
                    _ = AttachThreadInput(GetCurrentThreadId(), foregroundThread, false);
                }

                report.Append($"B attached={attached} before=0x{before:X} ok={ok} after=0x{after:X} fg={GetForegroundWindow() == handle}; ");
            }

            // C: SetForegroundWindow on the widget, then SetWindowPos with SWP_NOACTIVATE.
            using (var third = new WidgetSession())
            {
                third.Widget.Initialize();
                IntPtr handle = third.Widget.Handle;
                bool foregrounded = SetForegroundWindow(handle);
                bool isForeground = GetForegroundWindow() == handle;
                long before = Style(handle);
                bool ok = SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010);
                long after = Style(handle);
                report.Append($"C foregrounded={foregrounded} fg={isForeground} before=0x{before:X} ok={ok} after=0x{after:X}; ");
            }

            report.Append($"foregroundBefore=0x{foregroundBefore.ToInt64():X} now=0x{GetForegroundWindow().ToInt64():X}");

            throw new Xunit.Sdk.XunitException(report.ToString());
        });

        static long Style(IntPtr handle) => GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [Fact]
    public void TopmostIsSetAndClearedFromTheWindowStyles()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            session.Widget.Initialize();

            long style = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();
            Assert.True((style & 0x00080000) != 0, "WS_EX_LAYERED was lost.");
            Assert.True((style & 0x08000000) != 0, "WS_EX_NOACTIVATE was lost.");

            // A plain form with TopMost = true is the control: if this session
            // does not report or honour the topmost band for it, it cannot for
            // the clock either, and the assertions below are left to a machine
            // with an interactive desktop (see TEST_REPORT.md §6).
            if (!SessionHonoursTopmost())
            {
                return;
            }

            if ((style & WS_EX_TOPMOST) == 0)
            {
                var manager = new WindowManager(session.Widget.Handle);
                bool visible = IsWindowVisible(session.Widget.Handle);
                _ = GetWindowThreadProcessId(GetForegroundWindow(), out uint foregroundProcess);
                bool ours = foregroundProcess == (uint)Environment.ProcessId;

                manager.RaiseTopmost();
                long immediately = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();
                Application.DoEvents();
                long pumped = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();

                manager.RaiseTopmost();
                long raisedAgain = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();

                throw new Xunit.Sdk.XunitException(
                    $"The clock is not in the topmost band after starting: style 0x{style:X}, window visible {visible}, " +
                    $"our process owns the foreground {ours}, after RaiseTopmost 0x{immediately:X}, after DoEvents 0x{pumped:X}, " +
                    $"after a second RaiseTopmost 0x{raisedAgain:X}, handle 0x{session.Widget.Handle.ToInt64():X}.");
            }

            Application.DoEvents();

            var settings = DefaultSettings.Create();
            settings.Window.AlwaysOnTop = false;
            session.Widget.ApplySettings(settings);
            Application.DoEvents();

            style = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();
            Assert.True((style & WS_EX_TOPMOST) == 0, "Turning always-on-top off left the window in the topmost band.");

            settings.Window.AlwaysOnTop = true;
            session.Widget.ApplySettings(settings);
            Application.DoEvents();

            style = GetWindowLongPtr(session.Widget.Handle, GWL_EXSTYLE).ToInt64();
            Assert.True((style & WS_EX_TOPMOST) != 0, "Turning always-on-top back on did not restore the topmost band.");
        });
    }

    [Fact]
    public void AWindowInFrontOfTheClockIsDetected()
    {
        RunOnSta(() =>
        {
            using var session = new WidgetSession();
            session.Widget.Initialize();
            Application.DoEvents();

            Rectangle bounds = session.Widget.WidgetBounds;
            Assert.True(bounds.Width > 0 && bounds.Height > 0, "The widget has no bounds.");

            var manager = new WindowManager(session.Widget.Handle);

            manager.RaiseTopmost();
            Application.DoEvents();
            Assert.False(manager.IsCoveredByTopmostWindow(bounds), "A window was reported in front of the freshly raised clock.");

            // A player putting itself on top: a visible window that overlaps
            // the clock and sits above it in the Z-order.
            using var player = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                TopMost = true,
                Bounds = new Rectangle(bounds.X - 20, bounds.Y - 20, bounds.Width + 40, bounds.Height + 40),
            };

            player.Show();
            player.BringToFront();
            Application.DoEvents();

            Assert.True(manager.IsCoveredByTopmostWindow(bounds), "A window overlapping the clock in front of it was not detected.");

            player.Hide();
            Application.DoEvents();

            Assert.False(manager.IsCoveredByTopmostWindow(bounds), "A hidden window was still treated as covering the clock.");
        });
    }

    [Fact]
    public void ReassertingTheTopmostBandPutsTheClockBackAboveThePlayer()
    {
        RunOnSta(() =>
        {
            if (!SessionHonoursTopmost())
            {
                // Without an interactive desktop the session does not order the
                // topmost band; this half is verified on a real machine.
                return;
            }

            using var session = new WidgetSession();
            session.Widget.Initialize();
            Application.DoEvents();

            Rectangle bounds = session.Widget.WidgetBounds;
            var manager = new WindowManager(session.Widget.Handle);

            using var player = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                TopMost = true,
                Bounds = new Rectangle(bounds.X - 20, bounds.Y - 20, bounds.Width + 40, bounds.Height + 40),
            };

            player.Show();
            player.BringToFront();
            Application.DoEvents();
            Assert.True(manager.IsCoveredByTopmostWindow(bounds), "The player window in front of the clock was not detected.");

            manager.RaiseTopmost();
            Application.DoEvents();

            Assert.False(manager.IsCoveredByTopmostWindow(bounds), "Re-asserting the topmost band did not put the clock back above the player.");
        });
    }

    /// <summary>
    /// An ordinary window that overlaps the clock is behind it in the Z-order
    /// while the clock is topmost, so it is not something to re-assert over.
    /// </summary>
    [Fact]
    public void AnOrdinaryWindowBehindTheClockDoesNotCountAsCovering()
    {
        RunOnSta(() =>
        {
            if (!SessionHonoursTopmost())
            {
                return;
            }

            using var session = new WidgetSession();
            session.Widget.Initialize();
            Application.DoEvents();

            Rectangle bounds = session.Widget.WidgetBounds;
            var manager = new WindowManager(session.Widget.Handle);
            manager.RaiseTopmost();
            Application.DoEvents();

            using var ordinary = new Form
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                TopMost = false,
                Bounds = new Rectangle(bounds.X - 20, bounds.Y - 20, bounds.Width + 40, bounds.Height + 40),
            };

            ordinary.Show();
            ordinary.BringToFront();
            Application.DoEvents();

            Assert.False(manager.IsCoveredByTopmostWindow(bounds), "An ordinary window below the topmost clock was treated as covering it.");
        });
    }

    /// <summary>
    /// True when the test session reports and honours the topmost band: a
    /// plain form with <c>TopMost = true</c> reports <c>WS_EX_TOPMOST</c> and
    /// stays above an ordinary form that is brought to the front. A session
    /// without an interactive desktop does neither, which is a property of the
    /// runner rather than of the clock.
    /// </summary>
    private static bool SessionHonoursTopmost()
    {
        using var ordinary = new Form
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(0, 0, 120, 120),
        };

        using var top = new Form
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            TopMost = true,
            Bounds = new Rectangle(20, 20, 120, 120),
        };

        ordinary.Show();
        top.Show();
        Application.DoEvents();

        bool reported = (GetWindowLongPtr(top.Handle, GWL_EXSTYLE).ToInt64() & WS_EX_TOPMOST) != 0;

        ordinary.BringToFront();
        ordinary.Activate();
        Application.DoEvents();

        return reported && IsAbove(top.Handle, ordinary.Handle);
    }

    private static bool IsAbove(IntPtr upper, IntPtr lower)
    {
        IntPtr window = GetTopWindow(IntPtr.Zero);

        for (int guard = 0; window != IntPtr.Zero && guard < 4096; guard++)
        {
            if (window == upper)
            {
                return true;
            }

            if (window == lower)
            {
                return false;
            }

            window = GetWindow(window, GW_HWNDNEXT);
        }

        return false;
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
}
