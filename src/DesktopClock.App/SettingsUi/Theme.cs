using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Input;
using DesktopClock.Core.Settings;

namespace DesktopClock.App.SettingsUi;

/// <summary>
/// Shared look for the settings window, and the small controls it needs.
/// </summary>
/// <remarks>
/// The settings window is built in code rather than with the WinForms designer so
/// it can be generated from the settings model and reviewed as plain source.
/// One static theme keeps every page consistent, and the controls below exist
/// only because the stock WinForms set has no colour swatch, no slider with a
/// readout and no shortcut recorder.
/// </remarks>
internal static class Theme
{
    public static readonly Color Page = Color.FromArgb(0x15, 0x17, 0x1B);
    public static readonly Color Card = Color.FromArgb(0x1E, 0x21, 0x26);
    public static readonly Color CardHover = Color.FromArgb(0x26, 0x2A, 0x31);
    public static readonly Color Text = Color.FromArgb(0xEB, 0xEC, 0xEF);
    public static readonly Color Muted = Color.FromArgb(0x9A, 0x9F, 0xAA);
    public static readonly Color Accent = Color.FromArgb(0x4C, 0x9A, 0xFF);
    public static readonly Color Divider = Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
    public static readonly Color Field = Color.FromArgb(0x24, 0x28, 0x2F);

    public static readonly Font Body = new("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font BodyStrong = new("Segoe UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font Small = new("Segoe UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font Heading = new("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font SectionHeading = new("Segoe UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point);

    /// <summary>Rounded rectangle path for owner-drawn panels and swatches.</summary>
    public static GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));

        if (diameter <= 2)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>
/// A vertical stack that positions its children itself, top to bottom, each at
/// the width the stack has and the height the child sets.
/// </summary>
/// <remarks>
/// <para>
/// This is the replacement for the nested <c>AutoSize</c> + <c>Dock = Top</c>
/// panels of v1.0.1, which left the settings window blank on a real machine.
/// The layout is explicit: every child has a height fixed by whoever creates it
/// (a measured label, a card around its rows), and the stack only decides the
/// positions, so nothing depends on the order in which WinForms measures
/// auto-sized, docked controls.
/// </para>
/// <para>
/// A child with a height of 0 is hidden for layout purposes and takes no space.
/// Only the child's own height is consulted: WinForms' <c>Control.Visible</c>
/// walks the parent chain, so it is false for every child while the window has
/// not been shown yet — a layout that depended on it skipped every child when
/// it ran in the constructor, which is why v1.0.2's navigation buttons were
/// all left stacked at the origin until the window was resized. The layout of
/// this window therefore works at any time, shown or not.
/// </para>
/// </remarks>
internal sealed class StackPanel : Panel
{
    public StackPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Padding = new Padding(0);
        Margin = new Padding(0);
        AutoScroll = false;
    }

    /// <summary>Vertical space between two children.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Gap { get; set; } = 8;

    /// <summary>Width to assume before the stack has a real width (first layout).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int DesignWidth { get; set; } = 560;

    public int ContentWidth => Math.Max(1, (ClientSize.Width > 0 ? ClientSize.Width : DesignWidth) - Padding.Horizontal);

    /// <summary>Height the children need, padding included.</summary>
    public int ContentHeight
    {
        get
        {
            int height = Padding.Vertical;
            bool any = false;

            foreach (Control child in Controls)
            {
                if (child.Height <= 0)
                {
                    continue;
                }

                height += child.Height + Gap;
                any = true;
            }

            return Math.Max(1, any ? height - Gap : height);
        }
    }

    /// <summary>Positions every child that has a height; safe to call at any time.</summary>
    public void ArrangeChildren()
    {
        int width = ContentWidth;
        int y = Padding.Top;

        foreach (Control child in Controls)
        {
            if (child.Height <= 0)
            {
                continue;
            }

            child.SetBounds(Padding.Left, y, width, child.Height);
            y += child.Height + Gap;
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        ArrangeChildren();
    }
}

/// <summary>
/// A card-style container with a rounded background and one vertical stack of
/// rows inside it.
/// </summary>
internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        // Body first: setting Padding already runs a layout, and the layout
        // calls Fit(), which needs the body to exist.
        Body = new StackPanel { Gap = 6, Padding = new Padding(0) };
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Margin = new Padding(0);
        Padding = new Padding(16, 14, 16, 12);

        Controls.Add(Body);
    }

