using System.Text.RegularExpressions;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.Tests;

/// <summary>
/// The bilingual string tables, tested on their own before any window uses
/// them: both languages define the same keys, nothing is empty, the Persian
/// text is written in Persian, the arguments line up, and a missing key can
/// never blank the interface.
/// </summary>
public sealed class StringsTests
{
    /// <summary>
    /// The keys whose two texts are deliberately the same: the product name,
    /// the example formats and the technical filters, which are written the
    /// same in both languages.
    /// </summary>
    private static readonly HashSet<string> Shared = new(StringComparer.Ordinal)
    {
        "app.name",
        "page.about.title",
        "tray.tooltip",
        "enum.designator.latin",
        "enum.designator.persian",
        "enum.numerals.english",
        "enum.numerals.persian",
        "enum.gregorianFormat.iso",
        "dialog.export.fileName",
        "dialog.export.filter",
        "dialog.import.filter",
        "language.english",
        "language.persian",
    };

    [Fact]
    public void BothLanguagesDefineTheSameKeys()
    {
        foreach (string key in Strings.Keys)
        {
            Assert.True(Strings.HasKey(Language.English, key), $"\"{key}\" is missing in English.");
            Assert.True(Strings.HasKey(Language.Persian, key), $"\"{key}\" has no Persian text.");
        }

        foreach (string key in Strings.KeysFor(Language.Persian))
        {
            Assert.True(Strings.HasKey(Language.English, key), $"\"{key}\" has a Persian text but no English text.");
        }

        Assert.Equal(Strings.Keys.Count, Strings.KeysFor(Language.Persian).Count);
    }

    [Fact]
    public void NoTextIsEmpty()
    {
        Assert.NotEmpty(Strings.Keys);

        foreach (Language language in Enum.GetValues<Language>())
        {
            foreach (string key in Strings.KeysFor(language))
            {
                string text = Strings.Get(language, key);
                Assert.False(string.IsNullOrWhiteSpace(text), $"\"{key}\" is empty in {language}.");
                Assert.NotEqual(key, text);
            }
        }
    }

    [Fact]
    public void EveryPersianTextIsWrittenInPersian()
    {
        foreach (string key in Strings.Keys)
        {
            string english = Strings.Get(Language.English, key);
            string persian = Strings.Get(Language.Persian, key);

            if (Shared.Contains(key))
            {
                Assert.Equal(english, persian);
                continue;
            }

            Assert.NotEqual(english, persian);
            Assert.True(
                ContainsPersianLetter(persian),
                $"The Persian text of \"{key}\" has no Persian letter: \"{persian}\".");
        }
    }

    [Fact]
    public void BothLanguagesUseTheSameArguments()
    {
        foreach (string key in Strings.Keys)
        {
            int[] english = Arguments(Strings.Get(Language.English, key));
            int[] persian = Arguments(Strings.Get(Language.Persian, key));

            Assert.Equal(english, persian);
        }
    }

