namespace DesktopClock.Core.Settings;

/// <summary>
/// Clamps every value of a configuration into the range the application can
/// actually render, and reports what had to be fixed.
/// </summary>
/// <remarks>
/// The configuration file is user-editable by design (portable mode ships a
/// commented example), and it is the only thing standing between a typo and a
/// broken/invisible widget. Normalisation never throws and never discards the
/// user's file: it repairs values in place and hands the caller a list of
/// human-readable notes for the log.
/// </remarks>
public static class SettingsValidator
{
    public const double MinFontSize = 8;
    public const double MaxFontSize = 400;

    /// <summary>Repairs <paramref name="settings"/> in place; returns what changed.</summary>
    public static IReadOnlyList<string> Normalize(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var notes = new List<string>();

        if (settings.SchemaVersion <= 0 || settings.SchemaVersion > AppSettings.CurrentSchemaVersion)
        {
            notes.Add($"Schema version {settings.SchemaVersion} is not recognised; using version {AppSettings.CurrentSchemaVersion}.");
            settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        }

        var clock = settings.Clock ??= new ClockSettings();
        clock.FontFamily = NormalizeFontName(clock.FontFamily, "Segoe UI Variable Display", notes, "Clock font");
        clock.FontSize = ClampSize(clock.FontSize, 64, notes, "Clock font size");
        clock.FontWeight = ClampWeight(clock.FontWeight, notes, "Clock font weight");
        clock.Color = NormalizeColor(clock.Color, "#FFFFFFFF", notes, "Clock colour");
        if (!Enum.IsDefined(clock.Alignment))
        {
            notes.Add($"Clock alignment {(int)clock.Alignment} is not recognised; using centre.");
            clock.Alignment = TextAlignment.Center;
        }

        var dates = settings.Dates ??= new DateSettings();
        var persian = dates.Persian ??= new PersianDateSettings();
        persian.FontFamily = NormalizeFontName(persian.FontFamily, "Segoe UI", notes, "Persian date font");
        persian.FontSize = ClampSize(persian.FontSize, 20, notes, "Persian date font size");
        persian.FontWeight = ClampWeight(persian.FontWeight, notes, "Persian date font weight");
        persian.Color = NormalizeColor(persian.Color, "#FFE9E9E9", notes, "Persian date colour");

        var gregorian = dates.Gregorian ??= new GregorianDateSettings();
        gregorian.FontFamily = NormalizeFontName(gregorian.FontFamily, "Segoe UI", notes, "Gregorian date font");
        gregorian.FontSize = ClampSize(gregorian.FontSize, 18, notes, "Gregorian date font size");
        gregorian.FontWeight = ClampWeight(gregorian.FontWeight, notes, "Gregorian date font weight");
        gregorian.Color = NormalizeColor(gregorian.Color, "#FFB8BCC6", notes, "Gregorian date colour");

        dates.LineSpacing = Clamp(dates.LineSpacing, 0, 80, 6, notes, "Line spacing", onlyIfOutOfRange: true);

        var appearance = settings.Appearance ??= new AppearanceSettings();
        appearance.BackgroundColor = NormalizeColor(appearance.BackgroundColor, "#FF16181D", notes, "Background colour");
        appearance.BackgroundOpacity = Clamp(appearance.BackgroundOpacity, 0, 100, 72, notes, "Background opacity", onlyIfOutOfRange: true);
        appearance.WindowOpacity = Clamp(appearance.WindowOpacity, 20, 100, 100, notes, "Window opacity", onlyIfOutOfRange: true);
        appearance.CornerRadius = Clamp(appearance.CornerRadius, 0, 120, 18, notes, "Corner radius", onlyIfOutOfRange: true);
        appearance.BorderColor = NormalizeColor(appearance.BorderColor, "#33FFFFFF", notes, "Border colour");
        appearance.BorderThickness = Clamp(appearance.BorderThickness, 0, 12, 1, notes, "Border thickness", onlyIfOutOfRange: true);
        appearance.Padding = Clamp(appearance.Padding, 0, 160, 24, notes, "Padding", onlyIfOutOfRange: true);
        appearance.LineGap = Clamp(appearance.LineGap, 0, 80, 6, notes, "Line gap", onlyIfOutOfRange: true);
        appearance.ShadowOpacity = Clamp(appearance.ShadowOpacity, 0, 100, 55, notes, "Shadow opacity", onlyIfOutOfRange: true);
        appearance.CardShadow = Clamp(appearance.CardShadow, 0, 100, 0, notes, "Card shadow", onlyIfOutOfRange: true);
        appearance.MinWidth = Clamp(appearance.MinWidth, 0, 4000, 0, notes, "Minimum width", onlyIfOutOfRange: true);
        appearance.MinHeight = Clamp(appearance.MinHeight, 0, 4000, 0, notes, "Minimum height", onlyIfOutOfRange: true);
        if (appearance.BackgroundMode == BackgroundMode.Transparent && appearance.ShowBorder && appearance.BorderThickness == 0)
        {
            appearance.ShowBorder = false;
        }

        var window = settings.Window ??= new WindowSettings();
        window.AutoHideDelaySeconds = Clamp(window.AutoHideDelaySeconds, 0, 600, 1, notes, "Auto-hide delay", onlyIfOutOfRange: true);
        window.HiddenForProcesses = (window.HiddenForProcesses ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim().ToLowerInvariant())
            .Distinct()
            .Take(64)
            .ToList();

        var monitor = settings.Monitor ??= new MonitorSettings();
        monitor.DefaultMarginRight = Clamp(monitor.DefaultMarginRight, -4000, 8000, 48, notes, "Right margin", onlyIfOutOfRange: true);
        monitor.DefaultMarginTop = Clamp(monitor.DefaultMarginTop, -4000, 8000, 48, notes, "Top margin", onlyIfOutOfRange: true);
        if (monitor.Target == MonitorTarget.Specific && string.IsNullOrWhiteSpace(monitor.TargetDeviceName))
        {
            notes.Add("A specific monitor was selected but none was remembered; falling back to automatic placement.");
            monitor.Target = MonitorTarget.Automatic;
        }

        var hotkeys = settings.Hotkeys ??= new HotkeyBindings();
        NormalizeHotkey(hotkeys.ShowHide, notes, "Show / hide hotkey");
        NormalizeHotkey(hotkeys.ToggleClickThrough, notes, "Click-through hotkey");
        NormalizeHotkey(hotkeys.OpenSettings, notes, "Settings hotkey");

        var startup = settings.Startup ??= new StartupSettings();
        startup.StartupDelaySeconds = Clamp(startup.StartupDelaySeconds, 0, 120, 3, notes, "Startup delay", onlyIfOutOfRange: true);

        settings.Presets = NormalizePresets(settings.Presets, notes);
        return notes;
    }