    /// <summary>The rows of the card, in order.</summary>
    public StackPanel Body { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 10;

    /// <summary>Width available for the rows (the card width less its padding).</summary>
    public int InnerWidth => Math.Max(1, Width - Padding.Horizontal);

    /// <summary>Sizes the card to its rows and lays them out; returns the height.</summary>
    public int Fit()
    {
        int width = Width > 0 ? Width : 560 + Padding.Horizontal;
        Width = width;
        Body.SetBounds(Padding.Left, Padding.Top, Math.Max(1, width - Padding.Horizontal), Body.ContentHeight);
        Body.ArrangeChildren();
        int needed = Body.ContentHeight + Padding.Vertical;
        if (Height != needed)
        {
            Height = needed;
        }

        return needed;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _ = Fit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundedPath(new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1)), Radius);
        using var brush = new SolidBrush(Theme.Card);
        e.Graphics.FillPath(brush, path);

        using var pen = new Pen(Theme.Divider);
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>
/// A slider with a numeric readout beside it, used for every size, opacity and
/// spacing setting. English puts the track on the left and the readout on the
/// right; Persian puts the readout on the left and the track on the right.
/// </summary>
internal sealed class ValueSlider : Panel
{
    private readonly TrackBar _track;
    private readonly Label _readout;
    private readonly string _suffix;
    private readonly double _divisor;

    public ValueSlider(double minimum, double maximum, double value, string suffix, Action<double> onChange, bool integral = true, int dpi = 96, bool rtl = false)
    {
        _suffix = suffix;
        _divisor = integral ? 1 : 10;
        int Px(int dip) => SettingsWindowMetrics.Px(dip, dpi);
        SettingsLayoutMetrics.SliderPlacement placement = SettingsLayoutMetrics.Slider(dpi, rtl);

        BackColor = Color.Transparent;
        Height = Px(34);
        Width = Px(300);

        _track = new TrackBar
        {
            Minimum = (int)Math.Round(minimum * _divisor),
            Maximum = (int)Math.Round(maximum * _divisor),
            Value = (int)Math.Round(Math.Clamp(value, minimum, maximum) * _divisor),
            TickStyle = TickStyle.None,
            SmallChange = 1,
            LargeChange = Math.Max(1, (int)Math.Round((maximum - minimum) * _divisor / 10)),
            AutoSize = false,
            Height = Px(SettingsLayoutMetrics.SliderTrackHeight),
            Width = placement.TrackWidth,
            Location = new Point(placement.TrackX, 0),
        };

        _readout = new Label
        {
            AutoSize = false,
            Width = placement.ReadoutWidth,
            Height = Px(SettingsLayoutMetrics.SliderReadoutHeight),
            Location = new Point(placement.ReadoutX, Px(SettingsLayoutMetrics.SliderReadoutOffsetY)),

            // The label mirrors its alignment in a right-to-left parent, so the
            // text stays at the outer edge of the control in both directions.
            TextAlign = ContentAlignment.MiddleRight,
            Font = Theme.Small,
            ForeColor = Theme.Muted,
        };

        _track.ValueChanged += (_, _) =>
        {
            _readout.Text = Display();
            onChange(Value);
        };

        _readout.Text = Display();
        Controls.Add(_track);
        Controls.Add(_readout);
    }

    /// <summary>Current value in the caller's units.</summary>
    public double Value => _track.Value / _divisor;

