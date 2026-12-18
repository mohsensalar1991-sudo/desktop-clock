using System.Drawing;
using System.Windows.Forms;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.App.SettingsUi;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// Regression tests for the blank settings window of v1.0.1.
/// </summary>
/// <remarks>
/// <para>
/// v1.0.1 opened the settings window on a real machine with nothing inside it:
/// the window, the navigation and the page containers were there, but every
/// page had a height of zero because the nested <c>AutoSize</c> /
/// <c>Dock = Top</c> panels and the top-down <c>FlowLayoutPanel</c> inside an
/// <c>AutoScroll</c> panel produced no measurable size. A unit test that only
/// checked the settings model passed, so these tests create the real window on
/// an STA thread, show it, let WinForms lay it out, and check that every page
/// really has visible controls with a non-zero size inside the page.
/// </para>
/// <para>
/// They can only run on Windows with a desktop session, which is why the
/// project lives on the Windows runner of the workflow.
/// </para>
/// </remarks>
[Collection(WinFormsCollection.Name)]
public sealed class SettingsWindowTests
{
    [Fact]
    public void TheSettingsWindowShowsItsNavigationAndItsFirstPage()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Assert.True(session.Window.Visible, "The settings window did not become visible.");
            Assert.True(session.Window.ClientSize.Width >= 600, $"The window is only {session.Window.ClientSize.Width}px wide.");
            Assert.True(session.Window.ClientSize.Height >= 400, $"The window is only {session.Window.ClientSize.Height}px tall.");

            // Every page has a navigation button, and every button is on screen.
            Rectangle windowScreen = session.Window.RectangleToScreen(session.Window.ClientRectangle);

            foreach (string title in SettingsWindow.PageTitles)
            {
                Button? nav = FindButton(session.Window, title);
                Assert.True(nav is not null, $"There is no navigation button for \"{title}\".");
                Assert.True(nav!.Visible, $"The \"{title}\" navigation button is hidden.");
                Assert.True(nav.Width > 0 && nav.Height > 0, $"The \"{title}\" navigation button has no size.");

                Rectangle buttonScreen = nav.RectangleToScreen(nav.ClientRectangle);
                Assert.True(windowScreen.Contains(buttonScreen), $"The \"{title}\" navigation button is outside the window.");
            }

            // The page is not a zero-height ghost: it has its title, its
            // description and a card of controls, and the first card is inside
            // the visible part of the page.
            Control page = CurrentPage(session.Window);
            Assert.True(page.Width >= 300, $"The first page is only {page.Width}px wide.");
            Assert.True(page.Height >= 200, $"The first page is only {page.Height}px tall.");

            List<Control> visible = Descendants(page).Where(control => control.Visible).ToList();
            Assert.True(visible.Count >= 6, $"The first page has only {visible.Count} visible controls.");
            Assert.Contains(visible, control => control is Label label && !string.IsNullOrWhiteSpace(label.Text));

