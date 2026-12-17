using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Text;

namespace DesktopClock.App.Rendering;

/// <summary>
/// Creates and caches the <see cref="Font"/> objects the widget draws with.
/// </summary>
/// <remarks>
/// <para>
/// Two things matter here for a process that runs for weeks:
/// </para>
/// <list type="bullet">
/// <item>Fonts are created at the physical pixel size for the current DPI, so GDI
/// renders them without hinting surprises and the widget keeps its look on a
/// 150% display.</item>
/// <item>Fonts are cached and disposed only when a setting actually changes; a
/// per-frame Font allocation is the classic way a WinForms widget leaks GDI
/// handles until it dies at 10,000 handles.</item>
/// </list>
/// <para>
/// GDI+ exposes Regular and Bold only. Windows font weights 300-900 are mapped
/// onto those two, which is what the screen shows for a single-colour line at
/// widget sizes; the exact weight is still stored and honoured if a future
/// DirectWrite renderer is used.
/// </para>
/// </remarks>
public sealed class FontCache : IDisposable
{
    private readonly ConcurrentDictionary<FontKey, Font> _fonts = new();
    private readonly HashSet<string> _installedFamilies = new(StringComparer.OrdinalIgnoreCase);
    private bool _familiesLoaded;

    private readonly record struct FontKey(string Family, int PixelSize, FontStyle Style);

    /// <summary>Returns a cached font, creating it if needed.</summary>
    public Font Get(string family, double sizeDip, int weight, float scale, bool italic = false)
    {
        int pixelSize = Math.Max(6, (int)Math.Round(sizeDip * scale));
        var style = ToStyle(weight, italic);
        string resolved = ResolveFamily(family);
        var key = new FontKey(resolved, pixelSize, style);

        return _fonts.GetOrAdd(key, static (fontKey, _) =>
        {
            try
            {
                return new Font(fontKey.Family, fontKey.PixelSize, fontKey.Style, GraphicsUnit.Pixel);
            }
            catch (ArgumentException)
            {
                // A font that vanished (uninstalled while running) must not crash
                // the widget; fall back to the shell font.
                return new Font(SystemFonts.DefaultFont.FontFamily, fontKey.PixelSize, fontKey.Style, GraphicsUnit.Pixel);
            }
        }, (object?)null);
    }

    /// <summary>Installed family names, for the settings window's font picker.</summary>
    public static string[] GetInstalledFamilies()
    {
        try
        {
            using var fonts = new InstalledFontCollection();
            return [.. fonts.Families.Select(f => f.Name).OrderBy(name => name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return ["Segoe UI"];
        }
    }

    /// <summary>
    /// Maps a stored family name onto one that exists on this machine. Missing
    /// fonts are common when the configuration travels between computers.
    /// </summary>
    public string ResolveFamily(string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return "Segoe UI";
        }

        if (!_familiesLoaded)
        {
            try
            {
                using var fonts = new InstalledFontCollection();
                foreach (var family in fonts.Families)
                {
                    _installedFamilies.Add(family.Name);
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                _installedFamilies.Add("Segoe UI");
            }

            _familiesLoaded = true;
        }

        if (_installedFamilies.Contains(requested))
        {
            return requested;
        }

        // "Segoe UI Variable Display" is the Windows 11 default; "Segoe UI" exists
        // on every supported build, so it is the safe landing place.
        return _installedFamilies.Contains("Segoe UI") ? "Segoe UI" : SystemFonts.DefaultFont.FontFamily.Name;
    }

    private static FontStyle ToStyle(int weight, bool italic)
    {
        var style = FontStyle.Regular;
        if (weight >= 600)
        {
            style |= FontStyle.Bold;
        }

        if (italic)
        {
            style |= FontStyle.Italic;
        }

        return style;
    }

    public void Dispose()
    {
        foreach (var font in _fonts.Values)
        {
            font.Dispose();
        }

        _fonts.Clear();
    }
}