    [Fact]
    public void FormatFillsInEveryArgument()
    {
        foreach (Language language in Enum.GetValues<Language>())
        {
            foreach (string key in Strings.KeysFor(language))
            {
                int[] indices = Arguments(Strings.Get(language, key));
                int count = indices.Length == 0 ? 0 : indices.Max() + 1;
                object[] arguments = [.. Enumerable.Range(0, count).Select(index => (object)$"<{index}>")];

                string formatted = Strings.Format(language, key, arguments);
                for (int index = 0; index < count; index++)
                {
                    Assert.Contains($"<{index}>", formatted, StringComparison.Ordinal);
                    Assert.DoesNotContain($"{{{index}}}", formatted, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void FormatFillsInThePositionAndTheDate()
    {
        Assert.Equal(
            "Remembered at X = 100, Y = 200 on the last display used. Drag the clock to move it; the position is saved automatically.",
            Strings.Format(Language.English, "general.position.remembered", "100", "200", "the last display used"));
        Assert.Equal("Saved at 12:34:56.", Strings.Format(Language.English, "footer.saved", "12:34:56"));
        Assert.Equal("Version 1.0.3", Strings.Format(Language.English, "about.version", "1.0.3"));

        string detected = Strings.Format(Language.Persian, "displays.detected", 1, "Display", 1920, 1080, 100, 0, 0, 1920, 1080);
        Assert.Contains("1920×1080", detected, StringComparison.Ordinal);
        Assert.DoesNotContain("{1}", detected, StringComparison.Ordinal);

        Assert.Contains("1.0.3", Strings.Format(Language.Persian, "about.version", "1.0.3"), StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingKeyFallsBackToTheKeyItself()
    {
        Assert.Equal("no.such.key", Strings.Get(Language.English, "no.such.key"));
        Assert.Equal("no.such.key", Strings.Get(Language.Persian, "no.such.key"));
        Assert.False(Strings.HasKey(Language.English, "no.such.key"));
        Assert.False(Strings.HasKey(Language.Persian, "no.such.key"));
    }

    [Fact]
    public void EveryEnumCaptionComesFromTheTable()
    {
        foreach (Language language in Enum.GetValues<Language>())
        {
            var texts = new HashSet<string>(
                Strings.KeysFor(language).Select(key => Strings.Get(language, key)),
                StringComparer.Ordinal);

            foreach (PersianDateFormat value in Enum.GetValues<PersianDateFormat>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (GregorianDateFormat value in Enum.GetValues<GregorianDateFormat>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (TimeDesignatorMode value in Enum.GetValues<TimeDesignatorMode>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (NumeralSystem value in Enum.GetValues<NumeralSystem>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (BackgroundMode value in Enum.GetValues<BackgroundMode>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (TextStyle value in Enum.GetValues<TextStyle>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (TextAlignment value in Enum.GetValues<TextAlignment>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (MonitorTarget value in Enum.GetValues<MonitorTarget>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }

            foreach (StackOrder value in Enum.GetValues<StackOrder>())
            {
                Assert.Contains(EnumDisplay.Describe(value, language), texts);
            }
        }
    }

    [Fact]
    public void EnumCaptionsDifferBetweenTheLanguagesExceptTheSharedNames()
    {
        // Every enum caption has a Persian text; "AM / PM" and "ق.ظ / ب.ظ" and
        // the numeral examples are spelled the same on purpose.
        Assert.Equal("Left", EnumDisplay.Describe(TextAlignment.Left));
        Assert.Equal("Left", EnumDisplay.Describe(TextAlignment.Left, Language.English));
        Assert.Equal("چپ", EnumDisplay.Describe(TextAlignment.Left, Language.Persian));

        Assert.Equal("AM / PM", EnumDisplay.Describe(TimeDesignatorMode.Latin, Language.English));
        Assert.Equal("AM / PM", EnumDisplay.Describe(TimeDesignatorMode.Latin, Language.Persian));
        Assert.Equal("ق.ظ / ب.ظ", EnumDisplay.Describe(TimeDesignatorMode.Persian, Language.Persian));

        Assert.Equal("Soft shadow", EnumDisplay.Describe(TextStyle.Shadow));
        Assert.Equal("سایهٔ نرم", EnumDisplay.Describe(TextStyle.Shadow, Language.Persian));
    }

    /// <summary>
    /// The technical names, file names and shortcuts stay exactly as written in
    /// the Persian text too: a translated file name or key combination would be
    /// wrong. A token only has to match when the English text uses it as a
    /// whole word, so "Win" is checked in "Win" but not inside "Windows".
    /// </summary>
    [Fact]
    public void PersianTextsKeepTheTechnicalNamesIntact()
    {
        string[] technical =
        [
            "Desktop Clock",
            "DesktopClock.exe",
            "desktopclock-settings.json",
            "portable.txt",
            "Ctrl",
            "Alt",
            "Shift",
            "Win",
            "vlc",
            "mpv",
            "chrome",
            "PotPlayerMini64",
            "Task Manager",
            "Explorer",
            "Borkowski",
            "Jalaali",
            "ARGB",
            "JSON",
            "AM / PM",
            "ISO 8601",
            "Escape",
            "Delete",
        ];

        foreach (string key in Strings.Keys)
        {
            string english = Strings.Get(Language.English, key);
            string persian = Strings.Get(Language.Persian, key);

            foreach (string token in technical)
            {
                if (ContainsWord(english, token))
                {
                    Assert.True(
                        ContainsWord(persian, token),
                        $"The Persian text of \"{key}\" lost the technical name \"{token}\": \"{persian}\".");
                }
            }
        }
    }

    private static bool ContainsWord(string text, string word) =>
        Regex.IsMatch(text, $@"(?<![A-Za-z0-9_]){Regex.Escape(word)}(?![A-Za-z0-9_])");

    private static bool ContainsPersianLetter(string text)
    {
        foreach (char character in text)
        {
            if (character is >= '\u0600' and <= '\u06FF')
            {
                return true;
            }
        }

        return false;
    }

    private static int[] Arguments(string text) =>
    [
        .. Regex.Matches(text, @"\{(\d+)\}")
            .Select(match => int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .Distinct()
            .Order(),
    ];
}
