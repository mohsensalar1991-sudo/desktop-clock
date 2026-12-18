using System.Text.Json;
using DesktopClock.Core.Localization;

namespace DesktopClock.App.SettingsUi;

/// <summary>
/// The settings window's own state: the last window size it had and the
/// language it was shown in.
/// </summary>
internal sealed class UiState
{
    /// <summary>Client width in 96-DPI units, or null for the default.</summary>
    public int? WindowWidth { get; set; }

    /// <summary>Client height in 96-DPI units, or null for the default.</summary>
    public int? WindowHeight { get; set; }

    /// <summary>
    /// The interface language of the settings window, the tray and the clock's
    /// menu, or null for English. Named UiLanguage, not Language, so it does
    /// not shadow the type name inside this class.
    /// </summary>
    public Language? UiLanguage { get; set; }
}

/// <summary>
/// Keeps the settings window's own state in settings.ui.json beside the clock's
/// settings.json.
/// </summary>
/// <remarks>
/// Deliberately separate from the clock's <c>AppSettings</c>: neither the
/// window size nor the interface language may change the clock's appearance or
/// calendar settings, and the clock's configuration schema stays exactly as it
/// is. Sizes are stored in 96-DPI units so opening the window on a display
/// with another DPI does not inflate them; the language is stored by code
/// ("en"/"fa"). A value that is missing, malformed or out of range is ignored
/// on its own rather than rejecting the file: an unreadable file simply falls
/// back to the defaults (English, the design size), in the same spirit as the
/// clock's own settings file.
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

            // The value kind is checked first: TryGetInt32 throws rather than
            // returning false when the element is not a number, and one wrongly
            // typed size must not stop the language (or the whole file) from
            // being read.
            if (root.TryGetProperty("windowWidth", out JsonElement width)
                && width.ValueKind == JsonValueKind.Number
                && width.TryGetInt32(out int w) && w is >= MinSize and <= MaxSize)
            {
                state.WindowWidth = w;
            }

            if (root.TryGetProperty("windowHeight", out JsonElement height)
                && height.ValueKind == JsonValueKind.Number
                && height.TryGetInt32(out int h) && h is >= MinSize and <= MaxSize)
            {
                state.WindowHeight = h;
            }

            if (root.TryGetProperty("language", out JsonElement language)
                && language.ValueKind == JsonValueKind.String
                && TryParseLanguage(language.GetString(), out Language parsed))
            {
                state.UiLanguage = parsed;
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
                if (state.UiLanguage is Language uiLanguage)
                {
                    writer.WriteString("language", uiLanguage == Language.Persian ? "fa" : "en");
                }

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

    /// <summary>
    /// Reads a stored language: "en"/"fa" in any case, or the enum name
    /// ("English"/"Persian"). Anything else is ignored, so the window opens in
    /// English.
    /// </summary>
    private static bool TryParseLanguage(string? text, out Language language)
    {
        switch (text?.Trim())
        {
            case null:
                language = Language.English;
                return false;

            case var value when string.Equals(value, "en", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "English", StringComparison.OrdinalIgnoreCase):
                language = Language.English;
                return true;

            case var value when string.Equals(value, "fa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "Persian", StringComparison.OrdinalIgnoreCase):
                language = Language.Persian;
                return true;

            default:
                language = Language.English;
                return false;
        }
    }
}
