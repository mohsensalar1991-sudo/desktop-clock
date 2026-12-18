using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Input;
using DesktopClock.Core.Localization;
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

    // Title is the page's identity: ShowPage("Displays") and the tests use it.
    // CaptionKey is the text the user sees in the navigation column and as the
    // page heading, so a translated title never changes the identity.
    private static readonly (string Title, string CaptionKey, string Glyph, Func<SettingsWindow, StackPanel> Build)[] Pages =
    [
        (GeneralPage, "page.general.title", "\uE713", window => window.BuildGeneralPage()),
        (AppearancePage, "page.appearance.title", "\uE790", window => window.BuildAppearancePage()),
        (DateTimePage, "page.datetime.title", "\uE787", window => window.BuildDateTimePage()),
        (DisplaysPage, "page.displays.title", "\uE7F4", window => window.BuildDisplaysPage()),
        (BehaviourPage, "page.behaviour.title", "\uE7C4", window => window.BuildBehaviourPage()),
        (ShortcutsPage, "page.shortcuts.title", "\uE765", window => window.BuildShortcutsPage()),
        (StartupPage, "page.startup.title", "\uE7E8", window => window.BuildStartupPage()),
        (AboutPage, "page.about.title", "\uE946", window => window.BuildAboutPage()),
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
    private Language _language = Language.English;

    private TableLayoutPanel? _root;
    private Panel? _navHost;
    private StackPanel? _navStack;
    private Panel? _pageHost;
    private Panel? _footer;
    private StackPanel? _page;
    private Label? _statusText;
    private ComboBox? _languageCombo;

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
        _language = _ui.UiLanguage ?? Language.English;

        _dpi = ReadDpi();
        _scale = DpiScale(_dpi);

        SuspendLayout();

        Text = T("settings.title");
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

    /// <summary>
    /// Raised once when the interface language was switched, so the host can
    /// relabel the tray and the clock's menu. The window itself is already
    /// rebuilt in the new language when this fires.
    /// </summary>
    public event Action<Language>? LanguageChanged;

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

    /// <summary>A visible string of the interface in the language it is shown in.</summary>
    private string T(string key) => Strings.Get(_language, key);

    /// <summary>A visible string of the interface with its <c>{0}</c> arguments filled in.</summary>
    private string F(string key, params object[] arguments) => Strings.Format(_language, key, arguments);

    /// <summary>True when the interface reads right to left (Persian).</summary>
    private bool Rtl => _language == Language.Persian;

    /// <summary>The text the user sees for a page: its heading and its navigation button.</summary>
    private string PageCaption(string title)
    {
        foreach (var page in Pages)
        {
            if (string.Equals(page.Title, title, StringComparison.Ordinal))
            {
                return T(page.CaptionKey);
            }
        }

        return title;
    }

    /// <summary>The language the window, the tray and the clock's menu are shown in.</summary>
    internal Language CurrentLanguage => _language;

    /// <summary>The interface language combo box, for the tests.</summary>
    internal ComboBox? LanguageCombo => _languageCombo;

    /// <summary>
    /// The caption of a language option: each language is named in its own
    /// script in both interface languages, so it can be found whichever one
    /// is showing.
    /// </summary>
    private string LanguageCaption(Language language) =>
        language == Language.Persian ? T("language.persian") : T("language.english");

    /// <summary>
    /// Switches the whole interface to <paramref name="language"/>: saves the
    /// choice in settings.ui.json and rebuilds the window from the same edit
    /// clone, so unsaved edits, the selected page and the window size survive.
    /// The clock's settings are not touched and no preview is raised; Cancel
    /// does not undo the choice.
    /// </summary>
    private void ApplyLanguage(Language language)
    {
        if (language == _language)
        {
            return;
        }

        _language = language;
        _ui.UiLanguage = language;
        if (!_uiState.Save(_ui))
        {
            _log.Warn("The interface language could not be saved; it is in memory only.");
        }

        // The rebuild below restores the shell, navigation, page and footer;
        // the caption bar is the window's own and is set here.
        Text = T("settings.title");

        SuspendLayout();
        BuildWindow();
        ResumeLayout(performLayout: true);
        Relayout();

        LanguageChanged?.Invoke(language);
    }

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
        // The reading direction belongs to the language: Persian right to
        // left, English left to right. The geometry is placed explicitly in
        // each layout below; RightToLeftLayout stays false so WinForms does
        // not mirror anything a second time.
        RightToLeft = Rtl ? RightToLeft.Yes : RightToLeft.No;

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
        _languageCombo = null;

        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Theme.Page,
            Margin = new Padding(0),
            Padding = new Padding(0),

            // The columns are placed explicitly below for each direction; the
            // table itself stays left-to-right so WinForms does not mirror
            // them a second time.
            RightToLeft = RightToLeft.No,
        };

        // Persian puts the navigation column on the right and the page on the
        // left; English keeps the navigation on the left.
        if (Rtl)
        {
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(NavWidth)));
        }
        else
        {
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(NavWidth)));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        }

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
            RightToLeft = Rtl ? RightToLeft.Yes : RightToLeft.No,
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
            RightToLeft = Rtl ? RightToLeft.Yes : RightToLeft.No,
        };

        _pageHost.Resize += (_, _) => LayoutPage();

        _footer = BuildFooter();

        _root.Controls.Add(_navHost, Rtl ? 1 : 0, 0);
        _root.Controls.Add(_pageHost, Rtl ? 0 : 1, 0);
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
        _languageCombo = null;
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
        page.Controls.Add(TextBlock(T("build.failed.title"), Theme.Heading, Theme.Text, width));
        page.Controls.Add(TextBlock(
            F("build.failed.text", ex.Message),
            Theme.Small,
            WarningColor,
            width));

        var close = MakeButton(T("build.failed.close"), 92, primary: true);
        close.Click += (_, _) => Close();

        var buttonRow = new Panel { BackColor = Color.Transparent, Width = width, Height = close.Height + Px(4) };
        close.SetBounds(Rtl ? Math.Max(0, width - close.Width) : 0, 0, close.Width, close.Height);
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
            RightToLeft = Rtl ? RightToLeft.Yes : RightToLeft.No,
        };

        _statusText = new Label
        {
            Text = T("footer.status"),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Muted,
            Font = Theme.Small,
            BackColor = Color.Transparent,
        };

        var cancel = MakeButton(T("footer.cancel"), 92);
        cancel.Click += (_, _) => Cancel();

        var apply = MakeButton(T("footer.apply"), 92);
        apply.Click += (_, _) => ApplyAndKeepOpen();

        var ok = MakeButton(T("footer.ok"), 92, primary: true);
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

        int height = _footer.ClientSize.Height > 0 ? _footer.ClientSize.Height : Px(FooterHeight);
        int width = _footer.ClientSize.Width > 0
            ? _footer.ClientSize.Width
            : ClientSize.Width > 0 ? ClientSize.Width : Px(SettingsWindowMetrics.DesiredWidth);

        // English packs the buttons from the right edge (OK rightmost); Persian
        // packs them from the left edge (OK leftmost) with the status text on
        // the right. The status label keeps its mirrored alignment, so its
        // text sits at the outer edge in both directions.
        int buttonHeight = Px(SettingsLayoutMetrics.FooterButtonHeight);
        int[] widths = [.. _footerButtons.Select(button => button.Width)];
        SettingsLayoutMetrics.FooterPlacement placement = SettingsLayoutMetrics.Footer(_dpi, width, widths, Rtl);

        for (int index = 0; index < _footerButtons.Count; index++)
        {
            _footerButtons[index].SetBounds(
                placement.ButtonX[index],
                (height - buttonHeight) / 2,
                widths[index],
                buttonHeight);
        }

        _statusText.SetBounds(placement.StatusX, 0, placement.StatusWidth, height);
    }

    private void BuildNavigation()
    {
        if (_navStack is null)
        {
            return;
        }

        _navStack.Controls.Clear();
        _navButtons.Clear();

        foreach (var (title, captionKey, glyph, _) in Pages)
        {
            var button = new NavButton(
                glyph,
                T(captionKey),
                title,
                Rtl,
                Rtl ? Pad(0, 0, 14, 0) : Pad(14, 0, 0, 0))
            {
                Width = Px(NavButtonWidth),
                Height = Px(NavButtonHeight),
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

        for (int position = 0; position < _navButtons.Count; position++)
        {
            _navButtons[position].Selected = position == index;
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
        StackPanel page = NewPage(PageCaption(title), T("page.error.description"));
        CardPanel card = Section(page, T("section.error"));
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

    /// <summary>A caption and hint on one side and one control on the other.</summary>
    private void Row(CardPanel card, string label, string? hint, Control control)
    {
        int inner = Math.Max(Px(SettingsLayoutMetrics.MinRowWidth), card.InnerWidth);
        SettingsLayoutMetrics.RowPlacement placement = SettingsLayoutMetrics.Row(_dpi, card.InnerWidth, control.Width, Rtl);
        int labelWidth = placement.LabelWidth;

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

        // English: the label block on the left, the control on the right.
        // Persian: the control on the left, the label block on the right.
        labels.SetBounds(placement.LabelX, 0, labelWidth, labels.ContentHeight);
        labels.ArrangeChildren();

        control.SetBounds(placement.ControlX, 0, placement.ControlWidth, controlHeight);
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
        SettingsLayoutMetrics.CheckHintPlacement hintPlacement = SettingsLayoutMetrics.CheckHint(_dpi, width, Rtl);
        int hintHeight = string.IsNullOrEmpty(hint) ? 0 : MeasureTextHeight(hint, hintPlacement.Width, Theme.Small);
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
            // Inset 22 px from the left in English and from the right in
            // Persian, so the hint lines up with the check box's text.
            Label hintLabel = TextBlock(hint!, Theme.Small, Theme.Muted, hintPlacement.Width);
            hintLabel.SetBounds(hintPlacement.X, checkHeight + Px(2), hintPlacement.Width, hintHeight);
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
        var slider = new ValueSlider(min, max, value, suffix, onChange, integral: true, dpi: _dpi, rtl: Rtl);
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
        int widest = 0;
        foreach (T item in list)
        {
            string text = caption(item);
            combo.Items.Add(new ComboItem<T>(item, text));
            widest = Math.Max(widest, TextRenderer.MeasureText(text, combo.Font).Width);
        }

        // The drop-down is wide enough for the widest caption in the current
        // language and font, so a longer Persian caption is never cut off.
        combo.DropDownWidth = SettingsLayoutMetrics.DropDownWidth(combo.Width, widest, Px(SettingsLayoutMetrics.ComboDropDownExtra));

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
        var swatch = new ColorSwatchButton(hex, Rtl)
        {
            Width = Px(150),
            Height = Px(28),
            Padding = Rtl ? Pad(0, 0, 28, 0) : Pad(28, 0, 0, 0),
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
        int widest = 0;
        foreach (string family in families)
        {
            widest = Math.Max(widest, TextRenderer.MeasureText(family, combo.Font).Width);
        }

        combo.DropDownWidth = SettingsLayoutMetrics.DropDownWidth(combo.Width, widest, Px(SettingsLayoutMetrics.ComboDropDownExtra));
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

        button.SetBounds(Rtl ? Math.Max(0, row.Width - button.Width) : 0, 0, button.Width, button.Height);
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
        StackPanel page = NewPage(T("page.general.title"), T("page.general.description"));

        CardPanel userInterface = Section(page, T("section.interface"));
        _languageCombo = Combo(
            userInterface,
            T("general.interfaceLanguage"),
            T("general.interfaceLanguage.hint"),
            Enum.GetValues<Language>(),
            _language,
            LanguageCaption,
            language =>
            {
                if (language == _language)
                {
                    return;
                }

                // Rebuilt on the next message so the combo box is not disposed
                // inside its own SelectedIndexChanged.
                if (IsHandleCreated)
                {
                    BeginInvoke(new Action(() => ApplyLanguage(language)));
                }
                else
                {
                    ApplyLanguage(language);
                }
            });

        CardPanel clock = Section(page, T("section.clock"));
        Check(clock, T("general.showClock"), null, _edit.Clock.ShowClock, value =>
        {
            _edit.Clock.ShowClock = value;
            Changed();
        });

        CardPanel window = Section(page, T("section.window"));
        Check(window, T("general.alwaysOnTop"), T("general.alwaysOnTop.hint"), _edit.Window.AlwaysOnTop, value =>
        {
            _edit.Window.AlwaysOnTop = value;
            Changed();
        });

        Check(window, T("general.raiseOverFullscreen"), T("general.raiseOverFullscreen.hint"), _edit.Startup.RaiseOverFullscreen, value =>
        {
            _edit.Startup.RaiseOverFullscreen = value;
            Changed();
        });

        Check(window, T("general.clickThrough"), T("general.clickThrough.hint"), _edit.Window.ClickThrough, value =>
        {
            _edit.Window.ClickThrough = value;
            Changed();
        });

        Check(window, T("general.lockPosition"), T("general.lockPosition.hint"), _edit.Window.PositionLocked, value =>
        {
            _edit.Window.PositionLocked = value;
            Changed();
        });

        CardPanel position = Section(page, T("section.position"));
        Paragraph(
            position,
            F(
                "general.position.remembered",
                _edit.Monitor.X?.ToString(CultureInfo.InvariantCulture) ?? T("general.position.automatic"),
                _edit.Monitor.Y?.ToString(CultureInfo.InvariantCulture) ?? T("general.position.automatic"),
                _edit.Monitor.TargetFriendlyName ?? T("general.position.lastDisplay")));

        Action(position, T("general.showClockNow"), () => RevealClockRequested?.Invoke());

        return page;
    }

    private StackPanel BuildAppearancePage()
    {
        StackPanel page = NewPage(T("page.appearance.title"), T("page.appearance.description"));

        CardPanel presets = Section(page, T("section.preset"));
        Combo(
            presets,
            T("appearance.preset"),
            T("appearance.preset.hint"),
            _edit.Presets.Select(preset => preset.Name),
            _edit.ActivePreset ?? DefaultSettings.ClassicPresetName,
            PresetCaption,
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

        CardPanel background = Section(page, T("section.background"));
        Combo(background, T("background.mode"), T("background.mode.hint"), Enum.GetValues<BackgroundMode>(), _edit.Appearance.BackgroundMode, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Appearance.BackgroundMode = value;
            Changed();
        });

        ColorRow(background, T("background.colour"), null, _edit.Appearance.BackgroundColor, value =>
        {
            _edit.Appearance.BackgroundColor = value;
            Changed();
        });

        Slider(background, T("background.opacity"), T("background.opacity.hint"), 0, 100, _edit.Appearance.BackgroundOpacity, "%", value =>
        {
            _edit.Appearance.BackgroundOpacity = (int)Math.Round(value);
            Changed();
        });

        Slider(background, T("background.windowOpacity"), T("background.windowOpacity.hint"), 20, 100, _edit.Appearance.WindowOpacity, "%", value =>
        {
            _edit.Appearance.WindowOpacity = (int)Math.Round(value);
            Changed();
        });

        Check(background, T("background.fixedSize"), T("background.fixedSize.hint"), _edit.Appearance.FixedSize, value =>
        {
            _edit.Appearance.FixedSize = value;
            Changed();
        });

        CardPanel typography = Section(page, T("section.typography"));
        FontRow(typography, T("typography.clockFont"), null, _edit.Clock.FontFamily, value =>
        {
            _edit.Clock.FontFamily = value;
            Changed();
        });

        Slider(typography, T("typography.clockSize"), null, 16, 240, _edit.Clock.FontSize, " px", value =>
        {
            _edit.Clock.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, T("typography.clockWeight"), null, FontWeights, _edit.Clock.FontWeight, DescribeWeight, value =>
        {
            _edit.Clock.FontWeight = value;
            Changed();
        });

        ColorRow(typography, T("typography.clockColour"), null, _edit.Clock.Color, value =>
        {
            _edit.Clock.Color = value;
            Changed();
        });

        Combo(typography, T("typography.clockAlignment"), T("typography.clockAlignment.hint"), Enum.GetValues<ClockTextAlignment>(), _edit.Clock.Alignment, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Clock.Alignment = value;
            Changed();
        });

        FontRow(typography, T("typography.persianFont"), null, _edit.Dates.Persian.FontFamily, value =>
        {
            _edit.Dates.Persian.FontFamily = value;
            Changed();
        });

        Slider(typography, T("typography.persianSize"), null, 8, 80, _edit.Dates.Persian.FontSize, " px", value =>
        {
            _edit.Dates.Persian.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, T("typography.persianWeight"), null, FontWeights, _edit.Dates.Persian.FontWeight, DescribeWeight, value =>
        {
            _edit.Dates.Persian.FontWeight = value;
            Changed();
        });

        ColorRow(typography, T("typography.persianColour"), null, _edit.Dates.Persian.Color, value =>
        {
            _edit.Dates.Persian.Color = value;
            Changed();
        });

        FontRow(typography, T("typography.gregorianFont"), null, _edit.Dates.Gregorian.FontFamily, value =>
        {
            _edit.Dates.Gregorian.FontFamily = value;
            Changed();
        });

        Slider(typography, T("typography.gregorianSize"), null, 8, 80, _edit.Dates.Gregorian.FontSize, " px", value =>
        {
            _edit.Dates.Gregorian.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, T("typography.gregorianWeight"), null, FontWeights, _edit.Dates.Gregorian.FontWeight, DescribeWeight, value =>
        {
            _edit.Dates.Gregorian.FontWeight = value;
            Changed();
        });

        ColorRow(typography, T("typography.gregorianColour"), null, _edit.Dates.Gregorian.Color, value =>
        {
            _edit.Dates.Gregorian.Color = value;
            Changed();
        });

        CardPanel layout = Section(page, T("section.layout"));
        Slider(layout, T("layout.padding"), T("layout.padding.hint"), 0, 120, _edit.Appearance.Padding, " px", value =>
        {
            _edit.Appearance.Padding = (int)Math.Round(value);
            Changed();
        });

        Slider(layout, T("layout.lineSpacing"), T("layout.lineSpacing.hint"), 0, 60, _edit.Appearance.LineGap, " px", value =>
        {
            _edit.Appearance.LineGap = Math.Round(value);
            Changed();
        });

        Slider(layout, T("layout.cornerRadius"), T("layout.cornerRadius.hint"), 0, 80, _edit.Appearance.CornerRadius, " px", value =>
        {
            _edit.Appearance.CornerRadius = (int)Math.Round(value);
            Changed();
        });

        Check(layout, T("layout.showBorder"), null, _edit.Appearance.ShowBorder, value =>
        {
            _edit.Appearance.ShowBorder = value;
            Changed();
        });

        ColorRow(layout, T("layout.borderColour"), null, _edit.Appearance.BorderColor, value =>
        {
            _edit.Appearance.BorderColor = value;
            Changed();
        });

        Combo(layout, T("layout.textStyle"), T("layout.textStyle.hint"), Enum.GetValues<TextStyle>(), _edit.Appearance.TextStyle, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Appearance.TextStyle = value;
            Changed();
        });

        CardPanel shadows = Section(page, T("section.shadows"));
        Paragraph(shadows, T("shadows.paragraph"));

        Slider(shadows, T("shadows.textOpacity"), T("shadows.textOpacity.hint"), 0, 100, _edit.Appearance.ShadowOpacity, "%", value =>
        {
            _edit.Appearance.ShadowOpacity = (int)Math.Round(value);
            Changed();
        });

        Slider(shadows, T("shadows.card"), T("shadows.card.hint"), 0, 100, _edit.Appearance.CardShadow, "%", value =>
        {
            _edit.Appearance.CardShadow = (int)Math.Round(value);
            Changed();
        });

        return page;
    }

    private StackPanel BuildDateTimePage()
    {
        string today = $"{ClockTextFormatter.FormatPersianDate(DateTime.Now, new PersianDateSettings())}  /  {ClockTextFormatter.FormatGregorianDate(DateTime.Now, new GregorianDateSettings())}";
        StackPanel page = NewPage(T("page.datetime.title"), F("page.datetime.description", today));

        CardPanel time = Section(page, T("section.time"));
        Combo(time, T("datetime.format"), null, HourFormats, _edit.Clock.Use24Hour, value => value ? T("datetime.format.hour24") : T("datetime.format.hour12"), value =>
        {
            _edit.Clock.Use24Hour = value;
            Changed();
        });

        Check(time, T("datetime.showSeconds"), T("datetime.showSeconds.hint"), _edit.Clock.ShowSeconds, value =>
        {
            _edit.Clock.ShowSeconds = value;
            Changed();
        });

        Check(time, T("datetime.colonBlink"), T("datetime.colonBlink.hint"), _edit.Clock.ColonBlink, value =>
        {
            _edit.Clock.ColonBlink = value;
            Changed();
        });

        Combo(time, T("datetime.designator"), T("datetime.designator.hint"), Enum.GetValues<TimeDesignatorMode>(), _edit.Clock.Designator, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Clock.Designator = value;
            Changed();
        });

        Combo(time, T("datetime.clockDigits"), null, Enum.GetValues<NumeralSystem>(), _edit.Clock.Numerals, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Clock.Numerals = value;
            Changed();
        });

        CardPanel persian = Section(page, T("section.persianDate"));
        Check(persian, T("persian.show"), null, _edit.Dates.Persian.Visible, value =>
        {
            _edit.Dates.Persian.Visible = value;
            Changed();
        });

        Combo(persian, T("persian.format"), null, Enum.GetValues<PersianDateFormat>(), _edit.Dates.Persian.Format, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Dates.Persian.Format = value;
            Changed();
        });

        Combo(persian, T("persian.language"), T("persian.language.hint"), Enum.GetValues<NumeralSystem>(), _edit.Dates.Persian.Numerals, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Dates.Persian.Numerals = value;
            Changed();
        });

        CardPanel gregorian = Section(page, T("section.gregorianDate"));
        Check(gregorian, T("gregorian.show"), null, _edit.Dates.Gregorian.Visible, value =>
        {
            _edit.Dates.Gregorian.Visible = value;
            Changed();
        });

        Combo(gregorian, T("gregorian.format"), null, Enum.GetValues<GregorianDateFormat>(), _edit.Dates.Gregorian.Format, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Dates.Gregorian.Format = value;
            Changed();
        });

        Combo(gregorian, T("gregorian.language"), T("gregorian.language.hint"), Enum.GetValues<NumeralSystem>(), _edit.Dates.Gregorian.Numerals, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Dates.Gregorian.Numerals = value;
            Changed();
        });

        CardPanel order = Section(page, T("section.order"));
        Combo(order, T("datetime.order"), null, Enum.GetValues<StackOrder>(), _edit.Dates.Order, value => EnumDisplay.Describe(value, _language), value =>
        {
            _edit.Dates.Order = value;
            Changed();
        });

        return page;
    }

    private StackPanel BuildDisplaysPage()
    {
        StackPanel page = NewPage(T("page.displays.title"), T("page.displays.description"));

        List<MonitorInfo> monitors = MonitorService.GetMonitors();
        CardPanel section = Section(page, T("section.monitor"));

        var choices = new List<MonitorChoice>
        {
            new(MonitorTarget.Automatic, null, T("displays.choice.automatic")),
            new(MonitorTarget.Primary, null, T("displays.choice.primary")),
        };

        choices.AddRange(monitors.Select(monitor => new MonitorChoice(MonitorTarget.Specific, monitor.DeviceName, monitor.DisplayCaption)));

        MonitorChoice selected = _edit.Monitor.Target == MonitorTarget.Specific
            ? choices.FirstOrDefault(choice => string.Equals(choice.DeviceName, _edit.Monitor.TargetDeviceName, StringComparison.OrdinalIgnoreCase)) ?? choices[0]
            : choices.FirstOrDefault(choice => choice.Target == _edit.Monitor.Target) ?? choices[0];

        Combo(section, T("displays.placeOn"), T("displays.placeOn.hint"), choices, selected, choice => choice.Caption, choice =>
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

        CardPanel detected = Section(page, T("section.detectedDisplays"));
        foreach (MonitorInfo monitor in monitors)
        {
            Paragraph(
                detected,
                F(
                    "displays.detected",
                    monitor.Ordinal,
                    monitor.FriendlyName,
                    monitor.Bounds.Width,
                    monitor.Bounds.Height,
                    Math.Round(monitor.Scale * 100),
                    monitor.WorkArea.Left,
                    monitor.WorkArea.Top,
                    monitor.WorkArea.Right,
                    monitor.WorkArea.Bottom)
                + (string.Equals(monitor.DeviceName, _edit.Monitor.TargetDeviceName, StringComparison.OrdinalIgnoreCase)
                    ? "  " + T("displays.usedNow")
                    : string.Empty));
        }

        CardPanel defaults = Section(page, T("section.firstPlacement"));
        Paragraph(defaults, T("displays.firstPlacement.paragraph"));
        Slider(defaults, T("displays.marginRight"), null, 0, 400, _edit.Monitor.DefaultMarginRight, " px", value =>
        {
            _edit.Monitor.DefaultMarginRight = (int)Math.Round(value);
            Changed();
        });

        Slider(defaults, T("displays.marginTop"), null, 0, 400, _edit.Monitor.DefaultMarginTop, " px", value =>
        {
            _edit.Monitor.DefaultMarginTop = (int)Math.Round(value);
            Changed();
        });

        Check(defaults, T("displays.keepOnScreen"), T("displays.keepOnScreen.hint"), _edit.Monitor.KeepOnScreen, value =>
        {
            _edit.Monitor.KeepOnScreen = value;
            Changed();
        });

        CardPanel actions = Section(page, T("section.actions"));
        Action(actions, T("displays.moveDefault"), () =>
        {
            _edit.Monitor.X = null;
            _edit.Monitor.Y = null;
            Changed();
        });

        Action(actions, T("displays.forgetSaved"), () =>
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
        StackPanel page = NewPage(T("page.behaviour.title"), T("page.behaviour.description"));

        CardPanel autoHide = Section(page, T("section.autoHide"));
        Check(autoHide, T("behaviour.autoHide"), null, _edit.Window.AutoHideEnabled, value =>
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

        var add = MakeButton(T("behaviour.add"), 78);
        add.Height = Px(28);

        var entryRow = new Panel
        {
            BackColor = Color.Transparent,
            Width = width,
            Height = Px(30),
        };

        if (Rtl)
        {
            // Persian: the Add button on the left, the process name box on the right.
            add.SetBounds(0, 0, Px(78), Px(28));
            entry.SetBounds(Px(86), 0, width - Px(86), Px(28));
        }
        else
        {
            entry.SetBounds(0, 0, width - Px(86), Px(28));
            add.SetBounds(width - Px(78), 0, Px(78), Px(28));
        }

        entryRow.Controls.Add(entry);
        entryRow.Controls.Add(add);

        var remove = MakeButton(T("behaviour.remove"), 120);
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
        Row(autoHide, T("behaviour.hiddenFor"), T("behaviour.hiddenFor.hint"), controls);

        Slider(autoHide, T("behaviour.wait"), T("behaviour.wait.hint"), 0, 10, _edit.Window.AutoHideDelaySeconds, " s", value =>
        {
            _edit.Window.AutoHideDelaySeconds = (int)Math.Round(value);
            Changed();
        });

        Paragraph(autoHide, F("behaviour.running", string.Join(", ", RunningProcessNames().Take(14))));

        return page;
    }

    private StackPanel BuildShortcutsPage()
    {
        StackPanel page = NewPage(T("page.shortcuts.title"), T("page.shortcuts.description"));

        CardPanel section = Section(page, T("section.globalShortcuts"));
        AddHotkey(section, T("shortcuts.showHide"), _edit.Hotkeys.ShowHide);
        AddHotkey(section, T("shortcuts.toggleClickThrough"), _edit.Hotkeys.ToggleClickThrough);
        AddHotkey(section, T("shortcuts.openSettings"), _edit.Hotkeys.OpenSettings);
        Paragraph(section, T("shortcuts.hint"));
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

        // Tall enough for either warning in this language: both appear in the
        // same label, and a longer translation must not be clipped.
        string modifierWarning = T("shortcuts.warning.modifier");
        warning.Height = Math.Max(
            MeasureTextHeight(modifierWarning, card.InnerWidth, Theme.Small),
            MeasureTextHeight(T("shortcuts.warning.taken"), card.InnerWidth, Theme.Small));

        box.HotkeyEntered += (modifiers, key) =>
        {
            hotkey.Modifiers = modifiers;
            hotkey.VirtualKey = key;
            hotkey.Enabled = key != 0;
            hotkey.Display = key == 0 ? null : HotkeyText.Format(modifiers, key);

            if (key != 0 && !HotkeyText.IsUsableCombination(modifiers, key))
            {
                warning.Text = modifierWarning;
            }
            else if (key != 0 && !HotkeyManager.IsCombinationAvailable(modifiers, key))
            {
                warning.Text = T("shortcuts.warning.taken");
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
        StackPanel page = NewPage(T("page.startup.title"), T("page.startup.description"));

        CardPanel startup = Section(page, T("section.windowsStartup"));

        if (_environment.RunAtLoginSupported)
        {
            bool registered = SafeGetRunAtLogin();
            Check(startup, T("startup.runAtLogin"), F("startup.runAtLogin.hint", _environment.ExecutablePath), _edit.Startup.RunAtWindowsStartup, value =>
            {
                _edit.Startup.RunAtWindowsStartup = value;
                Changed();
            });

            Paragraph(startup, registered ? T("startup.registered") : T("startup.notRegistered"));
        }
        else
        {
            Paragraph(startup, T("startup.portable"), warning: true);
        }

        Slider(startup, T("startup.delay"), T("startup.delay.hint"), 0, 30, _edit.Startup.StartupDelaySeconds, " s", value =>
        {
            _edit.Startup.StartupDelaySeconds = (int)Math.Round(value);
            Changed();
        });

        CardPanel mode = Section(page, T("section.modeAndFiles"));
        Paragraph(mode, _environment.IsPortable
            ? F("startup.mode.portable", _environment.DataDirectory)
            : F("startup.mode.standard", _environment.DataDirectory));

        Action(mode, T("startup.openFolder"), () => OpenFolder(_environment.DataDirectory));

        CardPanel transfer = Section(page, T("section.backupAndTransfer"));
        Paragraph(transfer, T("startup.transfer.paragraph"));
        Action(transfer, T("startup.export"), ExportSettings);
        Action(transfer, T("startup.import"), ImportSettings);

        return page;
    }

    private StackPanel BuildAboutPage()
    {
        StackPanel page = NewPage(T("page.about.title"), T("page.about.description"));

        CardPanel version = Section(page, T("section.version"));
        Paragraph(version, F("about.version", _environment.ApplicationVersion));
        Paragraph(
            version,
            (_environment.IsPortable ? T("about.mode.portable") : T("about.mode.standard"))
            + F("about.settingsAt", _environment.DataDirectory));

        CardPanel cost = Section(page, T("section.cost"));
        Paragraph(cost, T("about.cost"));

        CardPanel calendar = Section(page, T("section.calendarAccuracy"));
        Paragraph(calendar, T("about.calendar"));

        CardPanel diagnostics = Section(page, T("section.diagnostics"));
        Action(diagnostics, T("about.openLog"), () => OpenFolder(_environment.DataDirectory));

        Action(diagnostics, T("about.restore"), () =>
        {
            if (MessageBox.Show(
                    this,
                    T("about.restore.confirm"),
                    T("about.restore.title"),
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
            _statusText.Text = F("footer.saved", DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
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
            Title = T("dialog.export.title"),
            FileName = T("dialog.export.fileName"),
            Filter = T("dialog.export.filter"),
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
                _statusText.Text = F("footer.exported", dialog.FileName);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error($"Export to {dialog.FileName} failed.", ex);
            MessageBox.Show(this, F("dialog.export.failed", ex.Message), T("dialog.export.failed.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ImportSettings()
    {
        using var dialog = new OpenFileDialog
        {
            Title = T("dialog.import.title"),
            Filter = T("dialog.import.filter"),
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var imported = _store.Import(dialog.FileName, out string? error, out IReadOnlyList<string> notes);
        if (imported is null)
        {
            MessageBox.Show(this, F("dialog.import.invalid", error ?? string.Empty), T("dialog.import.failed.title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SettingsCloner.CopyInto(imported, _edit);
        Changed();

        string summary = notes.Count == 0
            ? T("dialog.import.done")
            : F("dialog.import.repairs", string.Join('\n', notes.Take(6)));
        MessageBox.Show(this, summary, T("dialog.import.summary"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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

    private string DescribeWeight(int value) => value switch
    {
        <= 350 => T("weight.light"),
        <= 450 => T("weight.regular"),
        <= 650 => T("weight.semiBold"),
        <= 750 => T("weight.bold"),
        _ => T("weight.extraBold"),
    };

    /// <summary>
    /// A preset's name as the user sees it: the three built-in presets are
    /// translated, and a name someone chose stays as it was written.
    /// </summary>
    private string PresetCaption(string name) => name switch
    {
        DefaultSettings.MinimalPresetName => T("preset.minimal"),
        DefaultSettings.ClassicPresetName => T("preset.classic"),
        DefaultSettings.CinemaPresetName => T("preset.cinema"),
        _ => name,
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