    private string Display() =>
        _divisor == 1
            ? $"{_track.Value:0}{_suffix}"
            : $"{_track.Value / _divisor:0.0}{_suffix}";
}

/// <summary>
/// A button showing the current colour; clicking it opens the Windows colour
/// dialog and keeps the configured alpha.
/// </summary>
internal sealed class ColorSwatchButton : Button
{
    private string _hex;

    public ColorSwatchButton(string hex, bool rtl = false)
    {
        _hex = ColorUtil.ToHex(ColorUtil.ParseOr(hex, 0xFFFFFFFF));
        Width = 130;
        Height = 28;

        // The hex text is Latin, and the swatch is placed explicitly for each
        // direction, so the button does not let WinForms mirror it again:
        // English puts the swatch on the left, Persian on the right.
        RightToLeft = RightToLeft.No;
        TextAlign = rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = Theme.Divider;
        BackColor = Theme.Card;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Padding = new Padding(28, 0, 0, 0);
        Cursor = Cursors.Hand;
        ImageAlign = rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        UpdateVisual();
    }

    /// <summary>Current value as "#AARRGGBB".</summary>
    public string Value => _hex;

    public event Action<string>? ColorChanged;

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);

        uint current = ColorUtil.ParseOr(_hex, 0xFFFFFFFF);
        using var dialog = new ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = Color.FromArgb(ColorUtil.Red(current), ColorUtil.Green(current), ColorUtil.Blue(current)),
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        _hex = ColorUtil.ToHex(ColorUtil.FromArgb(
            ColorUtil.Alpha(current),
            dialog.Color.R,
            dialog.Color.G,
            dialog.Color.B));

        UpdateVisual();
        ColorChanged?.Invoke(_hex);
    }

    private void UpdateVisual()
    {
        Text = _hex;
        uint argb = ColorUtil.ParseOr(_hex, 0xFFFFFFFF);

        // A small swatch is drawn as the button's image so the alpha value stays readable.
        var bitmap = new Bitmap(18, 18);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Theme.Card);

            using var path = Theme.RoundedPath(new Rectangle(1, 1, 15, 15), 3);
            using var brush = new SolidBrush(Color.FromArgb(
                Math.Max(40, (int)ColorUtil.Alpha(argb)),
                ColorUtil.Red(argb),
                ColorUtil.Green(argb),
                ColorUtil.Blue(argb)));
            graphics.FillPath(brush, path);
            using var pen = new Pen(Theme.Divider);
            graphics.DrawPath(pen, path);
        }

        Image?.Dispose();
        Image = bitmap;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Image?.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>
/// A box that records a key combination instead of typing text.
/// </summary>
/// <remarks>
/// The recorder listens for true key presses, so the combination the user types
/// is exactly the one <c>RegisterHotKey</c> receives. Escape clears the binding;
/// Tab still moves focus so the window remains keyboard navigable.
/// </remarks>
internal sealed class HotkeyBox : TextBox
{
    private int _modifiers;
    private int _virtualKey;

    public HotkeyBox(string display)
    {
        ReadOnly = true;
        Text = display;
        ShortcutsEnabled = false;
        Cursor = Cursors.Hand;

        // A key combination (Ctrl+Alt+H) is Latin technical text: it keeps its
        // left-to-right order and centre alignment in both interface
        // languages.
        RightToLeft = RightToLeft.No;
        TextAlign = HorizontalAlignment.Center;
        BackColor = Theme.Field;
        ForeColor = Theme.Text;
        BorderStyle = BorderStyle.FixedSingle;
        Width = 190;
        Height = 26;
        Font = Theme.Body;
    }

    /// <summary>Raised with the modifier mask and virtual key; 0/0 when cleared.</summary>
    public event Action<int, int>? HotkeyEntered;

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        e.SuppressKeyPress = true;

        if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
        {
            _modifiers = 0;
            _virtualKey = 0;
            Text = string.Empty;
            HotkeyEntered?.Invoke(0, 0);
            return;
        }

