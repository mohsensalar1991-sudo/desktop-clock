using System.Text.Json.Serialization;

namespace DesktopClock.Core.Settings;

/// <summary>Clock (time) line settings.</summary>
public sealed class ClockSettings
{
    public bool ShowClock { get; set; } = true;

    public bool Use24Hour { get; set; } = true;

    public bool ShowSeconds { get; set; } = true;

    /// <summary>Blink the colon separators on the second boundary.</summary>
    public bool ColonBlink { get; set; }

    public TimeDesignatorMode Designator { get; set; } = TimeDesignatorMode.None;

    public Formatting.NumeralSystem Numerals { get; set; } = Formatting.NumeralSystem.Latin;

    public string FontFamily { get; set; } = "Segoe UI Variable Display";

    public double FontSize { get; set; } = 64;

    public int FontWeight { get; set; } = 700;

    public string Color { get; set; } = "#FFFFFFFF";

    /// <summary>Horizontal alignment of the clock text inside the fixed card.</summary>
    public TextAlignment Alignment { get; set; } = TextAlignment.Center;

    public bool Italic { get; set; }

    public bool Strikeout { get; set; }
}

/// <summary>Persian (Solar Hijri) date line settings.</summary>
public sealed class PersianDateSettings
{
    public bool Visible { get; set; } = true;

    public PersianDateFormat Format { get; set; } = PersianDateFormat.WeekdayDayMonthYear;

    public Formatting.NumeralSystem Numerals { get; set; } = Formatting.NumeralSystem.Persian;

    public string FontFamily { get; set; } = "Segoe UI";

    public double FontSize { get; set; } = 20;

    public int FontWeight { get; set; } = 600;

    public string Color { get; set; } = "#FFE8E8E8";
}

/// <summary>Gregorian date line settings.</summary>
public sealed class GregorianDateSettings
{
    public bool Visible { get; set; } = true;

    public GregorianDateFormat Format { get; set; } = GregorianDateFormat.WeekdayMonthDayYear;

    public Formatting.NumeralSystem Numerals { get; set; } = Formatting.NumeralSystem.Latin;

    public string FontFamily { get; set; } = "Segoe UI";

    public double FontSize { get; set; } = 18;

    public int FontWeight { get; set; } = 400;

    public string Color { get; set; } = "#FFB4B4B4";
}

/// <summary>Which lines are shown and in what order.</summary>
public sealed class DateSettings
{
    public PersianDateSettings Persian { get; set; } = new();

    public GregorianDateSettings Gregorian { get; set; } = new();

    public StackOrder Order { get; set; } = StackOrder.TimeFirst;

    /// <summary>Vertical gap in device-independent pixels between lines.</summary>
    public double LineSpacing { get; set; } = 6;
}

/// <summary>Pixel-level appearance of the widget.</summary>
public sealed class AppearanceSettings
{
    public BackgroundMode BackgroundMode { get; set; } = BackgroundMode.SemiTransparent;

    public string BackgroundColor { get; set; } = "#FF101114";

    /// <summary>0-100. Applied to a semi-transparent background, and to the whole widget as a floor.</summary>
    public int BackgroundOpacity { get; set; } = 70;

    /// <summary>Overall window opacity, 20-100, so the clock can never be made invisible by accident.</summary>
    public int WindowOpacity { get; set; } = 100;

    public int CornerRadius { get; set; } = 18;

    public bool ShowBorder { get; set; }

    public string BorderColor { get; set; } = "#33FFFFFF";

    public int BorderThickness { get; set; } = 1;

    public int Padding { get; set; } = 24;

    public double LineGap { get; set; } = 6;

    public string VerticalAlignment { get; set; } = "Center";

    public string HorizontalAlignment { get; set; } = "Center";

    public TextStyle TextStyle { get; set; } = TextStyle.Shadow;

    /// <summary>Adds a subtle shadow behind the text, used by the Cinema preset.</summary>
    public int ShadowOpacity { get; set; } = 55;

    /// <summary>
    /// Strength of the soft shadow drawn behind the card itself, 0-100. 0 (the
    /// default) leaves the card flat; anything else grows the window slightly so
    /// the shadow has room outside the card.
    /// </summary>
    public int CardShadow { get; set; }

    /// <summary>Minimum width in device-independent pixels; the widget grows when the text needs more.</summary>
    public int MinWidth { get; set; }

    /// <summary>Minimum height in device-independent pixels; 0 means height follows the content.</summary>
    public int MinHeight { get; set; }

    /// <summary>
    /// Fixed background size (the default): the card is sized from the widest text
    /// the current settings can produce, so its width and height no longer change
    /// when digits do. Off, the card follows the text of the moment.
    /// </summary>
    public bool FixedSize { get; set; } = true;
}

