using System.Text.Json;

namespace DesktopClock.App.SettingsUi;

/// <summary>The settings window's own state: the last window size it had.</summary>
internal sealed class UiState
{
    /// <summary>Client width in 96-DPI units, or null for the default.</summary>
    public int? WindowWidth { get; set; }

    /// <summary>Client height in 96-DPI units, or null for the default.</summary>
    public int? WindowHeight { get; set; }
}

/// <summary>
/// Keeps the settings window's own state in settings.ui.json beside the clock's
/// settings.json.
/// </summary>
/// <remarks>
/// Deliberately separate from the clock's <c>AppSettings</c>: the window size
/// must never change the clock's appearance or calendar settings, and the clock's
/// configuration schema stays exactly as it is. Sizes are stored in 96-DPI units
/// so opening the window on a display with another DPI does not inflate them,
/// and a value that is missing, malformed or out of range is ignored rather
/// than rejected: an unreadable file simply falls back to the defaults, in the
/// same spirit as the clock's own settings file.
/// </remarks>
internal sealed class UiStateStore
{
    public const string FileName = "settings.ui.json";
    public const int MinSize = 200;
    public const int MaxSize = 10000;

    private readonly string _path;

    public UiStateStore(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        // Qualified: the Path property below shadows System.IO.Path in this class.
        _path = System.IO.Path.Combine(dataDirectory, FileName);
    }

    /// <summary>Full path of the window-state file.</summary>
    public string Path => _path;

    /// <summary>Reads the stored state; anything missing or invalid is ignored.</summary>
    public UiState Load()
    {
        var state = new UiState();

        try
        {
            if (!File.Exists(_path))
            {
                return state;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return state;
            }

            if (root.TryGetProperty("windowWidth", out JsonElement width)
                && width.TryGetInt32(out int w) && w is >= MinSize and <= MaxSize)
            {
                state.WindowWidth = w;
            }

            if (root.TryGetProperty("windowHeight", out JsonElement height)
                && height.TryGetInt32(out int h) && h is >= MinSize and <= MaxSize)
            {
                state.WindowHeight = h;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A state file that cannot be read is the same as no state file.
        }

        return state;
    }

    /// <summary>Writes the state atomically; returns false and keeps the old file on failure.</summary>
    public bool Save(UiState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        try
        {
            string? directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("version", 1);
                if (state.WindowWidth is int width)
                {
                    writer.WriteNumber("windowWidth", Math.Clamp(width, MinSize, MaxSize));
                }

                if (state.WindowHeight is int height)
                {
                    writer.WriteNumber("windowHeight", Math.Clamp(height, MinSize, MaxSize));
                }

                writer.WriteEndObject();
            }

            // Written to a temporary file in the same folder and moved over the
            // real one, the same atomic replace the clock's settings use.
            string temporary = _path + ".tmp";
            File.WriteAllBytes(temporary, stream.ToArray());
            File.Move(temporary, _path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
