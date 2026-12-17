using DesktopClock.Core.Formatting;

namespace DesktopClock.Core.Settings;

/// <summary>
/// Factory for the configuration a fresh installation starts with, and for the
/// three built-in appearance presets.
/// </summary>
/// <remarks>
/// A first run must look finished, so the defaults are deliberately the look a
/// secondary-monitor viewer wants: a dark rounded card with a large 24-hour
/// clock between the Persian and Gregorian dates.
/// </remarks>
public static class DefaultSettings
{
    public const string MinimalPresetName = "Minimal";
    public const string ClassicPresetName = "Classic";
    public const string CinemaPresetName = "Cinema";

    /// <summary>A complete, validated default configuration.</summary>
    public static AppSettings Create()
    {
        var settings = new AppSettings
        {
            SchemaVersion = AppSettings.CurrentSchemaVersion,
            ActivePreset = ClassicPresetName,
        };

        settings.Presets = CreateBuiltInPresets();
        settings.Presets.First(preset => preset.Name == ClassicPresetName).ApplyTo(settings);
        return settings;
    }

    /// <summary>
    /// The built-in presets, always returned fresh so restoring them cannot be
    /// affected by whatever the user did to their copies.
    /// </summary>
    public static List<AppearancePreset> CreateBuiltInPresets() =>
    [
        new()
        {
            Name = MinimalPresetName,
            IsBuiltIn = true,
            BackgroundMode = BackgroundMode.Transparent,
            BackgroundColor = "#00000000",
            BackgroundOpacity = 0,
            CornerRadius = 0,
            ShowBorder = false,
            Padding = 8,
            LineGap = 2,
            TextStyle = TextStyle.Outline,
            ClockColor = "#FFFFFFFF",
            PersianDateColor = "#FFEDEDED",
            GregorianDateColor = "#FFCFCFCF",
            ClockFontFamily = "Segoe UI Variable Display",
            DateFontFamily = "Segoe UI",
            ClockFontSize = 60,
            PersianFontSize = 18,
            GregorianFontSize = 16,
            FontWeights = new StrutWeights { Clock = 700, Persian = 600, Gregorian = 400 },
        },
        new()
        {
            Name = ClassicPresetName,
            IsBuiltIn = true,
            BackgroundMode = BackgroundMode.SemiTransparent,
            BackgroundColor = "#FF16181D",
            BackgroundOpacity = 72,
            CornerRadius = 18,
            ShowBorder = true,
            BorderColor = "#33FFFFFF",
            BorderThickness = 1,
            Padding = 26,
            LineGap = 6,
            TextStyle = TextStyle.Shadow,
            ClockColor = "#FFFFFFFF",
            PersianDateColor = "#FFE9E9E9",
            GregorianDateColor = "#FFB8BCC6",
            ClockFontFamily = "Segoe UI Variable Display",
            DateFontFamily = "Segoe UI",
            ClockFontSize = 66,
            PersianFontSize = 20,
            GregorianFontSize = 18,
            FontWeights = new StrutWeights { Clock = 700, Persian = 600, Gregorian = 400 },
        },
        new()
        {
            Name = CinemaPresetName,
            IsBuiltIn = true,
            BackgroundMode = BackgroundMode.Transparent,
            BackgroundColor = "#00000000",
            BackgroundOpacity = 0,
            CornerRadius = 0,
            ShowBorder = false,
            Padding = 12,
            LineGap = 10,
            TextStyle = TextStyle.Shadow,
            ClockColor = "#FFF2F4F8",
            PersianDateColor = "#FFD9DEE8",
            GregorianDateColor = "#FFAEB6C4",
            ClockFontFamily = "Segoe UI Variable Display",
            DateFontFamily = "Segoe UI",
            ClockFontSize = 96,
            PersianFontSize = 24,
            GregorianFontSize = 20,
            FontWeights = new StrutWeights { Clock = 800, Persian = 600, Gregorian = 400 },
        },
    ];

    /// <summary>Resets <paramref name="settings"/> to factory values, keeping presets.</summary>
    public static void RestoreDefaults(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var presets = CreateBuiltInPresets();
        var fresh = Create();
        fresh.Presets = presets;
        SettingsCloner.CopyInto(fresh, settings);
    }
}