/// <summary>Where the widget lives on screen.</summary>
public sealed class WindowSettings
{
    public bool AlwaysOnTop { get; set; } = true;

    /// <summary>Mouse events pass through to whatever is behind the clock.</summary>
    public bool ClickThrough { get; set; }

    /// <summary>Position is frozen: dragging is disabled until unlocked.</summary>
    public bool PositionLocked { get; set; }

    public bool Visible { get; set; } = true;

    /// <summary>When true, the widget stays out of Alt+Tab and the taskbar (always the case).</summary>
    public bool HideFromTaskSwitcher { get; set; } = true;

    /// <summary>Hide while one of <see cref="HiddenForProcesses"/> is the foreground application.</summary>
    public bool AutoHideEnabled { get; set; }

    public List<string> HiddenForProcesses { get; set; } = [];

    /// <summary>Seconds to wait after such an application loses foreground before showing again.</summary>
    public int AutoHideDelaySeconds { get; set; } = 1;
}

/// <summary>Display placement and the persistent identity of the chosen monitor.</summary>
public sealed class MonitorSettings
{
    public MonitorTarget Target { get; set; } = MonitorTarget.Automatic;

    /// <summary>Device name of the selected monitor, e.g. "\\.\DISPLAY2".</summary>
    public string? TargetDeviceName { get; set; }

    /// <summary>A friendlier name to show in settings ("DELL U2720Q").</summary>
    public string? TargetFriendlyName { get; set; }

    /// <summary>Physical pixels from the left of the virtual desktop; null means "use the default corner".</summary>
    public int? X { get; set; }

    public int? Y { get; set; }

    /// <summary>Margin from the monitor's right/top edges used when no explicit position exists.</summary>
    public int DefaultMarginRight { get; set; } = 48;

    public int DefaultMarginTop { get; set; } = 48;

    /// <summary>Keep the widget fully inside the monitor's work area when dragging ends.</summary>
    public bool KeepOnScreen { get; set; } = true;
}

/// <summary>A global hotkey: modifiers (MOD_* flags) plus a virtual-key code.</summary>
public sealed class HotkeySettings
{
    public bool Enabled { get; set; }

    /// <summary>MOD_ALT=1, MOD_CONTROL=2, MOD_SHIFT=4, MOD_WIN=8.</summary>
    public int Modifiers { get; set; }

    public int VirtualKey { get; set; }

    /// <summary>Registry-free human readable form, filled on save.</summary>
    public string? Display { get; set; }

    public bool IsEmpty => VirtualKey == 0;
}

/// <summary>The three configurable global shortcuts, kept together so they can be
/// registered, validated and saved as one unit.</summary>
public sealed class HotkeyBindings
{
    public HotkeySettings ShowHide { get; set; } = new()
    {
        Enabled = true,
        Modifiers = 6,
        VirtualKey = 0x48, // Ctrl+Alt+H
        Display = "Ctrl+Alt+H",
    };

    public HotkeySettings ToggleClickThrough { get; set; } = new();

    public HotkeySettings OpenSettings { get; set; } = new();
}

/// <summary>Startup and shutdown behaviour.</summary>
public sealed class StartupSettings
{
    public bool RunAtWindowsStartup { get; set; }

    /// <summary>Delay before the widget appears, so it does not race the shell.</summary>
    public int StartupDelaySeconds { get; set; } = 3;

    /// <summary>Keep the clock above fullscreen video windows (topmost band).</summary>
    public bool RaiseOverFullscreen { get; set; } = true;
}

/// <summary>The persisted, versioned root of the configuration.</summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string? ActivePreset { get; set; }

    public DateTimeOffset? LastSavedUtc { get; set; }

    public ClockSettings Clock { get; set; } = new();

    public DateSettings Dates { get; set; } = new();

    public AppearanceSettings Appearance { get; set; } = new();

    public WindowSettings Window { get; set; } = new();

    public MonitorSettings Monitor { get; set; } = new();

    public HotkeyBindings Hotkeys { get; set; } = new();

    public StartupSettings Startup { get; set; } = new();

    public List<AppearancePreset> Presets { get; set; } = [];

    /// <summary>Deep copy used by the settings window's live preview.</summary>
    public AppSettings Clone() => SettingsSerializer.DeserializeJson(SettingsSerializer.Serialize(this));

    /// <summary>Every hotkey in a stable order, for registration and conflict checks.</summary>
    [JsonIgnore]
    public IReadOnlyList<(string Name, HotkeySettings Hotkey)> AllHotkeys =>
    [
        ("Show / hide clock", Hotkeys.ShowHide),
        ("Toggle click-through", Hotkeys.ToggleClickThrough),
        ("Open settings", Hotkeys.OpenSettings),
    ];
}