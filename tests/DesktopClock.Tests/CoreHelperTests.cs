using DesktopClock.Core.Calendar;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Input;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// Helpers that do not need a Windows desktop: numerals, colours, hotkey text,
/// enum captions and preset application.
/// </summary>
public sealed class CoreHelperTests
{
    [Fact]
    public void NumeralConversionIsReversible()
    {
        const string latin = "12:45:32 / 1405";
        string persian = NumeralConverter.Convert(latin, NumeralSystem.Persian);

        Assert.Equal("۱۲:۴۵:۳۲ / ۱۴۰۵", persian);
        Assert.Equal(latin, NumeralConverter.ToLatinDigits(persian));
    }

    [Fact]
    public void LatinConversionIsANoOp()
    {
        const string text = "2026-12-17";
        Assert.Equal(text, NumeralConverter.Convert(text, NumeralSystem.Latin));
    }

    [Fact]
    public void DigitsAreZeroPaddedBeforeConversion()
    {
        Assert.Equal("۰۰۰۷", NumeralConverter.Digits(7, 4, NumeralSystem.Persian));
        Assert.Equal("0007", NumeralConverter.Digits(7, 4, NumeralSystem.Latin));
    }

    [Theory]
    [InlineData("#FFFFFFFF", 0xFFFFFFFFu)]
    [InlineData("#00000000", 0x00000000u)]
    [InlineData("#80FF0000", 0x80FF0000u)]
    [InlineData("FF00FF00", 0xFF00FF00u)]
    [InlineData("#FFFFFF", 0xFFFFFFFFu)]
    [InlineData("123456", 0xFF123456u)]
    public void ParsesColours(string text, uint expected)
    {
        Assert.True(ColorUtil.TryParse(text, out uint argb));
        Assert.Equal(expected, argb);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("nonsense")]
    [InlineData(null)]
    public void RejectsBadColours(string? text)
    {
        Assert.False(ColorUtil.TryParse(text, out _));
    }

    [Fact]
    public void ColourRoundTripsThroughHex()
    {
        uint colour = ColorUtil.FromArgb(0x7F, 0x12, 0x34, 0x56);
        Assert.Equal("#7F123456", ColorUtil.ToHex(colour));
        Assert.True(ColorUtil.TryParse(ColorUtil.ToHex(colour), out uint parsed));
        Assert.Equal(colour, parsed);
    }

    [Fact]
    public void AlphaReplacementKeepsRgb()
    {
        uint colour = ColorUtil.FromArgb(0xFF, 0x10, 0x20, 0x30);
        uint translucent = ColorUtil.WithAlpha(colour, 0x80);

        Assert.Equal(0x80u, ColorUtil.Alpha(translucent));
        Assert.Equal(0x10u, ColorUtil.Red(translucent));
        Assert.Equal(0x20u, ColorUtil.Green(translucent));
        Assert.Equal(0x30u, ColorUtil.Blue(translucent));
    }

    [Theory]
    [InlineData(0x03, 0x48, "Ctrl+Alt+H")]            // MOD_CONTROL | MOD_ALT
    [InlineData(0x06, 0x48, "Ctrl+Shift+H")]           // MOD_CONTROL | MOD_SHIFT
    [InlineData(0x02, 0x43, "Ctrl+C")]
    [InlineData(0x0F, 0x7B, "Ctrl+Alt+Shift+Win+F12")] // all four bits
    [InlineData(0x09, 0x7B, "Alt+Win+F12")]             // MOD_ALT | MOD_WIN
    [InlineData(0x00, 0x70, "F1")]
    [InlineData(0x00, 0x00, "")]
    public void FormatsHotkeys(int modifiers, int key, string expected)
    {
        Assert.Equal(expected, HotkeyText.Format(modifiers, key));
    }

    [Fact]
    public void RecenterRejectsModifierOnlyOrBareKeys()
    {
        Assert.False(HotkeyText.IsUsableCombination(0, 0x41));      // no modifier at all
        Assert.False(HotkeyText.IsUsableCombination(0x02, 0));      // no key at all
        Assert.False(HotkeyText.IsUsableCombination(0x01, 0x41));   // Alt alone is the shell menu gesture
        Assert.False(HotkeyText.IsUsableCombination(0x02, 0x0D));   // Enter
        Assert.False(HotkeyText.IsUsableCombination(0x02, 0x1B));   // Escape
        Assert.False(HotkeyText.IsUsableCombination(0x02, 0x10));   // the Shift key itself
        Assert.False(HotkeyText.IsUsableCombination(0x02, 0x5B));   // the Windows key itself
        Assert.True(HotkeyText.IsUsableCombination(0x06, 0x48));    // Ctrl+Alt+H
        Assert.True(HotkeyText.IsUsableCombination(0x04, 0x41));    // Shift+A
        Assert.True(HotkeyText.IsUsableCombination(0x0A, 0x31));    // Ctrl+Shift+1
    }

