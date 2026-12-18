using System.Drawing;

namespace DesktopClock.App.SettingsUi;

/// <summary>
/// Where a row's label and control, a check box's hint, the footer's buttons
/// and status text and the slider's track and readout sit in either reading
/// direction, kept free of WinForms so every DPI can be tested without a
/// window.
/// </summary>
/// <remarks>
/// <para>
/// English keeps the left-to-right placement of the previous stages exactly:
/// the label on the left of a row and the control on the right, the footer's
/// buttons packed from the right edge (OK rightmost), the track left of the
/// readout.
/// </para>
/// <para>
/// Persian places the same parts deliberately right to left: the control on
/// the left of a row with its label on the right, the footer's buttons from
/// the left edge in the order OK, Apply, Cancel with the status text on the
/// right, the readout left of the track, the check box hint inset from the
/// right. Nothing is mirrored implicitly — the window keeps
/// <c>RightToLeftLayout = false</c> and every position below is stated for
/// the direction it belongs to.
/// </para>
/// <para>
/// The numbers are design numbers in 96-DPI pixels, scaled with
/// <see cref="SettingsWindowMetrics.Px"/>; the functions take and return
/// physical pixels.
/// </para>
/// </remarks>
internal static class SettingsLayoutMetrics
{
    // Design numbers, in 96-DPI pixels.
    public const int RowGap = 12;
    public const int MinRowWidth = 240;
    public const int MinLabelWidth = 96;
    public const int MinControlWidth = 140;
    public const int LabelReserve = 120;
    public const int FallbackControlWidth = 180;
    public const int CheckHintInset = 22;
    public const int FooterPadding = 16;
    public const int FooterGap = 8;
    public const int FooterButtonHeight = 30;
    public const int SliderTrackWidth = 220;
    public const int SliderReadoutWidth = 68;
    public const int SliderTrackHeight = 30;
    public const int SliderReadoutHeight = 24;
    public const int SliderReadoutOffsetY = 4;
    public const int SliderGap = 6;
    public const int ComboDropDownExtra = 24;

    /// <summary>The label and control columns of one row, in physical pixels.</summary>
    public readonly record struct RowPlacement(int LabelWidth, int ControlWidth, int LabelX, int ControlX);

    /// <summary>
    /// The two columns of a row: the control takes at most the inner width
    /// less the label reserve and the gap (a control without a width is given
    /// the default), the label takes the rest but never less than its
    /// minimum. English puts the label at the left and the control at the
    /// right of the row; Persian puts the control on the left and the label
    /// on the right.
    /// </summary>
    public static RowPlacement Row(int dpi, int innerWidth, int requestedControlWidth, bool rtl)
    {
        int inner = Math.Max(SettingsWindowMetrics.Px(MinRowWidth, dpi), innerWidth);
        int gap = SettingsWindowMetrics.Px(RowGap, dpi);
        int controlWidth = requestedControlWidth > 0
            ? Math.Min(
                requestedControlWidth,
                Math.Max(SettingsWindowMetrics.Px(MinControlWidth, dpi), inner - SettingsWindowMetrics.Px(LabelReserve, dpi)))
            : SettingsWindowMetrics.Px(FallbackControlWidth, dpi);
        int labelWidth = Math.Max(SettingsWindowMetrics.Px(MinLabelWidth, dpi), inner - controlWidth - gap);

        return new RowPlacement(
            labelWidth,
            controlWidth,
            rtl ? controlWidth + gap : 0,
            rtl ? 0 : labelWidth + gap);
    }

    /// <summary>The hint label under a check box: inset on the left in English, on the right in Persian.</summary>
    public readonly record struct CheckHintPlacement(int X, int Width);

    public static CheckHintPlacement CheckHint(int dpi, int width, bool rtl)
    {
        int inset = SettingsWindowMetrics.Px(CheckHintInset, dpi);
        return new CheckHintPlacement(rtl ? 0 : inset, Math.Max(0, width - inset));
    }

    /// <summary>Where the footer buttons and the status text sit, in physical pixels.</summary>
    public readonly record struct FooterPlacement(int[] ButtonX, int StatusX, int StatusWidth);

    /// <summary>
    /// The footer's buttons and status text. The button widths are in the
    /// order they are added (Cancel, Apply, OK): English packs them from the
    /// right edge, so OK is rightmost and the status text fills the left;
    /// Persian packs them from the left edge, so OK is leftmost and the
    /// status text fills the right. Neither ever overlaps the other.
    /// </summary>
    public static FooterPlacement Footer(int dpi, int footerWidth, IReadOnlyList<int> buttonWidths, bool rtl)
    {
        ArgumentNullException.ThrowIfNull(buttonWidths);

        int padding = SettingsWindowMetrics.Px(FooterPadding, dpi);
        int gap = SettingsWindowMetrics.Px(FooterGap, dpi);
        int count = buttonWidths.Count;
        int[] buttonX = new int[count];

        if (rtl)
        {
            int left = padding;
            for (int index = count - 1; index >= 0; index--)
            {
                buttonX[index] = left;
                left += buttonWidths[index] + gap;
            }

            int statusX = left + gap;
            return new FooterPlacement(buttonX, statusX, Math.Max(0, footerWidth - padding - statusX));
        }
        else
        {
            int right = footerWidth - padding;
            for (int index = count - 1; index >= 0; index--)
            {
                buttonX[index] = right - buttonWidths[index];
                right -= buttonWidths[index] + gap;
            }

            return new FooterPlacement(buttonX, padding, Math.Max(0, right - gap - padding));
        }
    }

    /// <summary>The slider's track and readout, in physical pixels.</summary>
    public readonly record struct SliderPlacement(int TrackX, int ReadoutX, int TrackWidth, int ReadoutWidth);

    /// <summary>
    /// English keeps the track on the left and the readout on the right;
    /// Persian puts the readout on the left and the track on the right.
    /// </summary>
    public static SliderPlacement Slider(int dpi, bool rtl)
    {
        int trackWidth = SettingsWindowMetrics.Px(SliderTrackWidth, dpi);
        int readoutWidth = SettingsWindowMetrics.Px(SliderReadoutWidth, dpi);
        int gap = SettingsWindowMetrics.Px(SliderGap, dpi);

        return rtl
            ? new SliderPlacement(readoutWidth + gap, 0, trackWidth, readoutWidth)
            : new SliderPlacement(0, trackWidth + gap, trackWidth, readoutWidth);
    }

    /// <summary>
    /// The width of a combo box's drop-down: never narrower than the box
    /// itself, and wide enough for its widest caption in the current font, so
    /// a longer Persian caption is never cut off.
    /// </summary>
    public static int DropDownWidth(int comboWidth, int widestItemWidth, int extra) =>
        Math.Max(comboWidth, widestItemWidth + Math.Max(0, extra));
}
