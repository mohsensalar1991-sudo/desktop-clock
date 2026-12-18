using System.Drawing;
using DesktopClock.App.SettingsUi;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// The settings window's size arithmetic at 100–200% DPI, across work areas
/// from a small laptop to a large monitor. No window is created, so the whole
/// range of DPI scales is checked here — a single CI runner has only one.
/// </summary>
public sealed class SettingsWindowMetricsTests
{
    private const int PageCount = 8;

    private static Size Frame(int dpi) =>
        new(SettingsWindowMetrics.Px(16, dpi), SettingsWindowMetrics.Px(39, dpi));

    private static Size Design(int dpi) =>
        new(
            SettingsWindowMetrics.Px(SettingsWindowMetrics.DesiredWidth, dpi),
            SettingsWindowMetrics.Px(SettingsWindowMetrics.DesiredHeight, dpi));

    private static int ColumnHeight(Size client, int dpi) =>
        client.Height
        - SettingsWindowMetrics.Px(SettingsWindowMetrics.FooterHeight, dpi)
        - SettingsWindowMetrics.Px(SettingsWindowMetrics.NavPaddingTop + SettingsWindowMetrics.NavPaddingBottom, dpi);

    [Fact]
    public void ALargeDisplayGetsTheDesignSize()
    {
        Size client = SettingsWindowMetrics.FitClientSize(96, Design(96), new Size(2560, 1400), Frame(96), PageCount);

        Assert.Equal(new Size(980, 700), client);
    }

    [Fact]
    public void ASavedSizeIsKeptWhenItFits()
    {
        Size client = SettingsWindowMetrics.FitClientSize(96, new Size(880, 620), new Size(1920, 1040), Frame(96), PageCount);

        Assert.Equal(new Size(880, 620), client);
    }

    [Fact]
    public void ASavedSizeIsClampedToASmallerWorkArea()
    {
        // A size saved on a large display, reopened on a 1366×768 one at 150%.
        Size client = SettingsWindowMetrics.FitClientSize(144, new Size(1600, 900), new Size(1366, 728), Frame(144), PageCount);

        Assert.True(client.Width + Frame(144).Width <= 1366, $"The window is {client.Width + Frame(144).Width}px wide in 1366px.");
        Assert.True(client.Height + Frame(144).Height <= 728, $"The window is {client.Height + Frame(144).Height}px tall in 728px.");
    }

    [Theory]
    [InlineData(96, 1024, 728)]
    [InlineData(96, 1920, 1040)]
    [InlineData(120, 1920, 1040)]
    [InlineData(144, 1920, 1016)]
    [InlineData(144, 1366, 728)]
    [InlineData(192, 1920, 1016)]
    [InlineData(192, 2560, 1380)]
    public void TheOpenedWindowFitsTheWorkAreaAndItsNavigationButtonsFitTheColumn(int dpi, int workWidth, int workHeight)
    {
        var work = new Size(workWidth, workHeight);
        Size frame = Frame(dpi);
        Size client = SettingsWindowMetrics.FitClientSize(dpi, Design(dpi), work, frame, PageCount);

        Assert.True(client.Width + frame.Width <= workWidth, $"The window is {client.Width + frame.Width}px wide in {workWidth}px.");
        Assert.True(client.Height + frame.Height <= workHeight, $"The window is {client.Height + frame.Height}px tall in {workHeight}px.");

        int column = ColumnHeight(client, dpi);
        int button = SettingsWindowMetrics.NavButtonHeightFor(column, dpi, PageCount);
        int used = (PageCount * button) + ((PageCount - 1) * SettingsWindowMetrics.Px(SettingsWindowMetrics.NavGap, dpi));

        Assert.True(button >= SettingsWindowMetrics.Px(SettingsWindowMetrics.NavButtonMinHeight, dpi), $"The buttons are {button}px tall.");
        Assert.True(button <= SettingsWindowMetrics.Px(SettingsWindowMetrics.NavButtonHeight, dpi), $"The buttons are {button}px tall.");
        Assert.True(used <= column, $"The buttons need {used}px in a {column}px column at {dpi} DPI.");
    }

    [Fact]
    public void AShortColumnShrinksTheButtonsToFitBeforeScrolling()
    {
        // Eight buttons at 38 px and 4 px gaps need 332 px; a 250 px column cannot.
        int button = SettingsWindowMetrics.NavButtonHeightFor(250, 96, PageCount);

        Assert.InRange(button, SettingsWindowMetrics.NavButtonMinHeight, SettingsWindowMetrics.NavButtonHeight - 1);
        Assert.True((PageCount * button) + ((PageCount - 1) * 4) <= 250);
    }

    [Fact]
    public void AColumnTooShortForTheMinimumScrolls()
    {
        Assert.Equal(SettingsWindowMetrics.NavButtonMinHeight, SettingsWindowMetrics.NavButtonHeightFor(100, 96, PageCount));
    }

    [Fact]
    public void ATallColumnUsesTheFullButtonHeight()
    {
        Assert.Equal(SettingsWindowMetrics.NavButtonHeight, SettingsWindowMetrics.NavButtonHeightFor(600, 96, PageCount));
        Assert.Equal(
            SettingsWindowMetrics.Px(SettingsWindowMetrics.NavButtonHeight, 192),
            SettingsWindowMetrics.NavButtonHeightFor(1200, 192, PageCount));
    }

    [Fact]
    public void TheRequiredHeightGrowsWithTheNumberOfPagesAndTheDpi()
    {
        Assert.True(SettingsWindowMetrics.RequiredClientHeight(96, 8) > SettingsWindowMetrics.RequiredClientHeight(96, 6));
        Assert.True(SettingsWindowMetrics.RequiredClientHeight(144, 8) > SettingsWindowMetrics.RequiredClientHeight(96, 8));
        Assert.Equal(408, SettingsWindowMetrics.RequiredClientHeight(96, 8));
        Assert.Equal(612, SettingsWindowMetrics.RequiredClientHeight(144, 8));
    }

    [Fact]
    public void ATinyWorkAreaNeverThrows()
    {
        Size client = SettingsWindowMetrics.FitClientSize(192, new Size(4000, 3000), new Size(320, 240), Frame(192), PageCount);

        Assert.InRange(client.Width, 1, 320);
        Assert.InRange(client.Height, 1, 240);

        Size minimum = SettingsWindowMetrics.MinimumWindowSize(192, new Size(320, 240), Frame(192), PageCount);
        Assert.InRange(minimum.Width, 1, 320);
        Assert.InRange(minimum.Height, 1, 240);
    }
}