            Control firstCard = visible.First(control => control.Parent == page && control is not Label);
            Rectangle hostScreen = FindPageHost(session.Window).RectangleToScreen(FindPageHost(session.Window).ClientRectangle);
            Rectangle cardScreen = firstCard.RectangleToScreen(firstCard.ClientRectangle);
            Assert.True(cardScreen.Top >= hostScreen.Top, "The first card starts above the visible page.");
            Assert.True(cardScreen.Top < hostScreen.Bottom, "The first card is below the visible part of the page: the window would look blank.");
            Assert.True(cardScreen.Height > 40, $"The first card is only {cardScreen.Height}px tall.");
        });
    }

    [Fact]
    public void EveryPageHasVisibleControlsInsideItsBounds()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Assert.NotEmpty(SettingsWindow.PageTitles);

            foreach (string title in SettingsWindow.PageTitles)
            {
                session.Window.ShowPage(title);
                Pump();
                AssertNoErrors(session);

                Panel host = FindPageHost(session.Window);
                Control[] pages = host.Controls.Cast<Control>().Where(control => control.Visible).ToArray();
                Assert.Single(pages);
                Control page = pages[0];

                Assert.True(page.Width >= 300, $"The \"{title}\" page is only {page.Width}px wide.");
                Assert.True(page.Height >= 150, $"The \"{title}\" page is only {page.Height}px tall.");

                List<Control> visible = Descendants(page).Where(control => control.Visible).ToList();
                Assert.True(visible.Count >= 6, $"The \"{title}\" page has only {visible.Count} visible controls.");

                // Every visible control has a real size and stays within the
                // page horizontally and within the page's scrollable height.
                foreach (Control control in visible)
                {
                    Assert.True(control.Width > 0 && control.Height > 0, $"A control on \"{title}\" has no size.");
                    Assert.True(
                        control.Width >= 8 && control.Height >= 8,
                        $"A control on the \"{title}\" page is only {control.Width}x{control.Height}: it would be invisible.");

                    Rectangle bounds = BoundsIn(control, page);
                    Assert.True(bounds.Left >= -1, $"A control on \"{title}\" starts {bounds.Left}px left of the page.");
                    Assert.True(bounds.Right <= page.Width + 2, $"A control on \"{title}\" runs {bounds.Right - page.Width}px past the page.");
                    Assert.True(bounds.Top >= -1, $"A control on \"{title}\" starts {bounds.Top}px above the page.");
                    Assert.True(bounds.Bottom <= page.Height + 2, $"A control on \"{title}\" runs {bounds.Bottom - page.Height}px past the page.");
                }

                // The page has a title and at least one card with readable text.
                Assert.Contains(visible, control => control is Label label && !string.IsNullOrWhiteSpace(label.Text) && label.Height >= 10);

                // The first card starts at the top of the page and is on screen.
                Control firstCard = visible
                    .Where(control => control.Parent == page && control is not Label)
                    .OrderBy(control => BoundsIn(control, page).Top)
                    .First();
                Rectangle cardInPage = BoundsIn(firstCard, page);
                Assert.True(cardInPage.Top < host.ClientSize.Height, $"The first card on \"{title}\" is below the visible part of the page.");
            }
        });
    }

    [Fact]
    public void ClickingANavigationButtonOpensThatPage()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();

            Button? appearance = FindButton(session.Window, "Appearance");
            Assert.NotNull(appearance);
            appearance!.PerformClick();
            Pump();
            AssertNoErrors(session);

            Control page = CurrentPage(session.Window);
            Assert.Contains(
                Descendants(page).OfType<Label>(),
                label => string.Equals(label.Text, "Appearance", StringComparison.Ordinal));

            // The page opened by the click has its controls laid out too.
            Control[] controls = Descendants(page).Where(control => control.Visible).ToArray();
            Assert.True(controls.Length >= 10, $"The Appearance page has only {controls.Length} visible controls.");
        });
    }

    [Fact]
    public void TheWindowSurvivesBeingResizedAndShownOnAnotherPage()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage("Displays");
            Pump();
            AssertNoErrors(session);

            Size original = session.Window.ClientSize;
            session.Window.ClientSize = new Size(original.Width + 120, original.Height + 80);
            Pump();
            AssertNoErrors(session);

            Control page = CurrentPage(session.Window);
            Assert.True(page.Width >= 300, "The page lost its width after a resize.");
            Assert.Contains(
                Descendants(page).OfType<Label>(),
                label => string.Equals(label.Text, "Displays", StringComparison.Ordinal));

            // Every navigation button is still on screen after the resize.
            Rectangle windowScreen = session.Window.RectangleToScreen(session.Window.ClientRectangle);
            foreach (string title in SettingsWindow.PageTitles)
            {
                Button? nav = FindButton(session.Window, title);
                Assert.NotNull(nav);
                Assert.True(windowScreen.Contains(nav!.RectangleToScreen(nav.ClientRectangle)), $"The \"{title}\" button left the window after a resize.");
            }

            Assert.NotNull(FindPageHost(session.Window).Controls.Cast<Control>().FirstOrDefault(control => control.Visible));
        });
    }

    [Fact]
    public void OpeningASecondTimeOnAnotherPageRebuildsItsControls()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            foreach (string title in new[] { "General", "Startup", "About", "General" })
            {
                session.Window.ShowPage(title);
                Pump();
                AssertNoErrors(session);

                Control page = CurrentPage(session.Window);
                int pageCount = FindPageHost(session.Window).Controls.Cast<Control>().Count(control => control.Visible);
                Assert.Equal(1, pageCount);
                Assert.True(Descendants(page).Count(control => control.Visible) >= 6, $"The \"{title}\" page did not rebuild its controls.");
            }
        });
    }

    // ------------------------------------------------------------- helpers

    private static void AssertNoErrors(SettingsSession session)
    {
        string[] errors = session.Log.Lines
            .Where(line => line.StartsWith("error:", StringComparison.Ordinal))
            .ToArray();

        Assert.True(errors.Length == 0, "The settings window logged an error: " + string.Join(" | ", errors));
    }

    private static void Pump()
    {
        for (int pass = 0; pass < 3; pass++)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }

        Application.DoEvents();
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        var pending = new Queue<Control>();
        pending.Enqueue(root);

        while (pending.Count > 0)
        {
            Control current = pending.Dequeue();
            foreach (Control child in current.Controls)
            {
                yield return child;
                pending.Enqueue(child);
            }
        }
    }

    private static Button? FindButton(Control root, string caption)
    {
        foreach (Control control in Descendants(root))
        {
            if (control is Button button && string.Equals(button.Text, caption, StringComparison.Ordinal))
            {
                return button;
            }
        }

        return null;
    }

    /// <summary>The scrollable area every page is shown in.</summary>
    private static Panel FindPageHost(Form window)
    {
        Panel? host = Descendants(window)
            .OfType<Panel>()
            .Where(panel => panel.AutoScroll && panel.Controls.Count > 0)
            .OrderByDescending(panel => panel.Width * panel.Height)
            .FirstOrDefault();

        return host ?? throw new Xunit.Sdk.XunitException("The settings window has no page area with a page in it.");
    }

    private static Control CurrentPage(Form window)
    {
        Panel host = FindPageHost(window);
        Control? page = host.Controls.Cast<Control>().FirstOrDefault(control => control.Visible);
        return page ?? throw new Xunit.Sdk.XunitException("The settings window shows no page.");
    }

    private static Rectangle BoundsIn(Control control, Control ancestor)
    {
        Point screen = control.PointToScreen(Point.Empty);
        Point origin = ancestor.PointToScreen(Point.Empty);
        return new Rectangle(screen.X - origin.X, screen.Y - origin.Y, control.Width, control.Height);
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

/// <summary>Captures the log so a failed window build reports its exception.</summary>
internal sealed class RecordingLog : ILog
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lines)
            {
                return [.. _lines];
            }
        }
    }

    public void Info(string message) => Add("info: " + message);

    public void Warn(string message) => Add("warn: " + message);

    public void Error(string message, Exception? exception = null) =>
        Add("error: " + message + (exception is null ? string.Empty : " " + exception));

    private void Add(string line)
    {
        lock (_lines)
        {
            _lines.Add(line);
        }
    }
}

