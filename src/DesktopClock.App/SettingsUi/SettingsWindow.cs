using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Input;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using ClockTextAlignment = DesktopClock.Core.Settings.TextAlignment;

namespace DesktopClock.App.SettingsUi;

/// <summary>
/// The settings window.
/// </summary>
/// <remarks>
/// <para>
/// The window edits a <em>clone</em> of the live configuration. Every control
/// writes into that clone and raises <see cref="PreviewChanged"/>, which the host
/// applies to the on-screen clock at once — that is the live preview. <b>Apply</b>
/// copies the clone onto the live settings and persists it; <b>Cancel</b> drops
/// the clone and re-applies the live settings, which restores the previous look
/// without restarting the application.
/// </para>
/// <para>
/// Pages are rebuilt when opened rather than bound, because the monitor list and
/// the shortcut availability change while the program runs.
/// </para>
/// <para>
/// v1.0.1 built the pages from nested <c>AutoSize</c> + <c>Dock = Top</c> panels
/// inside <c>AutoScroll</c> containers, and a top-down <c>FlowLayoutPanel</c>
/// that measures with width 0 made the whole page zero high: the window opened
/// blank on a real machine. Everything here is laid out explicitly instead — a
/// <see cref="StackPanel"/> places rows at the heights their creators set, a
/// <see cref="CardPanel"/> sizes itself to its rows — so nothing depends on the
/// order in which WinForms measures auto-sized, docked controls. Every number
/// below is written in 96-DPI units and scaled by <see cref="Px"/> to the
/// display the window is on.
/// </para>
/// </remarks>
public sealed class SettingsWindow : Form
{
    // Design numbers are in 96-DPI pixels; Px() scales them to the display.
    private const int PageWidth = SettingsWindowMetrics.PageWidth;
    private const int PagePadding = 24;
    private const int PageGap = 14;
    private const int NavWidth = SettingsWindowMetrics.NavWidth;
    private const int NavButtonWidth = SettingsWindowMetrics.NavButtonWidth;
    private const int NavButtonHeight = SettingsWindowMetrics.NavButtonHeight;
    private const int FooterHeight = SettingsWindowMetrics.FooterHeight;
    private const int RowGap = 12;

    private const string GeneralPage = "General";
    private const string AppearancePage = "Appearance";
    private const string DateTimePage = "Date & Time";
    private const string DisplaysPage = "Displays";
    private const string BehaviourPage = "Behaviour";
    private const string ShortcutsPage = "Shortcuts";
    private const string StartupPage = "Startup";
    private const string AboutPage = "About";

    private static readonly Color WarningColor = Color.FromArgb(0xFF, 0xB4, 0x6A);

    private static readonly bool[] HourFormats = [true, false];
    private static readonly int[] FontWeights = [300, 400, 600, 700, 800];

    private static readonly (string Title, string Glyph, Func<SettingsWindow, StackPanel> Build)[] Pages =
    [
        (GeneralPage, "\uE713", window => window.BuildGeneralPage()),
        (AppearancePage, "\uE790", window => window.BuildAppearancePage()),
        (DateTimePage, "\uE787", window => window.BuildDateTimePage()),
        (DisplaysPage, "\uE7F4", window => window.BuildDisplaysPage()),
        (BehaviourPage, "\uE7C4", window => window.BuildBehaviourPage()),
        (ShortcutsPage, "\uE765", window => window.BuildShortcutsPage()),
        (StartupPage, "\uE7E8", window => window.BuildStartupPage()),
        (AboutPage, "\uE946", window => window.BuildAboutPage()),
    ];

    /// <summary>Page titles in navigation order.</summary>
    public static IReadOnlyList<string> PageTitles { get; } = [.. Pages.Select(page => page.Title)];

    private readonly AppSettings _live;
    private readonly AppSettings _edit;
    private readonly ClockRenderer _renderer;
    private readonly IAppEnvironment _environment;
    private readonly SettingsStore _store;
    private readonly ILog _log;

    private readonly List<NavButton> _navButtons = [];
    private readonly List<Button> _footerButtons = [];
    private readonly UiStateStore _uiState;
    private UiState _ui;

    private float _scale = 1f;
    private int _dpi;

    private TableLayoutPanel? _root;
    private Panel? _navHost;
    private StackPanel? _navStack;
    private Panel? _pageHost;
    private Panel? _footer;
    private StackPanel? _page;
    private Label? _statusText;

    private string _selectedPage = GeneralPage;
    private bool _loading;

    public SettingsWindow(
        AppSettings live,
        ClockRenderer renderer,
        IAppEnvironment environment,
        SettingsStore store,
        ILog log)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(renderer);

        _live = live;
        _edit = live.Clone();
        _renderer = renderer;
        _environment = environment;
        _store = store;
        _log = log ?? NullLog.Instance;
        _uiState = new UiStateStore(environment.DataDirectory);
        _ui = _uiState.Load();

        _dpi = ReadDpi();
        _scale = DpiScale(_dpi);

        SuspendLayout();

        Text = "Desktop Clock settings";
        Font = Theme.Body;
        BackColor = Theme.Page;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowIcon = false;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;

        ApplyWindowMetrics();
        BuildWindow();

        ResumeLayout(performLayout: true);

