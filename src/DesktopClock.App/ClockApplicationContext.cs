using System.Drawing;
using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.App.SettingsUi;
using DesktopClock.App.Widget;
using DesktopClock.Core.Input;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using WinTimer = System.Windows.Forms.Timer;

namespace DesktopClock.App;

/// <summary>
/// The application's composition root and message loop.
/// </summary>
/// <remarks>
/// <para>
/// One WinForms <see cref="ApplicationContext"/> owns the process: no main
/// window (the widget is not a "main window" in the normal sense), no
/// <see cref="Application.Run(Form)"/> lifecycle. Everything is created here and
/// disposed in a fixed order on exit.
/// </para>
/// <para>
/// All foreground-driven work — auto-hide, hotkeys, display changes — runs on
/// this thread's message loop, so the widget needs no locking and no marshalling.
/// </para>
/// </remarks>
public sealed class ClockApplicationContext : ApplicationContext
{
    private readonly ILog _log;
    private readonly SettingsStore _store;
    private readonly AppEnvironment _environment;
    private readonly ClockRenderer _renderer;
    private readonly WidgetForm _widget;
    private readonly TrayIcon _tray;
    private readonly HotkeyManager _hotkeys;
    private readonly HotkeyMessageFilter _hotkeyFilter;
    private readonly ForegroundWatcher _watcher;
    private readonly WinTimer _autoHideDelayTimer;
    private readonly WinTimer _startupDelayTimer;

    private AppSettings _settings;
    private Language _language;
    private SettingsWindow? _settingsWindow;
    private bool _pendingHideForForegroundApp;
    private string _foregroundProcessName = string.Empty;
    private bool _shuttingDown;

    public ClockApplicationContext(AppSettings settings, SettingsStore store, AppEnvironment environment, ILog log)
    {
        _settings = settings;
        _store = store;
        _environment = environment;
        _log = log;

        // The interface language is a window-UI preference kept in
        // settings.ui.json; the clock's own settings are never consulted for it.
        _language = new UiStateStore(environment.DataDirectory).Load().UiLanguage ?? Language.English;

        _renderer = new ClockRenderer();
        _widget = new WidgetForm(settings, _renderer, log, _language);

        // The handle must exist before hotkeys, the tray icon and the message
        // routing can refer to it.
        _widget.EnsureHandle();

        _widget.SettingsRequested += ShowSettings;
        _widget.ShowRequested += ShowSettings;
        _widget.ExitRequested += ExitApplication;
        _widget.StateChanged += PersistSettings;

        _hotkeys = new HotkeyManager(_widget.Handle);
        _hotkeys.Pressed += OnHotkeyPressed;

        // WM_HOTKEY is posted to the thread's message queue, not to the widget's
        // window, so a message filter is what actually delivers it.
        _hotkeyFilter = new HotkeyMessageFilter(_hotkeys);
        Application.AddMessageFilter(_hotkeyFilter);

        _watcher = new ForegroundWatcher();
        _watcher.ForegroundChanged += OnForegroundChanged;

        _autoHideDelayTimer = new WinTimer { Interval = 1000 };
        _autoHideDelayTimer.Tick += OnAutoHideDelayElapsed;

        _startupDelayTimer = new WinTimer { Interval = 1000 };
        _startupDelayTimer.Tick += OnStartupDelayElapsed;

        _tray = new TrayIcon(settings, _language);
        _tray.SettingsRequested += ShowSettings;
        _tray.ToggleClockRequested += () => _widget.ToggleUserVisible();
        _tray.SettingsChangeRequested += OnTrayAction;
        _tray.ExitRequested += ExitApplication;

        ApplyHotkeys();
        ApplyAutoHideWatching();
        ApplyStartupRegistration();

        _tray.Update(_settings, true, DescribeShowHideHotkey());

        // Startup delay: the clock itself appears immediately (so the user sees it
        // when they launch it by hand); only an automatic start at sign-in waits,
        // which is what the delayed path below is for.
        bool launchedAtSignIn = Environment.GetCommandLineArgs().Any(argument =>
            string.Equals(argument, "--startup", StringComparison.OrdinalIgnoreCase));

        if (launchedAtSignIn && _settings.Startup.StartupDelaySeconds > 0)
        {
            _startupDelayTimer.Interval = Math.Clamp(_settings.Startup.StartupDelaySeconds, 1, 120) * 1000;
            _widget.Initialize();
            _widget.SetUserVisible(false);
            _startupDelayTimer.Start();
        }
        else
        {
            _widget.Initialize();
        }
    }

    /// <summary>Whether the settings window is currently open.</summary>
    public bool IsSettingsOpen => _settingsWindow is { IsDisposed: false, Visible: true };

    // --------------------------------------------------------------- settings

