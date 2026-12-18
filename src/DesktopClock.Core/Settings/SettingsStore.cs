using DesktopClock.Core.Logging;

namespace DesktopClock.Core.Settings;

/// <summary>Result of a load or save attempt.</summary>
/// <param name="Settings">The settings in effect; never null.</param>
/// <param name="Path">The file that was read or written.</param>
/// <param name="Notes">Repairs, migrations and warnings worth logging.</param>
/// <param name="RecoveredFromError">True when the stored file was unusable and defaults were used.</param>
public readonly record struct SettingsLoadResult(AppSettings Settings, string Path, IReadOnlyList<string> Notes, bool RecoveredFromError);

/// <summary>
/// Loads and saves the configuration file with atomic writes, corruption
/// recovery and one-step migration.
/// </summary>
/// <remarks>
/// Writing goes to a temporary file in the same folder and is then moved over
/// the real one. Windows only guarantees the rename is atomic on the same
/// volume, and a half-written settings.json is the most likely way for this
/// application to lose a user's configuration, so it is worth the extra call.
/// </remarks>
public sealed class SettingsStore
{
    public const string FileName = "settings.json";

    private readonly IAppEnvironment _environment;
    private readonly ILog? _log;

    public SettingsStore(IAppEnvironment environment, ILog? log = null)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _log = log;
    }

    /// <summary>Full path of the configuration file.</summary>
    public string Path => System.IO.Path.Combine(_environment.DataDirectory, FileName);

    /// <summary>Loads the configuration, falling back to defaults with a backup when it is broken.</summary>
    public SettingsLoadResult Load()
    {
        string path = Path;
        var notes = new List<string>();
        Directory.CreateDirectory(_environment.DataDirectory);

        if (!File.Exists(path))
        {
            _log?.Info($"No configuration at {path}; starting from defaults.");
            var defaults = DefaultSettings.Create();
            Save(defaults);
            return new SettingsLoadResult(defaults, path, notes, RecoveredFromError: false);
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (IOException ex)
        {
            _log?.Error($"Could not read {path}", ex);
            return new SettingsLoadResult(DefaultSettings.Create(), path, ["The configuration file could not be read."], true);
        }
        catch (UnauthorizedAccessException ex)
        {
            _log?.Error($"Access denied reading {path}", ex);
            return new SettingsLoadResult(DefaultSettings.Create(), path, ["The configuration file could not be read (access denied)."], true);
        }

        var loaded = SettingsSerializer.TryDeserialize(json, out string? error);
        if (loaded is null)
        {
            string backup = QuarantineBrokenFile(path);
            _log?.Error($"Configuration at {path} is invalid ({error}). Preserved as {backup}; using defaults.");
            notes.Add($"settings.json was invalid and has been preserved as {System.IO.Path.GetFileName(backup)}. Default settings are in effect.");
            var defaults = DefaultSettings.Create();
            Save(defaults);
            return new SettingsLoadResult(defaults, path, notes, true);
        }

        Migrate(loaded, notes);
        notes.AddRange(SettingsValidator.Normalize(loaded));
        notes.AddRange(SettingsValidator.FindHotkeyConflicts(loaded));

        foreach (string note in notes)
        {
            _log?.Warn(note);
        }

        _log?.Info($"Configuration loaded from {path} (schema {loaded.SchemaVersion}).");
        return new SettingsLoadResult(loaded, path, notes, false);
    }

    /// <summary>Writes the configuration atomically; returns false and logs on failure.</summary>
    public bool Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        try
        {
            Directory.CreateDirectory(_environment.DataDirectory);
            settings.LastSavedUtc = DateTimeOffset.UtcNow;
            string json = SettingsSerializer.Serialize(settings);

            string path = Path;
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, json);

            // File.Move with overwrite maps to MoveFileEx(MOVEFILE_REPLACE_EXISTING):
            // a single atomic replace, so a crash mid-save leaves either the old file
            // or the new one, never a truncated mixture.
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _log?.Error("Could not save the configuration.", ex);
            return false;
        }
    }

    /// <summary>Copies settings to a user-chosen file (Export).</summary>
    public void Export(AppSettings settings, string destinationPath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        string json = SettingsSerializer.Serialize(settings);
        string? directory = System.IO.Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(destinationPath, json);
        _log?.Info($"Settings exported to {destinationPath}.");
    }

    /// <summary>Reads an exported file; returns null and a message when it is not a valid configuration.</summary>
    public AppSettings? Import(string sourcePath, out string? error, out IReadOnlyList<string> notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        var collected = new List<string>();

        try
        {
            string json = File.ReadAllText(sourcePath);
            var imported = SettingsSerializer.TryDeserialize(json, out error);
            if (imported is null)
            {
                notes = collected;
                return null;
            }

            Migrate(imported, collected);
            collected.AddRange(SettingsValidator.Normalize(imported));
            notes = collected;
            return imported;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            notes = collected;
            return null;
        }
    }

    /// <summary>Keeps an unreadable file around instead of deleting the user's data.</summary>
    private string QuarantineBrokenFile(string path)
    {
        string backup = System.IO.Path.Combine(
            _environment.DataDirectory,
            $"settings.invalid-{DateTime.Now:yyyyMMdd-HHmmss}.json");

        try
        {
            File.Copy(path, backup, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn($"Could not preserve the invalid configuration file: {ex.Message}");
        }

        return backup;
    }

    /// <summary>
    /// Upgrades older schema versions in place.
    /// </summary>
    /// <remarks>
    /// Schema 1 (v1.0.0 and v1.0.1) wrote <c>fixedSize</c> but never used it,
    /// so every v1 file carries <c>false</c>. The fixed background is the new
    /// default, and a stored <c>false</c> from that version does not mean the
    /// user chose it — so it is switched on during the upgrade. From schema 2 on,
    /// the stored value is the user's.
    /// </remarks>
    private static void Migrate(AppSettings settings, List<string> notes)
    {
        if (settings.SchemaVersion <= 0)
        {
            settings.SchemaVersion = 1;
            notes.Add("Configuration had no schema version; assumed version 1.");
        }

        if (settings.SchemaVersion < 2)
        {
            settings.Appearance ??= new AppearanceSettings();
            settings.Appearance.FixedSize = true;
            notes.Add("Configuration upgraded to schema 2: fixed background size is now enabled.");
            settings.SchemaVersion = 2;
        }

        if (settings.SchemaVersion > AppSettings.CurrentSchemaVersion)
        {
            notes.Add($"Configuration was written by a newer version (schema {settings.SchemaVersion}); unknown values were ignored.");
            settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        }
    }
}