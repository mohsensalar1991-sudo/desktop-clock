using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using WinTimer = System.Windows.Forms.Timer;

namespace DesktopClock.App.Widget;

/// <summary>
/// The desktop clock itself: a layered, borderless, per-monitor DPI aware window
/// that shows the time and dates and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// The window is created with <c>CreateParams</c> so it never appears in the
/// taskbar or Alt+Tab, and it never activates: clicking the clock must not take
/// keyboard focus from the video the user is watching. Painting does not go
/// through WM_PAINT at all — each frame is rendered into a 32bpp ARGB bitmap and
/// handed to <c>UpdateLayeredWindow</c>, which is what provides true per-pixel
/// transparency and a genuinely semi-transparent rounded card.
/// </para>
/// <para>
/// The ticker is one-shot and re-armed to the next boundary the display can
/// actually change at: once a second with seconds shown, once a minute without.
/// Nothing polls, and an unchanged frame is not re-rendered.
/// </para>
/// </remarks>
public sealed class WidgetForm : Form
{
    private readonly ClockRenderer _renderer;
    private readonly ILog _log;
    private Language _language;
    private readonly WindowManager _window;
    private readonly WinTimer _ticker;
    private readonly WinTimer _topmostKeeper;
    private readonly WinTimer _persistPositionTimer;
    private readonly WinTimer _displayChangeSettleTimer;
    private readonly int _showMessage;

    private AppSettings _settings;
    private WidgetFrame? _frame;
    private Bitmap? _surface;
    private string _lastSignature = string.Empty;
    private float _scale = 1f;
    private bool _dragging;
    private bool _dragMoved;
    private Point _dragOffset;
    private bool _shown;
    private bool _hiddenByUser;
    private bool _hiddenForApplication;
    private bool _rendering;
    private ContextMenuStrip? _contextMenu;
    private ToolStripMenuItem? _menuSettingsItem;
    private ToolStripMenuItem? _menuToggleItem;
    private ToolStripMenuItem? _menuLockItem;
    private ToolStripMenuItem? _menuTopmostItem;
    private ToolStripMenuItem? _menuClickThroughItem;
    private ToolStripMenuItem? _menuExitItem;
    private int _topmostIntervalMs = 1000;
    private int _quietTopmostTicks;
    private int? _preferredX;
    private int? _preferredY;
    private bool _onFallbackMonitor;
    private bool _followWidgetBounds;
    private bool _missingMonitorLogged;
    private bool _topmost;

    public WidgetForm(AppSettings settings, ClockRenderer renderer, ILog log, Language language = Language.English)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(renderer);

        _settings = settings;
        _renderer = renderer;
        _log = log ?? NullLog.Instance;
        _language = language;

        // Registered (not a fixed WM_APP + n) so a second launch of another build
        // of this program cannot accidentally match, and so two portable copies
        // do not talk to each other's windows.
        _showMessage = (int)InstanceChannel.RegisterShowMessage();

        SetStyle(ControlStyles.Opaque, true);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowIcon = false;
        // Deliberately not localized: this caption is the window's identity for
        // the single-instance hand-over (InstanceChannel finds the window by
        // it), and the window has no caption bar to show it in.
        Text = AppEnvironment.WidgetWindowTitle;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;

        _window = new WindowManager(Handle);

        _ticker = new WinTimer { Interval = 1000 };
        _ticker.Tick += OnTick;

        // Another topmost window (a player entering fullscreen, an overlay) can be
        // placed above ours. Re-asserting the topmost band every few seconds is the
        // cheapest reliable countermeasure: one SetWindowPos, no focus change.
        _topmostKeeper = new WinTimer { Interval = 4000 };
        _topmostKeeper.Tick += OnKeepTopmost;

        _persistPositionTimer = new WinTimer { Interval = 700 };
        _persistPositionTimer.Tick += OnPersistPositionTick;