    /// <summary>Raises any duplicate global hotkey to a logged warning (registration happens later).</summary>
    public static IReadOnlyList<string> FindHotkeyConflicts(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var conflicts = new List<string>();
        var seen = new Dictionary<(int, int), string>();

        foreach (var (name, hotkey) in settings.AllHotkeys)
        {
            if (!hotkey.Enabled || hotkey.IsEmpty)
            {
                continue;
            }

            var key = (hotkey.Modifiers, hotkey.VirtualKey);
            if (seen.TryGetValue(key, out string? other))
            {
                conflicts.Add($"{name} uses the same key combination as {other}.");
            }
            else
            {
                seen[key] = name;
            }
        }

        return conflicts;
    }

    private static List<AppearancePreset> NormalizePresets(List<AppearancePreset>? presets, List<string> notes)
    {
        var builtIns = DefaultSettings.CreateBuiltInPresets();
        var supplied = presets ?? [];
        var result = new List<AppearancePreset>();

        // Built-ins always exist, in their canonical order; a user-modified copy
        // of a built-in is respected as long as it still claims that name.
        foreach (var builtIn in builtIns)
        {
            var match = supplied.FirstOrDefault(p => string.Equals(p.Name, builtIn.Name, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                result.Add(builtIn);
                continue;
            }

            match.IsBuiltIn = true;
            result.Add(match);
        }

        var seenNames = new HashSet<string>(result.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var preset in supplied.Where(p => !p.IsBuiltIn && !string.IsNullOrWhiteSpace(p.Name)))
        {
            if (!seenNames.Add(preset.Name!))
            {
                notes.Add($"Duplicate preset \"{preset.Name}\" ignored.");
                continue;
            }

            NormalizePreset(preset, notes);
            result.Add(preset);
        }

        if (result.Count == 0)
        {
            result.AddRange(builtIns);
        }

        return result;
    }

    private static void NormalizePreset(AppearancePreset preset, List<string> notes)
    {
        preset.Name = preset.Name!.Trim();
        preset.BackgroundColor = NormalizeColor(preset.BackgroundColor, "#FF16181D", notes, $"Preset \"{preset.Name}\" background");
        preset.BorderColor = NormalizeColor(preset.BorderColor, "#33FFFFFF", notes, $"Preset \"{preset.Name}\" border");
        preset.ClockColor = NormalizeColor(preset.ClockColor, "#FFFFFFFF", notes, $"Preset \"{preset.Name}\" clock colour");
        preset.PersianDateColor = NormalizeColor(preset.PersianDateColor, "#FFE9E9E9", notes, $"Preset \"{preset.Name}\" Persian colour");
        preset.GregorianDateColor = NormalizeColor(preset.GregorianDateColor, "#FFB8BCC6", notes, $"Preset \"{preset.Name}\" Gregorian colour");
        preset.BackgroundOpacity = Clamp(preset.BackgroundOpacity, 0, 100, 72, notes, $"Preset \"{preset.Name}\" opacity");
        preset.ClockFontSize = ClampSize(preset.ClockFontSize, 66, notes, $"Preset \"{preset.Name}\" clock size");
        preset.PersianFontSize = ClampSize(preset.PersianFontSize, 20, notes, $"Preset \"{preset.Name}\" Persian size");
        preset.GregorianFontSize = ClampSize(preset.GregorianFontSize, 18, notes, $"Preset \"{preset.Name}\" Gregorian size");
    }

    private static void NormalizeHotkey(HotkeySettings hotkey, List<string> notes, string label)
    {
        // Only the four documented MOD_* bits are legal.
        hotkey.Modifiers &= 0x0F;
        if (hotkey.VirtualKey is < 0 or > 0xFF)
        {
            notes.Add($"{label} has an invalid key code; it has been cleared.");
            hotkey.VirtualKey = 0;
            hotkey.Modifiers = 0;
        }

        if (hotkey.VirtualKey == 0)
        {
            hotkey.Enabled = false;
            hotkey.Display = null;
        }

        if (!hotkey.Enabled)
        {
            hotkey.Display = hotkey.VirtualKey == 0 ? null : hotkey.Display;
        }
    }

    private static string NormalizeColor(string? value, string fallback, List<string> notes, string label)
    {
        if (ColorUtil.TryParse(value, out uint argb))
        {
            return ColorUtil.ToHex(argb);
        }

        notes.Add($"{label} \"{value}\" is not a valid colour; using {fallback}.");
        return fallback;
    }

    private static string NormalizeFontName(string? value, string fallback, List<string> notes, string label)
    {
        if (!string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 128)
        {
            return value.Trim();
        }

        notes.Add($"{label} was empty; using {fallback}.");
        return fallback;
    }

    private static int ClampWeight(int weight, List<string> notes, string label)
    {
        int clamped = Math.Clamp(weight, 1, 999);
        if (clamped != weight)
        {
            notes.Add($"{label} {weight} out of range; using {clamped}.");
        }

        return clamped;
    }

    private static double ClampSize(double size, double fallback, List<string> notes, string label)
    {
        if (double.IsNaN(size) || double.IsInfinity(size) || size < MinFontSize || size > MaxFontSize)
        {
            notes.Add($"{label} {size} out of range; using {fallback}.");
            return fallback;
        }

        return size;
    }

    private static int Clamp(int value, int min, int max, int fallback, List<string> notes, string label, bool onlyIfOutOfRange = false)
    {
        if (value < min || value > max)
        {
            int clamped = Math.Clamp(value, min, max);
            notes.Add(onlyIfOutOfRange
                ? $"{label} {value} out of range; clamped to {clamped}."
                : $"{label} {value} out of range; using {clamped}.");
            return clamped;
        }

        return value;
    }

    private static double Clamp(double value, double min, double max, double fallback, List<string> notes, string label, bool onlyIfOutOfRange = false)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max)
        {
            double clamped = double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
            notes.Add(onlyIfOutOfRange
                ? $"{label} {value} out of range; clamped to {clamped}."
                : $"{label} {value} out of range; using {clamped}.");
            return clamped;
        }

        return value;
    }
}