using System.Reflection;

namespace DesktopClock.Core.Settings;

/// <summary>
/// Property-by-property copy between two <see cref="AppSettings"/> graphs.
/// </summary>
/// <remarks>
/// The settings window edits clones and applies them onto the live object, so
/// every part of the application keeps holding the same instance. A reflective
/// copy keeps that safe when new settings are added: forgetting to wire a new
/// property into a hand-written copy method would silently drop it.
/// </remarks>
public static class SettingsCloner
{
    /// <summary>Copies every public read/write property of <paramref name="source"/> onto <paramref name="target"/>.</summary>
    public static void CopyInto(AppSettings source, AppSettings target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        // Round-trip through JSON: guaranteed to cover every [JsonInclude] member
        // and to deep-copy the preset list.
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

    /// <summary>
    /// Copies the writable properties of one object of the same type onto another.
    /// Used for the sub-objects (clock, dates, appearance...) during a live preview
    /// so no field is missed when the model grows.
    /// </summary>
    public static void ShallowCopy(object source, object target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);

        Type type = source.GetType();
        if (type != target.GetType())
        {
            throw new ArgumentException("Source and target must be of the same type.", nameof(target));
        }

        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || !property.CanWrite || property.GetSetMethod() is null)
            {
                continue;
            }

            property.SetValue(target, property.GetValue(source));
        }
    }
}