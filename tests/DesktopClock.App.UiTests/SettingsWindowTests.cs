using System.Drawing;
using System.Windows.Forms;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.App.SettingsUi;
using DesktopClock.Core.Localization;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// Regression tests for the blank settings window of v1.0.1.
/// </summary>
/// <remarks>
/// <para>
/// v1.0.1 opened the settings window on a real machine with nothing inside it:
/// the window, the navigation and the page containers were there, but every
/// page had a height of zero because the nested <c>AutoSize</c> /
/// <c>Dock = Top</c> panels and the top-down <c>FlowLayoutPanel</c> inside an
/// <c>AutoScroll</c> panel produced no measurable size. A unit test that only
/// checked the settings model passed, so these tests create the real window on
/// an STA thread, show it, let WinForms lay it out, and check that every page
/// really has visible controls with a non-zero size inside the page.
/// </para>
/// <para>
/// They can only run on Windows with a desktop session, which is why the
/// project lives on the Windows runner of the workflow.
/// </para>
/// </remarks>
[Collection(WinFormsCollection.Name)]
public sealed class SettingsWindowTests
{
    [Fact]
    public void TheSettingsWindowShowsItsNavigationAndItsFirstPage()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Assert.True(session.Window.Visible, "The settings window did not become visible.");
            Assert.True(session.Window.ClientSize.Width >= 600, $"The window is only {session.Window.ClientSize.Width}px wide.");
            Assert.True(session.Window.ClientSize.Height >= 400, $"The window is only {session.Window.ClientSize.Height}px tall.");

            // Every page has a navigation button, and every button is on screen.
            Rectangle windowScreen = session.Window.RectangleToScreen(session.Window.ClientRectangle);

            foreach (string title in SettingsWindow.PageTitles)
            {
                Button? nav = FindNavButton(session.Window, title);
                Assert.True(nav is not null, $"There is no navigation button for \"{title}\".");
                Assert.True(nav!.Visible, $"The \"{title}\" navigation button is hidden.");
                Assert.True(nav.Width > 0 && nav.Height > 0, $"The \"{title}\" navigation button has no size.");

                Rectangle buttonScreen = nav.RectangleToScreen(nav.ClientRectangle);
                Assert.True(windowScreen.Contains(buttonScreen), $"The \"{title}\" navigation button is outside the window.");
            }

            // The page is not a zero-height ghost: it has its title, its
            // description and a card of controls, and the first card is inside
            // the visible part of the page.
            Control page = CurrentPage(session.Window);
            Assert.True(page.Width >= 300, $"The first page is only {page.Width}px wide.");
            Assert.True(page.Height >= 200, $"The first page is only {page.Height}px tall.");

            List<Control> visible = Descendants(page).Where(control => control.Visible).ToList();
            Assert.True(visible.Count >= 6, $"The first page has only {visible.Count} visible controls.");
            Assert.Contains(visible, control => control is Label label && !string.IsNullOrWhiteSpace(label.Text));