    [Fact]
    public void EveryEnumValueHasACaption()
    {
        foreach (var value in Enum.GetValues<PersianDateFormat>())
        {
            Assert.False(string.IsNullOrWhiteSpace(EnumDisplay.Describe(value)));
        }

        foreach (var value in Enum.GetValues<GregorianDateFormat>())
        {
            Assert.False(string.IsNullOrWhiteSpace(EnumDisplay.Describe(value)));
        }

        foreach (var value in Enum.GetValues<BackgroundMode>())
        {
            Assert.False(string.IsNullOrWhiteSpace(EnumDisplay.Describe(value)));
        }

        foreach (var value in Enum.GetValues<TextStyle>())
        {
            Assert.False(string.IsNullOrWhiteSpace(EnumDisplay.Describe(value)));
        }

        foreach (var value in Enum.GetValues<MonitorTarget>())
        {
            Assert.False(string.IsNullOrWhiteSpace(EnumDisplay.Describe(value)));
        }

        // The clock alignment added in v1.0.2 is shown in a combo box too.
        foreach (var value in Enum.GetValues<TextAlignment>())
        {
            Assert.False(string.IsNullOrWhiteSpace(EnumDisplay.Describe(value)));
        }
    }

    [Fact]
    public void PresetsApplyEveryLookValue()
    {
        var settings = DefaultSettings.Create();

        foreach (var preset in DefaultSettings.CreateBuiltInPresets())
        {
            preset.ApplyTo(settings);

            Assert.Equal(preset.BackgroundMode, settings.Appearance.BackgroundMode);
            Assert.Equal(preset.BackgroundColor, settings.Appearance.BackgroundColor);
            Assert.Equal(preset.CornerRadius, settings.Appearance.CornerRadius);
            Assert.Equal(preset.ClockColor, settings.Clock.Color);
            Assert.Equal(preset.ClockFontSize, settings.Clock.FontSize);
            Assert.Equal(preset.PersianDateColor, settings.Dates.Persian.Color);
            Assert.Equal(preset.GregorianDateColor, settings.Dates.Gregorian.Color);
            Assert.Equal(preset.ShadowOpacity, settings.Appearance.ShadowOpacity);
            Assert.Equal(preset.CardShadow, settings.Appearance.CardShadow);
            Assert.Equal(preset.ClockAlignment, settings.Clock.Alignment);
            Assert.Equal(preset.FontWeights.Persian, settings.Dates.Persian.FontWeight);
            Assert.Equal(preset.FontWeights.Gregorian, settings.Dates.Gregorian.FontWeight);
            Assert.Equal(preset.Name, settings.ActivePreset);
        }
    }

    [Fact]
    public void AShadowAndAlignmentTravelWithAPreset()
    {
        var settings = DefaultSettings.Create();
        settings.Clock.Alignment = TextAlignment.Left;
        settings.Appearance.CardShadow = 60;
        settings.Appearance.ShadowOpacity = 15;

        var preset = AppearancePreset.FromSettings("Shadowed", settings);
        var restored = DefaultSettings.Create();
        preset.ApplyTo(restored);

        Assert.Equal(TextAlignment.Left, restored.Clock.Alignment);
        Assert.Equal(60, restored.Appearance.CardShadow);
        Assert.Equal(15, restored.Appearance.ShadowOpacity);
        Assert.Equal(TextAlignment.Left, preset.ClockAlignment);
        Assert.Equal(60, preset.CardShadow);
        Assert.Equal(15, preset.ShadowOpacity);
    }

    [Fact]
    public void MinimalPresetIsGenuinelyTransparent()
    {
        var settings = DefaultSettings.Create();
        DefaultSettings.CreateBuiltInPresets().First(p => p.Name == DefaultSettings.MinimalPresetName).ApplyTo(settings);

        Assert.Equal(BackgroundMode.Transparent, settings.Appearance.BackgroundMode);
        Assert.False(settings.Appearance.ShowBorder);
        Assert.Equal(0, settings.Appearance.CornerRadius);
    }