        _displayChangeSettleTimer = new WinTimer { Interval = 400 };
        _displayChangeSettleTimer.Tick += OnDisplaySettled;
    }

    /// <summary>Raised when the user asks for the settings window.</summary>
    public event Action? SettingsRequested;

    /// <summary>Raised when the user asks to quit.</summary>
    public event Action? ExitRequested;

    /// <summary>Raised when a state that must be persisted immediately changed.</summary>
    public event Action? StateChanged;

    /// <summary>The monitor the widget is currently on.</summary>
    public MonitorInfo? CurrentMonitor { get; private set; }

    /// <summary>Physical pixel bounds of the clock on the virtual desktop.</summary>
    public Rectangle WidgetBounds { get; private set; }

    /// <summary>True when the clock is on screen (not hidden by the user or by auto-hide).</summary>
    public bool IsWidgetVisible => _shown && !_hiddenByUser && !_hiddenForApplication;

    /// <summary>True when the user chose to hide the clock.</summary>
    public bool IsHiddenByUser => _hiddenByUser;

    /// <summary>Creates the native window without showing it.</summary>
    public void EnsureHandle() => _ = Handle;

    /// <summary>Adopts a new settings object (after Apply or Cancel in the settings window).</summary>
    public void ApplySettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _window.ApplyWidgetStyles(noActivate: true);
        _window.ApplyWindowCorners(rounded: settings.Appearance.CornerRadius > 2);
        _topmost = settings.Window.AlwaysOnTop;
        _window.SetTopmost(settings.Window.AlwaysOnTop);
        ApplyClickThrough();
        RequestRender(force: true);
        UpdateVisibility();
        RestartTopmostGuard();
    }

    /// <summary>Restores the saved position, applies window styles, and shows the clock.</summary>
    public void Initialize()
    {
        _window.ApplyWidgetStyles(noActivate: true);
        _window.ApplyWindowCorners(rounded: _settings.Appearance.CornerRadius > 2);
        _topmost = _settings.Window.AlwaysOnTop;
        _window.SetTopmost(_settings.Window.AlwaysOnTop);
        ApplyClickThrough();

        _preferredX = _settings.Monitor.X;
        _preferredY = _settings.Monitor.Y;
        _hiddenByUser = !_settings.Window.Visible;
        PlaceAtSavedPosition();
        RequestRender(force: true);

        _shown = true;
        UpdateVisibility();
        RestartTopmostGuard();

        _ticker.Start();
    }

    /// <summary>Shows or hides the clock without ending the process.</summary>
    public void SetUserVisible(bool visible)
    {
        _hiddenByUser = !visible;
        _settings.Window.Visible = visible;
        UpdateVisibility();

        if (visible)
        {
            RequestRender(force: true);
            RestartTopmostGuard();
        }

        StateChanged?.Invoke();
    }

    /// <summary>Toggles the clock, as the tray menu and hotkey do.</summary>
    public void ToggleUserVisible() => SetUserVisible(!IsWidgetVisible);

    /// <summary>Called by the auto-hide feature when a watched application takes the foreground.</summary>
    public void SetHiddenForApplication(bool hidden)
    {
        if (_hiddenForApplication == hidden)
        {
            return;
        }

        _hiddenForApplication = hidden;
        UpdateVisibility();
        if (!hidden)
        {
            RequestRender(force: true);
        }
    }

    /// <summary>Applies the click-through setting to the native window.</summary>
    public void ApplyClickThrough()
    {
        _window.SetClickThrough(_settings.Window.ClickThrough);
    }

    /// <summary>Recomputes the frame and pushes it to the screen when it changed.</summary>
    public void RequestRender(bool force = false)
    {
        if (IsDisposed || _rendering || _dragging)
        {
            // While the user is dragging, the drag loop owns the position: a
            // render from the remembered point would pull the clock back.
            return;
        }

        _rendering = true;
        try
        {
            uint dpi = _window.GetCurrentMonitorDpi();
            _scale = dpi / 96f;

            var monitors = MonitorService.GetMonitors();
            var (monitor, preferredAvailable) = ResolveTargetMonitor(monitors, WidgetBounds.Width > 0 ? WidgetBounds : null);
            CurrentMonitor = monitor;

            var frame = _renderer.Build(DateTime.Now, _settings, _scale, monitor.WorkArea.Width);
            string signature = frame.Signature;

            if (!force && signature == _lastSignature && _surface is not null)
            {
                return;
            }

            _frame = frame;
            _lastSignature = signature;

            if (_surface is null || _surface.Width != frame.Width || _surface.Height != frame.Height)
            {
                _surface?.Dispose();
                _surface = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppArgb);
            }

            using (var graphics = Graphics.FromImage(_surface))
            {
                _renderer.Paint(graphics, frame);
            }

            var position = ComputePosition(monitor, frame);
            Push(position, preferredAvailable);

            if (!_onFallbackMonitor)
            {
                // Placement is done: from now on the display the clock sits on is
                // the one under it, so a drag to another display is followed
                // rather than pulled back to the remembered device name.
                _followWidgetBounds = true;
            }
        }
        catch (Exception ex) when (ex is ExternalException or ArgumentException or OutOfMemoryException or InvalidOperationException)
        {
            _log.Error("Rendering the clock widget failed.", ex);
        }
        finally
        {
            _rendering = false;
        }
    }

    private void Push(Point position, bool preferredMonitorAvailable)
    {
        if (_surface is null || !_shown)
        {
            WidgetBounds = new Rectangle(position.X, position.Y, _surface?.Width ?? 1, _surface?.Height ?? 1);
            return;
        }

        int opacity = (int)Math.Round(Math.Clamp(_settings.Appearance.WindowOpacity, 20, 100) * 2.55);
        bool updated = LayeredWindow.Apply(Handle, _surface, position.X, position.Y, (byte)Math.Clamp(opacity, 1, 255));

        if (!updated)
        {
            _log.Warn($"UpdateLayeredWindow failed for {_surface.Width}x{_surface.Height} at {position.X},{position.Y}.");
        }

        WidgetBounds = new Rectangle(position.X, position.Y, _surface.Width, _surface.Height);

        if (!preferredMonitorAvailable && !_missingMonitorLogged)
        {
            _missingMonitorLogged = true;
            _log.Warn($"The remembered display \"{_settings.Monitor.TargetDeviceName}\" is not connected; showing the clock on {CurrentMonitor?.DeviceName} until it returns.");
        }
        else if (preferredMonitorAvailable)
        {
            _missingMonitorLogged = false;
        }
    }

    private Point ComputePosition(MonitorInfo monitor, WidgetFrame frame)
    {
        int x;
        int y;

        if (!_onFallbackMonitor && _settings.Monitor.X is int savedX && _settings.Monitor.Y is int savedY)
        {
            x = savedX;
            y = savedY;
        }
        else
        {
            var corner = MonitorService.GetDefaultPosition(
                monitor,
                frame.Width,
                frame.Height,
                _settings.Monitor.DefaultMarginRight,
                _settings.Monitor.DefaultMarginTop);
            x = corner.X;
            y = corner.Y;
        }

        if (_settings.Monitor.KeepOnScreen)
        {
            // A resolution change or an unplugged display can leave the remembered
            // point outside every work area; clamping is what keeps the clock
            // reachable instead of invisible off-screen.
            var clamped = MonitorService.EnsureVisible(new Rectangle(x, y, frame.Width, frame.Height), monitor);
            x = clamped.X;
            y = clamped.Y;
        }

        return new Point(x, y);
    }

    private (MonitorInfo Monitor, bool PreferredAvailable) ResolveTargetMonitor(IReadOnlyList<MonitorInfo> monitors, Rectangle? current)
    {
        if (_settings.Monitor.Target == MonitorTarget.Primary)
        {
            return MonitorService.ResolveMonitor(monitors, null, null, preferPrimary: true);
        }

        if (_settings.Monitor.Target == MonitorTarget.Automatic)
        {
            if (_followWidgetBounds && !_onFallbackMonitor && current is { Width: > 0 } bounds)
            {
                // "Remember position": the display the clock lives on is the one
                // under it. Resolving by the remembered device name instead
                // pinned it to the display it was first placed on, and pulled a
                // dragged clock back to the primary.
                var under = MonitorService.GetMonitorAt(monitors, bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
                return (under, true);
            }

            return MonitorService.ResolveMonitor(monitors, _settings.Monitor.TargetDeviceName, SavedBounds(current), preferPrimary: false);
        }

        // A specific display: by name, then by the remembered bounds, then the primary.
        return MonitorService.ResolveMonitor(monitors, _settings.Monitor.TargetDeviceName, SavedBounds(current), preferPrimary: false);
    }

    private Rectangle? SavedBounds(Rectangle? current) =>
        _settings.Monitor.X is int sx && _settings.Monitor.Y is int sy && !_onFallbackMonitor
            ? new Rectangle(sx, sy, Math.Max(1, current?.Width ?? 1), Math.Max(1, current?.Height ?? 1))
            : current;

    /// <summary>Puts the clock back on its remembered display and position.</summary>
    public void PlaceAtSavedPosition()
    {
        var monitors = MonitorService.GetMonitors();
        var (monitor, available) = ResolveTargetMonitor(monitors, null);
        CurrentMonitor = monitor;
        _onFallbackMonitor = !available;
        _followWidgetBounds = false;

        if (!available)
        {
            // The preferred display is gone. The clock is shown at the default
            // corner of the display that is there, but the remembered position
            // stays in _preferredX/_preferredY so the clock returns when that
            // display does.
            var fallback = MonitorService.GetDefaultPosition(
                monitor,
                1,
                1,
                _settings.Monitor.DefaultMarginRight,
                _settings.Monitor.DefaultMarginTop);

            _settings.Monitor.X = fallback.X;
            _settings.Monitor.Y = fallback.Y;
        }
        else if (_preferredX is int preferredX && _preferredY is int preferredY)
        {
            _settings.Monitor.X = preferredX;
            _settings.Monitor.Y = preferredY;
        }
    }

    /// <summary>Reacts to WM_DISPLAYCHANGE and WM_DPICHANGED.</summary>
    public void OnDisplayChanged()
    {
        // During a mode change EnumDisplayMonitors can still report the old
        // geometry, so the actual re-layout waits a fraction of a second.
        _displayChangeSettleTimer.Stop();
        _displayChangeSettleTimer.Start();
    }

    private void OnDisplaySettled(object? sender, EventArgs e)
    {
        _displayChangeSettleTimer.Stop();

        float previousScale = _scale;
        if (_settings.Monitor.Target is MonitorTarget.Automatic or MonitorTarget.Specific)
        {
            PlaceAtSavedPosition();
        }

        _window.ApplyWidgetStyles(noActivate: true);
        RequestRender(force: true);

        if (Math.Abs(previousScale - _scale) > 0.001f)
        {
            _log.Info($"Display configuration changed; DPI scale is now {_scale:0.##}.");
        }
    }

    private void UpdateVisibility()
    {
        bool shouldShow = _shown && !_hiddenByUser && !_hiddenForApplication;

        if (shouldShow)
        {
            _window.SetVisible(true);
            if (_settings.Window.AlwaysOnTop)
            {
                _window.RaiseTopmost();
            }

            RestartTopmostGuard();
            _ticker.Start();
            return;
        }

        _window.SetVisible(false);
        _ticker.Stop();
        _topmostKeeper.Stop();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _ticker.Stop();

        try
        {
            RequestRender();
            _ticker.Interval = Math.Clamp(
                ClockTextFormatter.NextUpdateDelay(DateTime.Now, _settings),
                200,
                60000);
        }
        finally
        {
            _ticker.Start();
        }
    }

    private void OnKeepTopmost(object? sender, EventArgs e)
    {
        _topmostKeeper.Stop();

        if (!_settings.Window.AlwaysOnTop || !_settings.Startup.RaiseOverFullscreen || !IsWidgetVisible)
        {
            return;
        }

        // Only pay for a SetWindowPos when something topmost is actually in
        // front of the clock: the Z-order is read, and nothing is touched when
        // the clock is still on top. Every quiet tick doubles the interval, up
        // to eight seconds, and being covered resets it to one second, so a
        // player that stays in front is met quickly while the idle clock still
        // wakes only once every eight seconds.
        bool covered = _window.IsCoveredByTopmostWindow(WidgetBounds);

        if (covered)
        {
            _window.RaiseTopmost();
            _quietTopmostTicks = 0;
            _topmostIntervalMs = 1000;
        }
        else
        {
            _quietTopmostTicks++;
            if (_quietTopmostTicks >= 3)
            {
                _topmostIntervalMs = Math.Min(8000, _topmostIntervalMs * 2);
            }
        }

        _topmostKeeper.Interval = _topmostIntervalMs;
        _topmostKeeper.Start();
    }

    /// <summary>
    /// Re-arms the topmost guard at its fastest interval. Called when the clock
    /// becomes visible, and by the host when another application becomes the
    /// foreground window: a player entering fullscreen usually does so a moment
    /// after it is activated, so a quick re-assert is scheduled first.
    /// </summary>
    public void RestartTopmostGuard()
    {
        _topmostKeeper.Stop();
        _quietTopmostTicks = 0;
        _topmostIntervalMs = 1000;

        if (!_settings.Window.AlwaysOnTop || !_settings.Startup.RaiseOverFullscreen || !IsWidgetVisible)
        {
            return;
        }

        _topmostKeeper.Interval = 1000;
        _topmostKeeper.Start();
    }

    /// <summary>
    /// Another application just became the foreground window. If a player is
    /// about to go fullscreen or put itself above other windows, the topmost
    /// band must be re-asserted within a moment, not only on the slow interval.
    /// </summary>
    public void OnForegroundApplicationChanged()
    {
        if (!_settings.Window.AlwaysOnTop || !_settings.Startup.RaiseOverFullscreen || !IsWidgetVisible)
        {
            return;
        }

        _topmostKeeper.Stop();
        _quietTopmostTicks = 0;
        _topmostIntervalMs = 1000;
        _topmostKeeper.Interval = 300;
        _topmostKeeper.Start();
    }

    private void OnPersistPositionTick(object? sender, EventArgs e)
    {
        _persistPositionTimer.Stop();

        if (_dragging || WidgetBounds.Width <= 0)
        {
            return;
        }

        bool changed = _settings.Monitor.X != WidgetBounds.X || _settings.Monitor.Y != WidgetBounds.Y;
        _settings.Monitor.X = WidgetBounds.X;
        _settings.Monitor.Y = WidgetBounds.Y;

        if (CurrentMonitor is { } monitor)
        {
            changed |= !string.Equals(_settings.Monitor.TargetDeviceName, monitor.DeviceName, StringComparison.OrdinalIgnoreCase);
            _settings.Monitor.TargetDeviceName = monitor.DeviceName;
            _settings.Monitor.TargetFriendlyName = monitor.FriendlyName;
        }

        if (changed)
        {
            StateChanged?.Invoke();
        }
    }

    // ------------------------------------------------------------------ dragging

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button != MouseButtons.Left || _settings.Window.PositionLocked || _settings.Window.ClickThrough)
        {
            return;
        }

        var (cursorX, cursorY) = WindowManager.GetCursorPosition();
        _dragOffset = new Point(cursorX - WidgetBounds.X, cursorY - WidgetBounds.Y);
        _dragging = true;
        _dragMoved = false;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (!_dragging || _surface is null || _frame is null)
        {
            return;
        }

        var (cursorX, cursorY) = WindowManager.GetCursorPosition();
        int newX = cursorX - _dragOffset.X;
        int newY = cursorY - _dragOffset.Y;
        _dragMoved |= Math.Abs(newX - WidgetBounds.X) > 1 || Math.Abs(newY - WidgetBounds.Y) > 1;

        // Dragging onto a display with a different scale changes the bitmap size, so
        // the frame has to be rebuilt; between displays of equal scale it is reused.
        var monitors = MonitorService.GetMonitors();
        var monitor = MonitorService.GetMonitorAt(monitors, cursorX, cursorY);
        CurrentMonitor = monitor;
        float scale = monitor.Dpi / 96f;

        if (Math.Abs(scale - _scale) > 0.001f)
        {
            _scale = scale;
            var rebuilt = _renderer.Build(DateTime.Now, _settings, _scale, monitor.WorkArea.Width);
            _frame = rebuilt;
            _lastSignature = rebuilt.Signature;
            _surface.Dispose();
            _surface = new Bitmap(rebuilt.Width, rebuilt.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(_surface);
            _renderer.Paint(graphics, rebuilt);
            _window.ApplyWindowCorners(rounded: _settings.Appearance.CornerRadius > 2);
        }

        WidgetBounds = new Rectangle(newX, newY, _surface.Width, _surface.Height);
        int opacity = (int)Math.Round(Math.Clamp(_settings.Appearance.WindowOpacity, 20, 100) * 2.55);
        _ = LayeredWindow.Apply(Handle, _surface, newX, newY, (byte)Math.Clamp(opacity, 1, 255));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        Capture = false;

        if (!_dragMoved)
        {
            return;
        }

        var monitors = MonitorService.GetMonitors();
        var monitor = MonitorService.GetMonitorAt(
            monitors,
            WidgetBounds.Left + (WidgetBounds.Width / 2),
            WidgetBounds.Top + (WidgetBounds.Height / 2));

        if (_settings.Monitor.KeepOnScreen && _surface is not null)
        {
            var clamped = MonitorService.EnsureVisible(WidgetBounds, monitor);
            if (clamped.Location != WidgetBounds.Location)
            {
                WidgetBounds = clamped;
                int opacity = (int)Math.Round(Math.Clamp(_settings.Appearance.WindowOpacity, 20, 100) * 2.55);
                _ = LayeredWindow.Apply(Handle, _surface, clamped.X, clamped.Y, (byte)Math.Clamp(opacity, 1, 255));
            }
        }

        // The user has placed the clock: that display and position are now the
        // preferred ones, and the display under the clock is the one it lives on.
        CurrentMonitor = monitor;
        _onFallbackMonitor = false;
        _followWidgetBounds = true;
        _preferredX = WidgetBounds.X;
        _preferredY = WidgetBounds.Y;

        // Persisting immediately means a crash or a power cut right after a move
        // cannot cost the user their position.
        _settings.Monitor.X = WidgetBounds.X;
        _settings.Monitor.Y = WidgetBounds.Y;
        _settings.Monitor.TargetDeviceName = monitor.DeviceName;
        _settings.Monitor.TargetFriendlyName = monitor.FriendlyName;

        StateChanged?.Invoke();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        SettingsRequested?.Invoke();
    }

    // ------------------------------------------------------------ context menu

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_contextMenu is null)
        {
            _contextMenu = BuildContextMenu();
            ContextMenuStrip = _contextMenu;
        }
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        var settingsItem = new ToolStripMenuItem(T("tray.settings"));
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke();
        _menuSettingsItem = settingsItem;

        var toggleItem = new ToolStripMenuItem(T("tray.hide"));
        toggleItem.Click += (_, _) => ToggleUserVisible();
        _menuToggleItem = toggleItem;

        var lockItem = new ToolStripMenuItem(T("tray.lock")) { CheckOnClick = true };
        lockItem.Click += (_, _) =>
        {
            _settings.Window.PositionLocked = lockItem.Checked;
            StateChanged?.Invoke();
        };
        _menuLockItem = lockItem;

        var topmostItem = new ToolStripMenuItem(T("tray.alwaysOnTop")) { CheckOnClick = true };
        topmostItem.Click += (_, _) =>
        {
            _settings.Window.AlwaysOnTop = topmostItem.Checked;
            _topmost = topmostItem.Checked;
            _window.SetTopmost(topmostItem.Checked);
            if (topmostItem.Checked && _settings.Startup.RaiseOverFullscreen)
            {
                _topmostKeeper.Start();
            }
            else
            {
                _topmostKeeper.Stop();
            }

            StateChanged?.Invoke();
        };
        _menuTopmostItem = topmostItem;

        var clickThroughItem = new ToolStripMenuItem(T("tray.clickThrough")) { CheckOnClick = true };
        clickThroughItem.Click += (_, _) =>
        {
            _settings.Window.ClickThrough = clickThroughItem.Checked;
            ApplyClickThrough();
            StateChanged?.Invoke();
        };
        _menuClickThroughItem = clickThroughItem;

        var exitItem = new ToolStripMenuItem(T("tray.exit"));
        exitItem.Click += (_, _) => ExitRequested?.Invoke();
        _menuExitItem = exitItem;

        menu.Items.AddRange(
        [
            settingsItem,
            new ToolStripSeparator(),
            toggleItem,
            lockItem,
            topmostItem,
            clickThroughItem,
            new ToolStripSeparator(),
            exitItem,
        ]);

        menu.Opening += (_, _) =>
        {
            toggleItem.Text = IsWidgetVisible ? T("tray.hide") : T("tray.show");
            lockItem.Checked = _settings.Window.PositionLocked;
            topmostItem.Checked = _settings.Window.AlwaysOnTop;
            clickThroughItem.Checked = _settings.Window.ClickThrough;
        };

        ApplyMenuLanguage(menu);
        return menu;
    }

    /// <summary>
    /// Shows the clock's menu in <paramref name="language"/>: the existing
    /// items are relabelled in place, never recreated, so their handlers, the
    /// checked state and the item order are untouched; the menu's reading
    /// direction follows the language. If the window has not created its
    /// handle yet, the menu is simply built later with the language.
    /// </summary>
    public void SetLanguage(Language language)
    {
        if (_language == language)
        {
            return;
        }

        _language = language;
        if (_contextMenu is not null && !_contextMenu.IsDisposed)
        {
            ApplyMenuLanguage(_contextMenu);
        }
    }

    private void ApplyMenuLanguage(ContextMenuStrip menu)
    {
        ToolStripMenuItem? settings = _menuSettingsItem;
        ToolStripMenuItem? toggle = _menuToggleItem;
        ToolStripMenuItem? lockItem = _menuLockItem;
        ToolStripMenuItem? topmost = _menuTopmostItem;
        ToolStripMenuItem? clickThrough = _menuClickThroughItem;
        ToolStripMenuItem? exit = _menuExitItem;

        if (settings is null || toggle is null || lockItem is null
            || topmost is null || clickThrough is null || exit is null)
        {
            return;
        }

        settings.Text = T("tray.settings");
        toggle.Text = IsWidgetVisible ? T("tray.hide") : T("tray.show");
        lockItem.Text = T("tray.lock");
        topmost.Text = T("tray.alwaysOnTop");
        clickThrough.Text = T("tray.clickThrough");
        exit.Text = T("tray.exit");
        menu.RightToLeft = _language == Language.Persian ? RightToLeft.Yes : RightToLeft.No;
    }

    private string T(string key) => Strings.Get(_language, key);

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;

            // The window keeps WinForms' own registered class. CreateParams.ClassName
            // is NOT a label for a window: NativeWindow.WindowClass.RegisterClass
            // calls GetClassInfo on it as the name of an *existing* system class to
            // derive from, and throws "Window class name is not valid"
            // (ERROR_INVALID_WINDOW_HANDLE) for a name nobody has registered. The
            // application is identified by its mutex and its registered message
            // instead (see SingleInstanceGuard / InstanceChannel), never by the
            // window class.

            // A layered tool window with no caption: no taskbar button, no Alt+Tab
            // entry, and no focus stealing when clicked.
            parameters.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_NOACTIVATE;
            parameters.ExStyle &= ~NativeMethods.WS_EX_APPWINDOW;

            // WinForms rewrites a window's extended style from CreateParams
            // whenever it updates the control's styles (UpdateStylesCore), and
            // that would drop the topmost bit SetWindowPos just set. Reporting
            // the bit here keeps the clock in the topmost band across any such
            // refresh, and also creates the window topmost.
            if (_topmost)
            {
                parameters.ExStyle |= NativeMethods.WS_EX_TOPMOST;
            }

            return parameters;
        }
    }

    /// <summary>Raised when a second launch asked this instance to show itself.</summary>
    public event Action? ShowRequested;

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case NativeMethods.WM_DISPLAYCHANGE:
            case NativeMethods.WM_DPICHANGED:
                OnDisplayChanged();
                break;

            case NativeMethods.WM_HOTKEY:
                // WM_HOTKEY has no target window: it is posted to the thread's
                // queue and WinForms delivers it to the message-only window it
                // creates for the thread, not necessarily to this form. It is
                // therefore handled on whichever window receives it (see
                // HotkeyMessageFilter) and never here.
                break;

            case NativeMethods.WM_NCHITTEST:
                // The window is exactly the size of the card, so a normal client hit
                // is right; HTTRANSPARENT keeps the widget inert in click-through mode.
                m.Result = _settings.Window.ClickThrough
                    ? new IntPtr(-1) // HTTRANSPARENT
                    : new IntPtr(1); // HTCLIENT
                return;

            case NativeMethods.WM_SETTINGCHANGE:
                // A theme, accent or font change alters tray metrics and text fallback;
                // re-render so nothing stale stays on screen.
                MobileRedraw();
                break;
        }

        if (m.Msg == _showMessage && _showMessage != 0)
        {
            // Another launch asked for the clock and the settings window.
            SetUserVisible(true);
            ShowRequested?.Invoke();
            return;
        }

        base.WndProc(ref m);
    }

    /// <summary>Queues one repaint after a system setting change.</summary>
    private void MobileRedraw()
    {
        _lastSignature = string.Empty;
        _ticker.Interval = 250;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // There is no close button; a plain WM_CLOSE (Alt+F4 at the wrong moment)
        // must not silently kill the app.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _ticker.Stop();
            _ticker.Dispose();
            _topmostKeeper.Stop();
            _topmostKeeper.Dispose();
            _persistPositionTimer.Stop();
            _persistPositionTimer.Dispose();
            _displayChangeSettleTimer.Stop();
            _displayChangeSettleTimer.Dispose();
            _contextMenu?.Dispose();
            _surface?.Dispose();
        }

        base.Dispose(disposing);
    }
}