            Control firstCard = visible.First(control => control.Parent == page && control is not Label);
            Rectangle hostScreen = FindPageHost(session.Window).RectangleToScreen(FindPageHost(session.Window).ClientRectangle);
            Rectangle cardScreen = firstCard.RectangleToScreen(firstCard.ClientRectangle);
            Assert.True(cardScreen.Top >= hostScreen.Top, "The first card starts above the visible page.");
            Assert.True(cardScreen.Top < hostScreen.Bottom, "The first card is below the visible part of the page: the window would look blank.");
            Assert.True(cardScreen.Height > 40, $"The first card is only {cardScreen.Height}px tall.");
        });
    }

    [Fact]
    public void EveryPageHasVisibleControlsInsideItsBounds()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Assert.NotEmpty(SettingsWindow.PageTitles);

            foreach (string title in SettingsWindow.PageTitles)
            {
                session.Window.ShowPage(title);
                Pump();
                AssertNoErrors(session);

                Panel host = FindPageHost(session.Window);
                Control[] pages = host.Controls.Cast<Control>().Where(control => control.Visible).ToArray();
                Assert.Single(pages);
                Control page = pages[0];

                Assert.True(page.Width >= 300, $"The \"{title}\" page is only {page.Width}px wide.");
                Assert.True(page.Height >= 150, $"The \"{title}\" page is only {page.Height}px tall.");

                List<Control> visible = Descendants(page).Where(control => control.Visible).ToList();
                Assert.True(visible.Count >= 6, $"The \"{title}\" page has only {visible.Count} visible controls.");

                // Every visible control has a real size and stays within the
                // page horizontally and within the page's scrollable height.
                foreach (Control control in visible)
                {
                    Assert.True(control.Width > 0 && control.Height > 0, $"A control on \"{title}\" has no size.");
                    Assert.True(
                        control.Width >= 8 && control.Height >= 8,
                        $"A control on the \"{title}\" page is only {control.Width}x{control.Height}: it would be invisible.");

                    Rectangle bounds = BoundsIn(control, page);
                    Assert.True(bounds.Left >= -1, $"A control on \"{title}\" starts {bounds.Left}px left of the page.");
                    Assert.True(bounds.Right <= page.Width + 2, $"A control on \"{title}\" runs {bounds.Right - page.Width}px past the page.");
                    Assert.True(bounds.Top >= -1, $"A control on \"{title}\" starts {bounds.Top}px above the page.");
                    Assert.True(bounds.Bottom <= page.Height + 2, $"A control on \"{title}\" runs {bounds.Bottom - page.Height}px past the page.");
                }

                // The page has a title and at least one card with readable text.
                Assert.Contains(visible, control => control is Label label && !string.IsNullOrWhiteSpace(label.Text) && label.Height >= 10);

                // The first card starts at the top of the page and is on screen.
                Control firstCard = visible
                    .Where(control => control.Parent == page && control is not Label)
                    .OrderBy(control => BoundsIn(control, page).Top)
                    .First();
                Rectangle cardInPage = BoundsIn(firstCard, page);
                Assert.True(cardInPage.Top < host.ClientSize.Height, $"The first card on \"{title}\" is below the visible part of the page.");
            }
        });
    }

    [Fact]
    public void ClickingANavigationButtonOpensThatPage()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();

            Button? appearance = FindButton(session.Window, "Appearance");
            Assert.NotNull(appearance);
            appearance!.PerformClick();
            Pump();
            AssertNoErrors(session);

            Control page = CurrentPage(session.Window);
            Assert.Contains(
                Descendants(page).OfType<Label>(),
                label => string.Equals(label.Text, "Appearance", StringComparison.Ordinal));

            // The page opened by the click has its controls laid out too.
            Control[] controls = Descendants(page).Where(control => control.Visible).ToArray();
            Assert.True(controls.Length >= 10, $"The Appearance page has only {controls.Length} visible controls.");
        });
    }

    [Fact]
    public void TheWindowSurvivesBeingResizedAndShownOnAnotherPage()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage("Displays");
            Pump();
            AssertNoErrors(session);

            Size original = session.Window.ClientSize;
            session.Window.ClientSize = new Size(original.Width + 120, original.Height + 80);
            Pump();
            AssertNoErrors(session);

            Control page = CurrentPage(session.Window);
            Assert.True(page.Width >= 300, "The page lost its width after a resize.");
            Assert.Contains(
                Descendants(page).OfType<Label>(),
                label => string.Equals(label.Text, "Displays", StringComparison.Ordinal));

            // Every navigation button is still on screen after the resize.
            Rectangle windowScreen = session.Window.RectangleToScreen(session.Window.ClientRectangle);
            foreach (string title in SettingsWindow.PageTitles)
            {
                Button? nav = FindNavButton(session.Window, title);
                Assert.NotNull(nav);
                Assert.True(windowScreen.Contains(nav!.RectangleToScreen(nav.ClientRectangle)), $"The \"{title}\" button left the window after a resize.");
            }

            Assert.NotNull(FindPageHost(session.Window).Controls.Cast<Control>().FirstOrDefault(control => control.Visible));
        });
    }

    [Fact]
    public void OpeningASecondTimeOnAnotherPageRebuildsItsControls()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            foreach (string title in new[] { "General", "Startup", "About", "General" })
            {
                session.Window.ShowPage(title);
                Pump();
                AssertNoErrors(session);

                Control page = CurrentPage(session.Window);
                int pageCount = FindPageHost(session.Window).Controls.Cast<Control>().Count(control => control.Visible);
                Assert.Equal(1, pageCount);
                Assert.True(Descendants(page).Count(control => control.Visible) >= 6, $"The \"{title}\" page did not rebuild its controls.");
            }
        });
    }

    /// <summary>
    /// Every navigation button is visible, has a usable size, sits inside the
    /// window and none overlaps another — the regression for v1.0.2, where the
    /// buttons were all left stacked at the origin until a manual resize.
    /// </summary>
    [Fact]
    public void EveryNavigationButtonIsVisibleAndSeparateWhenTheWindowOpens()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            AssertNavigationButtonsLayOut(session.Window);
        });
    }

    [Fact]
    public void TheWindowFitsInsideTheWorkAreaWhenItOpens()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Rectangle bounds = session.Window.Bounds;
            Rectangle work = Screen.FromControl(session.Window).WorkingArea;

            Assert.True(work.Contains(bounds), $"The window {bounds} is not inside the work area {work}.");
        });
    }

    [Fact]
    public void EveryNavigationButtonStaysVisibleAtTheMinimumSize()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();

            // The smallest size the user can drag the window to is its minimum.
            session.Window.Size = session.Window.MinimumSize;
            Pump();
            AssertNavigationButtonsLayOut(session.Window);

            // Smaller still (a program can set it, a drag cannot): the
            // navigation column scrolls rather than losing a button.
            session.Window.ClientSize = new Size(300, 200);
            Pump();
            AssertNavigationScrollsToEveryButton(session.Window);
        });
    }

    [Fact]
    public void ReopeningTheWindowKeepsEveryNavigationButtonLaidOut()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();

            session.Window.Hide();
            Pump();
            session.Window.ShowPage();
            Pump();

            AssertNavigationButtonsLayOut(session.Window);
        });
    }

    /// <summary>
    /// The size the user chooses is kept: resizing, ending the resize and
    /// opening the window again gives the same client size.
    /// </summary>
    [Fact]
    public void TheSizeTheUserChoosesIsSavedAndRestored()
    {
        RunOnSta(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);

            try
            {
                Size target;
                using (var first = new SettingsSession(folder))
                {
                    first.Window.ShowPage();
                    Pump();

                    Rectangle work = Screen.FromControl(first.Window).WorkingArea;
                    Size frame = new(
                        first.Window.Width - first.Window.ClientSize.Width,
                        first.Window.Height - first.Window.ClientSize.Height);
                    int width = first.Window.ClientSize.Width - 60;
                    int height = Math.Min(first.Window.ClientSize.Height, work.Height - frame.Height) - 40;
                    target = new Size(Math.Max(SettingsWindowMetrics.MinimumClientWidth(96) + 40, width), Math.Max(300, height));

                    first.Window.ClientSize = target;
                    Pump();

                    // WM_EXITSIZEMOVE is what WinForms raises ResizeEnd from: the
                    // end of a user resize.
                    _ = SendMessage(first.Window.Handle, WM_EXITSIZEMOVE, IntPtr.Zero, IntPtr.Zero);
                    Pump();

                    Assert.True(
                        File.Exists(Path.Combine(folder, UiStateStore.FileName)),
                        "Ending a resize did not save the window size.");
                }

                using var second = new SettingsSession(folder);
                second.Window.ShowPage();
                Pump();

                Assert.True(
                    Math.Abs(second.Window.ClientSize.Width - target.Width) <= 2,
                    $"The saved width {target.Width} came back as {second.Window.ClientSize.Width}.");
                Assert.True(
                    Math.Abs(second.Window.ClientSize.Height - target.Height) <= 2,
                    $"The saved height {target.Height} came back as {second.Window.ClientSize.Height}.");

                AssertNavigationButtonsLayOut(second.Window);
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
        });
    }

    /// <summary>
    /// Every visible text of the settings window comes from the strings table
    /// of the language it is shown in: the window title, every navigation
    /// caption and page heading, the footer buttons, every check box and every
    /// action button. A missing key would show as the raw key, which is
    /// checked for too. Checked in English and again after switching to
    /// Persian.
    /// </summary>
    [Fact]
    public void EveryVisibleTextComesFromTheStringsTable()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            AssertVisibleTexts(session, Language.English);

            SelectLanguage(session.Window, Language.Persian);
            AssertNoErrors(session);
            AssertVisibleTexts(session, Language.Persian);
        });
    }

    [Fact]
    public void TheWindowOpensInEnglishByDefault()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Assert.Equal(Language.English, session.Window.CurrentLanguage);
            Assert.Equal(Strings.Get(Language.English, "settings.title"), session.Window.Text);
            Assert.Equal(Strings.Get(Language.English, "page.general.title"), CurrentHeading(session.Window));

            session.Window.ShowPage("General");
            Pump();
            ComboBox? combo = session.Window.LanguageCombo;
            Assert.NotNull(combo);
            Assert.Equal(2, combo!.Items.Count);
            Assert.Equal(Strings.Get(Language.English, "language.english"), combo!.GetItemText(combo.SelectedItem));
        });
    }

    [Fact]
    public void ChoosingPersianSwitchesAndSavesTheWindow()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            int previews = 0;
            session.Window.PreviewChanged += _ => previews++;

            SelectLanguage(session.Window, Language.Persian);
            AssertNoErrors(session);

            Assert.Equal(Language.Persian, session.Window.CurrentLanguage);
            Assert.Equal(Strings.Get(Language.Persian, "settings.title"), session.Window.Text);
            AssertNavCaptions(session.Window, Language.Persian);
            Assert.Equal(Strings.Get(Language.Persian, "page.general.title"), CurrentHeading(session.Window));

            // Switching the interface is not a clock edit: no preview, and the
            // clock's own settings file was not written.
            Assert.Equal(0, previews);
            string file = Path.Combine(session.Folder, UiStateStore.FileName);
            Assert.True(File.Exists(file), "Choosing a language did not save settings.ui.json.");
            Assert.Contains("\"language\": \"fa\"", File.ReadAllText(file), StringComparison.Ordinal);
            Assert.False(
                File.Exists(Path.Combine(session.Folder, "settings.json")),
                "Choosing a language wrote the clock's settings.json.");
        });
    }

    [Fact]
    public void RestartingOpensInTheChosenLanguage()
    {
        RunOnSta(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);

            try
            {
                using (var first = new SettingsSession(folder))
                {
                    first.Window.ShowPage();
                    Pump();
                    SelectLanguage(first.Window, Language.Persian);
                    Assert.Equal(Language.Persian, first.Window.CurrentLanguage);
                }

                using var second = new SettingsSession(folder);
                second.Window.ShowPage();
                Pump();
                AssertNoErrors(second);

                Assert.Equal(Language.Persian, second.Window.CurrentLanguage);
                Assert.Equal(Strings.Get(Language.Persian, "settings.title"), second.Window.Text);
                AssertNavCaptions(second.Window, Language.Persian);
                Assert.Equal(Strings.Get(Language.Persian, "page.general.title"), CurrentHeading(second.Window));

                second.Window.ShowPage("General");
                Pump();
                ComboBox? combo = second.Window.LanguageCombo;
                Assert.NotNull(combo);
                Assert.Equal(Strings.Get(Language.Persian, "language.persian"), combo!.GetItemText(combo.SelectedItem));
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
        });
    }

    [Fact]
    public void SwitchingBackToEnglishRestoresEveryCaption()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            SelectLanguage(session.Window, Language.Persian);
            SelectLanguage(session.Window, Language.English);
            AssertNoErrors(session);

            Assert.Equal(Language.English, session.Window.CurrentLanguage);
            Assert.Equal(Strings.Get(Language.English, "settings.title"), session.Window.Text);
            AssertNavCaptions(session.Window, Language.English);
            Assert.Equal(Strings.Get(Language.English, "page.general.title"), CurrentHeading(session.Window));
            Assert.Contains(
                "\"language\": \"en\"",
                File.ReadAllText(Path.Combine(session.Folder, UiStateStore.FileName)),
                StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ChangingTheLanguageKeepsUnsavedEdits()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage("Date & Time");
            Pump();
            AssertNoErrors(session);

            CheckBox? seconds = FindCheckBox(session.Window, Strings.Get(Language.English, "datetime.showSeconds"));
            Assert.NotNull(seconds);
            Assert.True(seconds!.Checked);

            int previews = 0;
            session.Window.PreviewChanged += _ => previews++;
            seconds.Checked = false;
            Pump();
            Assert.Equal(1, previews);

            SelectLanguage(session.Window, Language.Persian);
            Assert.Equal(1, previews); // the switch itself raised no preview

            session.Window.ShowPage("Date & Time");
            Pump();
            AssertNoErrors(session);

            CheckBox? persian = FindCheckBox(session.Window, Strings.Get(Language.Persian, "datetime.showSeconds"));
            Assert.NotNull(persian);
            Assert.False(persian!.Checked, "The unsaved edit was lost when the language changed.");
        });
    }

    [Fact]
    public void TheInterfaceLanguageDoesNotTouchTheClockOrCalendar()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            int previews = 0;
            AppSettings? applied = null;
            session.Window.PreviewChanged += _ => previews++;
            session.Window.Applied += settings => applied = settings;

            SelectLanguage(session.Window, Language.Persian);
            Assert.Equal(0, previews);
            Assert.False(
                File.Exists(Path.Combine(session.Folder, "settings.json")),
                "Switching the language wrote the clock's settings.json.");

            Button? ok = FindButton(session.Window, Strings.Get(Language.Persian, "footer.ok"));
            Assert.NotNull(ok);
            ok!.PerformClick();
            Pump();

            Assert.NotNull(applied);
            AppSettings expected = DefaultSettings.Create();
            Assert.Equal(expected.Clock.Numerals, applied!.Clock.Numerals);
            Assert.Equal(expected.Clock.ShowSeconds, applied.Clock.ShowSeconds);
            Assert.Equal(expected.Clock.Use24Hour, applied.Clock.Use24Hour);
            Assert.Equal(expected.Clock.Designator, applied.Clock.Designator);
            Assert.Equal(expected.Dates.Persian.Numerals, applied.Dates.Persian.Numerals);
            Assert.Equal(expected.Dates.Gregorian.Numerals, applied.Dates.Gregorian.Numerals);
            Assert.Equal(expected.Dates.Order, applied.Dates.Order);
            Assert.Equal(expected.Window.AlwaysOnTop, applied.Window.AlwaysOnTop);
            Assert.Equal(expected.Window.PositionLocked, applied.Window.PositionLocked);
            Assert.Equal(expected.Appearance.FixedSize, applied.Appearance.FixedSize);
        });
    }

    [Fact]
    public void AnInvalidLanguageFallsBackToEnglish()
    {
        RunOnSta(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);

            try
            {
                File.WriteAllText(
                    Path.Combine(folder, UiStateStore.FileName),
                    "{\"version\": 1, \"language\": \"xx\", \"windowWidth\": 900, \"windowHeight\": 640}");

                using var session = new SettingsSession(folder);
                session.Window.ShowPage();
                Pump();
                AssertNoErrors(session);

                Assert.Equal(Language.English, session.Window.CurrentLanguage);
                Assert.Equal(Strings.Get(Language.English, "settings.title"), session.Window.Text);
                AssertNavCaptions(session.Window, Language.English);
                Assert.True(session.Window.ClientSize.Width >= 600, $"The window is only {session.Window.ClientSize.Width}px wide.");
                Assert.True(session.Window.ClientSize.Height >= 400, $"The window is only {session.Window.ClientSize.Height}px tall.");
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
        });
    }

    /// <summary>Asserts the visible texts of the window against one language's table.</summary>
    private static void AssertVisibleTexts(SettingsSession session, Language language)
    {
        SettingsWindow window = session.Window;
        Assert.Equal(Strings.Get(language, "settings.title"), window.Text);

        var texts = new HashSet<string>(
            Strings.KeysFor(language).Select(key => Strings.Get(language, key)),
            StringComparer.Ordinal);
        var keys = new HashSet<string>(Strings.Keys, StringComparer.Ordinal);

        foreach (string key in new[] { "footer.cancel", "footer.apply", "footer.ok" })
        {
            string caption = Strings.Get(language, key);
            Assert.True(FindButton(window, caption) is not null, $"There is no footer button \"{caption}\".");
        }

        foreach (string title in SettingsWindow.PageTitles)
        {
            Button? nav = FindNavButton(window, title);
            Assert.NotNull(nav);
            Assert.True(
                texts.Contains(nav!.Text),
                $"The \"{title}\" navigation caption \"{nav.Text}\" is not in the {language} strings table.");
            Assert.False(
                keys.Contains(nav.Text),
                $"The \"{title}\" navigation button shows the raw key \"{nav.Text}\".");

            window.ShowPage(title);
            Pump();
            AssertNoErrors(session);

            Control page = CurrentPage(window);
            List<Control> visible = Descendants(page).Where(control => control.Visible).ToList();

            Label heading = visible.OfType<Label>().First();
            Assert.True(
                texts.Contains(heading.Text),
                $"The \"{title}\" heading \"{heading.Text}\" is not in the {language} strings table.");
            Assert.False(
                keys.Contains(heading.Text),
                $"The \"{title}\" heading shows the raw key \"{heading.Text}\".");

            foreach (CheckBox check in visible.OfType<CheckBox>())
            {
                Assert.False(string.IsNullOrWhiteSpace(check.Text), $"A check box on \"{title}\" has no text.");
                Assert.True(
                    texts.Contains(check.Text),
                    $"The check box \"{check.Text}\" on \"{title}\" is not in the {language} strings table.");
                Assert.False(
                    keys.Contains(check.Text),
                    $"A check box on \"{title}\" shows the raw key \"{check.Text}\".");
            }

            foreach (Button button in visible.OfType<Button>())
            {
                // The colour swatch shows the colour as hex, not a caption.
                if (button is ColorSwatchButton)
                {
                    continue;
                }

                Assert.False(string.IsNullOrWhiteSpace(button.Text), $"A button on \"{title}\" has no text.");
                Assert.True(
                    texts.Contains(button.Text),
                    $"The button \"{button.Text}\" on \"{title}\" is not in the {language} strings table.");
                Assert.False(
                    keys.Contains(button.Text),
                    $"A button on \"{title}\" shows the raw key \"{button.Text}\".");
            }
        }
    }

    /// <summary>
    /// Selects <paramref name="language"/> in the interface language combo box
    /// and lets the deferred rebuild run.
    /// </summary>
    private static void SelectLanguage(SettingsWindow window, Language language)
    {
        window.ShowPage("General");
        Pump();

        ComboBox? found = window.LanguageCombo;
        Assert.NotNull(found);
        ComboBox combo = found!;

        string caption = Strings.Get(language, language == Language.Persian ? "language.persian" : "language.english");
        int index = -1;
        for (int item = 0; item < combo.Items.Count; item++)
        {
            if (string.Equals(combo.GetItemText(combo.Items[item]), caption, StringComparison.Ordinal))
            {
                index = item;
                break;
            }
        }

        Assert.True(index >= 0, $"The language combo box has no \"{caption}\" item.");
        combo.SelectedIndex = index;
        Pump();
    }

    private static void AssertNavCaptions(SettingsWindow window, Language language)
    {
        var texts = new HashSet<string>(
            Strings.KeysFor(language).Select(key => Strings.Get(language, key)),
            StringComparer.Ordinal);

        foreach (string title in SettingsWindow.PageTitles)
        {
            Button? nav = FindNavButton(window, title);
            Assert.NotNull(nav);
            Assert.True(
                texts.Contains(nav!.Text),
                $"The \"{title}\" navigation caption \"{nav.Text}\" is not in the {language} strings table.");
        }
    }

    private static string CurrentHeading(SettingsWindow window) =>
        Descendants(CurrentPage(window)).First(control => control is Label && control.Visible).Text;

    private static CheckBox? FindCheckBox(Control root, string caption)
    {
        foreach (Control control in Descendants(root))
        {
            if (control is CheckBox check && string.Equals(check.Text, caption, StringComparison.Ordinal))
            {
                return check;
            }
        }

        return null;
    }

    // ------------------------------------------------- stage 3B: layout direction

    [Fact]
    public void EnglishOpensLeftToRight()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Assert.Equal(RightToLeft.No, session.Window.RightToLeft);
            Assert.False(session.Window.RightToLeftLayout, "RightToLeftLayout must stay false: the layout is placed explicitly.");

            (Panel nav, Panel page) = FindHosts(session.Window);
            Assert.True(nav.Left < page.Left, $"The navigation column is not left of the page: {nav.Bounds} / {page.Bounds}.");

            Button? general = FindNavButton(session.Window, "General");
            Assert.NotNull(general);
            Assert.Equal(ContentAlignment.MiddleLeft, general!.TextAlign);
            Assert.Equal(Scaled(14, session.Window), general.Padding.Left);
            Assert.Equal(0, general.Padding.Right);

            Label heading = CurrentHeadingLabel(session.Window);
            Assert.Equal(RightToLeft.No, heading.RightToLeft);
        });
    }

    [Fact]
    public void PersianOpensRightToLeft()
    {
        RunOnSta(() =>
        {
            string folder = CreatePersianFolder();
            try
            {
                using var session = new SettingsSession(folder);
                session.Window.ShowPage();
                Pump();
                AssertNoErrors(session);

                Assert.Equal(RightToLeft.Yes, session.Window.RightToLeft);
                Assert.False(session.Window.RightToLeftLayout, "RightToLeftLayout must stay false: the layout is placed explicitly.");

                (Panel nav, Panel page) = FindHosts(session.Window);
                Assert.True(nav.Left > page.Left, $"The navigation column is not right of the page: {nav.Bounds} / {page.Bounds}.");

                // The sidebar is the rightmost column: its right edge meets the window's right edge.
                Rectangle navInWindow = session.Window.RectangleToClient(nav.RectangleToScreen(nav.ClientRectangle));
                Assert.True(
                    Math.Abs(navInWindow.Right - session.Window.ClientSize.Width) <= 2,
                    $"The navigation column does not meet the right edge: {navInWindow} in {session.Window.ClientSize}.");

                Button? general = FindNavButton(session.Window, "General");
                Assert.NotNull(general);
                Assert.Equal(ContentAlignment.MiddleRight, general!.TextAlign);
                Assert.Equal(Scaled(14, session.Window), general.Padding.Right);
                Assert.Equal(0, general.Padding.Left);

                Label heading = CurrentHeadingLabel(session.Window);
                Assert.Equal(Strings.Get(Language.Persian, "page.general.title"), heading.Text);
                Assert.Equal(RightToLeft.Yes, heading.RightToLeft);

                CheckBox? check = FindCheckBox(session.Window, Strings.Get(Language.Persian, "general.showClock"));
                Assert.NotNull(check);
                Assert.Equal(RightToLeft.Yes, check!.RightToLeft);

                ComboBox? combo = session.Window.LanguageCombo;
                Assert.NotNull(combo);
                Assert.Equal(RightToLeft.Yes, combo!.RightToLeft);
            }
            finally
            {
                DeleteFolder(folder);
            }
        });
    }

    [Fact]
    public void SwitchingTheLanguageMovesTheSidebar()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            Size size = session.Window.ClientSize;
            (Panel nav, Panel page) = FindHosts(session.Window);
            Assert.True(nav.Left < page.Left);

            SelectLanguage(session.Window, Language.Persian);
            AssertNoErrors(session);
            (nav, page) = FindHosts(session.Window);
            Assert.Equal(RightToLeft.Yes, session.Window.RightToLeft);
            Assert.True(nav.Left > page.Left, "The navigation column did not move to the right in Persian.");
            Assert.True(
                Math.Abs(session.Window.ClientSize.Width - size.Width) <= 2
                && Math.Abs(session.Window.ClientSize.Height - size.Height) <= 2,
                $"The window changed size on the language switch: {size} -> {session.Window.ClientSize}.");

            Button? general = FindNavButton(session.Window, "General");
            Assert.NotNull(general);
            Assert.Equal(ContentAlignment.MiddleRight, general!.TextAlign);
            Assert.Equal(Scaled(14, session.Window), general.Padding.Right);

            SelectLanguage(session.Window, Language.English);
            AssertNoErrors(session);
            (nav, page) = FindHosts(session.Window);
            Assert.Equal(RightToLeft.No, session.Window.RightToLeft);
            Assert.True(nav.Left < page.Left, "The navigation column did not move back to the left in English.");

            general = FindNavButton(session.Window, "General");
            Assert.NotNull(general);
            Assert.Equal(ContentAlignment.MiddleLeft, general!.TextAlign);
        });
    }

    [Fact]
    public void TheFooterMirrorsItsButtons()
    {
        RunOnSta(() =>
        {
            using var session = new SettingsSession();
            session.Window.ShowPage();
            Pump();
            AssertNoErrors(session);

            AssertFooterOrder(session.Window, Language.English);

            SelectLanguage(session.Window, Language.Persian);
            AssertNoErrors(session);
            AssertFooterOrder(session.Window, Language.Persian);

            SelectLanguage(session.Window, Language.English);
            AssertFooterOrder(session.Window, Language.English);
        });
    }

    [Fact]
    public void EveryNavigationButtonStaysVisibleInPersian()
    {
        RunOnSta(() =>
        {
            string folder = CreatePersianFolder();
            try
            {
                using var session = new SettingsSession(folder);
                session.Window.ShowPage();
                Pump();
                AssertNoErrors(session);

                AssertNavigationButtonsLayOut(session.Window);

                session.Window.Size = session.Window.MinimumSize;
                Pump();
                AssertNavigationButtonsLayOut(session.Window);

                session.Window.ClientSize = new Size(300, 200);
                Pump();
                AssertNavigationScrollsToEveryButton(session.Window);
            }
            finally
            {
                DeleteFolder(folder);
            }
        });
    }

    [Fact]
    public void TheComboBoxDropDownsAreWideEnough()
    {
        RunOnSta(() =>
        {
            string folder = CreatePersianFolder();
            try
            {
                using var session = new SettingsSession(folder);
                session.Window.ShowPage();
                Pump();
                AssertNoErrors(session);

                foreach (string title in SettingsWindow.PageTitles)
                {
                    session.Window.ShowPage(title);
                    Pump();
                    AssertNoErrors(session);

                    Control page = CurrentPage(session.Window);
                    foreach (ComboBox combo in Descendants(page).OfType<ComboBox>().Where(control => control.Visible))
                    {
                        Assert.True(
                            combo.DropDownWidth >= combo.Width,
                            $"A combo box on \"{title}\" has a drop-down narrower than the box.");

                        foreach (object item in combo.Items)
                        {
                            string text = combo.GetItemText(item);
                            int needed = TextRenderer.MeasureText(text, combo.Font).Width;
                            Assert.True(
                                combo.DropDownWidth >= needed,
                                $"The drop-down of a combo box on \"{title}\" cuts \"{text}\": {combo.DropDownWidth}px for {needed}px.");
                        }
                    }
                }
            }
            finally
            {
                DeleteFolder(folder);
            }
        });
    }

    [Fact]
    public void ThePersianTextsMeasureInTheUiFont()
    {
        foreach (string key in Strings.KeysFor(Language.Persian))
        {
            string text = Strings.Get(Language.Persian, key);
            Size measured = TextRenderer.MeasureText(text, Theme.Body);

            Assert.True(
                measured.Width > 0 && measured.Height > 0,
                $"The Persian text of \"{key}\" does not measure in the UI font: \"{text}\".");
        }
    }

    private static void AssertFooterOrder(SettingsWindow window, Language language)
    {
        Button? cancel = FindButton(window, Strings.Get(language, "footer.cancel"));
        Button? apply = FindButton(window, Strings.Get(language, "footer.apply"));
        Button? ok = FindButton(window, Strings.Get(language, "footer.ok"));

        Assert.NotNull(cancel);
        Assert.NotNull(apply);
        Assert.NotNull(ok);

        // The three buttons are siblings in the footer, so their Left values compare directly.
        if (language == Language.Persian)
        {
            Assert.True(ok!.Left < apply!.Left, "OK is not left of Apply in Persian.");
            Assert.True(apply.Left < cancel!.Left, "Apply is not left of Cancel in Persian.");
        }
        else
        {
            Assert.True(cancel!.Left < apply!.Left, "Cancel is not left of Apply in English.");
            Assert.True(apply.Left < ok!.Left, "Apply is not left of OK in English.");
        }
    }

    private static (Panel NavHost, Panel PageHost) FindHosts(Form window)
    {
        Panel pageHost = FindPageHost(window);
        Panel? navHost = Descendants(window)
            .OfType<Panel>()
            .FirstOrDefault(panel => panel.AutoScroll && !ReferenceEquals(panel, pageHost));

        Assert.True(navHost is not null, "The settings window has no navigation column.");
        return (navHost!, pageHost);
    }

    private static Label CurrentHeadingLabel(SettingsWindow window) =>
        Descendants(CurrentPage(window)).OfType<Label>().First(label => label.Visible);

    private static int Scaled(int dip, Form window) =>
        (int)Math.Round(dip * window.DeviceDpi / 96.0);

    private static string CreatePersianFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, UiStateStore.FileName),
            "{\"version\": 1, \"language\": \"fa\"}");
        return folder;
    }

    private static void DeleteFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // ------------------------------------------------------------- helpers

    private const int WM_EXITSIZEMOVE = 0x0232;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// When the window is shorter than its buttons, the navigation column
    /// scrolls: every button is inside the column's scrollable extent.
    /// </summary>
    private static void AssertNavigationScrollsToEveryButton(Form window)
    {
        Panel pageHost = FindPageHost(window);
        Panel? navHost = Descendants(window)
            .OfType<Panel>()
            .FirstOrDefault(panel => panel.AutoScroll && !ReferenceEquals(panel, pageHost));
        Assert.True(navHost is not null, "The settings window has no navigation column to scroll.");

        Control column = navHost!.Controls[0];

        foreach (string title in SettingsWindow.PageTitles)
        {
            Button? nav = FindNavButton(column, title);
            Assert.True(nav is not null, $"There is no navigation button for \"{title}\".");
            Assert.True(
                nav!.Top >= 0 && nav.Bottom <= column.Height + 1,
                $"The \"{title}\" navigation button is outside the scrollable column: {nav.Bounds} in {column.Height}px.");
        }
    }

    /// <summary>
    /// Every navigation button is visible, has a usable size, sits inside the
    /// window, and none overlaps another.
    /// </summary>
    private static void AssertNavigationButtonsLayOut(Form window)
    {
        var buttons = new List<Button>();

        foreach (string title in SettingsWindow.PageTitles)
        {
            Button? nav = FindNavButton(window, title);
            Assert.True(nav is not null, $"There is no navigation button for \"{title}\".");
            Assert.True(nav!.Visible, $"The \"{title}\" navigation button is hidden.");
            Assert.True(nav.Height >= 20, $"The \"{title}\" navigation button is only {nav.Height}px tall.");
            Assert.True(nav.Width > 0, $"The \"{title}\" navigation button has no width.");
            buttons.Add(nav);
        }

        buttons.Sort((left, right) => left.Top.CompareTo(right.Top));

        for (int index = 0; index < buttons.Count; index++)
        {
            Button button = buttons[index];
            Rectangle inWindow = window.RectangleToClient(button.RectangleToScreen(button.ClientRectangle));

            Assert.True(
                inWindow.Left >= 0 && inWindow.Right <= window.ClientSize.Width,
                $"The \"{button.Text}\" navigation button is outside the window horizontally: {inWindow} in {window.ClientSize}.");
            Assert.True(
                inWindow.Top >= 0 && inWindow.Bottom <= window.ClientSize.Height,
                $"The \"{button.Text}\" navigation button is outside the window vertically: {inWindow} in {window.ClientSize}.");

            if (index > 0)
            {
                Button previous = buttons[index - 1];
                Assert.True(
                    button.Top >= previous.Bottom,
                    $"The \"{button.Text}\" navigation button overlaps \"{previous.Text}\": {previous.Bounds} / {button.Bounds}.");
            }
        }
    }

    private static void AssertNoErrors(SettingsSession session)
    {
        string[] errors = session.Log.Lines
            .Where(line => line.StartsWith("error:", StringComparison.Ordinal))
            .ToArray();

        Assert.True(errors.Length == 0, "The settings window logged an error: " + string.Join(" | ", errors));
    }

    private static void Pump()
    {
        for (int pass = 0; pass < 3; pass++)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }

        Application.DoEvents();
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        var pending = new Queue<Control>();
        pending.Enqueue(root);

        while (pending.Count > 0)
        {
            Control current = pending.Dequeue();
            foreach (Control child in current.Controls)
            {
                yield return child;
                pending.Enqueue(child);
            }
        }
    }

    private static Button? FindButton(Control root, string caption)
    {
        foreach (Control control in Descendants(root))
        {
            if (control is Button button && string.Equals(button.Text, caption, StringComparison.Ordinal))
            {
                return button;
            }
        }

        return null;
    }

    /// <summary>
    /// A navigation button by the page it opens, whatever its caption says in
    /// the current interface language.
    /// </summary>
    private static Button? FindNavButton(Control root, string pageTitle)
    {
        foreach (Control control in Descendants(root))
        {
            if (control is NavButton nav && string.Equals(nav.PageTitle, pageTitle, StringComparison.Ordinal))
            {
                return nav;
            }
        }

        return null;
    }

    /// <summary>The scrollable area every page is shown in.</summary>
    private static Panel FindPageHost(Form window)
    {
        Panel? host = Descendants(window)
            .OfType<Panel>()
            .Where(panel => panel.AutoScroll && panel.Controls.Count > 0)
            .OrderByDescending(panel => panel.Width * panel.Height)
            .FirstOrDefault();

        return host ?? throw new Xunit.Sdk.XunitException("The settings window has no page area with a page in it.");
    }

    private static Control CurrentPage(Form window)
    {
        Panel host = FindPageHost(window);
        Control? page = host.Controls.Cast<Control>().FirstOrDefault(control => control.Visible);
        return page ?? throw new Xunit.Sdk.XunitException("The settings window shows no page.");
    }

    private static Rectangle BoundsIn(Control control, Control ancestor)
    {
        Point screen = control.PointToScreen(Point.Empty);
        Point origin = ancestor.PointToScreen(Point.Empty);
        return new Rectangle(screen.X - origin.X, screen.Y - origin.Y, control.Width, control.Height);
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            throw new Xunit.Sdk.XunitException($"The STA thread threw: {failure}");
        }
    }
}