/// <summary>Creates and disposes one settings window with a throwaway data folder.</summary>
internal sealed class SettingsSession : IDisposable
{
    private readonly string _folder;
    private readonly ClockRenderer _renderer;

    public SettingsSession()
    {
        _folder = Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);

        var environment = new TestEnvironment(_folder);
        _renderer = new ClockRenderer();
        var store = new SettingsStore(environment, NullLog.Instance);
        Log = new RecordingLog();
        Window = new SettingsWindow(DefaultSettings.Create(), _renderer, environment, store, Log);
    }

    public SettingsWindow Window { get; }

    /// <summary>Everything the window logged; an error here is why a page is missing.</summary>
    public RecordingLog Log { get; }

    public void Dispose()
    {
        try
        {
            if (!Window.IsDisposed)
            {
                Window.Close();
                Window.Dispose();
            }
        }
        finally
        {
            _renderer.Dispose();

            try
            {
                Directory.Delete(_folder, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>An environment with no registry and no real user folder.</summary>
    private sealed class TestEnvironment : IAppEnvironment
    {
        public TestEnvironment(string dataDirectory) => DataDirectory = dataDirectory;

        public string DataDirectory { get; }

        public bool IsPortable => false;

        public bool RunAtLoginSupported => true;

        public string ExecutablePath => @"C:\Apps\DesktopClock.exe";

        public string ApplicationVersion => "1.0.2-test";

        public bool GetRunAtLogin() => false;

        public void SetRunAtLogin(bool enabled, string executablePath, string arguments)
        {
        }

        public void WaitForOtherInstance(int milliseconds)
        {
        }

        public void SignalExistingInstance()
        {
        }
    }
}
