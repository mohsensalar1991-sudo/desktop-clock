using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// Settings persistence tests: defaults, validation, corruption recovery,
/// migration and atomic saving.
/// </summary>
public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder;
    private readonly FakeEnvironment _environment;

    public SettingsStoreTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "DesktopClockTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _environment = new FakeEnvironment(_folder);
    }

    [Fact]
    public void FirstRunWritesDefaults()
    {
        var store = new SettingsStore(_environment);
        var result = store.Load();

        Assert.True(File.Exists(store.Path));
        Assert.False(result.RecoveredFromError);
        Assert.NotNull(result.Settings.Clock);
        Assert.True(result.Settings.Clock.ShowClock);
        Assert.Equal(AppSettings.CurrentSchemaVersion, result.Settings.SchemaVersion);
        Assert.Contains(result.Settings.Presets, preset => preset.Name == DefaultSettings.ClassicPresetName);
    }

    [Fact]
    public void RoundTripsEveryValue()
    {
        var settings = DefaultSettings.Create();
        settings.Clock.FontFamily = "Consolas";
        settings.Clock.FontSize = 88;
        settings.Clock.Numerals = Core.Formatting.NumeralSystem.Persian;
        settings.Dates.Order = StackOrder.GregorianFirst;
        settings.Appearance.BackgroundOpacity = 42;
        settings.Appearance.ShowBorder = true;
        settings.Window.HiddenForProcesses.Add("vlc");
        settings.Monitor.X = -1920;
        settings.Monitor.Y = 120;
        settings.Monitor.TargetDeviceName = @"\\.\DISPLAY2";
        settings.Hotkeys.ToggleClickThrough.Enabled = true;
        settings.Hotkeys.ToggleClickThrough.Modifiers = 6;
        settings.Hotkeys.ToggleClickThrough.VirtualKey = 0x43;
        settings.Startup.RunAtWindowsStartup = true;

        var store = new SettingsStore(_environment);
        Assert.True(store.Save(settings));

        var reloaded = store.Load().Settings;

        Assert.Equal("Consolas", reloaded.Clock.FontFamily);
        Assert.Equal(88, reloaded.Clock.FontSize);
        Assert.Equal(Core.Formatting.NumeralSystem.Persian, reloaded.Clock.Numerals);
        Assert.Equal(StackOrder.GregorianFirst, reloaded.Dates.Order);
        Assert.Equal(42, reloaded.Appearance.BackgroundOpacity);
        Assert.True(reloaded.Appearance.ShowBorder);
        Assert.Contains("vlc", reloaded.Window.HiddenForProcesses);
        Assert.Equal(-1920, reloaded.Monitor.X);
        Assert.Equal(120, reloaded.Monitor.Y);
        Assert.Equal(@"\\.\DISPLAY2", reloaded.Monitor.TargetDeviceName);
        Assert.True(reloaded.Hotkeys.ToggleClickThrough.Enabled);
        Assert.Equal(0x43, reloaded.Hotkeys.ToggleClickThrough.VirtualKey);
        Assert.True(reloaded.Startup.RunAtWindowsStartup);
    }

    [Fact]
    public void EnumsAreWrittenByNameSoAReorderingCannotBreakFiles()
    {
        var settings = DefaultSettings.Create();
        settings.Dates.Persian.Format = PersianDateFormat.Numeric;

        string json = SettingsSerializer.Serialize(settings);
        Assert.Contains("\"Numeric\"", json);

        // And a hand-written name is accepted.
        var parsed = SettingsSerializer.DeserializeJson(json.Replace("\"Numeric\"", "\"DayMonth\"", StringComparison.Ordinal));
        Assert.Equal(PersianDateFormat.DayMonth, parsed.Dates.Persian.Format);
    }

    [Fact]
    public void BrokenFileIsQuarantinedAndDefaultsAreUsed()
    {
        var store = new SettingsStore(_environment);
        File.WriteAllText(store.Path, "{ this is not json ");

        var result = store.Load();

        Assert.True(result.RecoveredFromError);
        Assert.NotEmpty(result.Notes);
        Assert.True(File.Exists(store.Path)); // rewritten with valid defaults
        Assert.NotEmpty(Directory.GetFiles(_folder, "settings.invalid-*.json")); // original preserved
    }

    [Fact]
    public void PartiallyBrokenFileKeepsGoodValues()
    {
        var store = new SettingsStore(_environment);
        File.WriteAllText(
            store.Path,
            """
            {
              "schemaVersion": 1,
              "clock": { "fontSize": 120, "showSeconds": false },
              "appearance": { "cornerRadius": 5 }
            }
            """);

        var result = store.Load();

        Assert.False(result.RecoveredFromError);
        Assert.Equal(120, result.Settings.Clock.FontSize);
        Assert.False(result.Settings.Clock.ShowSeconds);
        Assert.Equal(5, result.Settings.Appearance.CornerRadius);
    }

    [Theory]
    [InlineData(-5.0)]
    [InlineData(0.0)]
    [InlineData(100000.0)]
    [InlineData(double.NaN)]
    public void InvalidNumbersAreRepaired(double fontSize)
    {
        var settings = DefaultSettings.Create();
        settings.Clock.FontSize = fontSize;

        var notes = SettingsValidator.Normalize(settings);

        Assert.InRange(settings.Clock.FontSize, SettingsValidator.MinFontSize, SettingsValidator.MaxFontSize);
        Assert.NotEmpty(notes);
    }

    [Fact]
    public void InvalidColorsAreRepaired()
    {
        var settings = DefaultSettings.Create();
        settings.Clock.Color = "not a colour";
        settings.Dates.Persian.Color = "#12";
        settings.Appearance.BackgroundColor = "#GGGGGG";

        SettingsValidator.Normalize(settings);

        Assert.True(ColorUtil.TryParse(settings.Clock.Color, out _));
        Assert.True(ColorUtil.TryParse(settings.Dates.Persian.Color, out _));
        Assert.True(ColorUtil.TryParse(settings.Appearance.BackgroundColor, out _));
    }

    [Fact]
    public void OpacityIsClampedToTheUsableRange()
    {
        var settings = DefaultSettings.Create();
        settings.Appearance.WindowOpacity = 0;   // would make the clock invisible
        settings.Appearance.BackgroundOpacity = 500;

        SettingsValidator.Normalize(settings);

        Assert.InRange(settings.Appearance.WindowOpacity, 20, 100);
        Assert.InRange(settings.Appearance.BackgroundOpacity, 0, 100);
    }

    [Fact]
    public void BuiltInPresetsAlwaysExistEvenWhenTheFileOmitsThem()
    {
        var settings = DefaultSettings.Create();
        settings.Presets.Clear();

        SettingsValidator.Normalize(settings);

        Assert.Contains(settings.Presets, preset => preset.Name == DefaultSettings.MinimalPresetName);
        Assert.Contains(settings.Presets, preset => preset.Name == DefaultSettings.ClassicPresetName);
        Assert.Contains(settings.Presets, preset => preset.Name == DefaultSettings.CinemaPresetName);
    }

    [Fact]
    public void SpecificMonitorWithoutADeviceFallsBackToAutomatic()
    {
        var settings = DefaultSettings.Create();
        settings.Monitor.Target = MonitorTarget.Specific;
        settings.Monitor.TargetDeviceName = "  ";

        SettingsValidator.Normalize(settings);

        Assert.Equal(MonitorTarget.Automatic, settings.Monitor.Target);
    }

    [Fact]
    public void StartupRegistrationRoundTripsThroughTheEnvironment()
    {
        Assert.False(_environment.GetRunAtLogin());

        _environment.SetRunAtLogin(true, @"C:\Apps\DesktopClock.exe", "--startup");
        Assert.True(_environment.GetRunAtLogin());

        _environment.SetRunAtLogin(false, string.Empty, string.Empty);
        Assert.False(_environment.GetRunAtLogin());
    }

    [Fact]
    public void SaveIsAtomicAndLeavesNoTemporaryFile()
    {
        var store = new SettingsStore(_environment);
        var settings = DefaultSettings.Create();

        Assert.True(store.Save(settings));
        Assert.True(store.Save(settings));

        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
        Assert.Single(Directory.GetFiles(_folder, "settings.json"));
    }

    [Fact]
    public void ExportAndImportRoundTrip()
    {
        var store = new SettingsStore(_environment);
        var settings = DefaultSettings.Create();
        settings.Clock.FontSize = 101;

        string exportPath = Path.Combine(_folder, "exported.json");
        store.Export(settings, exportPath);
        Assert.True(File.Exists(exportPath));

        var imported = store.Import(exportPath, out string? error, out _);
        Assert.Null(error);
        Assert.NotNull(imported);
        Assert.Equal(101, imported!.Clock.FontSize);
    }

    [Fact]
    public void ImportRejectsGarbage()
    {
        var store = new SettingsStore(_environment);
        string path = Path.Combine(_folder, "garbage.json");
        File.WriteAllText(path, "][");

        var imported = store.Import(path, out string? error, out _);

        Assert.Null(imported);
        Assert.NotNull(error);
    }

    [Fact]
    public void NewerSchemaIsAcceptedWithAWarning()
    {
        var store = new SettingsStore(_environment);
        File.WriteAllText(store.Path, """{ "schemaVersion": 99, "clock": { "fontSize": 50 } }""");

        var result = store.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, result.Settings.SchemaVersion);
        Assert.Equal(50, result.Settings.Clock.FontSize);
        Assert.Contains(result.Notes, note => note.Contains("newer version", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// v1.0.0 and v1.0.1 wrote <c>fixedSize: false</c> without ever using it,
    /// so a file from either version must come out of the upgrade with the
    /// fixed background on. The upgrade is the default of v1.0.2.
    /// </summary>
    [Fact]
    public void SchemaOneUpgradesToAFixedBackground()
    {
        var store = new SettingsStore(_environment);
        File.WriteAllText(
            store.Path,
            """
            {
              "schemaVersion": 1,
              "appearance": { "backgroundOpacity": 80, "fixedSize": false }
            }
            """);

        var result = store.Load();

        Assert.True(result.Settings.Appearance.FixedSize);
        Assert.Equal(AppSettings.CurrentSchemaVersion, result.Settings.SchemaVersion);
        Assert.Equal(80, result.Settings.Appearance.BackgroundOpacity);
        Assert.Contains(result.Notes, note => note.Contains("schema 2", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A choice made in v1.0.2 or later is the user's and must survive a load.</summary>
    [Fact]
    public void SchemaTwoKeepsTheStoredFixedSizeChoice()
    {
        var store = new SettingsStore(_environment);
        File.WriteAllText(
            store.Path,
            """
            {
              "schemaVersion": 2,
              "appearance": { "fixedSize": false, "cardShadow": 40 },
              "clock": { "alignment": "Left" }
            }
            """);

        var result = store.Load();

        Assert.False(result.Settings.Appearance.FixedSize);
        Assert.Equal(40, result.Settings.Appearance.CardShadow);
        Assert.Equal(TextAlignment.Left, result.Settings.Clock.Alignment);
        Assert.DoesNotContain(result.Notes, note => note.Contains("schema 2", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FixedSizeIsOnByDefault()
    {
        Assert.True(new AppearanceSettings().FixedSize);
        Assert.True(DefaultSettings.Create().Appearance.FixedSize);
        Assert.Equal(AppSettings.CurrentSchemaVersion, DefaultSettings.Create().SchemaVersion);
    }

    [Fact]
    public void CardShadowAndAlignmentAreValidated()
    {
        var settings = DefaultSettings.Create();
        settings.Appearance.CardShadow = 500;
        settings.Clock.Alignment = (TextAlignment)42;

        var notes = SettingsValidator.Normalize(settings);

        Assert.InRange(settings.Appearance.CardShadow, 0, 100);
        Assert.Equal(TextAlignment.Center, settings.Clock.Alignment);
        Assert.NotEmpty(notes);

        settings.Appearance.CardShadow = -5;
        Assert.NotEmpty(SettingsValidator.Normalize(settings));
        Assert.InRange(settings.Appearance.CardShadow, 0, 100);
    }

    [Fact]
    public void CloningIsDeep()
    {
        var settings = DefaultSettings.Create();
        var clone = settings.Clone();

        clone.Clock.FontSize = 12;
        clone.Window.HiddenForProcesses.Add("mpv");

        Assert.NotEqual(12, settings.Clock.FontSize);
        Assert.Empty(settings.Window.HiddenForProcesses);
    }

    [Fact]
    public void RestoreDefaultsKeepsPresetsAndResetsValues()
    {
        var settings = DefaultSettings.Create();
        settings.Clock.FontSize = 200;
        string presetName = settings.Presets[0].Name;

        DefaultSettings.RestoreDefaults(settings);

        Assert.NotEqual(200, settings.Clock.FontSize);
        Assert.Contains(settings.Presets, preset => preset.Name == presetName);
    }

    [Fact]
    public void DuplicateHotkeysAreReported()
    {
        var settings = DefaultSettings.Create();
        settings.Hotkeys.ToggleClickThrough = new HotkeySettings
        {
            Enabled = true,
            Modifiers = settings.Hotkeys.ShowHide.Modifiers,
            VirtualKey = settings.Hotkeys.ShowHide.VirtualKey,
        };

        var conflicts = SettingsValidator.FindHotkeyConflicts(settings);
        Assert.Single(conflicts);
    }

    [Fact]
    public void FileLogCreatesABoundedDailyFile()
    {
        var log = new FileLog(_folder, "test");
        log.Info("hello");
        log.Error("boom", new InvalidOperationException("inner"));

        Assert.True(File.Exists(log.CurrentFile));
        string contents = File.ReadAllText(log.CurrentFile);
        Assert.Contains("hello", contents);
        Assert.Contains("inner", contents);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>In-memory registry so startup tests never touch the real HKCU.</summary>
    private sealed class FakeEnvironment : IAppEnvironment
    {
        private bool _runAtLogin;
        private string _command = string.Empty;

        public FakeEnvironment(string folder) => DataDirectory = folder;

        public string DataDirectory { get; }

        public bool IsPortable => false;

        public bool RunAtLoginSupported => true;

        public string ExecutablePath => @"C:\Apps\DesktopClock.exe";

        public string ApplicationVersion => "1.0.0-test";

        public bool GetRunAtLogin() => _runAtLogin;

        public void SetRunAtLogin(bool enabled, string executablePath, string arguments)
        {
            _runAtLogin = enabled;
            _command = enabled ? $"\"{executablePath}\" {arguments}" : string.Empty;
        }

        public void WaitForOtherInstance(int milliseconds)
        {
        }

        public void SignalExistingInstance()
        {
        }
    }
}