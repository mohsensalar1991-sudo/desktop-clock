namespace DesktopClock.Core.Settings;

/// <summary>
/// A named, recolourable subset of the appearance settings. Only values that
/// make sense as a "look" are stored here; position, monitor and hotkeys are
/// per machine and stay in the main settings.
/// </summary>
public sealed class AppearancePreset
{
    public string Name { get; set; } = "Custom";

    /// <summary>True for Minimal / Classic / Cinema, which cannot be deleted, only reset.</summary>
    public bool IsBuiltIn { get; set; }

    public BackgroundMode BackgroundMode { get; set; } = BackgroundMode.SemiTransparent;

    public string BackgroundColor { get; set; } = "#FF101114";

    public int BackgroundOpacity { get; set; } = 70;

    public int CornerRadius { get; set; } = 18;

    public bool ShowBorder { get; set; }

    public string BorderColor { get; set; } = "#33FFFFFF";

    public int BorderThickness { get; set; } = 1;

    public int Padding { get; set; } = 24;

    public double LineGap { get; set; } = 6;

    public TextStyle TextStyle { get; set; } = TextStyle.Shadow;

    /// <summary>Text shadow strength of this look, 0-100.</summary>
    public int ShadowOpacity { get; set; } = 55;

    /// <summary>Card shadow strength of this look, 0-100.</summary>
    public int CardShadow { get; set; }

    /// <summary>Horizontal alignment of the clock text in this look.</summary>
    public TextAlignment ClockAlignment { get; set; } = TextAlignment.Center;

    public string ClockColor { get; set; } = "#FFFFFFFF";

    public string PersianDateColor { get; set; } = "#FFE8E8E8";

    public string GregorianDateColor { get; set; } = "#FFB4B4B4";

    public string ClockFontFamily { get; set; } = "Segoe UI Variable Display";

    public string DateFontFamily { get; set; } = "Segoe UI";

    public double ClockFontSize { get; set; } = 64;

    public double PersianFontSize { get; set; } = 20;

    public double GregorianFontSize { get; set; } = 18;

    public StrutWeights FontWeights { get; set; } = new();

    /// <summary>Copies this preset's look onto <paramref name="settings"/>.</summary>
    public void ApplyTo(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.ActivePreset = Name;

        var appearance = settings.Appearance;
        appearance.BackgroundMode = BackgroundMode;
        appearance.BackgroundColor = BackgroundColor;
        appearance.BackgroundOpacity = BackgroundOpacity;
        appearance.CornerRadius = CornerRadius;
        appearance.ShowBorder = ShowBorder;
        appearance.BorderColor = BorderColor;
        appearance.BorderThickness = BorderThickness;
        appearance.Padding = Padding;
        appearance.LineGap = LineGap;
        appearance.TextStyle = TextStyle;
        appearance.ShadowOpacity = ShadowOpacity;
        appearance.CardShadow = CardShadow;

        settings.Clock.Color = ClockColor;
        settings.Clock.FontFamily = ClockFontFamily;
        settings.Clock.FontSize = ClockFontSize;
        settings.Clock.FontWeight = FontWeights.Clock;
        settings.Clock.Alignment = ClockAlignment;

        settings.Dates.Persian.Color = PersianDateColor;
        settings.Dates.Persian.FontFamily = DateFontFamily;
        settings.Dates.Persian.FontSize = PersianFontSize;
        settings.Dates.Persian.FontWeight = FontWeights.Persian;

        settings.Dates.Gregorian.Color = GregorianDateColor;
        settings.Dates.Gregorian.FontFamily = DateFontFamily;
        settings.Dates.Gregorian.FontSize = GregorianFontSize;
        settings.Dates.Gregorian.FontWeight = FontWeights.Gregorian;
    }

    /// <summary>Captures the current look of <paramref name="settings"/> into a new preset.</summary>
    public static AppearancePreset FromSettings(string name, AppSettings settings, bool isBuiltIn = false)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new AppearancePreset
        {
            Name = name,
            IsBuiltIn = isBuiltIn,
            BackgroundMode = settings.Appearance.BackgroundMode,
            BackgroundColor = settings.Appearance.BackgroundColor,
            BackgroundOpacity = settings.Appearance.BackgroundOpacity,
            CornerRadius = settings.Appearance.CornerRadius,
            ShowBorder = settings.Appearance.ShowBorder,
            BorderColor = settings.Appearance.BorderColor,
            BorderThickness = settings.Appearance.BorderThickness,
            Padding = settings.Appearance.Padding,
            LineGap = settings.Appearance.LineGap,
            TextStyle = settings.Appearance.TextStyle,
            ShadowOpacity = settings.Appearance.ShadowOpacity,
            CardShadow = settings.Appearance.CardShadow,
            ClockAlignment = settings.Clock.Alignment,
            ClockColor = settings.Clock.Color,
            PersianDateColor = settings.Dates.Persian.Color,
            GregorianDateColor = settings.Dates.Gregorian.Color,
            ClockFontFamily = settings.Clock.FontFamily,
            DateFontFamily = settings.Dates.Persian.FontFamily,
            ClockFontSize = settings.Clock.FontSize,
            PersianFontSize = settings.Dates.Persian.FontSize,
            GregorianFontSize = settings.Dates.Gregorian.FontSize,
            FontWeights = new StrutWeights
            {
                Clock = settings.Clock.FontWeight,
                Persian = settings.Dates.Persian.FontWeight,
                Gregorian = settings.Dates.Gregorian.FontWeight,
            },
        };
    }
}

/// <summary>Font weights of the three lines, kept together so a preset carries them.</summary>
public sealed class StrutWeights
{
    public int Clock { get; set; } = 700;

    public int Persian { get; set; } = 600;

    public int Gregorian { get; set; } = 400;
}