using DesktopClock.App.SettingsUi;
using Xunit;

namespace DesktopClock.App.UiTests;

/// <summary>
/// The right-to-left and left-to-right placement arithmetic of the settings
/// window at 100–200% DPI, without creating a window: English keeps the
/// previous left-to-right placement, Persian places the same parts
/// deliberately right to left, and neither direction overlaps or clips.
/// </summary>
public sealed class SettingsLayoutTests
{
    public static IEnumerable<object[]> Dpis() =>
    [
        [96],
        [120],
        [144],
        [192],
    ];

    [Theory]
    [MemberData(nameof(Dpis))]
    public void RowsKeepTheLabelLeftAndTheControlRightInEnglish(int dpi)
    {
        int gap = SettingsWindowMetrics.Px(SettingsLayoutMetrics.RowGap, dpi);

        foreach (int innerDip in new[] { 300, 480, 620, 900 })
        {
            int inner = SettingsWindowMetrics.Px(innerDip, dpi);
            SettingsLayoutMetrics.RowPlacement row =
                SettingsLayoutMetrics.Row(dpi, inner, SettingsWindowMetrics.Px(250, dpi), rtl: false);

            Assert.Equal(0, row.LabelX);
            Assert.Equal(row.LabelWidth + gap, row.ControlX);
            Assert.True(row.LabelX + row.LabelWidth <= row.ControlX, "The label and the control overlap.");
            Assert.True(row.ControlX + row.ControlWidth <= inner, $"The control leaves the {innerDip}px row at {dpi} DPI.");
            Assert.True(row.LabelWidth >= SettingsWindowMetrics.Px(SettingsLayoutMetrics.MinLabelWidth, dpi));
        }
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void RowsPutTheControlLeftAndTheLabelRightInPersian(int dpi)
    {
        int gap = SettingsWindowMetrics.Px(SettingsLayoutMetrics.RowGap, dpi);

        foreach (int innerDip in new[] { 300, 480, 620, 900 })
        {
            int inner = SettingsWindowMetrics.Px(innerDip, dpi);
            SettingsLayoutMetrics.RowPlacement row =
                SettingsLayoutMetrics.Row(dpi, inner, SettingsWindowMetrics.Px(250, dpi), rtl: true);

            Assert.Equal(0, row.ControlX);
            Assert.Equal(row.ControlWidth + gap, row.LabelX);
            Assert.True(row.ControlX + row.ControlWidth <= row.LabelX, "The control and the label overlap.");
            Assert.True(row.LabelX + row.LabelWidth <= inner, $"The label leaves the {innerDip}px row at {dpi} DPI.");
            Assert.True(row.LabelWidth >= SettingsWindowMetrics.Px(SettingsLayoutMetrics.MinLabelWidth, dpi));
        }
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void BothDirectionsGiveARowTheSameTwoColumns(int dpi)
    {
        int inner = SettingsWindowMetrics.Px(620, dpi);
        int control = SettingsWindowMetrics.Px(250, dpi);

        SettingsLayoutMetrics.RowPlacement english = SettingsLayoutMetrics.Row(dpi, inner, control, rtl: false);
        SettingsLayoutMetrics.RowPlacement persian = SettingsLayoutMetrics.Row(dpi, inner, control, rtl: true);

        Assert.Equal(english.LabelWidth, persian.LabelWidth);
        Assert.Equal(english.ControlWidth, persian.ControlWidth);
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void TheCheckHintIsInsetFromTheLeftInEnglishAndFromTheRightInPersian(int dpi)
    {
        int width = SettingsWindowMetrics.Px(560, dpi);
        int inset = SettingsWindowMetrics.Px(SettingsLayoutMetrics.CheckHintInset, dpi);

        SettingsLayoutMetrics.CheckHintPlacement english = SettingsLayoutMetrics.CheckHint(dpi, width, rtl: false);
        SettingsLayoutMetrics.CheckHintPlacement persian = SettingsLayoutMetrics.CheckHint(dpi, width, rtl: true);

        Assert.Equal(inset, english.X);
        Assert.Equal(0, persian.X);
        Assert.Equal(width - inset, english.Width);
        Assert.Equal(english.Width, persian.Width);
        Assert.Equal(0, persian.X + persian.Width - (width - inset));
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void TheFooterButtonsRunFromTheRightInEnglish(int dpi)
    {
        int footerWidth = SettingsWindowMetrics.Px(980, dpi);
        int button = SettingsWindowMetrics.Px(92, dpi);
        int[] widths = [button, button, button];

        SettingsLayoutMetrics.FooterPlacement footer = SettingsLayoutMetrics.Footer(dpi, footerWidth, widths, rtl: false);

        // The list is Cancel, Apply, OK: OK is rightmost, then Apply, then Cancel.
        Assert.True(footer.ButtonX[2] > footer.ButtonX[1] && footer.ButtonX[1] > footer.ButtonX[0]);

        int previousRight = footer.StatusX + footer.StatusWidth;
        Assert.Equal(SettingsWindowMetrics.Px(SettingsLayoutMetrics.FooterPadding, dpi), footer.StatusX);
        Assert.True(previousRight <= footer.ButtonX[0], "The status text overlaps the Cancel button.");
        Assert.True(footer.ButtonX[2] + widths[2] <= footerWidth, "The OK button leaves the footer.");
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void TheFooterButtonsRunFromTheLeftInPersian(int dpi)
    {
        int footerWidth = SettingsWindowMetrics.Px(980, dpi);
        int button = SettingsWindowMetrics.Px(92, dpi);
        int[] widths = [button, button, button];

        SettingsLayoutMetrics.FooterPlacement footer = SettingsLayoutMetrics.Footer(dpi, footerWidth, widths, rtl: true);

        // The list is Cancel, Apply, OK: OK is leftmost, then Apply, then Cancel.
        Assert.Equal(SettingsWindowMetrics.Px(SettingsLayoutMetrics.FooterPadding, dpi), footer.ButtonX[2]);
        Assert.True(footer.ButtonX[2] < footer.ButtonX[1] && footer.ButtonX[1] < footer.ButtonX[0]);
        Assert.True(footer.StatusX >= footer.ButtonX[0] + widths[0], "The status text overlaps the Cancel button.");
        Assert.True(footer.StatusX + footer.StatusWidth <= footerWidth, "The status text leaves the footer.");
        Assert.True(footer.StatusWidth > 0, "The status text has no room in the footer.");
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void BothDirectionsGiveTheStatusTextTheSameWidth(int dpi)
    {
        int[] widths =
        [
            SettingsWindowMetrics.Px(92, dpi),
            SettingsWindowMetrics.Px(92, dpi),
            SettingsWindowMetrics.Px(92, dpi),
        ];
        int footerWidth = SettingsWindowMetrics.Px(980, dpi);

        SettingsLayoutMetrics.FooterPlacement english = SettingsLayoutMetrics.Footer(dpi, footerWidth, widths, rtl: false);
        SettingsLayoutMetrics.FooterPlacement persian = SettingsLayoutMetrics.Footer(dpi, footerWidth, widths, rtl: true);

        Assert.Equal(english.StatusWidth, persian.StatusWidth);
        Assert.Equal(english.ButtonX.Length, persian.ButtonX.Length);
    }

    [Theory]
    [MemberData(nameof(Dpis))]
    public void TheSliderReadoutAndTrackSwapSidesInPersian(int dpi)
    {
        int gap = SettingsWindowMetrics.Px(SettingsLayoutMetrics.SliderGap, dpi);

        SettingsLayoutMetrics.SliderPlacement english = SettingsLayoutMetrics.Slider(dpi, rtl: false);
        SettingsLayoutMetrics.SliderPlacement persian = SettingsLayoutMetrics.Slider(dpi, rtl: true);

        Assert.Equal(0, english.TrackX);
        Assert.Equal(english.TrackWidth + gap, english.ReadoutX);

        Assert.Equal(0, persian.ReadoutX);
        Assert.Equal(persian.ReadoutWidth + gap, persian.TrackX);

        Assert.Equal(english.TrackWidth, persian.TrackWidth);
        Assert.Equal(english.ReadoutWidth, persian.ReadoutWidth);
        Assert.True(persian.TrackX + persian.TrackWidth <= SettingsWindowMetrics.Px(300, dpi), "The slider leaves its 300px control.");
    }

    [Fact]
    public void ADropDownIsAtLeastAsWideAsItsWidestItem()
    {
        Assert.Equal(424, SettingsLayoutMetrics.DropDownWidth(250, 400, 24));
        Assert.Equal(250, SettingsLayoutMetrics.DropDownWidth(250, 100, 24));
    }
}