/// <summary>Captures the log so a failed window build reports its exception.</summary>
internal sealed class RecordingLog : ILog
{
    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lines)
            {
                return [.. _lines];
            }
        }
    }

    public void Info(string message) => Add("info: " + message);

    public void Warn(string message) => Add("warn: " + message);

    public void Error(string message, Exception? exception = null) =>
        Add("error: " + message + (exception is null ? string.Empty : " " + exception));

    private void Add(string line)
    {
        lock (_lines)
        {
            _lines.Add(line);
        }
    }
}

/// <summary>Creates and disposes one settings window; a fresh data folder unless one is given.</summary>
internal sealed class SettingsSession : IDisposable
{
    private readonly string _folder;
    private readonly bool _deleteFolder;
    private readonly ClockRenderer _renderer;

    public SettingsSession(string? folder = null)
    {
        _deleteFolder = folder is null;
        _folder = folder ?? Path.Combine(Path.GetTempPath(), "DesktopClockUiTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);

        var environment = new TestEnvironment(_folder);
        _renderer = new ClockRenderer();
        var store = new SettingsStore(environment, NullLog.Instance);
        Log = new RecordingLog();
        Window = new SettingsWindow(DefaultSettings.Create(), _renderer, environment, store, Log);
    }

    public SettingsWindow Window { get; }

    /// <summary>The data folder the window keeps settings.ui.json in.</summary>
    public string Folder => _folder;

    /// <summary>Everything the window logged; an error here is why a page is missing.</summary>
    public RecordingLog Log { get; }

    public void Dispose()
    {
        try
        {
            if (!Window.IsDisposed)
            {
                Window.Close();
                Window.Dispose();
            }
        }
        finally
        {
            _renderer.Dispose();

            if (_deleteFolder)
            {
                try
                {
                    Directory.Delete(_folder, recursive: true);
                }
                catch (IOException)
                {
                }
            }
        }
    }

    /// <summary>An environment with no registry and no real user folder.</summary>
    private sealed class TestEnvironment : IAppEnvironment
    {
        public TestEnvironment(string dataDirectory) => DataDirectory = dataDirectory;

        public string DataDirectory { get; }

        public bool IsPortable => false;

        public bool RunAtLoginSupported => true;

        public string ExecutablePath => @"C:\Apps\DesktopClock.exe";

        public string ApplicationVersion => "1.0.2-test";

        public bool GetRunAtLogin() => false;

        public void SetRunAtLogin(bool enabled, string executablePath, string arguments)
        {
        }

        public void WaitForOtherInstance(int milliseconds)
        {
        }

        public void SignalExistingInstance()
        {
        }
    }
}
