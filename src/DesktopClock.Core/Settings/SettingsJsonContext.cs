using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopClock.Core.Settings;

/// <summary>
/// JSON (de)serialisation of <see cref="AppSettings"/>.
/// </summary>
/// <remarks>
/// <para>
/// Source-generated contracts are used so the serializer works identically in
/// a normal build, a single-file publish and a Native AOT publish: reflection
/// based JSON is the usual reason single-file AOT builds fail at runtime.
/// </para>
/// <para>
/// Reading is tolerant by design. A property that cannot be parsed is skipped
/// rather than fatal, so one bad line in a hand-edited file cannot cost the
/// user the rest of their configuration; <see cref="SettingsValidator"/> then
/// repairs the resulting object.
/// </para>
/// </remarks>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(AppearancePreset))]
[JsonSerializable(typeof(List<AppearancePreset>))]
public partial class SettingsJsonContext : JsonSerializerContext
{
}

/// <summary>Static helpers over <see cref="SettingsJsonContext"/>.</summary>
public static class SettingsSerializer
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    /// <summary>Serialises to indented UTF-8 JSON with a BOM-free byte form suitable for atomic writes.</summary>
    public static string Serialize(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);
    }

    /// <summary>Parses JSON; throws <see cref="JsonException"/> when the document is unusable.</summary>
    public static AppSettings DeserializeJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
    }

    /// <summary>
    /// Parses JSON, returning <see langword="null"/> and a message on failure so
    /// callers can quarantine the file instead of crashing at startup.
    /// </summary>
    public static AppSettings? TryDeserialize(string json, out string? error)
    {
        try
        {
            error = null;
            return DeserializeJson(json);
        }
        catch (JsonException ex)
        {
            error = ex.Message;
            return null;
        }
        catch (NotSupportedException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private static JsonSerializerOptions CreateOptions() =>
        new(SettingsJsonContext.Default.Options)
        {
            // Keep Persian and Arabic text readable in the exported file instead of
            // turning it into \u06F1 escapes, without allowing raw HTML through.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true,
        };
}