using DesktopClock.Core.Formatting;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// Time and date formatting tests: the exact strings the widget shows.
/// </summary>
public sealed class ClockTextFormatterTests
{
    private static AppSettings Defaults() => DefaultSettings.Create();

    [Fact]
    public void Formats24HourWithSeconds()
    {
        var settings = Defaults();
        settings.Clock.Use24Hour = true;
        settings.Clock.ShowSeconds = true;
        settings.Clock.ColonBlink = false;
        settings.Clock.Numerals = NumeralSystem.Latin;

        var text = ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 12, 45, 32), settings.Clock);
        Assert.Equal("12:45:32", text);
    }

    [Fact]
    public void Formats24HourWithoutSeconds()
    {
        var settings = Defaults();
        settings.Clock.ShowSeconds = false;
        settings.Clock.ColonBlink = false;

        Assert.Equal("12:45", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 12, 45, 32), settings.Clock));
        Assert.Equal("00:05", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 0, 5, 1), settings.Clock));
    }

    [Theory]
    [InlineData(0, 5, "12:05 AM")]
    [InlineData(9, 30, "9:30 AM")]
    [InlineData(12, 0, "12:00 PM")]
    [InlineData(13, 45, "1:45 PM")]
    [InlineData(23, 59, "11:59 PM")]
    public void Formats12HourWithLatinDesignator(int hour, int minute, string expected)
    {
        var settings = Defaults();
        settings.Clock.Use24Hour = false;
        settings.Clock.ShowSeconds = false;
        settings.Clock.Designator = TimeDesignatorMode.Latin;

        // Leading zero is dropped in 12-hour mode so the clock reads like a wall clock.
        string actual = ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, hour, minute, 0), settings.Clock);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FormatsPersianNumerals()
    {
        var settings = Defaults();
        settings.Clock.ShowSeconds = true;
        settings.Clock.ColonBlink = false;
        settings.Clock.Numerals = NumeralSystem.Persian;

        string text = ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 12, 45, 32), settings.Clock);
        Assert.Equal("۱۲:۴۵:۳۲", text);

        // Every digit is an Extended Arabic-Indic digit, and the separators are not.
        Assert.All(text.Where(char.IsDigit), c => Assert.True(NumeralConverter.IsPersianDigit(c)));
        Assert.Contains(':', text);
    }

    [Fact]
    public void FormatsPersianDesignator()
    {
        var settings = Defaults();
        settings.Clock.Use24Hour = false;
        settings.Clock.ShowSeconds = false;
        settings.Clock.Designator = TimeDesignatorMode.Persian;
        settings.Clock.Numerals = NumeralSystem.Persian;

        Assert.Equal("۹:۳۰ ق.ظ", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 9, 30, 0), settings.Clock));
        Assert.Equal("۱:۴۵ ب.ظ", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 13, 45, 0), settings.Clock));
    }

    [Fact]
    public void FormatsPersianDateAsInTheSpecification()
    {
        var settings = new PersianDateSettings
        {
            Format = PersianDateFormat.WeekdayDayMonthYear,
            Numerals = NumeralSystem.Persian,
        };

        Assert.Equal(
            "پنجشنبه، ۲۶ آذر ۱۴۰۵",
            ClockTextFormatter.FormatPersianDate(new DateTime(2026, 12, 17), settings));
    }

    [Fact]
    public void FormatsGregorianDateAsInTheSpecification()
    {
        var settings = new GregorianDateSettings
        {
            Format = GregorianDateFormat.WeekdayMonthDayYear,
            Numerals = NumeralSystem.Latin,
        };

        Assert.Equal(
            "Thursday, December 17, 2026",
            ClockTextFormatter.FormatGregorianDate(new DateTime(2026, 12, 17), settings));
    }

    [Theory]
    [InlineData(PersianDateFormat.DayMonthYear, "۲۶ آذر ۱۴۰۵")]
    [InlineData(PersianDateFormat.DayMonth, "۲۶ آذر")]
    [InlineData(PersianDateFormat.Numeric, "۱۴۰۵/۰۹/۲۶")]
    public void PersianDateFormats(PersianDateFormat format, string expected)
    {
        var settings = new PersianDateSettings { Format = format, Numerals = NumeralSystem.Persian };
        Assert.Equal(expected, ClockTextFormatter.FormatPersianDate(new DateTime(2026, 12, 17), settings));
    }

    [Theory]
    [InlineData(GregorianDateFormat.MonthDayYear, "December 17, 2026")]
    [InlineData(GregorianDateFormat.DayMonthWeekday, "Thursday, December 17")]
    [InlineData(GregorianDateFormat.DayMonth, "December 17")]
    [InlineData(GregorianDateFormat.Numeric, "12/17/2026")]
    [InlineData(GregorianDateFormat.Iso, "2026-12-17")]
    public void GregorianDateFormats(GregorianDateFormat format, string expected)
    {
        var settings = new GregorianDateSettings { Format = format, Numerals = NumeralSystem.Latin };
        Assert.Equal(expected, ClockTextFormatter.FormatGregorianDate(new DateTime(2026, 12, 17), settings));
    }

    [Fact]
    public void BothCalendarsCanBeShownTogether()
    {
        var settings = Defaults();
        settings.Clock.Use24Hour = true;
        settings.Clock.ShowSeconds = true;
        settings.Clock.ColonBlink = false;

        var lines = ClockTextFormatter.Build(new DateTime(2026, 12, 17, 12, 45, 32), settings);

        Assert.NotNull(lines.Time);
        Assert.NotNull(lines.PersianDate);
        Assert.NotNull(lines.GregorianDate);
        Assert.Equal("12:45:32", lines.Time);
        Assert.Contains("آذر", lines.PersianDate!);
        Assert.Contains("December", lines.GregorianDate!);
    }

    [Fact]
    public void DisabledLinesAreNull()
    {
        var settings = Defaults();
        settings.Dates.Persian.Visible = false;
        settings.Dates.Gregorian.Visible = false;
        settings.Clock.ShowClock = false;

        var lines = ClockTextFormatter.Build(DateTime.Now, settings);
        Assert.True(lines.IsEmpty);
    }

    [Fact]
    public void SeparateNumeralSystemsPerLine()
    {
        var settings = Defaults();
        settings.Clock.Numerals = NumeralSystem.Persian;
        settings.Dates.Persian.Numerals = NumeralSystem.Persian;
        settings.Dates.Gregorian.Numerals = NumeralSystem.Latin;

        var lines = ClockTextFormatter.Build(new DateTime(2026, 12, 17, 12, 45, 32), settings);

        Assert.All(lines.Time!.Where(char.IsDigit), c => Assert.True(NumeralConverter.IsPersianDigit(c)));
        Assert.All(lines.GregorianDate!.Where(char.IsDigit), c => Assert.InRange(c, '0', '9'));
    }

    [Fact]
    public void NextUpdateDelayIsOneSecondWithSecondsShown()
    {
        var settings = Defaults();
        settings.Clock.ShowClock = true;
        settings.Clock.ShowSeconds = true;
        settings.Clock.ColonBlink = false;

        int delay = ClockTextFormatter.NextUpdateDelay(new DateTime(2026, 12, 17, 12, 45, 30, 250), settings);
        Assert.InRange(delay, 700, 800);
    }

    [Fact]
    public void NextUpdateDelayIsOneMinuteWithoutSeconds()
    {
        var settings = Defaults();
        settings.Clock.ShowSeconds = false;
        settings.Clock.ColonBlink = false;

        // At :30 into a minute the next change is ~30s away, not 1s.
        int delay = ClockTextFormatter.NextUpdateDelay(new DateTime(2026, 12, 17, 12, 45, 30), settings);
        Assert.InRange(delay, 29000, 31000);

        // At :00 exactly it must be a full minute so the clock does not wake every second.
        int atBoundary = ClockTextFormatter.NextUpdateDelay(new DateTime(2026, 12, 17, 12, 45, 0), settings);
        Assert.InRange(atBoundary, 59000, 61000);
    }

    [Fact]
    public void BlinkingColonForcesSecondResolution()
    {
        var settings = Defaults();
        settings.Clock.ShowSeconds = false;
        settings.Clock.ColonBlink = true;

        int delay = ClockTextFormatter.NextUpdateDelay(new DateTime(2026, 12, 17, 12, 45, 30, 500), settings);
        Assert.InRange(delay, 400, 600);
    }

    [Fact]
    public void TimeFormatsAreStableAtMidnightAndNoon()
    {
        var settings = Defaults();
        settings.Clock.ShowSeconds = false;
        settings.Clock.ColonBlink = false;

        Assert.Equal("00:00", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 0, 0, 0), settings.Clock));
        Assert.Equal("12:00", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 12, 0, 0), settings.Clock));
        Assert.Equal("23:59", ClockTextFormatter.FormatTime(new DateTime(2026, 12, 17, 23, 59, 59), settings.Clock));
    }
}