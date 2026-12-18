using System.Drawing;
using DesktopClock.App.Services;
using DesktopClock.Core.Input;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Settings;

namespace DesktopClock.App.Services;

/// <summary>
/// The notification-area icon and its menu: the only always-available way into
/// the application when the clock is hidden or click-through is on.
/// </summary>
/// <remarks>
/// Every caption comes from <see cref="Strings"/> in the interface language.
/// The language is a constructor argument (default English) and can be changed
/// with <see cref="SetLanguage"/>, which relabels the existing items in place:
/// no item is recreated, no handler is re-wired, and the icon, the items and
/// their order are unchanged.
/// </remarks>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _toggleClock;
    private readonly ToolStripMenuItem _lockPosition;
    private readonly ToolStripMenuItem _topmost;
    private readonly ToolStripMenuItem _clickThrough;
    private readonly ToolStripMenuItem _aboutItem;
    private readonly ToolStripMenuItem _exitItem;
    private Language _language;
    private AppSettings _settings;
    private bool _disposed;

    public TrayIcon(AppSettings settings, Language language = Language.English)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _language = language;

        _menu = new ContextMenuStrip { ShowImageMargin = false };

        _settingsItem = new ToolStripMenuItem(T("tray.openSettings")) { Font = new Font(Control.DefaultFont, FontStyle.Bold) };
        _settingsItem.Click += (_, _) => SettingsRequested?.Invoke();

        _toggleClock = new ToolStripMenuItem(T("tray.hide"));
        _toggleClock.Click += (_, _) => ToggleClockRequested?.Invoke();

        _lockPosition = new ToolStripMenuItem(T("tray.lock")) { CheckOnClick = true };
        _lockPosition.Click += (_, _) => SettingsChangeRequested?.Invoke(new TrayAction(TrayActionKind.LockPosition, _lockPosition.Checked));

        _topmost = new ToolStripMenuItem(T("tray.alwaysOnTop")) { CheckOnClick = true };
        _topmost.Click += (_, _) => SettingsChangeRequested?.Invoke(new TrayAction(TrayActionKind.AlwaysOnTop, _topmost.Checked));

        _clickThrough = new ToolStripMenuItem(T("tray.clickThrough")) { CheckOnClick = true };
        _clickThrough.Click += (_, _) => SettingsChangeRequested?.Invoke(new TrayAction(TrayActionKind.ClickThrough, _clickThrough.Checked));

        _aboutItem = new ToolStripMenuItem(T("tray.about"));
        _aboutItem.Click += (_, _) => SettingsRequested?.Invoke();

        _exitItem = new ToolStripMenuItem(T("tray.exit"));
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.AddRange(
        [
            _settingsItem,
            new ToolStripSeparator(),
            _toggleClock,
            _lockPosition,
            _topmost,
            _clickThrough,
            new ToolStripSeparator(),
            _aboutItem,
            _exitItem,
        ]);

        _menu.Opening += (_, _) => Refresh();

        _icon = new NotifyIcon
        {
            Icon = IconFactory.CreateTrayIcon(),
            Text = T("tray.tooltip"),
            Visible = true,
            ContextMenuStrip = _menu,
        };

        _icon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                SettingsRequested?.Invoke();
            }
        };

        ApplyLanguage();
    }

    /// <summary>Raised on "Open settings", a double-click, or the About item.</summary>
    public event Action? SettingsRequested;

    /// <summary>Raised on "Hide clock" / "Show clock".</summary>
    public event Action? ToggleClockRequested;

    /// <summary>Raised when the user flips one of the checkable items.</summary>
    public event Action<TrayAction>? SettingsChangeRequested;

    /// <summary>Raised on "Exit".</summary>
    public event Action? ExitRequested;

    /// <summary>The tray's context menu, for the tests.</summary>
    internal ContextMenuStrip? Menu => _menu;

    /// <summary>Updates the menu state and tooltip from the current settings.</summary>
    public void Update(AppSettings settings, bool clockVisible, string? hotkeyDisplay)
    {
        _settings = settings;
        Refresh(clockVisible, hotkeyDisplay);
    }

    /// <summary>
    /// Shows the menu and the tooltip in <paramref name="language"/>: the
    /// existing items are relabelled in place, never recreated, so their
    /// handlers, their checked state and their order are untouched. The menu's
    /// reading direction follows the language.
    /// </summary>
    public void SetLanguage(Language language)
    {
        if (_language == language)
        {
            return;
        }

        _language = language;
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        _settingsItem.Text = T("tray.openSettings");
        _aboutItem.Text = T("tray.about");
        _exitItem.Text = T("tray.exit");
        _lockPosition.Text = T("tray.lock");
        _topmost.Text = T("tray.alwaysOnTop");
        _clickThrough.Text = T("tray.clickThrough");
        _menu.RightToLeft = _language == Language.Persian ? RightToLeft.Yes : RightToLeft.No;
        Refresh();
    }

    private void Refresh() => Refresh(null, null);

    private void Refresh(bool? clockVisible, string? hotkeyDisplay)
    {
        _toggleClock.Text = clockVisible is null or true ? T("tray.hide") : T("tray.show");
        _lockPosition.Checked = _settings.Window.PositionLocked;
        _topmost.Checked = _settings.Window.AlwaysOnTop;
        _clickThrough.Checked = _settings.Window.ClickThrough;

        // NotifyIcon.Text is limited to 127 characters; longer text throws.
        string hotkey = hotkeyDisplay ?? FormatHotkey(_settings.Hotkeys.ShowHide);
        string tooltip = hotkey.Length > 0
            ? Strings.Format(_language, "tray.tooltip.hotkey", hotkey)
            : T("tray.tooltip");
        _icon.Text = tooltip.Length <= 127 ? tooltip : tooltip[..127];
    }

    private string T(string key) => Strings.Get(_language, key);

    private static string FormatHotkey(HotkeySettings hotkey) =>
        hotkey.Enabled && !hotkey.IsEmpty ? HotkeyText.Format(hotkey.Modifiers, hotkey.VirtualKey) : string.Empty;

    /// <summary>Shows a balloon tip, used for the one-off "still running" notice.</summary>
    public void ShowBalloon(string title, string text, ToolTipIcon icon = ToolTipIcon.Info, int timeoutMilliseconds = 4000)
    {
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = text;
        _icon.BalloonTipIcon = icon;
        _icon.ShowBalloonTip(timeoutMilliseconds);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }
}

public enum TrayActionKind
{
    LockPosition,
    AlwaysOnTop,
    ClickThrough,
}

/// <summary>A checkable tray item the user toggled.</summary>
public readonly record struct TrayAction(TrayActionKind Kind, bool Value);