        _loading = false;

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                ApplyAndKeepOpen();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                Cancel();
                e.Handled = true;
            }
        };
    }

    /// <summary>Raised for every edit so the host can show the live preview.</summary>
    public event Action<AppSettings>? PreviewChanged;

    /// <summary>Raised when the user applies; the host persists and re-applies.</summary>
    public event Action<AppSettings>? Applied;

    /// <summary>Raised before the window closes, whatever the reason.</summary>
    public event Action? ClosedByUser;

    /// <summary>Raised when the user wants the clock on screen (Displays page).</summary>
    public event Action? RevealClockRequested;

    /// <summary>Shows the window, optionally on a specific page.</summary>
    public void ShowPage(string? pageTitle = null)
    {
        try
        {
            if (pageTitle is not null && Pages.Any(page => page.Title == pageTitle))
            {
                Navigate(pageTitle);
            }

            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            LayoutPage();
        }
        catch (Exception ex)
        {
            _log.Error("Showing the settings window failed.", ex);
        }
    }

    // ------------------------------------------------------------------ scale

    private int Px(int value) => (int)Math.Round(value * _scale);

    private Padding Pad(int left, int top, int right, int bottom) =>
        new(Px(left), Px(top), Px(right), Px(bottom));

    private int ReadDpi()
    {
        int dpi = DeviceDpi;
        return dpi is >= 48 and <= 480 ? dpi : 96;
    }

    private static float DpiScale(int dpi) => Math.Clamp(dpi, 48, 480) / 96f;

    private void ApplyWindowMetrics()
    {
        // Before the handle exists the window frame cannot be measured, so the
        // window is created at the design size; the real minimum and the initial
        // size follow in OnHandleCreated, once the frame and the display are
        // known.
        MinimumSize = new Size(
            SettingsWindowMetrics.MinimumClientWidth(_dpi),
            SettingsWindowMetrics.RequiredClientHeight(_dpi, Pages.Length));
        ClientSize = new Size(
            SettingsWindowMetrics.Px(SettingsWindowMetrics.DesiredWidth, _dpi),
            SettingsWindowMetrics.Px(SettingsWindowMetrics.DesiredHeight, _dpi));
    }

    /// <summary>Re-lays the whole window out for the DPI it was created or moved to.</summary>
    private void ApplyDpi(int dpi)
    {
        _dpi = dpi;
        _scale = DpiScale(dpi);

        SuspendLayout();
        ApplyWindowMetrics();
        BuildWindow();
        ResumeLayout(performLayout: true);

        FitWindowToWorkArea();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        // Before the handle exists DeviceDpi can only report the system DPI;
        // the window may open on a display that scales differently.
        int dpi = ReadDpi();
        if (dpi != _dpi)
        {
            ApplyDpi(dpi);
            return;
        }

        FitWindowToWorkArea();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);

        if (e.DeviceDpiNew != _dpi)
        {
            ApplyDpi(e.DeviceDpiNew);
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);

        if (!Visible)
        {
            SaveWindowSize();
            return;
        }

        // The constructor's layout ran before the children were really visible;
        // finish it now that the window is shown, and keep the window inside
        // the work area of the display it opened on.
        FitWindowToWorkArea(clampLocation: true);
        Relayout();
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);

        // The user has finished resizing or moving the window: remember the
        // size they chose.
        SaveWindowSize();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveWindowSize();
        base.OnFormClosing(e);
    }

    private Size WindowFrame()
    {
        if (!IsHandleCreated)
        {
            return Size.Empty;
        }

        return new Size(
            Math.Max(0, Width - ClientSize.Width),
            Math.Max(0, Height - ClientSize.Height));
    }

    /// <summary>
    /// Sizes the window to the saved size — or the design size — clamped to the
    /// work area of the display it is on, and keeps the window inside that work
    /// area, so no navigation button, footer button or window frame is ever
    /// off-screen.
    /// </summary>
    private void FitWindowToWorkArea(bool clampLocation = false)
    {
        if (!IsHandleCreated || IsDisposed || WindowState != FormWindowState.Normal)
        {
            return;
        }

        Size frame = WindowFrame();
        var monitors = MonitorService.GetMonitors();
        var monitor = MonitorService.GetMonitorAt(monitors, Left + (Width / 2), Top + (Height / 2));
        Rectangle work = monitor.WorkArea;

        Size requested = _ui.WindowWidth is int width && _ui.WindowHeight is int height
            ? new Size(Px(width), Px(height))
            : new Size(
                SettingsWindowMetrics.Px(SettingsWindowMetrics.DesiredWidth, _dpi),
                SettingsWindowMetrics.Px(SettingsWindowMetrics.DesiredHeight, _dpi));

        MinimumSize = SettingsWindowMetrics.MinimumWindowSize(_dpi, work.Size, frame, Pages.Length);

        Size client = SettingsWindowMetrics.FitClientSize(_dpi, requested, work.Size, frame, Pages.Length);
        if (ClientSize != client)
        {
            ClientSize = client;
        }

        if (clampLocation || Visible)
        {
            int x = Math.Clamp(Left, work.Left, Math.Max(work.Left, work.Right - Width));
            int y = Math.Clamp(Top, work.Top, Math.Max(work.Top, work.Bottom - Height));
            if (x != Left || y != Top)
            {
                Location = new Point(x, y);
            }
        }
    }

    private void Relayout()
    {
        if (_page is not null && !_page.IsDisposed)
        {
            FitCards(_page);
            LayoutPage();
        }

        LayoutFooter();
        LayoutNav();
    }

    /// <summary>Remembers the size the window has now, in 96-DPI units.</summary>
    private void SaveWindowSize()
    {
        if (!IsHandleCreated || IsDisposed || WindowState != FormWindowState.Normal || ClientSize.Width <= 0 || ClientSize.Height <= 0)
        {
            return;
        }

        int width = (int)Math.Round(ClientSize.Width * 96.0 / _dpi);
        int height = (int)Math.Round(ClientSize.Height * 96.0 / _dpi);
        if (_ui.WindowWidth == width && _ui.WindowHeight == height)
        {
            return;
        }

        _ui.WindowWidth = width;
        _ui.WindowHeight = height;
        _ = _uiState.Save(_ui);
    }

    // ------------------------------------------------------------------ shell

    private void BuildWindow()
    {
        try
        {
            BuildShell();
            BuildNavigation();
            Navigate(_selectedPage);
        }
        catch (Exception ex)
        {
            _log.Error("The settings window could not be built; showing the error instead.", ex);
            ShowBuildFailure(ex);
        }
    }

    private static void DisposeChildren(Control parent)
    {
        foreach (Control child in parent.Controls.Cast<Control>().ToList())
        {
            parent.Controls.Remove(child);
            child.Dispose();
        }
    }

    private void BuildShell()
    {
        DisposeChildren(this);

        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Theme.Page,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };

        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(NavWidth)));
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(FooterHeight)));

        _navHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Card,
            Margin = new Padding(0),
            Padding = Pad(10, 12, 10, 10),

            // A scrollbar only appears when the display is too short even for
            // the minimum button height; otherwise every button fits outright.
            AutoScroll = true,
        };

        _navStack = new StackPanel
        {
            Gap = Px(4),
            Padding = new Padding(0),
            DesignWidth = Px(NavButtonWidth),
        };

        _navHost.Controls.Add(_navStack);
        _navHost.Resize += (_, _) => LayoutNav();

        _pageHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Page,
            Margin = new Padding(0),
            Padding = new Padding(0),
            AutoScroll = true,
        };

        _pageHost.Resize += (_, _) => LayoutPage();

        _footer = BuildFooter();

        _root.Controls.Add(_navHost, 0, 0);
        _root.Controls.Add(_pageHost, 1, 0);
        _root.Controls.Add(_footer, 0, 1);
        _root.SetColumnSpan(_footer, 2);

        Controls.Add(_root);
    }

    private void ShowBuildFailure(Exception ex)
    {
        DisposeChildren(this);

        _root = null;
        _navHost = null;
        _navStack = null;
        _pageHost = null;
        _footer = null;
        _page = null;
        _statusText = null;
        _navButtons.Clear();
        _footerButtons.Clear();

        var page = new StackPanel
        {
            BackColor = Theme.Page,
            Padding = Pad(24, 20, 24, 24),
            Gap = Px(PageGap),
            DesignWidth = Px(PageWidth),
            Dock = DockStyle.Fill,
        };

        int width = Math.Max(Px(200), Px(PageWidth - (PagePadding * 2)));
        page.Controls.Add(TextBlock("Desktop Clock settings", Theme.Heading, Theme.Text, width));
        page.Controls.Add(TextBlock(
            "The settings could not be laid out. The details are in the log file.\n\n" + ex.Message,
            Theme.Small,
            WarningColor,
            width));

        var close = MakeButton("Close", 92, primary: true);
        close.Click += (_, _) => Close();

        var buttonRow = new Panel { BackColor = Color.Transparent, Width = width, Height = close.Height + Px(4) };
        close.SetBounds(0, 0, close.Width, close.Height);
        buttonRow.Controls.Add(close);
        page.Controls.Add(buttonRow);

        Controls.Add(page);
    }

    private Panel BuildFooter()
    {
        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Card,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };

        _statusText = new Label
        {
            Text = "Changes are previewed on the clock as you make them.",
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Muted,
            Font = Theme.Small,
            BackColor = Color.Transparent,
        };

        var cancel = MakeButton("Cancel", 92);
        cancel.Click += (_, _) => Cancel();

        var apply = MakeButton("Apply", 92);
        apply.Click += (_, _) => ApplyAndKeepOpen();

        var ok = MakeButton("OK", 92, primary: true);
        ok.Click += (_, _) => ApplyAndClose();

        _footerButtons.Clear();
        _footerButtons.Add(cancel);
        _footerButtons.Add(apply);
        _footerButtons.Add(ok);

        footer.Controls.Add(_statusText);
        footer.Controls.Add(cancel);
        footer.Controls.Add(apply);
        footer.Controls.Add(ok);
        footer.Resize += (_, _) => LayoutFooter();

        return footer;
    }

    private void LayoutFooter()
    {
        if (_footer is null || _statusText is null)
        {
            return;
        }

        int padding = Px(16);
        int gap = Px(8);
        int height = _footer.ClientSize.Height > 0 ? _footer.ClientSize.Height : Px(FooterHeight);
        int right = (_footer.ClientSize.Width > 0
            ? _footer.ClientSize.Width
            : ClientSize.Width > 0 ? ClientSize.Width : Px(SettingsWindowMetrics.DesiredWidth)) - padding;

        for (int index = _footerButtons.Count - 1; index >= 0; index--)
        {
            Button button = _footerButtons[index];
            int buttonHeight = Px(30);
            button.SetBounds(right - button.Width, (height - buttonHeight) / 2, button.Width, buttonHeight);
            right -= button.Width + gap;
        }

        _statusText.SetBounds(padding, 0, Math.Max(0, right - gap - padding), height);
    }

    private void BuildNavigation()
    {
        if (_navStack is null)
        {
            return;
        }

        _navStack.Controls.Clear();
        _navButtons.Clear();

        foreach (var (title, glyph, _) in Pages)
        {
            var button = new NavButton(glyph, title)
            {
                Width = Px(NavButtonWidth),
                Height = Px(NavButtonHeight),
                Padding = Pad(14, 0, 0, 0),
                Selected = title == _selectedPage,
            };

            string captured = title;
            button.Click += (_, _) => Navigate(captured);
            _navStack.Controls.Add(button);
            _navButtons.Add(button);
        }

        LayoutNav();
    }

    private void LayoutNav()
    {
        if (_navStack is null || _navHost is null)
        {
            return;
        }

        int hostWidth = _navHost.ClientSize.Width > 0 ? _navHost.ClientSize.Width : Px(NavWidth);

        // The height the navigation column has for its buttons: the host's
        // client height less its padding, falling back to the design height
        // before the first layout.
        int hostHeight = _navHost.ClientSize.Height > 0
            ? _navHost.ClientSize.Height
            : Px(SettingsWindowMetrics.DesiredHeight) - Px(FooterHeight);
        int columnHeight = Math.Max(1, hostHeight - _navHost.Padding.Vertical);

        // Every button is sized so that all of them are visible at once; only a
        // display too short even for the minimum height scrolls the column.
        int buttonHeight = SettingsWindowMetrics.NavButtonHeightFor(columnHeight, _dpi, _navButtons.Count);
        foreach (NavButton button in _navButtons)
        {
            if (button.Height != buttonHeight)
            {
                button.Height = buttonHeight;
            }
        }

        _navStack.Location = new Point(_navHost.Padding.Left, _navHost.Padding.Top);
        _navStack.Width = Math.Max(Px(120), hostWidth - _navHost.Padding.Horizontal);
        _navStack.Height = _navStack.ContentHeight;
        _navStack.ArrangeChildren();
    }

    private void Navigate(string title)
    {
        int index = Array.FindIndex(Pages, page => string.Equals(page.Title, title, StringComparison.Ordinal));
        if (index < 0)
        {
            index = 0;
        }

        var definition = Pages[index];
        _selectedPage = definition.Title;

        foreach (NavButton button in _navButtons)
        {
            button.Selected = string.Equals(button.Text, definition.Title, StringComparison.Ordinal);
        }

        StackPanel page;
        try
        {
            page = definition.Build(this);
        }
        catch (Exception ex)
        {
            _log.Error($"Building the \"{definition.Title}\" page of the settings window failed.", ex);
            page = BuildErrorPage(definition.Title, ex);
        }

        // Every card sizes itself to its rows only after they have all been
        // added, which is what gives the page its height and the rows their
        // positions.
        FitCards(page);
        ShowPageInHost(page);
    }

    private static void FitCards(StackPanel page)
    {
        foreach (Control child in page.Controls)
        {
            if (child is CardPanel card)
            {
                _ = card.Fit();
            }
        }
    }

    private StackPanel BuildErrorPage(string title, Exception ex)
    {
        StackPanel page = NewPage(title, "This page could not be built. The details are in the log file.");
        CardPanel card = Section(page, "Error");
        Paragraph(card, ex.ToString(), warning: true);
        return page;
    }

    private void ShowPageInHost(StackPanel page)
    {
        if (_pageHost is null)
        {
            return;
        }

        _page = page;
        _pageHost.SuspendLayout();

        foreach (Control control in _pageHost.Controls.Cast<Control>().ToList())
        {
            _pageHost.Controls.Remove(control);
            control.Dispose();
        }

        page.Location = new Point(0, 0);
        page.Width = Px(PageWidth);
        _pageHost.Controls.Add(page);
        if (_pageHost.IsHandleCreated)
        {
            _pageHost.AutoScrollPosition = new Point(0, 0);
        }

        _pageHost.ResumeLayout(performLayout: false);

        LayoutPage();
        _pageHost.PerformLayout();
    }

    /// <summary>Sizes the open page to its content and lays its rows out.</summary>
    private void LayoutPage()
    {
        if (_page is null || _page.IsDisposed)
        {
            return;
        }

        int width = Px(PageWidth);
        if (_page.Width != width)
        {
            _page.Width = width;
        }

        if (_page.Location != new Point(0, 0))
        {
            _page.Location = new Point(0, 0);
        }

        int height = _page.ContentHeight;
        if (_page.Height != height)
        {
            _page.Height = height;
        }

        _page.ArrangeChildren();
    }

    private void Changed()
    {
        if (!_loading)
        {
            PreviewChanged?.Invoke(_edit);
        }
    }

    // ------------------------------------------------------------ page helpers

    private int ContentWidth => Px(PageWidth) - (Px(PagePadding) * 2);

    private static Label TextBlock(string text, Font font, Color color, int width)
    {
        return new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            BackColor = Color.Transparent,
            AutoSize = false,
            Width = Math.Max(1, width),
            Height = MeasureTextHeight(text, width, font),
            Margin = new Padding(0),
        };
    }

    private StackPanel NewPage(string title, string description)
    {
        var page = new StackPanel
        {
            BackColor = Theme.Page,
            Padding = Pad(PagePadding, 18, PagePadding, PagePadding),
            Gap = Px(PageGap),
            DesignWidth = Px(PageWidth),
            Width = Px(PageWidth),
            Margin = new Padding(0),
        };

        int width = ContentWidth;
        page.Controls.Add(TextBlock(title, Theme.Heading, Theme.Text, width));
        page.Controls.Add(TextBlock(description, Theme.Small, Theme.Muted, width));
        return page;
    }

    /// <summary>A titled card of rows, sized to its content.</summary>
    private CardPanel Section(StackPanel page, string? title = null)
    {
        var card = new CardPanel
        {
            Width = ContentWidth,
            Margin = new Padding(0),
        };

        if (!string.IsNullOrEmpty(title))
        {
            card.Body.Controls.Add(TextBlock(title.ToUpperInvariant(), Theme.SectionHeading, Theme.Accent, card.InnerWidth));
        }

        page.Controls.Add(card);
        return card;
    }

    /// <summary>A caption and hint on the left and one control on the right.</summary>
    private void Row(CardPanel card, string label, string? hint, Control control)
    {
        int inner = Math.Max(Px(240), card.InnerWidth);
        int gap = Px(RowGap);
        int controlWidth = control.Width > 0
            ? Math.Min(control.Width, Math.Max(Px(140), inner - Px(120)))
            : Px(180);
        int labelWidth = Math.Max(Px(96), inner - controlWidth - gap);

        int labelHeight = MeasureTextHeight(label, labelWidth, Theme.Body);
        int hintHeight = string.IsNullOrEmpty(hint) ? 0 : MeasureTextHeight(hint, labelWidth, Theme.Small);
        int textHeight = labelHeight + (hintHeight > 0 ? Px(2) + hintHeight : 0);

        int controlHeight = ControlHeight(control);
        int rowHeight = Math.Max(Math.Max(controlHeight, textHeight), Px(24)) + Px(8);

        var row = new Panel
        {
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Width = inner,
            Height = rowHeight,
        };

        var labels = new StackPanel { Gap = Px(2), Padding = new Padding(0) };
        labels.Controls.Add(TextBlock(label, Theme.Body, Theme.Text, labelWidth));
        if (hintHeight > 0)
        {
            labels.Controls.Add(TextBlock(hint!, Theme.Small, Theme.Muted, labelWidth));
        }

        labels.SetBounds(0, 0, labelWidth, labels.ContentHeight);
        labels.ArrangeChildren();

        control.SetBounds(labelWidth + gap, 0, controlWidth, controlHeight);
        row.Controls.Add(labels);
        row.Controls.Add(control);

        card.Body.Controls.Add(row);
    }

    private int ControlHeight(Control control)
    {
        if (control is ComboBox combo)
        {
            // A combo box picks its own height from its font; the row must be
            // at least as tall as it will be, or the next row would overlap it.
            return Math.Max(combo.Height, combo.Font.Height + Px(9));
        }

        return Math.Max(control.Height, Px(24));
    }

    private CheckBox Check(CardPanel card, string label, string? hint, bool value, Action<bool> onChange)
    {
        int width = Math.Max(Px(200), card.InnerWidth);
        int checkHeight = Px(26);
        int hintHeight = string.IsNullOrEmpty(hint) ? 0 : MeasureTextHeight(hint, width - Px(22), Theme.Small);
        int blockHeight = checkHeight + (hintHeight > 0 ? Px(2) + hintHeight : 0) + Px(8);

        var block = new Panel
        {
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Width = width,
            Height = blockHeight,
        };

        var check = new CheckBox
        {
            Text = label,
            Checked = value,
            AutoSize = false,
            Font = Theme.Body,
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            FlatStyle = FlatStyle.Flat,
        };

        check.SetBounds(0, 0, width, checkHeight);
        check.CheckedChanged += (_, _) => onChange(check.Checked);
        block.Controls.Add(check);

        if (hintHeight > 0)
        {
            Label hintLabel = TextBlock(hint!, Theme.Small, Theme.Muted, width - Px(22));
            hintLabel.SetBounds(Px(22), checkHeight + Px(2), width - Px(22), hintHeight);
            block.Controls.Add(hintLabel);
        }

        card.Body.Controls.Add(block);
        return check;
    }

    private static Label Paragraph(CardPanel card, string text, bool warning = false)
    {
        Label label = TextBlock(text, Theme.Small, warning ? WarningColor : Theme.Muted, card.InnerWidth);
        card.Body.Controls.Add(label);
        return label;
    }

    private ValueSlider Slider(CardPanel card, string label, string? hint, double min, double max, double value, string suffix, Action<double> onChange)
    {
        var slider = new ValueSlider(min, max, value, suffix, onChange, integral: true, scale: _scale);
        Row(card, label, hint, slider);
        return slider;
    }

    private ComboBox Combo<T>(CardPanel card, string label, string? hint, IEnumerable<T> items, T selected, Func<T, string> caption, Action<T> onChange)
    {
        var combo = new ComboBox
        {
            Width = Px(250),
            Height = Px(30),
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.Body,
            MaxDropDownItems = 16,
        };

        var list = items.ToList();
        foreach (T item in list)
        {
            combo.Items.Add(new ComboItem<T>(item, caption(item)));
        }

        combo.DisplayMember = nameof(ComboItem<T>.Caption);
        combo.SelectedIndex = Math.Max(0, list.FindIndex(item => EqualityComparer<T>.Default.Equals(item, selected)));
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboItem<T> item)
            {
                onChange(item.Value);
            }
        };

        Row(card, label, hint, combo);
        return combo;
    }

    private ColorSwatchButton ColorRow(CardPanel card, string label, string? hint, string hex, Action<string> onChange)
    {
        var swatch = new ColorSwatchButton(hex)
        {
            Width = Px(150),
            Height = Px(28),
            Padding = Pad(28, 0, 0, 0),
        };

        swatch.ColorChanged += value => onChange(value);
        Row(card, label, hint, swatch);
        return swatch;
    }

    private ComboBox FontRow(CardPanel card, string label, string? hint, string selected, Action<string> onChange)
    {
        var families = ClockRenderer.InstalledFonts;
        var combo = new ComboBox
        {
            Width = Px(250),
            Height = Px(30),
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.Body,
            MaxDropDownItems = 20,
        };

        combo.Items.AddRange(families);
        int index = Array.FindIndex(families, family => string.Equals(family, selected, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            index = Array.FindIndex(families, family => family == "Segoe UI");
        }

        combo.SelectedIndex = Math.Max(0, index);
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (combo.SelectedItem is string family)
            {
                onChange(family);
            }
        };

        Row(card, label, hint, combo);
        return combo;
    }

    private Button Action(CardPanel card, string caption, Action onClick, bool primary = false)
    {
        var button = MakeButton(caption, 170, primary);
        button.Click += (_, _) => onClick();

        var row = new Panel
        {
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Width = card.InnerWidth,
            Height = button.Height + Px(4),
        };

        button.SetBounds(0, 0, button.Width, button.Height);
        row.Controls.Add(button);
        card.Body.Controls.Add(row);
        return button;
    }

    private Button MakeButton(string caption, int width, bool primary = false)
    {
        var button = new Button
        {
            Text = caption,
            Width = Px(width),
            Height = Px(30),
            Margin = new Padding(0),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Theme.Accent : Theme.Field,
            ForeColor = primary ? Color.White : Theme.Text,
            Cursor = Cursors.Hand,
            Font = Theme.Body,
        };

        button.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.Divider;
        return button;
    }

    /// <summary>A vertical stack with its own height, for a group of controls.</summary>
    private static StackPanel Column(int width, int gap, params Control[] children)
    {
        var stack = new StackPanel { Gap = gap, Padding = new Padding(0), Width = width };

        foreach (Control child in children)
        {
            stack.Controls.Add(child);
        }

        stack.Height = stack.ContentHeight;
        stack.ArrangeChildren();
        return stack;
    }

    // ------------------------------------------------------------------ pages

    private StackPanel BuildGeneralPage()
    {
        StackPanel page = NewPage(GeneralPage, "How the clock behaves day to day. Always-On-Top, position lock and click-through are also on the tray menu and the clock's right-click menu.");

        CardPanel clock = Section(page, "Clock");
        Check(clock, "Show the time", null, _edit.Clock.ShowClock, value =>
        {
            _edit.Clock.ShowClock = value;
            Changed();
        });

        CardPanel window = Section(page, "Window");
        Check(window, "Always on top", "Keeps the clock above normal windows. A player rendering in exclusive fullscreen can still cover it.", _edit.Window.AlwaysOnTop, value =>
        {
            _edit.Window.AlwaysOnTop = value;
            Changed();
        });

        Check(window, "Keep the clock above fullscreen video", "Re-asserts the topmost position when another topmost window covers the clock, without taking focus. This is what keeps the clock visible over borderless-fullscreen video.", _edit.Startup.RaiseOverFullscreen, value =>
        {
            _edit.Startup.RaiseOverFullscreen = value;
            Changed();
        });

        Check(window, "Click-through", "The mouse passes through the clock to whatever is behind it. Use the tray icon or the shortcut to turn this off again.", _edit.Window.ClickThrough, value =>
        {
            _edit.Window.ClickThrough = value;
            Changed();
        });

        Check(window, "Lock position", "Prevents accidental dragging.", _edit.Window.PositionLocked, value =>
        {
            _edit.Window.PositionLocked = value;
            Changed();
        });

        CardPanel position = Section(page, "Position");
        Paragraph(
            position,
            $"Remembered at X = {_edit.Monitor.X?.ToString(CultureInfo.InvariantCulture) ?? "automatic"}, " +
            $"Y = {_edit.Monitor.Y?.ToString(CultureInfo.InvariantCulture) ?? "automatic"} " +
            $"on {_edit.Monitor.TargetFriendlyName ?? "the last display used"}. Drag the clock to move it; the position is saved automatically.");

        Action(position, "Show the clock now", () => RevealClockRequested?.Invoke());

        return page;
    }

    private StackPanel BuildAppearancePage()
    {
        StackPanel page = NewPage(AppearancePage, "Background, typography and layout. Every change appears on the clock immediately; Cancel puts the previous look back.");

        CardPanel presets = Section(page, "Preset");
        Combo(
            presets,
            "Apply a preset",
            "Minimal has no card at all, Classic is a translucent card, Cinema is a large card-less clock for video.",
            _edit.Presets.Select(preset => preset.Name),
            _edit.ActivePreset ?? DefaultSettings.ClassicPresetName,
            name => name,
            name =>
            {
                AppearancePreset? preset = _edit.Presets.FirstOrDefault(item => item.Name == name);
                if (preset is null)
                {
                    return;
                }

                preset.ApplyTo(_edit);
                Changed();

                // Reload the page so every control shows the values just applied.
                BeginInvoke(new Action(() => ReloadPage(AppearancePage)));
            });

        CardPanel background = Section(page, "Background");
        Combo(background, "Mode", "Transparent paints nothing; the desktop shows through.", Enum.GetValues<BackgroundMode>(), _edit.Appearance.BackgroundMode, EnumDisplay.Describe, value =>
        {
            _edit.Appearance.BackgroundMode = value;
            Changed();
        });

        ColorRow(background, "Colour", null, _edit.Appearance.BackgroundColor, value =>
        {
            _edit.Appearance.BackgroundColor = value;
            Changed();
        });

        Slider(background, "Opacity", "0 is fully transparent, 100 fully solid.", 0, 100, _edit.Appearance.BackgroundOpacity, "%", value =>
        {
            _edit.Appearance.BackgroundOpacity = (int)Math.Round(value);
            Changed();
        });

        Slider(background, "Window opacity", "Never goes below 20% so the clock cannot vanish by accident.", 20, 100, _edit.Appearance.WindowOpacity, "%", value =>
        {
            _edit.Appearance.WindowOpacity = (int)Math.Round(value);
            Changed();
        });

        Check(background, "Fixed background size", "Sizes the card from the widest text the settings can produce, so it no longer changes size when the digits do. Off, the card follows the text of the moment.", _edit.Appearance.FixedSize, value =>
        {
            _edit.Appearance.FixedSize = value;
            Changed();
        });

        CardPanel typography = Section(page, "Typography");
        FontRow(typography, "Clock font", null, _edit.Clock.FontFamily, value =>
        {
            _edit.Clock.FontFamily = value;
            Changed();
        });

        Slider(typography, "Clock size", null, 16, 240, _edit.Clock.FontSize, " px", value =>
        {
            _edit.Clock.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, "Clock weight", null, FontWeights, _edit.Clock.FontWeight, DescribeWeight, value =>
        {
            _edit.Clock.FontWeight = value;
            Changed();
        });

        ColorRow(typography, "Clock colour", null, _edit.Clock.Color, value =>
        {
            _edit.Clock.Color = value;
            Changed();
        });

        Combo(typography, "Clock alignment", "Where the time sits inside the card. The card keeps its fixed width, so the digits stay put.", Enum.GetValues<ClockTextAlignment>(), _edit.Clock.Alignment, EnumDisplay.Describe, value =>
        {
            _edit.Clock.Alignment = value;
            Changed();
        });

        FontRow(typography, "Persian date font", null, _edit.Dates.Persian.FontFamily, value =>
        {
            _edit.Dates.Persian.FontFamily = value;
            Changed();
        });

        Slider(typography, "Persian date size", null, 8, 80, _edit.Dates.Persian.FontSize, " px", value =>
        {
            _edit.Dates.Persian.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, "Persian date weight", null, FontWeights, _edit.Dates.Persian.FontWeight, DescribeWeight, value =>
        {
            _edit.Dates.Persian.FontWeight = value;
            Changed();
        });

        ColorRow(typography, "Persian date colour", null, _edit.Dates.Persian.Color, value =>
        {
            _edit.Dates.Persian.Color = value;
            Changed();
        });

        FontRow(typography, "Gregorian date font", null, _edit.Dates.Gregorian.FontFamily, value =>
        {
            _edit.Dates.Gregorian.FontFamily = value;
            Changed();
        });

        Slider(typography, "Gregorian date size", null, 8, 80, _edit.Dates.Gregorian.FontSize, " px", value =>
        {
            _edit.Dates.Gregorian.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, "Gregorian date weight", null, FontWeights, _edit.Dates.Gregorian.FontWeight, DescribeWeight, value =>
        {
            _edit.Dates.Gregorian.FontWeight = value;
            Changed();
        });

        ColorRow(typography, "Gregorian date colour", null, _edit.Dates.Gregorian.Color, value =>
        {
            _edit.Dates.Gregorian.Color = value;
            Changed();
        });

        CardPanel layout = Section(page, "Layout");
        Slider(layout, "Padding", "Space between the text and the card edge.", 0, 120, _edit.Appearance.Padding, " px", value =>
        {
            _edit.Appearance.Padding = (int)Math.Round(value);
            Changed();
        });

        Slider(layout, "Line spacing", "Vertical gap between the time and the dates.", 0, 60, _edit.Appearance.LineGap, " px", value =>
        {
            _edit.Appearance.LineGap = Math.Round(value);
            Changed();
        });

        Slider(layout, "Corner radius", "0 gives a square card.", 0, 80, _edit.Appearance.CornerRadius, " px", value =>
        {
            _edit.Appearance.CornerRadius = (int)Math.Round(value);
            Changed();
        });

        Check(layout, "Show border", null, _edit.Appearance.ShowBorder, value =>
        {
            _edit.Appearance.ShowBorder = value;
            Changed();
        });

        ColorRow(layout, "Border colour", null, _edit.Appearance.BorderColor, value =>
        {
            _edit.Appearance.BorderColor = value;
            Changed();
        });

        Combo(layout, "Text style", "Outline is the most legible over bright video.", Enum.GetValues<TextStyle>(), _edit.Appearance.TextStyle, EnumDisplay.Describe, value =>
        {
            _edit.Appearance.TextStyle = value;
            Changed();
        });

        CardPanel shadows = Section(page, "Shadows");
        Paragraph(shadows, "The text shadow sits behind the letters and is drawn when the text style is Soft shadow. The card shadow sits behind the card itself; anything above 0 grows the window a little so the shadow has room outside it.");

        Slider(shadows, "Text shadow opacity", "Strength of the shadow behind the text.", 0, 100, _edit.Appearance.ShadowOpacity, "%", value =>
        {
            _edit.Appearance.ShadowOpacity = (int)Math.Round(value);
            Changed();
        });

        Slider(shadows, "Card shadow", "Strength of the soft shadow behind the card. 0 leaves the card flat.", 0, 100, _edit.Appearance.CardShadow, "%", value =>
        {
            _edit.Appearance.CardShadow = (int)Math.Round(value);
            Changed();
        });

        return page;
    }

    private StackPanel BuildDateTimePage()
    {
        string today = $"{ClockTextFormatter.FormatPersianDate(DateTime.Now, new PersianDateSettings())}  /  {ClockTextFormatter.FormatGregorianDate(DateTime.Now, new GregorianDateSettings())}";
        StackPanel page = NewPage(DateTimePage, $"Both dates come from the Windows clock. Persian dates use the Solar Hijri (Jalali) calendar. Today is {today}.");

        CardPanel time = Section(page, "Time");
        Combo(time, "Format", null, HourFormats, _edit.Clock.Use24Hour, value => value ? "24-hour — 17:05" : "12-hour — 5:05 PM", value =>
        {
            _edit.Clock.Use24Hour = value;
            Changed();
        });

        Check(time, "Show seconds", "With seconds hidden the clock redraws once a minute instead of once a second.", _edit.Clock.ShowSeconds, value =>
        {
            _edit.Clock.ShowSeconds = value;
            Changed();
        });

        Check(time, "Blink the separators", "Blinks on the second, which forces a redraw every second even without seconds shown.", _edit.Clock.ColonBlink, value =>
        {
            _edit.Clock.ColonBlink = value;
            Changed();
        });

        Combo(time, "AM / PM marker", "Only used in 12-hour mode.", Enum.GetValues<TimeDesignatorMode>(), _edit.Clock.Designator, EnumDisplay.Describe, value =>
        {
            _edit.Clock.Designator = value;
            Changed();
        });

        Combo(time, "Clock digits", null, Enum.GetValues<NumeralSystem>(), _edit.Clock.Numerals, EnumDisplay.Describe, value =>
        {
            _edit.Clock.Numerals = value;
            Changed();
        });

        CardPanel persian = Section(page, "Persian (Solar Hijri) date");
        Check(persian, "Show the Persian date", null, _edit.Dates.Persian.Visible, value =>
        {
            _edit.Dates.Persian.Visible = value;
            Changed();
        });

        Combo(persian, "Format", null, Enum.GetValues<PersianDateFormat>(), _edit.Dates.Persian.Format, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Persian.Format = value;
            Changed();
        });

        Combo(persian, "Language", "The weekday and month names are always Persian; this chooses which digits the date uses.", Enum.GetValues<NumeralSystem>(), _edit.Dates.Persian.Numerals, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Persian.Numerals = value;
            Changed();
        });

        CardPanel gregorian = Section(page, "Gregorian date");
        Check(gregorian, "Show the Gregorian date", null, _edit.Dates.Gregorian.Visible, value =>
        {
            _edit.Dates.Gregorian.Visible = value;
            Changed();
        });

        Combo(gregorian, "Format", null, Enum.GetValues<GregorianDateFormat>(), _edit.Dates.Gregorian.Format, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Gregorian.Format = value;
            Changed();
        });

        Combo(gregorian, "Language", "The weekday and month names are always English; this chooses which digits the date uses.", Enum.GetValues<NumeralSystem>(), _edit.Dates.Gregorian.Numerals, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Gregorian.Numerals = value;
            Changed();
        });

        CardPanel order = Section(page, "Order");
        Combo(order, "Line order", null, Enum.GetValues<StackOrder>(), _edit.Dates.Order, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Order = value;
            Changed();
        });

        return page;
    }

    private StackPanel BuildDisplaysPage()
    {
        StackPanel page = NewPage(DisplaysPage, "Which display the clock lives on, and where. The remembered display and position survive restarts, resolution changes and unplugging the screen.");

        List<MonitorInfo> monitors = MonitorService.GetMonitors();
        CardPanel section = Section(page, "Monitor");

        var choices = new List<MonitorChoice>
        {
            new(MonitorTarget.Automatic, null, "Remember position (recommended)"),
            new(MonitorTarget.Primary, null, "Primary display"),
        };

        choices.AddRange(monitors.Select(monitor => new MonitorChoice(MonitorTarget.Specific, monitor.DeviceName, monitor.DisplayCaption)));

        MonitorChoice selected = _edit.Monitor.Target == MonitorTarget.Specific
            ? choices.FirstOrDefault(choice => string.Equals(choice.DeviceName, _edit.Monitor.TargetDeviceName, StringComparison.OrdinalIgnoreCase)) ?? choices[0]
            : choices.FirstOrDefault(choice => choice.Target == _edit.Monitor.Target) ?? choices[0];

        Combo(section, "Place the clock on", "Automatic keeps the clock on whichever display you drag it to, even across restarts.", choices, selected, choice => choice.Caption, choice =>
        {
            _edit.Monitor.Target = choice.Target;
            if (choice.Target == MonitorTarget.Specific)
            {
                _edit.Monitor.TargetDeviceName = choice.DeviceName;
                _edit.Monitor.TargetFriendlyName = monitors.FirstOrDefault(monitor => monitor.DeviceName == choice.DeviceName)?.FriendlyName;
                _edit.Monitor.X = null;
                _edit.Monitor.Y = null;
            }

            Changed();
        });

        CardPanel detected = Section(page, "Detected displays");
        foreach (MonitorInfo monitor in monitors)
        {
            Paragraph(
                detected,
                $"{monitor.Ordinal}. {monitor.FriendlyName} — {monitor.Bounds.Width}×{monitor.Bounds.Height} at {Math.Round(monitor.Scale * 100)}% scale, " +
                $"work area {monitor.WorkArea.Left},{monitor.WorkArea.Top} → {monitor.WorkArea.Right},{monitor.WorkArea.Bottom}" +
                (string.Equals(monitor.DeviceName, _edit.Monitor.TargetDeviceName, StringComparison.OrdinalIgnoreCase) ? "  (used now)" : string.Empty));
        }

        CardPanel defaults = Section(page, "First placement");
        Paragraph(defaults, "Used for a display the clock has not been positioned on yet. The clock appears near the upper-right corner of that display.");
        Slider(defaults, "Margin from the right edge", null, 0, 400, _edit.Monitor.DefaultMarginRight, " px", value =>
        {
            _edit.Monitor.DefaultMarginRight = (int)Math.Round(value);
            Changed();
        });

        Slider(defaults, "Margin from the top edge", null, 0, 400, _edit.Monitor.DefaultMarginTop, " px", value =>
        {
            _edit.Monitor.DefaultMarginTop = (int)Math.Round(value);
            Changed();
        });

        Check(defaults, "Keep the clock fully on screen", "Stops the clock ending up outside the work area after a resolution change.", _edit.Monitor.KeepOnScreen, value =>
        {
            _edit.Monitor.KeepOnScreen = value;
            Changed();
        });

        CardPanel actions = Section(page, "Actions");
        Action(actions, "Move to the default corner", () =>
        {
            _edit.Monitor.X = null;
            _edit.Monitor.Y = null;
            Changed();
        });

        Action(actions, "Forget the saved display", () =>
        {
            _edit.Monitor.X = null;
            _edit.Monitor.Y = null;
            _edit.Monitor.Target = MonitorTarget.Automatic;
            _edit.Monitor.TargetDeviceName = null;
            _edit.Monitor.TargetFriendlyName = null;
            Changed();
            ReloadPage(DisplaysPage);
        });

        return page;
    }

    private StackPanel BuildBehaviourPage()
    {
        StackPanel page = NewPage(BehaviourPage, "Hiding the clock while a chosen application is in front is handy for fullscreen video: the clock returns as soon as you switch back.");

        CardPanel autoHide = Section(page, "Automatic hiding");
        Check(autoHide, "Hide the clock while these applications are in front", null, _edit.Window.AutoHideEnabled, value =>
        {
            _edit.Window.AutoHideEnabled = value;
            Changed();
        });

        int width = Px(250);
        var list = new ListBox
        {
            Width = width,
            Height = Px(120),
            Font = Theme.Body,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
        };

        foreach (string name in _edit.Window.HiddenForProcesses)
        {
            list.Items.Add(name);
        }

        var entry = new TextBox
        {
            Width = width - Px(86),
            Height = Px(28),
            Font = Theme.Body,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };

        var add = MakeButton("Add", 78);
        add.Height = Px(28);

        var entryRow = new Panel
        {
            BackColor = Color.Transparent,
            Width = width,
            Height = Px(30),
        };

        entry.SetBounds(0, 0, width - Px(86), Px(28));
        add.SetBounds(width - Px(78), 0, Px(78), Px(28));
        entryRow.Controls.Add(entry);
        entryRow.Controls.Add(add);

        var remove = MakeButton("Remove", 120);
        remove.Height = Px(28);

        add.Click += (_, _) =>
        {
            string name = entry.Text.Trim();
            if (name.Length == 0 || _edit.Window.HiddenForProcesses.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            _edit.Window.HiddenForProcesses.Add(name);
            list.Items.Add(name);
            entry.Clear();
            Changed();
        };

        remove.Click += (_, _) =>
        {
            if (list.SelectedItem is not string name)
            {
                return;
            }

            _edit.Window.HiddenForProcesses.RemoveAll(item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
            list.Items.Remove(name);
            Changed();
        };

        StackPanel controls = Column(width, Px(6), entryRow, list, remove);
        Row(autoHide, "Hidden for these applications", "Process name without .exe: vlc, mpv, chrome, PotPlayerMini64.", controls);

        Slider(autoHide, "Wait before showing again", "Gives a fullscreen player time to settle after you switch away.", 0, 10, _edit.Window.AutoHideDelaySeconds, " s", value =>
        {
            _edit.Window.AutoHideDelaySeconds = (int)Math.Round(value);
            Changed();
        });

        Paragraph(autoHide, "Running applications: " + string.Join(", ", RunningProcessNames().Take(14)) + "…");

        return page;
    }

    private StackPanel BuildShortcutsPage()
    {
        StackPanel page = NewPage(ShortcutsPage, "Global shortcuts work even while another application has focus. A combination Windows or another program already owns is reported rather than silently ignored.");

        CardPanel section = Section(page, "Global shortcuts");
        AddHotkey(section, "Show or hide the clock", _edit.Hotkeys.ShowHide);
        AddHotkey(section, "Turn click-through on or off", _edit.Hotkeys.ToggleClickThrough);
        AddHotkey(section, "Open settings", _edit.Hotkeys.OpenSettings);
        Paragraph(section, "Click a shortcut box and press the combination you want. Escape or Delete clears it.");
        return page;
    }

    private void AddHotkey(CardPanel card, string label, HotkeySettings hotkey)
    {
        var box = new HotkeyBox(hotkey.Enabled ? HotkeyText.Format(hotkey.Modifiers, hotkey.VirtualKey) : string.Empty)
        {
            Width = Px(190),
            Height = Px(26),
        };

        Label warning = TextBlock(string.Empty, Theme.Small, WarningColor, card.InnerWidth);
        warning.Height = MeasureTextHeight(
            "That shortcut needs Ctrl, Alt, Shift or Win together with a key.",
            card.InnerWidth,
            Theme.Small);

        box.HotkeyEntered += (modifiers, key) =>
        {
            hotkey.Modifiers = modifiers;
            hotkey.VirtualKey = key;
            hotkey.Enabled = key != 0;
            hotkey.Display = key == 0 ? null : HotkeyText.Format(modifiers, key);

            if (key != 0 && !HotkeyText.IsUsableCombination(modifiers, key))
            {
                warning.Text = "That shortcut needs Ctrl, Alt, Shift or Win together with a key.";
            }
            else if (key != 0 && !HotkeyManager.IsCombinationAvailable(modifiers, key))
            {
                warning.Text = "Windows or another application already uses that combination.";
            }
            else
            {
                warning.Text = string.Empty;
            }

            Changed();
        };

        Row(card, label, null, box);
        card.Body.Controls.Add(warning);
    }

    private StackPanel BuildStartupPage()
    {
        StackPanel page = NewPage(StartupPage, "Start the clock automatically when you sign in. No administrator rights are needed: registration uses the per-user Windows startup key, which Task Manager's Startup tab also lists.");

        CardPanel startup = Section(page, "Windows startup");

        if (_environment.RunAtLoginSupported)
        {
            bool registered = SafeGetRunAtLogin();
            Check(startup, "Start Desktop Clock when I sign in", $"Registers \"{_environment.ExecutablePath}\" for this Windows account only.", _edit.Startup.RunAtWindowsStartup, value =>
            {
                _edit.Startup.RunAtWindowsStartup = value;
                Changed();
            });

            Paragraph(startup, registered
                ? "Windows currently has Desktop Clock registered to start automatically."
                : "Windows does not currently start Desktop Clock automatically.");
        }
        else
        {
            Paragraph(startup, "Startup registration is disabled in portable mode. Put a shortcut to DesktopClock.exe in your Startup folder instead.", warning: true);
        }

        Slider(startup, "Delay after sign-in", "Lets Explorer finish loading so the clock appears without a flash.", 0, 30, _edit.Startup.StartupDelaySeconds, " s", value =>
        {
            _edit.Startup.StartupDelaySeconds = (int)Math.Round(value);
            Changed();
        });

        CardPanel mode = Section(page, "Mode and files");
        Paragraph(mode, _environment.IsPortable
            ? $"Portable mode is active. Settings, log and presets are kept in {_environment.DataDirectory}."
            : $"Standard mode. Settings, log and presets are kept in {_environment.DataDirectory}. To switch to portable mode, create an empty file named portable.txt next to the executable.");

        Action(mode, "Open settings folder", () => OpenFolder(_environment.DataDirectory));

        CardPanel transfer = Section(page, "Backup and transfer");
        Paragraph(transfer, "Export writes a readable JSON file with every setting. Import reads one back, after checking it.");
        Action(transfer, "Export settings…", ExportSettings);
        Action(transfer, "Import settings…", ImportSettings);

        return page;
    }

    private StackPanel BuildAboutPage()
    {
        StackPanel page = NewPage("Desktop Clock", "A minimal, native clock for Windows 11, made to sit on a second monitor while video plays fullscreen.");

        CardPanel version = Section(page, "Version");
        Paragraph(version, $"Version {_environment.ApplicationVersion}");
        Paragraph(version, (_environment.IsPortable ? "Portable mode. " : "Standard mode. ") + $"Settings and log: {_environment.DataDirectory}");

        CardPanel cost = Section(page, "What it costs");
        Paragraph(cost, "The clock renders into a single ARGB bitmap and repaints only when the drawn text actually changes: once a minute with seconds hidden, once a second with seconds shown, and not at all while the clock is hidden. There are no background threads, no network access and no telemetry.");

        CardPanel calendar = Section(page, "Calendar accuracy");
        Paragraph(calendar, "Persian dates use the Solar Hijri leap-year rule with its irregular 33-year cycles (the Borkowski / Jalaali algorithm). The supported range is 1799 to 2254, and the automated tests check it against reference dates on every build. It agrees with the browser's Persian calendar on every day of that range except two 22nd-23rd century years (see Known limitations, §4a).");

        CardPanel diagnostics = Section(page, "Diagnostics");
        Action(diagnostics, "Open log folder", () => OpenFolder(_environment.DataDirectory));

        Action(diagnostics, "Restore all defaults", () =>
        {
            if (MessageBox.Show(
                    this,
                    "Reset every setting to its default? Your saved appearance presets are kept.",
                    "Restore defaults",
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question) != DialogResult.OK)
            {
                return;
            }

            DefaultSettings.RestoreDefaults(_edit);
            Changed();
            ReloadPage(AboutPage);
        });

        return page;
    }

    // ------------------------------------------------------------- operations

    private void Cancel()
    {
        // Dropping the clone is the cancel: the live settings were never touched,
        // so re-applying them restores the widget's previous appearance.
        PreviewChanged?.Invoke(_live);
        Close();
    }

    private void ApplyAndKeepOpen()
    {
        SettingsCloner.CopyInto(_edit, _live);
        Applied?.Invoke(_live);
        if (_statusText is not null)
        {
            _statusText.Text = "Saved at " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + ".";
        }
    }

    private void ApplyAndClose()
    {
        SettingsCloner.CopyInto(_edit, _live);
        Applied?.Invoke(_live);
        Close();
    }

    private void ReloadPage(string? title = null) => Navigate(title ?? _selectedPage);

    private void ExportSettings()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Export settings",
            FileName = "desktopclock-settings.json",
            Filter = "JSON settings (*.json)|*.json|All files (*.*)|*.*",
            AddExtension = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _store.Export(_edit, dialog.FileName);
            if (_statusText is not null)
            {
                _statusText.Text = $"Exported to {dialog.FileName}";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error($"Export to {dialog.FileName} failed.", ex);
            MessageBox.Show(this, $"The file could not be written.\n\n{ex.Message}", "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ImportSettings()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Import settings",
            Filter = "JSON settings (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var imported = _store.Import(dialog.FileName, out string? error, out IReadOnlyList<string> notes);
        if (imported is null)
        {
            MessageBox.Show(this, $"That file is not a valid settings file.\n\n{error}", "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SettingsCloner.CopyInto(imported, _edit);
        Changed();

        string summary = notes.Count == 0
            ? "Settings imported."
            : "Settings imported with repairs:\n\n" + string.Join('\n', notes.Take(6));
        MessageBox.Show(this, summary, "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
        ReloadPage(StartupPage);
    }

    private bool SafeGetRunAtLogin()
    {
        try
        {
            return _environment.GetRunAtLogin();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _log.Warn($"Could not read the startup registration: {ex.Message}");
            return false;
        }
    }

    private void OpenFolder(string path)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            _log.Warn($"Could not open {path}: {ex.Message}");
        }
    }

    private static string[] RunningProcessNames()
    {
        string[] names;
        try
        {
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            names = System.Diagnostics.Process.GetProcesses()
                .Select(process =>
                {
                    string name = process.ProcessName;
                    process.Dispose();
                    return name;
                })
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException)
        {
            names = [];
        }

        return names;
    }

    private static string DescribeWeight(int value) => value switch
    {
        <= 350 => "Light (300)",
        <= 450 => "Regular (400)",
        <= 650 => "Semi-bold (600)",
        <= 750 => "Bold (700)",
        _ => "Extra-bold (800)",
    };

    /// <summary>Height needed to wrap a label at a given width.</summary>
    private static int MeasureTextHeight(string text, int width, Font font)
    {
        if (string.IsNullOrEmpty(text))
        {
            return font.Height + 2;
        }

        Size proposed = TextRenderer.MeasureText(
            text,
            font,
            new Size(Math.Max(16, width), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        return Math.Max(font.Height, proposed.Height) + 2;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        try
        {
            // The window frame follows the app's dark theme so it does not flash white.
            NativeMethods.SetDarkTheme(Handle, dark: true);
            NativeMethods.SetRoundedWindowCorners(Handle, rounded: true);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _log.Warn($"Could not theme the settings window frame: {ex.Message}");
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);

        try
        {
            ClosedByUser?.Invoke();
        }
        catch (Exception ex)
        {
            _log.Error("A settings window listener failed while the window was closing.", ex);
        }
    }

    private sealed record MonitorChoice(MonitorTarget Target, string? DeviceName, string Caption);

    private sealed record ComboItem<T>(T Value, string Caption);
}
