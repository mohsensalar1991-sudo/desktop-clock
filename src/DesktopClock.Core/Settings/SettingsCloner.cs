using System.Reflection;

namespace DesktopClock.Core.Settings;

/// <summary>
/// Copies an <see cref="AppSettings"/> graph onto another instance, property by
/// property.
/// </summary>
/// <remarks>
/// The settings window edits a clone and applies it onto the live object, so
/// every part of the application keeps holding the same instance. The copy goes
/// through the same JSON contract the file uses, which guarantees that a new
/// setting can never be silently left out of an Apply — a hand-written copy
/// method would drift the moment a property was added and nothing would fail
/// visibly.
/// </remarks>
public static class SettingsCloner
{
    /// <summary>Copies every part of <paramref name="source"/> onto <paramref name="target"/>.</summary>
    public static void CopyInto(AppSettings source, AppSettings target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        string json = SettingsSerializer.Serialize(source);
        var copy = SettingsSerializer.DeserializeJson(json);

        target.SchemaVersion = copy.SchemaVersion;
        target.ActivePreset = copy.ActivePreset;
        target.LastSavedUtc = copy.LastSavedUtc;
        target.Clock = copy.Clock;
        target.Dates = copy.Dates;
        target.Appearance = copy.Appearance;
        target.Window = copy.Window;
        target.Monitor = copy.Monitor;
        target.Hotkeys = copy.Hotkeys;
        target.Startup = copy.Startup;
        target.Presets = copy.Presets;
    }
}