        // Tab must keep working for keyboard users; it is not a bindable hotkey.
        if (e.KeyCode == Keys.Tab)
        {
            e.Handled = false;
            e.SuppressKeyPress = false;
            base.OnKeyDown(e);
            return;
        }

        _modifiers = ToModifierMask(e.Modifiers);
        _virtualKey = e.KeyValue;

        if (IsModifierKey(e.KeyCode))
        {
            Text = HotkeyText.Format(_modifiers, 0) is { Length: > 0 } partial ? partial + "…" : "…";
            return;
        }

        Text = HotkeyText.Format(_modifiers, _virtualKey);
        HotkeyEntered?.Invoke(_modifiers, _virtualKey);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);

        // When the user releases all keys, a modifier-only press is discarded rather
        // than left as a half-entered shortcut.
        if (IsModifierKey(e.KeyCode) && ModifierKeys == Keys.None && _virtualKey != 0)
        {
            HotkeyEntered?.Invoke(_modifiers, _virtualKey);
        }
    }

    private static bool IsModifierKey(Keys key) =>
        key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin
            or Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey
            or Keys.LMenu or Keys.RMenu;

    private static int ToModifierMask(Keys modifiers)
    {
        int mask = 0;
        if (modifiers.HasFlag(Keys.Control))
        {
            mask |= HotkeyText.ModControl;
        }

        if (modifiers.HasFlag(Keys.Alt))
        {
            mask |= HotkeyText.ModAlt;
        }

        if (modifiers.HasFlag(Keys.Shift))
        {
            mask |= HotkeyText.ModShift;
        }

        return mask;
    }
}

/// <summary>
/// Navigation entry: a glyph plus a caption, highlighted when selected.
/// English puts the caption and the accent bar on the left and the glyph on
/// the right; Persian puts the caption and the accent bar on the right and the
/// glyph on the left.
/// </summary>
internal sealed class NavButton : Button
{
    private readonly string _glyph;
    private readonly bool _rtl;
    private bool _selected;

    public NavButton(string glyph, string caption, string pageTitle, bool rtl, Padding padding)
    {
        _glyph = glyph;
        _rtl = rtl;
        PageTitle = pageTitle;
        Text = caption;
        Width = 186;
        Height = 38;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;

        // Placed explicitly for each direction (the caption and padding scaled
        // by the caller), so the button does not let WinForms mirror its
        // caption a second time.
        RightToLeft = RightToLeft.No;
        TextAlign = rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
        Padding = padding;
        Font = Theme.Body;
        Cursor = Cursors.Hand;
        ForeColor = Theme.Muted;
        BackColor = Color.Transparent;
    }

    /// <summary>
    /// The page this button opens, as <c>SettingsWindow.PageTitles</c> names it;
    /// the caption is in the interface language and is not an identity.
    /// </summary>
    public string PageTitle { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            BackColor = value ? Theme.CardHover : Color.Transparent;
            ForeColor = value ? Theme.Text : Theme.Muted;
            Font = value ? Theme.BodyStrong : Theme.Body;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        // A flat button has no selection state of its own, so an accent bar on
        // the leading edge is the indicator: the left edge in English, the
        // right edge in Persian. The glyph sits at the opposite end.
        if (_selected)
        {
            using var brush = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(
                brush,
                _rtl
                    ? new Rectangle(Math.Max(0, Width - 3), 6, 3, Height - 12)
                    : new Rectangle(0, 6, 3, Height - 12));
        }

        TextRenderer.DrawText(
            e.Graphics,
            _glyph,
            _glyphFont ??= new Font("Segoe MDL2 Assets", 10f),
            _rtl
                ? new Rectangle(6, 0, 24, Height)
                : new Rectangle(Width - 30, 0, 24, Height),
            _selected ? Theme.Accent : Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _glyphFont?.Dispose();
        }

        base.Dispose(disposing);
    }

    private Font? _glyphFont;
}
