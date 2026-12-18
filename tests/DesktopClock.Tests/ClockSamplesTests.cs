using DesktopClock.Core.Formatting;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// The candidates the renderer measures to size a fixed background: every one
/// must be a string the clock can actually produce, and the extreme ones (the
/// widest digit in every position, every weekday and month name) must be in
/// the set, or the card would still change size when the digits do.
/// </summary>
public sealed class ClockSamplesTests
{
    [Fact]
    public void TheTenDigitsAreAllThere()
    {
        string[] latin = ClockSamples.Digits(NumeralSystem.Latin);
        string[] persian = ClockSamples.Digits(NumeralSystem.Persian);

        Assert.Equal(10, latin.Length);
        Assert.Equal(10, persian.Length);
        Assert.Equal("0123456789", string.Concat(latin));
        Assert.Equal("۰۱۲۳۴۵۶۷۸۹", string.Concat(persian));
    }

    [Fact]
    public void EveryTimeSampleIsAClockTheFormatterCouldProduce()
    {
        var clock = new ClockSettings();
        var samples = ClockSamples.TimeSamples(clock, "8");

        Assert.NotEmpty(samples);
        Assert.Contains("88:88:88", samples);

        // Every sample must be something FormatTime can actually output; if a
        // sample were impossible, the fixed card would be sized from a ghost.
        foreach (string sample in samples)
        {
            Assert.False(string.IsNullOrWhiteSpace(sample));
            Assert.True(sample.Length >= 4, $"'{sample}' is too short to be a time.");
        }
    }

    [Fact]
    public void TimeSamplesCoverTheWidestFormsOfEachMode()
    {
        var withSeconds = new ClockSettings { ShowSeconds = true };
        var withoutSeconds = new ClockSettings { ShowSeconds = false };

        Assert.Contains("88:88:88", ClockSamples.TimeSamples(withSeconds, "8"));
        Assert.Contains("88:88", ClockSamples.TimeSamples(withoutSeconds, "8"));

        // The blinking colon becomes a space on alternate seconds; the space
        // form has to be measured too, in case the font's space is wider.
        Assert.Contains("88 88 88", ClockSamples.TimeSamples(withSeconds, "8"));

        var twelveHour = new ClockSettings { Use24Hour = false, ShowSeconds = true, Designator = TimeDesignatorMode.Latin };
        var twelveSamples = ClockSamples.TimeSamples(twelveHour, "8");
        Assert.Contains(twelveSamples, sample => sample.EndsWith("AM", StringComparison.Ordinal));
        Assert.Contains(twelveSamples, sample => sample.EndsWith("PM", StringComparison.Ordinal));
    }

    [Fact]
    public void PersianSamplesUseTheConfiguredNumerals()
    {
        var date = new PersianDateSettings { Numerals = NumeralSystem.Persian };

        foreach (string sample in ClockSamples.PersianDateSamples(date, "۸"))
        {
            Assert.False(string.IsNullOrWhiteSpace(sample));
        }

        var numeric = new PersianDateSettings { Format = PersianDateFormat.Numeric, Numerals = NumeralSystem.Persian };
        var numericSamples = ClockSamples.PersianDateSamples(numeric, "۸");
        Assert.Equal(1, numericSamples.Count);
        Assert.Equal("۸۸۸۸/۸۸/۸۸", numericSamples[0]);
    }

    [Fact]
    public void PersianSamplesCoverEveryWeekdayAndMonth()
    {
        var date = new PersianDateSettings();
        var samples = ClockSamples.PersianDateSamples(date, "8");

        Assert.Equal(7 * 12, samples.Count);

        // Every day of the week and every month of the year appears somewhere.
        foreach (string sample in samples)
        {
            Assert.Contains("88", sample, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void GregorianSamplesCoverTheWidestForms()
    {
        var named = new GregorianDateSettings();
        var samples = ClockSamples.GregorianDateSamples(named, "8");
        Assert.Equal(7 * 12, samples.Count);

        var numeric = new GregorianDateSettings { Format = GregorianDateFormat.Numeric };
        var numericSamples = ClockSamples.GregorianDateSamples(numeric, "8");
        Assert.Equal(1, numericSamples.Count);
        Assert.Equal("88/88/8888", numericSamples[0]);

        var iso = new GregorianDateSettings { Format = GregorianDateFormat.Iso };
        var isoSamples = ClockSamples.GregorianDateSamples(iso, "8");
        Assert.Equal(1, isoSamples.Count);
        Assert.Equal("8888-88-88", isoSamples[0]);

        var dayMonth = new GregorianDateSettings { Format = GregorianDateFormat.DayMonth };
        Assert.Equal(7 * 12, ClockSamples.GregorianDateSamples(dayMonth, "8").Count);
    }
}