    private void ShowSettings()
    {
        try
        {
            if (_settingsWindow is { IsDisposed: false })
            {
                _settingsWindow.ShowPage();
                if (_settingsWindow.WindowState == FormWindowState.Minimized)
                {
                    _settingsWindow.WindowState = FormWindowState.Normal;
                }

                _settingsWindow.BringToFront();
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(_settings, _renderer, _environment, _store, _log);
            _settingsWindow.PreviewChanged += PreviewSettings;
            _settingsWindow.Applied += ApplySettings;
            _settingsWindow.RevealClockRequested += () => _widget.SetUserVisible(true);
            _settingsWindow.ClosedByUser += OnSettingsWindowClosed;
            _settingsWindow.LanguageChanged += OnLanguageChanged;
            _settingsWindow.ShowPage();
        }
        catch (Exception ex)
        {
            _log.Error("Could not open the settings window.", ex);
            MessageBox.Show(
                Strings.Format(_language, "settings.openFailed", ex.Message),
                Strings.Get(_language, "app.name"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    /// <summary>
    /// The window has already switched and saved its interface language; the
    /// tray and the clock's menu follow it. The clock's settings are not
    /// touched.
    /// </summary>
    private void OnLanguageChanged(Language language)
    {
        _language = language;
        _tray.SetLanguage(language);
        _widget.SetLanguage(language);
    }

    /// <summary>Live preview: swaps in the edited clone and re-renders immediately.</summary>
    private void PreviewSettings(AppSettings edited)
    {
        _settings = edited;
        _widget.ApplySettings(_settings);
        _tray.Update(_settings, _widget.IsWidgetVisible, DescribeShowHideHotkey());
    }

    /// <summary>Apply: persist, re-register the hotkeys and the startup entry.</summary>
    private void ApplySettings(AppSettings applied)
    {
        _settings = applied;
        _widget.ApplySettings(_settings);
        ApplyHotkeys();
        ApplyAutoHideWatching();
        ApplyStartupRegistration();
        _tray.Update(_settings, _widget.IsWidgetVisible, DescribeShowHideHotkey());
        PersistSettings();
    }

    private void OnSettingsWindowClosed()
    {
        // A window closed with the X button behaves like Cancel: the widget keeps
        // the last applied configuration, not the half-edited preview.
        if (!IsSettingsOpen)
        {
            _widget.ApplySettings(_settings);
        }

        _settingsWindow = null;
    }

    private void PersistSettings()
    {
        if (_shuttingDown)
        {
            return;
        }

        if (!_store.Save(_settings))
        {
            _log.Warn("The configuration could not be saved; changes are in memory only.");
        }
    }

    private void ApplyHotkeys()
    {
        try
        {
            _hotkeys.Apply(_settings.Hotkeys);
        }
        catch (Exception ex)
        {
            _log.Error("Registering global hotkeys failed.", ex);
        }

        foreach (var (identifier, message) in _hotkeys.Failures)
        {
            _log.Warn($"Hotkey {identifier}: {message}");
        }
    }

    private void ApplyStartupRegistration()
    {
        if (!_environment.RunAtLoginSupported)
        {
            return;
        }

        try
        {
            bool current = _environment.GetRunAtLogin();
            if (current == _settings.Startup.RunAtWindowsStartup)
            {
                return;
            }

            _environment.SetRunAtLogin(
                _settings.Startup.RunAtWindowsStartup,
                _environment.ExecutablePath,
                "--startup");

            _log.Info(_settings.Startup.RunAtWindowsStartup
                ? "Registered to start with Windows."
                : "Removed from the Windows startup list.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or InvalidOperationException or PlatformNotSupportedException)
        {
            _log.Warn($"The Windows startup registration could not be changed: {ex.Message}");
        }
    }

    private void ApplyAutoHideWatching()
    {
        _watcher.SetWatchedProcesses(_settings.Window.HiddenForProcesses);

        bool autoHide = _settings.Window.AutoHideEnabled && _settings.Window.HiddenForProcesses.Count > 0;
        bool topmostGuard = _settings.Window.AlwaysOnTop && _settings.Startup.RaiseOverFullscreen;

        // The foreground hook serves both features: auto-hide, and the topmost
        // guard, which needs to know the moment a player takes the foreground so
        // the topmost band can be re-asserted at once instead of on the slow
        // fallback interval.
        if (autoHide || topmostGuard)
        {
            _watcher.Start();
        }
        else
        {
            _watcher.Stop();
            _widget.SetHiddenForApplication(false);
        }
    }

    private void OnForegroundChanged(string processName)
    {
        _foregroundProcessName = processName;

        // Raising our own window to re-assert the topmost band produces a
        // foreground event for our own process; it must not schedule a reveal.
        if (string.Equals(processName, "desktopclock", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _widget.OnForegroundApplicationChanged();

        if (!_settings.Window.AutoHideEnabled)
        {
            return;
        }

        if (_watcher.ShouldHideFor(processName))
        {
            _autoHideDelayTimer.Stop();
            _pendingHideForForegroundApp = false;
            _widget.SetHiddenForApplication(true);
            return;
        }

        if (_widget.IsHiddenByUser)
        {
            // The user hid the clock itself; auto-hide must not overrule that.
            _autoHideDelayTimer.Stop();
            _pendingHideForForegroundApp = false;
            _widget.SetHiddenForApplication(false);
            return;
        }

        int delay = Math.Clamp(_settings.Window.AutoHideDelaySeconds, 0, 600);

        if (delay == 0)
        {
            _widget.SetHiddenForApplication(false);
            return;
        }

        _pendingHideForForegroundApp = true;
        _autoHideDelayTimer.Interval = delay * 1000;
        _autoHideDelayTimer.Stop();
        _autoHideDelayTimer.Start();
    }

    private void OnAutoHideDelayElapsed(object? sender, EventArgs e)
    {
        _autoHideDelayTimer.Stop();

        if (!_pendingHideForForegroundApp)
        {
            return;
        }

        _pendingHideForForegroundApp = false;

        // Confirm against the *current* foreground window: the delay exists so a
        // brief switch does not make the clock flicker.
        string current = _watcher.GetForegroundProcessName();
        if (_settings.Window.AutoHideEnabled && !_watcher.ShouldHideFor(current))
        {
            _widget.SetHiddenForApplication(false);
        }
    }

    private void OnHotkeyPressed(int identifier)
    {
        switch (identifier)
        {
            case HotkeyManager.HotkeyShowHide:
                _widget.ToggleUserVisible();
                _tray.Update(_settings, _widget.IsWidgetVisible, DescribeShowHideHotkey());
                break;

            case HotkeyManager.HotkeyClickThrough:
                _settings.Window.ClickThrough = !_settings.Window.ClickThrough;
                _widget.ApplyClickThrough();
                _tray.Update(_settings, _widget.IsWidgetVisible, DescribeShowHideHotkey());
                PersistSettings();
                break;

            case HotkeyManager.HotkeyOpenSettings:
                ShowSettings();
                break;

            default:
                _log.Warn($"Unexpected hotkey identifier {identifier}.");
                break;
        }
    }

    private void OnTrayAction(TrayAction action)
    {
        switch (action.Kind)
        {
            case TrayActionKind.LockPosition:
                _settings.Window.PositionLocked = action.Value;
                break;

            case TrayActionKind.AlwaysOnTop:
                _settings.Window.AlwaysOnTop = action.Value;
                _widget.ApplySettings(_settings);
                break;

            case TrayActionKind.ClickThrough:
                _settings.Window.ClickThrough = action.Value;
                _widget.ApplyClickThrough();
                break;

            default:
                return;
        }

        _tray.Update(_settings, _widget.IsWidgetVisible, DescribeShowHideHotkey());
        PersistSettings();
    }

    private void OnStartupDelayElapsed(object? sender, EventArgs e)
    {
        _startupDelayTimer.Stop();
        if (_settings.Window.Visible)
        {
            _widget.SetUserVisible(true);
            _log.Info($"Clock shown {_settings.Startup.StartupDelaySeconds}s after sign-in.");
        }
    }

    private string DescribeShowHideHotkey() => DescribeShowHideHotkeyStatic(_settings);

    private static string DescribeShowHideHotkeyStatic(AppSettings settings)
    {
        var hotkey = settings.Hotkeys.ShowHide;
        return hotkey.Enabled && !hotkey.IsEmpty ? HotkeyText.Format(hotkey.Modifiers, hotkey.VirtualKey) : string.Empty;
    }

    /// <summary>Shuts down in a fixed order so no timer fires on a disposed window.</summary>
    public void ExitApplication()
    {
        if (_shuttingDown)
        {
            return;
        }

        _shuttingDown = true;

        try
        {
            _hotkeys.Dispose();
            Application.RemoveMessageFilter(_hotkeyFilter);
            _watcher.Dispose();
            _autoHideDelayTimer.Stop();
            _autoHideDelayTimer.Dispose();
            _startupDelayTimer.Stop();
            _startupDelayTimer.Dispose();

            // Store the visibility the user actually left the clock in, not the
            // transient auto-hidden state.
            _settings.Window.Visible = !_widget.IsHiddenByUser;
            PersistSettings();

            _settingsWindow = null;

            _tray.Dispose();
            _widget.Dispose();
            _renderer.Dispose();
            _log.Info("Desktop Clock exited cleanly.");
        }
        finally
        {
            ExitThread();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_shuttingDown)
        {
            _hotkeys.Dispose();
            Application.RemoveMessageFilter(_hotkeyFilter);
            _watcher.Dispose();
            _autoHideDelayTimer.Dispose();
            _startupDelayTimer.Dispose();
            _tray.Dispose();
            _widget.Dispose();
            _renderer.Dispose();
        }

        base.Dispose(disposing);
    }
}