    [Fact]
    public void BuildingAPresetFromSettingsCapturesTheLook()
    {
        var settings = DefaultSettings.Create();
        settings.Clock.Color = "#FF00FF00";
        settings.Appearance.Padding = 7;

        var preset = AppearancePreset.FromSettings("Mine", settings);

        Assert.Equal("#FF00FF00", preset.ClockColor);
        Assert.Equal(7, preset.Padding);
        Assert.False(preset.IsBuiltIn);
        Assert.Equal(settings.Clock.FontWeight, preset.FontWeights.Clock);
    }

    [Fact]
    public void RestoringDefaultsIsComplete()
    {
        var settings = DefaultSettings.Create();
        settings.Clock.ShowSeconds = false;
        settings.Appearance.Padding = 3;
        settings.Window.ClickThrough = true;

        DefaultSettings.RestoreDefaults(settings);

        Assert.True(settings.Clock.ShowSeconds);
        Assert.NotEqual(3, settings.Appearance.Padding);
        Assert.False(settings.Window.ClickThrough);
    }

    [Fact]
    public void AnyTimeOfDayProducesANonEmptyPersianDate()
    {
        var settings = new PersianDateSettings();
        for (int hour = 0; hour < 24; hour++)
        {
            string text = ClockTextFormatter.FormatPersianDate(new DateTime(2026, 3, 20, hour, 0, 0), settings);
            Assert.False(string.IsNullOrWhiteSpace(text));
        }

        // 20 March 2026 is a Friday and the last day of 1404; the 21st is
        // Saturday and Nowruz. The default format starts with the weekday.
        Assert.StartsWith("جمعه، ۲۹ اسفند ۱۴۰۴", ClockTextFormatter.FormatPersianDate(new DateTime(2026, 3, 20), settings), StringComparison.Ordinal);
        Assert.StartsWith("شنبه، ۱ فروردین ۱۴۰۵", ClockTextFormatter.FormatPersianDate(new DateTime(2026, 3, 21), settings), StringComparison.Ordinal);
    }

    [Fact]
    public void PersianNewYearTransitionIsOneDay()
    {
        var beforeNowruz = JalaliCalendar.FromGregorian(new DateOnly(2026, 3, 20));
        var onNowruz = JalaliCalendar.FromGregorian(new DateOnly(2026, 3, 21));

        Assert.Equal(new JalaliDate(1404, 12, 29), beforeNowruz);
        Assert.Equal(new JalaliDate(1405, 1, 1), onNowruz);
    }

    /// <summary>
    /// The last days of Esfand sit in the window where the Persian and Gregorian
    /// years disagree, which is where a converter is most likely to slip a day.
    /// The expected date of the last day is derived from the NEXT year's Nowruz
    /// (the last day of year N is the day before Nowruz(N + 1)) rather than
    /// written by hand; the five years below cover leap, common-after-leap and
    /// the case where two consecutive years' Nowruz fall on different days.
    /// The last-day values are the ones ICU reports for those years.
    /// </summary>
    [Theory]
    [InlineData(1399, 30)] // leap
    [InlineData(1403, 30)] // leap
    [InlineData(1404, 29)] // common, immediately after a leap year
    [InlineData(1405, 29)] // common
    [InlineData(1408, 30)] // leap
    public void EveryDayOfEsfandConvertsBothWays(int year, int expectedLastDay)
    {
        int days = JalaliCalendar.DaysInMonth(year, 12);
        Assert.Equal(expectedLastDay, days);

        var lastDayOfYear = JalaliCalendar.Nowruz(year + 1).AddDays(-1);

        for (int day = 1; day <= days; day++)
        {
            var persian = new JalaliDate(year, 12, day);

            // Both directions, every day.
            var gregorian = JalaliCalendar.ToGregorian(persian);
            Assert.Equal(persian, JalaliCalendar.FromGregorian(gregorian));

            // The last day must land exactly on Nowruz minus one.
            if (day == days)
            {
                Assert.Equal(lastDayOfYear, gregorian);
            }
        }

        // And the day after the last day is Nowruz, not Esfand 31.
        var nextYear = JalaliCalendar.FromGregorian(lastDayOfYear.AddDays(1));
        Assert.Equal(new JalaliDate(year + 1, 1, 1), nextYear);
    }

    [Fact]
    public void GregorianNewYearTransitionIsDisplayed()
    {
        var settings = new GregorianDateSettings { Format = GregorianDateFormat.Iso, Numerals = NumeralSystem.Latin };

        Assert.Equal("2025-12-31", ClockTextFormatter.FormatGregorianDate(new DateTime(2025, 12, 31), settings));
        Assert.Equal("2026-01-01", ClockTextFormatter.FormatGregorianDate(new DateTime(2026, 1, 1), settings));
    }
}