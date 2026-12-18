using DesktopClock.App.SettingsUi;
using DesktopClock.Core.Localization;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// The settings window's own state file (settings.ui.json), tested without a
/// window: the interface language and the window size are read and written
/// independently, and anything missing or invalid opens in English. The clock's
/// settings.json is not involved in any of these tests.
/// </summary>
public sealed class UiStateStoreTests
{
    [Fact]
    public void MissingFileLoadsDefaults()
    {
        WithFolder(folder =>
        {
            UiState state = new UiStateStore(folder).Load();

            Assert.Null(state.UiLanguage);
            Assert.Null(state.WindowWidth);
            Assert.Null(state.WindowHeight);
        });
    }

    [Fact]
    public void LanguageRoundTripsThroughTheFile()
    {
        WithFolder(folder =>
        {
            var store = new UiStateStore(folder);

            Assert.True(store.Save(new UiState { UiLanguage = Language.Persian }));
            Assert.Contains("\"language\": \"fa\"", File.ReadAllText(store.Path), StringComparison.Ordinal);
            Assert.Equal<Language?>(Language.Persian, store.Load().UiLanguage);

            Assert.True(store.Save(new UiState { UiLanguage = Language.English }));
            Assert.Contains("\"language\": \"en\"", File.ReadAllText(store.Path), StringComparison.Ordinal);
            Assert.Equal<Language?>(Language.English, store.Load().UiLanguage);
        });
    }

    [Fact]
    public void AStageOneFileLoadsInEnglishAndKeepsItsSize()
    {
        WithFolder(folder =>
        {
            File.WriteAllText(
                Path.Combine(folder, UiStateStore.FileName),
                "{\"version\": 1, \"windowWidth\": 900, \"windowHeight\": 640}");

            UiState state = new UiStateStore(folder).Load();

            Assert.Null(state.UiLanguage);
            Assert.Equal(900, state.WindowWidth);
            Assert.Equal(640, state.WindowHeight);
        });
    }

    [Fact]
    public void AnUnknownLanguageIsIgnoredAndTheSizeKept()
    {
        WithFolder(folder =>
        {
            File.WriteAllText(
                Path.Combine(folder, UiStateStore.FileName),
                "{\"version\": 1, \"language\": \"xx\", \"windowWidth\": 900, \"windowHeight\": 640}");

            UiState state = new UiStateStore(folder).Load();

            Assert.Null(state.UiLanguage);
            Assert.Equal(900, state.WindowWidth);
            Assert.Equal(640, state.WindowHeight);
        });
    }

    [Fact]
    public void LanguageAndSizeDoNotInterfere()
    {
        WithFolder(folder =>
        {
            File.WriteAllText(
                Path.Combine(folder, UiStateStore.FileName),
                "{\"version\": 1, \"language\": \"fa\", \"windowWidth\": 50, \"windowHeight\": \"tall\"}");

            UiState state = new UiStateStore(folder).Load();

            Assert.Equal<Language?>(Language.Persian, state.UiLanguage);
            Assert.Null(state.WindowWidth);
            Assert.Null(state.WindowHeight);
        });

        WithFolder(folder =>
        {
            File.WriteAllText(
                Path.Combine(folder, UiStateStore.FileName),
                "{\"version\": 1, \"language\": 7, \"windowWidth\": 900, \"windowHeight\": 640}");

            UiState state = new UiStateStore(folder).Load();

            Assert.Null(state.UiLanguage);
            Assert.Equal(900, state.WindowWidth);
            Assert.Equal(640, state.WindowHeight);
        });
    }

    [Fact]
    public void EnumNamesAreAccepted()
    {
        WithFolder(folder =>
        {
            var store = new UiStateStore(folder);

            File.WriteAllText(store.Path, "{\"language\": \"Persian\"}");
            Assert.Equal<Language?>(Language.Persian, store.Load().UiLanguage);

            File.WriteAllText(store.Path, "{\"language\": \"english\"}");
            Assert.Equal<Language?>(Language.English, store.Load().UiLanguage);
        });
    }

    [Fact]
    public void ABrokenFileLoadsDefaults()
    {
        WithFolder(folder =>
        {
            File.WriteAllText(Path.Combine(folder, UiStateStore.FileName), "}{");

            UiState state = new UiStateStore(folder).Load();

            Assert.Null(state.UiLanguage);
            Assert.Null(state.WindowWidth);
        });
    }

    [Fact]
    public void SavingKeepsTheSizeWithTheLanguage()
    {
        WithFolder(folder =>
        {
            var store = new UiStateStore(folder);
            Assert.True(store.Save(new UiState
            {
                UiLanguage = Language.Persian,
                WindowWidth = 880,
                WindowHeight = 610,
            }));

            UiState state = store.Load();

            Assert.Equal<Language?>(Language.Persian, state.UiLanguage);
            Assert.Equal(880, state.WindowWidth);
            Assert.Equal(610, state.WindowHeight);
            Assert.False(File.Exists(store.Path + ".tmp"), "A temporary file was left behind.");
        });
    }

    private static void WithFolder(Action<string> action)
    {
        string folder = Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            action(folder);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
