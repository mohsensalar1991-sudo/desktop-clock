using System.Drawing;
using System.Windows.Forms;
using DesktopClock.App.Native;
using DesktopClock.App.Rendering;
using DesktopClock.App.Services;
using DesktopClock.Core.Calendar;
using DesktopClock.Core.Formatting;
using DesktopClock.Core.Input;
using DesktopClock.Core.Logging;
using DesktopClock.Core.Settings;

namespace DesktopClock.App.SettingsUi;

/// <summary>
/// The settings window.
/// </summary>
/// <remarks>
/// <para>
/// The window edits a <em>clone</em> of the live configuration. Every control
/// writes into that clone and raises <see cref="PreviewChanged"/>, which the host
/// applies to the on-screen clock at once — that is the live preview. <b>Apply</b>
/// copies the clone onto the live settings and persists it; <b>Cancel</b> drops
/// the clone and re-applies the live settings, which restores the previous look
/// without restarting the application.
/// </para>
/// <para>
/// Pages are rebuilt when opened rather than bound, because the monitor list and
/// the shortcut availability change while the program runs.
/// </para>
/// </remarks>
public sealed class SettingsWindow : Form
{
    private const int PageWidth = 620;

    private static readonly bool[] HourFormats = [true, false];
    private static readonly int[] FontWeights = [300, 400, 600, 700, 800];

    private readonly AppSettings _live;
    private readonly AppSettings _edit;
    private readonly ClockRenderer _renderer;
    private readonly IAppEnvironment _environment;
    private readonly SettingsStore _store;
    private readonly ILog _log;

    private readonly Panel _pageHost = new();
    private readonly Panel _navHost = new();
    private readonly FlowLayoutPanel _navFlow = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly Label _statusText = new();
    private readonly List<(string Title, string Glyph, Func<Panel> Build)> _pages;
    private readonly List<NavButton> _navButtons = [];

    private string _selectedPage = "General";
    private bool _loading;

    public SettingsWindow(
        AppSettings live,
        ClockRenderer renderer,
        IAppEnvironment environment,
        SettingsStore store,
        ILog log)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(renderer);

        _live = live;
        _edit = live.Clone();
        _renderer = renderer;
        _environment = environment;
        _store = store;
        _log = log ?? NullLog.Instance;

        _pages =
        [
            ("General", "\uE713", BuildGeneralPage),
            ("Appearance", "\uE790", BuildAppearancePage),
            ("Date & Time", "\uE787", BuildDateTimePage),
            ("Displays", "\uE7F4", BuildDisplaysPage),
            ("Behaviour", "\uE7C4", BuildBehaviourPage),
            ("Shortcuts", "\uE765", BuildShortcutsPage),
            ("Startup", "\uE7E8", BuildStartupPage),
            ("About", "\uE946", BuildAboutPage),
        ];

        SuspendLayout();

        Text = "Desktop Clock settings";
        Font = Theme.Body;
        BackColor = Theme.Page;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowIcon = false;
        ClientSize = new Size(900, 640);
        MinimumSize = new Size(820, 560);
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        KeyPreview = true;

        BuildShell();
        BuildNavigation();
        Navigate("General");

        _loading = false;
        ResumeLayout(performLayout: true);

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                ApplyAndKeepOpen();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                Cancel();
                e.Handled = true;
            }
        };
    }

    /// <summary>Raised for every edit so the host can show the live preview.</summary>
    public event Action<AppSettings>? PreviewChanged;

    /// <summary>Raised when the user applies; the host persists and re-applies.</summary>
    public event Action<AppSettings>? Applied;

    /// <summary>Raised before the window closes, whatever the reason.</summary>
    public event Action? ClosedByUser;

    /// <summary>Raised when the user wants the clock on screen (Displays page).</summary>
    public event Action? RevealClockRequested;

    /// <summary>Shows the window, optionally on a specific page.</summary>
    public void ShowPage(string? pageTitle = null)
    {
        if (pageTitle is not null && _pages.Any(page => page.Title == pageTitle))
        {
            Navigate(pageTitle);
        }

        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    // ------------------------------------------------------------------ shell

    private void BuildShell()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Theme.Page,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };

        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 208));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

        _navHost.Dock = DockStyle.Fill;
        _navHost.BackColor = Theme.Card;
        _navHost.Padding = new Padding(10, 12, 10, 10);
        _navHost.Controls.Add(_navFlow);
        _navFlow.FlowDirection = FlowDirection.TopDown;
        _navFlow.WrapContents = false;
        _navFlow.Dock = DockStyle.Top;
        _navFlow.AutoSize = true;

        _pageHost.Dock = DockStyle.Fill;
        _pageHost.BackColor = Theme.Page;
        _pageHost.AutoScroll = true;
        _pageHost.Padding = new Padding(0);

        var footer = BuildFooter();

        root.Controls.Add(_navHost, 0, 0);
        root.Controls.Add(_pageHost, 1, 0);
        root.Controls.Add(footer, 0, 1);
        root.SetColumnSpan(footer, 2);

        Controls.Add(root);
    }

    private Panel BuildFooter()
    {
        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(16, 10, 16, 10) };

        _statusText.Text = "Changes are previewed on the clock as you make them.";
        _statusText.AutoSize = false;
        _statusText.Dock = DockStyle.Left;
        _statusText.Width = 430;
        _statusText.TextAlign = ContentAlignment.MiddleLeft;
        _statusText.ForeColor = Theme.Muted;
        _statusText.Font = Theme.Small;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0),
            Margin = new Padding(0),
        };

        var cancel = MakeButton("Cancel", 92);
        cancel.Click += (_, _) => Cancel();

        var apply = MakeButton("Apply", 92);
        apply.Click += (_, _) => ApplyAndKeepOpen();

        var ok = MakeButton("OK", 92, primary: true);
        ok.Click += (_, _) => ApplyAndClose();

        buttons.Controls.Add(cancel);
        buttons.Controls.Add(apply);
        buttons.Controls.Add(ok);

        footer.Controls.Add(buttons);
        footer.Controls.Add(_statusText);
        return footer;
    }

    private static Button MakeButton(string caption, int width, bool primary = false)
    {
        var button = new Button
        {
            Text = caption,
            Width = width,
            Height = 30,
            Margin = new Padding(8, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Theme.Accent : Theme.Field,
            ForeColor = primary ? Color.White : Theme.Text,
            Cursor = Cursors.Hand,
            Font = Theme.Body,
        };

        button.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.Divider;
        return button;
    }

    private void BuildNavigation()
    {
        _navFlow.Controls.Clear();
        _navButtons.Clear();

        foreach (var (title, glyph, _) in _pages)
        {
            var button = new NavButton(glyph, title) { Width = 186, Selected = title == _selectedPage };
            string captured = title;
            button.Click += (_, _) => Navigate(captured);
            _navFlow.Controls.Add(button);
            _navButtons.Add(button);
        }
    }

    private void Navigate(string title)
    {
        _selectedPage = title;

        foreach (var button in _navButtons)
        {
            button.Selected = string.Equals(button.Text, title, StringComparison.Ordinal);
        }

        _pageHost.SuspendLayout();
        foreach (Control control in _pageHost.Controls.Cast<Control>().ToList())
        {
            _pageHost.Controls.Remove(control);
            control.Dispose();
        }

        var page = _pages.First(item => item.Title == title);
        var built = page.Build();
        built.Dock = DockStyle.Top;
        _pageHost.Controls.Add(built);
        _pageHost.ResumeLayout(performLayout: true);
        _pageHost.AutoScrollPosition = new Point(0, 0);
    }

    private void Changed()
    {
        if (!_loading)
        {
            PreviewChanged?.Invoke(_edit);
        }
    }

    // ------------------------------------------------------------ page helpers

    private static Panel NewPage(string title, string description)
    {
        var page = new Panel
        {
            Width = PageWidth,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Page,
            Padding = new Padding(24, 20, 24, 24),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Width = PageWidth - 48,
            BackColor = Theme.Page,
            Margin = new Padding(0),
        };

        flow.Controls.Add(new Label
        {
            Text = title,
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4),
        });

        flow.Controls.Add(new Label
        {
            Text = description,
            Font = Theme.Small,
            ForeColor = Theme.Muted,
            AutoSize = false,
            Width = PageWidth - 48,
            Height = MeasureTextHeight(description, PageWidth - 48, Theme.Small),
            Margin = new Padding(0, 0, 0, 16),
        });

        page.Controls.Add(flow);
        page.Tag = flow;
        return page;
    }

    private static FlowLayoutPanel Flow(Panel page) => (FlowLayoutPanel)page.Tag!;

    /// <summary>A titled card of rows.</summary>
    private static CardPanel Section(Panel page, string? title = null)
    {
        var card = new CardPanel
        {
            Width = PageWidth - 48,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 14),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Width = card.Width - 34,
            BackColor = Color.Transparent,
        };

        if (!string.IsNullOrEmpty(title))
        {
            flow.Controls.Add(new Label
            {
                Text = title.ToUpperInvariant(),
                Font = Theme.SectionHeading,
                ForeColor = Theme.Accent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8),
            });
        }

        card.Controls.Add(flow);
        card.Tag = flow;
        Flow(page).Controls.Add(card);
        return card;
    }

    private static FlowLayoutPanel Flow(CardPanel card) => (FlowLayoutPanel)card.Tag!;

    /// <summary>A label + hint on the left and a control on the right.</summary>
    private static void Row(CardPanel card, string label, string? hint, Control control)
    {
        var flow = Flow(card);
        var row = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            Width = flow.Width,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = Color.Transparent,
        };

        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var labels = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            MaximumSize = new Size(flow.Width - 320, 0),
        };

        labels.Controls.Add(new Label
        {
            Text = label,
            Font = Theme.Body,
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 0),
        });

        if (!string.IsNullOrEmpty(hint))
        {
            labels.Controls.Add(new Label
            {
                Text = hint,
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                AutoSize = false,
                Width = Math.Max(220, flow.Width - 330),
                Height = MeasureTextHeight(hint, Math.Max(220, flow.Width - 330), Theme.Small),
                Margin = new Padding(0, 1, 0, 2),
            });
        }

        control.Margin = new Padding(0, 2, 0, 2);
        control.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        row.Controls.Add(labels, 0, 0);
        row.Controls.Add(control, 1, 0);
        flow.Controls.Add(row);
    }

    private static CheckBox Check(CardPanel card, string label, string? hint, bool value, Action<bool> onChange)
    {
        var flow = Flow(card);

        var check = new CheckBox
        {
            Text = label,
            Checked = value,
            AutoSize = false,
            Width = flow.Width,
            Height = 24,
            Font = Theme.Body,
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 2, 0, 0),
        };

        check.CheckedChanged += (_, _) => onChange(check.Checked);
        flow.Controls.Add(check);

        if (!string.IsNullOrEmpty(hint))
        {
            flow.Controls.Add(new Label
            {
                Text = hint,
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                AutoSize = false,
                Width = flow.Width - 22,
                Height = MeasureTextHeight(hint, flow.Width - 22, Theme.Small),
                Margin = new Padding(22, 0, 0, 8),
            });
        }
        else
        {
            check.Margin = new Padding(0, 2, 0, 8);
        }

        return check;
    }

    private static void Paragraph(CardPanel card, string text, bool warning = false)
    {
        var flow = Flow(card);

        flow.Controls.Add(new Label
        {
            Text = text,
            Font = Theme.Small,
            ForeColor = warning ? Color.FromArgb(0xFF, 0xB4, 0x6A) : Theme.Muted,
            AutoSize = false,
            Width = flow.Width,
            Height = MeasureTextHeight(text, flow.Width, Theme.Small),
            Margin = new Padding(0, 2, 0, 8),
        });
    }

    private static ValueSlider Slider(CardPanel card, string label, string? hint, double min, double max, double value, string suffix, Action<double> onChange)
    {
        var slider = new ValueSlider(min, max, value, suffix, onChange);
        Row(card, label, hint, slider);
        return slider;
    }

    private static ComboBox Combo<T>(CardPanel card, string label, string? hint, IEnumerable<T> items, T selected, Func<T, string> caption, Action<T> onChange)
    {
        var combo = new ComboBox
        {
            Width = 250,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.Body,
        };

        var list = items.ToList();
        foreach (T item in list)
        {
            combo.Items.Add(new ComboItem<T>(item, caption(item)));
        }

        combo.DisplayMember = nameof(ComboItem<T>.Caption);
        combo.SelectedIndex = Math.Max(0, list.FindIndex(item => EqualityComparer<T>.Default.Equals(item, selected)));
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboItem<T> item)
            {
                onChange(item.Value);
            }
        };

        Row(card, label, hint, combo);
        return combo;
    }

    private static ColorSwatchButton ColorRow(CardPanel card, string label, string? hint, string hex, Action<string> onChange)
    {
        var swatch = new ColorSwatchButton(hex) { Width = 150 };
        swatch.ColorChanged += value => onChange(value);
        Row(card, label, hint, swatch);
        return swatch;
    }

    private static ComboBox FontRow(CardPanel card, string label, string? hint, string selected, Action<string> onChange)
    {
        var families = ClockRenderer.InstalledFonts;
        var combo = new ComboBox
        {
            Width = 250,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.Body,
            MaxDropDownItems = 20,
        };

        combo.Items.AddRange(families);
        int index = Array.FindIndex(families, family => string.Equals(family, selected, StringComparison.OrdinalIgnoreCase));
        combo.SelectedIndex = index >= 0 ? index : Array.FindIndex(families, family => family == "Segoe UI");
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (combo.SelectedItem is string family)
            {
                onChange(family);
            }
        };

        Row(card, label, hint, combo);
        return combo;
    }

    private static Button Action(CardPanel card, string caption, Action onClick, bool primary = false)
    {
        var button = MakeButton(caption, 150, primary);
        button.Height = 30;
        button.Margin = new Padding(0, 4, 0, 8);
        button.Click += (_, _) => onClick();
        Flow(card).Controls.Add(button);
        return button;
    }

    // ------------------------------------------------------------------ pages

    private Panel BuildGeneralPage()
    {
        var page = NewPage("General", "How the clock behaves day to day. Always-On-Top, position lock and click-through are also on the tray menu and the clock's right-click menu.");

        var clock = Section(page, "Clock");
        Check(clock, "Show the time", null, _edit.Clock.ShowClock, value =>
        {
            _edit.Clock.ShowClock = value;
            Changed();
        });

        var window = Section(page, "Window");
        Check(window, "Always on top", "Keeps the clock above normal windows. A player rendering in exclusive fullscreen can still cover it.", _edit.Window.AlwaysOnTop, value =>
        {
            _edit.Window.AlwaysOnTop = value;
            Changed();
        });

        Check(window, "Keep the clock above fullscreen video", "Re-asserts the topmost position every few seconds without taking focus. This is what keeps the clock visible over borderless-fullscreen video.", _edit.Startup.RaiseOverFullscreen, value =>
        {
            _edit.Startup.RaiseOverFullscreen = value;
            Changed();
        });

        Check(window, "Click-through", "The mouse passes through the clock to whatever is behind it. Use the tray icon or the shortcut to turn this off again.", _edit.Window.ClickThrough, value =>
        {
            _edit.Window.ClickThrough = value;
            Changed();
        });

        Check(window, "Lock position", "Prevents accidental dragging.", _edit.Window.PositionLocked, value =>
        {
            _edit.Window.PositionLocked = value;
            Changed();
        });

        var position = Section(page, "Position");
        Paragraph(position, $"Remembered at X = {( _edit.Monitor.X?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "automatic")}, " +
                            $"Y = {(_edit.Monitor.Y?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "automatic")} " +
                            $"on {_edit.Monitor.TargetFriendlyName ?? "the last display used"}. Drag the clock to move it; the position is saved automatically.");

        Action(position, "Show the clock now", () => RevealClockRequested?.Invoke());

        return page;
    }

    private Panel BuildAppearancePage()
    {
        var page = NewPage("Appearance", "Background, typography and layout. Every change appears on the clock immediately; Cancel puts the previous look back.");

        var presets = Section(page, "Preset");
        Combo(
            presets,
            "Apply a preset",
            "Minimal has no card at all, Classic is a translucent card, Cinema is a large card-less clock for video.",
            _edit.Presets.Select(preset => preset.Name),
            _edit.ActivePreset ?? DefaultSettings.ClassicPresetName,
            name => name,
            name =>
            {
                var preset = _edit.Presets.FirstOrDefault(item => item.Name == name);
                if (preset is null)
                {
                    return;
                }

                preset.ApplyTo(_edit);
                Changed();

                // Reload the page so every control shows the values just applied.
                BeginInvoke(new Action(() => ReloadPage("Appearance")));
            });

        var background = Section(page, "Background");
        Combo(background, "Mode", null, Enum.GetValues<BackgroundMode>(), _edit.Appearance.BackgroundMode, EnumDisplay.Describe, value =>
        {
            _edit.Appearance.BackgroundMode = value;
            Changed();
        });

        ColorRow(background, "Colour", null, _edit.Appearance.BackgroundColor, value =>
        {
            _edit.Appearance.BackgroundColor = value;
            Changed();
        });

        Slider(background, "Opacity", "0 is fully transparent, 100 fully solid.", 0, 100, _edit.Appearance.BackgroundOpacity, "%", value =>
        {
            _edit.Appearance.BackgroundOpacity = (int)Math.Round(value);
            Changed();
        });

        Slider(background, "Window opacity", "Never goes below 20% so the clock cannot vanish by accident.", 20, 100, _edit.Appearance.WindowOpacity, "%", value =>
        {
            _edit.Appearance.WindowOpacity = (int)Math.Round(value);
            Changed();
        });

        var typography = Section(page, "Typography");
        FontRow(typography, "Clock font", null, _edit.Clock.FontFamily, value =>
        {
            _edit.Clock.FontFamily = value;
            Changed();
        });

        Slider(typography, "Clock size", null, 16, 240, _edit.Clock.FontSize, " px", value =>
        {
            _edit.Clock.FontSize = Math.Round(value);
            Changed();
        });

        Combo(typography, "Clock weight", null, FontWeights, _edit.Clock.FontWeight, DescribeWeight, value =>
        {
            _edit.Clock.FontWeight = value;
            Changed();
        });

        ColorRow(typography, "Clock colour", null, _edit.Clock.Color, value =>
        {
            _edit.Clock.Color = value;
            Changed();
        });

        FontRow(typography, "Date font", null, _edit.Dates.Persian.FontFamily, value =>
        {
            _edit.Dates.Persian.FontFamily = value;
            _edit.Dates.Gregorian.FontFamily = value;
            Changed();
        });

        Slider(typography, "Persian date size", null, 8, 80, _edit.Dates.Persian.FontSize, " px", value =>
        {
            _edit.Dates.Persian.FontSize = Math.Round(value);
            Changed();
        });

        Slider(typography, "Gregorian date size", null, 8, 80, _edit.Dates.Gregorian.FontSize, " px", value =>
        {
            _edit.Dates.Gregorian.FontSize = Math.Round(value);
            Changed();
        });

        ColorRow(typography, "Persian date colour", null, _edit.Dates.Persian.Color, value =>
        {
            _edit.Dates.Persian.Color = value;
            Changed();
        });

        ColorRow(typography, "Gregorian date colour", null, _edit.Dates.Gregorian.Color, value =>
        {
            _edit.Dates.Gregorian.Color = value;
            Changed();
        });

        var layout = Section(page, "Layout");
        Slider(layout, "Padding", "Space between the text and the card edge.", 0, 120, _edit.Appearance.Padding, " px", value =>
        {
            _edit.Appearance.Padding = (int)Math.Round(value);
            Changed();
        });

        Slider(layout, "Line spacing", null, 0, 60, _edit.Appearance.LineGap, " px", value =>
        {
            _edit.Appearance.LineGap = Math.Round(value);
            Changed();
        });

        Slider(layout, "Corner radius", "0 gives a square card.", 0, 80, _edit.Appearance.CornerRadius, " px", value =>
        {
            _edit.Appearance.CornerRadius = (int)Math.Round(value);
            Changed();
        });

        Check(layout, "Show border", null, _edit.Appearance.ShowBorder, value =>
        {
            _edit.Appearance.ShowBorder = value;
            Changed();
        });

        ColorRow(layout, "Border colour", null, _edit.Appearance.BorderColor, value =>
        {
            _edit.Appearance.BorderColor = value;
            Changed();
        });

        Combo(layout, "Text style", "Outline is the most legible over bright video.", Enum.GetValues<TextStyle>(), _edit.Appearance.TextStyle, EnumDisplay.Describe, value =>
        {
            _edit.Appearance.TextStyle = value;
            Changed();
        });

        return page;
    }

    private Panel BuildDateTimePage()
    {
        string today = $"{ClockTextFormatter.FormatPersianDate(DateTime.Now, new PersianDateSettings())}  /  {ClockTextFormatter.FormatGregorianDate(DateTime.Now, new GregorianDateSettings())}";
        var page = NewPage("Date & Time", $"Both dates come from the Windows clock. Persian dates use the Solar Hijri (Jalali) calendar. Today is {today}.");

        var time = Section(page, "Time");
        Combo(time, "Format", null, HourFormats, _edit.Clock.Use24Hour, value => value ? "24-hour — 17:05" : "12-hour — 5:05 PM", value =>
        {
            _edit.Clock.Use24Hour = value;
            Changed();
        });

        Check(time, "Show seconds", "With seconds hidden the clock redraws once a minute instead of once a second.", _edit.Clock.ShowSeconds, value =>
        {
            _edit.Clock.ShowSeconds = value;
            Changed();
        });

        Check(time, "Blink the separators", "Blinks on the second, which forces a redraw every second even without seconds shown.", _edit.Clock.ColonBlink, value =>
        {
            _edit.Clock.ColonBlink = value;
            Changed();
        });

        Combo(time, "AM / PM marker", "Only used in 12-hour mode.", Enum.GetValues<TimeDesignatorMode>(), _edit.Clock.Designator, EnumDisplay.Describe, value =>
        {
            _edit.Clock.Designator = value;
            Changed();
        });

        Combo(time, "Clock digits", null, Enum.GetValues<NumeralSystem>(), _edit.Clock.Numerals, EnumDisplay.Describe, value =>
        {
            _edit.Clock.Numerals = value;
            Changed();
        });

        var persian = Section(page, "Persian (Solar Hijri) date");
        Check(persian, "Show the Persian date", null, _edit.Dates.Persian.Visible, value =>
        {
            _edit.Dates.Persian.Visible = value;
            Changed();
        });

        Combo(persian, "Format", null, Enum.GetValues<PersianDateFormat>(), _edit.Dates.Persian.Format, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Persian.Format = value;
            Changed();
        });

        Combo(persian, "Digits", null, Enum.GetValues<NumeralSystem>(), _edit.Dates.Persian.Numerals, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Persian.Numerals = value;
            Changed();
        });

        var gregorian = Section(page, "Gregorian date");
        Check(gregorian, "Show the Gregorian date", null, _edit.Dates.Gregorian.Visible, value =>
        {
            _edit.Dates.Gregorian.Visible = value;
            Changed();
        });

        Combo(gregorian, "Format", null, Enum.GetValues<GregorianDateFormat>(), _edit.Dates.Gregorian.Format, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Gregorian.Format = value;
            Changed();
        });

        Combo(gregorian, "Digits", null, Enum.GetValues<NumeralSystem>(), _edit.Dates.Gregorian.Numerals, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Gregorian.Numerals = value;
            Changed();
        });

        var order = Section(page, "Order");
        Combo(order, "Line order", null, Enum.GetValues<StackOrder>(), _edit.Dates.Order, EnumDisplay.Describe, value =>
        {
            _edit.Dates.Order = value;
            Changed();
        });

        return page;
    }

    private Panel BuildDisplaysPage()
    {
        var page = NewPage("Displays", "Which display the clock lives on, and where. The remembered display and position survive restarts, resolution changes and unplugging the screen.");

        var monitors = MonitorService.GetMonitors();
        var section = Section(page, "Monitor");

        var choices = new List<MonitorChoice>
        {
            new(MonitorTarget.Automatic, null, "Remember position (recommended)"),
            new(MonitorTarget.Primary, null, "Primary display"),
        };

        choices.AddRange(monitors.Select(monitor => new MonitorChoice(MonitorTarget.Specific, monitor.DeviceName, monitor.DisplayCaption)));

        var selected = _edit.Monitor.Target == MonitorTarget.Specific
            ? choices.FirstOrDefault(choice => string.Equals(choice.DeviceName, _edit.Monitor.TargetDeviceName, StringComparison.OrdinalIgnoreCase)) ?? choices[0]
            : choices.FirstOrDefault(choice => choice.Target == _edit.Monitor.Target) ?? choices[0];

        Combo(section, "Place the clock on", "Automatic keeps the clock wherever you last put it, even across restarts.", choices, selected, choice => choice.Caption, choice =>
        {
            _edit.Monitor.Target = choice.Target;
            if (choice.Target == MonitorTarget.Specific)
            {
                _edit.Monitor.TargetDeviceName = choice.DeviceName;
                _edit.Monitor.TargetFriendlyName = monitors.FirstOrDefault(m => m.DeviceName == choice.DeviceName)?.FriendlyName;
                _edit.Monitor.X = null;
                _edit.Monitor.Y = null;
            }

            Changed();
        });

        var detected = Section(page, "Detected displays");
        foreach (var monitor in monitors)
        {
            Paragraph(
                detected,
                $"{monitor.Ordinal}. {monitor.FriendlyName} — {monitor.Bounds.Width}×{monitor.Bounds.Height} at {Math.Round(monitor.Scale * 100)}% scale, " +
                $"work area {monitor.WorkArea.Left},{monitor.WorkArea.Top} → {monitor.WorkArea.Right},{monitor.WorkArea.Bottom}" +
                (string.Equals(monitor.DeviceName, _edit.Monitor.TargetDeviceName, StringComparison.OrdinalIgnoreCase) ? "  (used now)" : string.Empty));
        }

        var defaults = Section(page, "First placement");
        Paragraph(defaults, "Used for a display the clock has not been positioned on yet. The clock appears near the upper-right corner of that display.");
        Slider(defaults, "Margin from the right edge", null, 0, 400, _edit.Monitor.DefaultMarginRight, " px", value =>
        {
            _edit.Monitor.DefaultMarginRight = (int)Math.Round(value);
            Changed();
        });

        Slider(defaults, "Margin from the top edge", null, 0, 400, _edit.Monitor.DefaultMarginTop, " px", value =>
        {
            _edit.Monitor.DefaultMarginTop = (int)Math.Round(value);
            Changed();
        });

        Check(defaults, "Keep the clock fully on screen", "Stops the clock ending up outside the work area after a resolution change.", _edit.Monitor.KeepOnScreen, value =>
        {
            _edit.Monitor.KeepOnScreen = value;
            Changed();
        });

        var actions = Section(page, "Actions");
        Action(actions, "Move to the default corner", () =>
        {
            _edit.Monitor.X = null;
            _edit.Monitor.Y = null;
            Changed();
        });

        Action(actions, "Forget the saved display", () =>
        {
            _edit.Monitor.X = null;
            _edit.Monitor.Y = null;
            _edit.Monitor.Target = MonitorTarget.Automatic;
            _edit.Monitor.TargetDeviceName = null;
            _edit.Monitor.TargetFriendlyName = null;
            Changed();
            ReloadPage("Displays");
        });

        return page;
    }

    private Panel BuildBehaviourPage()
    {
        var page = NewPage("Behaviour", "Hiding the clock while a chosen application is in front is handy for fullscreen video: the clock returns as soon as you switch back.");

        var autoHide = Section(page, "Automatic hiding");
        Check(autoHide, "Hide the clock while these applications are in front", null, _edit.Window.AutoHideEnabled, value =>
        {
            _edit.Window.AutoHideEnabled = value;
            Changed();
        });

        var list = new ListBox
        {
            Width = 250,
            Height = 132,
            Font = Theme.Body,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
        };

        foreach (string name in _edit.Window.HiddenForProcesses)
        {
            list.Items.Add(name);
        }

        var entry = new TextBox { Width = 168, Font = Theme.Body, BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
        var add = MakeButton("Add", 76);
        var remove = MakeButton("Remove", 176);

        add.Click += (_, _) =>
        {
            string name = entry.Text.Trim();
            if (name.Length == 0 || _edit.Window.HiddenForProcesses.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            _edit.Window.HiddenForProcesses.Add(name);
            list.Items.Add(name);
            entry.Clear();
            Changed();
        };

        remove.Click += (_, _) =>
        {
            if (list.SelectedItem is not string name)
            {
                return;
            }

            _edit.Window.HiddenForProcesses.RemoveAll(item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
            list.Items.Remove(name);
            Changed();
        };

        var controls = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent };
        var entryRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 6) };
        entryRow.Controls.Add(entry);
        entryRow.Controls.Add(add);
        controls.Controls.Add(entryRow);
        controls.Controls.Add(list);
        controls.Controls.Add(remove);

        Row(autoHide, "Hidden for these applications", "Process name without .exe: vlc, mpv, chrome, PotPlayerMini64.", controls);

        Slider(autoHide, "Wait before showing again", "Gives a fullscreen player time to settle after you switch away.", 0, 10, _edit.Window.AutoHideDelaySeconds, " s", value =>
        {
            _edit.Window.AutoHideDelaySeconds = (int)Math.Round(value);
            Changed();
        });

        Paragraph(autoHide, "Running applications: " + string.Join(", ", RunningProcessNames().Take(14)) + "…");

        return page;
    }

    private Panel BuildShortcutsPage()
    {
        var page = NewPage("Shortcuts", "Global shortcuts work even while another application has focus. A combination Windows or another program already owns is reported rather than silently ignored.");

        var section = Section(page, "Global shortcuts");
        AddHotkey(section, "Show or hide the clock", _edit.Hotkeys.ShowHide);
        AddHotkey(section, "Turn click-through on or off", _edit.Hotkeys.ToggleClickThrough);
        AddHotkey(section, "Open settings", _edit.Hotkeys.OpenSettings);

        Paragraph(section, "Click a shortcut box and press the combination you want. Escape or Delete clears it.");
        return page;
    }

    private void AddHotkey(CardPanel card, string label, HotkeySettings hotkey)
    {
        var box = new HotkeyBox(hotkey.Enabled ? HotkeyText.Format(hotkey.Modifiers, hotkey.VirtualKey) : string.Empty) { Width = 190 };
        var warning = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Color.FromArgb(0xFF, 0xB4, 0x6A),
            AutoSize = false,
            Width = Flow(card).Width,
            Height = 16,
            Margin = new Padding(0, 0, 0, 6),
        };

        box.HotkeyEntered += (modifiers, key) =>
        {
            hotkey.Modifiers = modifiers;
            hotkey.VirtualKey = key;
            hotkey.Enabled = key != 0;
            hotkey.Display = key == 0 ? null : HotkeyText.Format(modifiers, key);

            if (key != 0 && !HotkeyText.IsUsableCombination(modifiers, key))
            {
                warning.Text = "That shortcut needs Ctrl, Alt, Shift or Win together with a key.";
            }
            else if (key != 0 && !HotkeyManager.IsCombinationAvailable(modifiers, key))
            {
                warning.Text = "Windows or another application already uses that combination.";
            }
            else
            {
                warning.Text = string.Empty;
            }

            Changed();
        };

        Row(card, label, null, box);
        Flow(card).Controls.Add(warning);
    }

    private Panel BuildStartupPage()
    {
        var page = NewPage("Startup", "Start the clock automatically when you sign in. No administrator rights are needed: registration uses the per-user Windows startup key, which Task Manager's Startup tab also lists.");

        var startup = Section(page, "Windows startup");

        if (_environment.RunAtLoginSupported)
        {
            bool registered = SafeGetRunAtLogin();
            Check(startup, "Start Desktop Clock when I sign in", $"Registers \"{_environment.ExecutablePath}\" for this Windows account only.", _edit.Startup.RunAtWindowsStartup, value =>
            {
                _edit.Startup.RunAtWindowsStartup = value;
                Changed();
            });

            Paragraph(startup, registered
                ? "Windows currently has Desktop Clock registered to start automatically."
                : "Windows does not currently start Desktop Clock automatically.");
        }
        else
        {
            Paragraph(startup, "Startup registration is disabled in portable mode. Put a shortcut to DesktopClock.exe in your Startup folder instead.", warning: true);
        }

        Slider(startup, "Delay after sign-in", "Lets Explorer finish loading so the clock appears without a flash.", 0, 30, _edit.Startup.StartupDelaySeconds, " s", value =>
        {
            _edit.Startup.StartupDelaySeconds = (int)Math.Round(value);
            Changed();
        });

        var mode = Section(page, "Mode and files");
        Paragraph(mode, _environment.IsPortable
            ? $"Portable mode is active. Settings, log and presets are kept in {_environment.DataDirectory}."
            : $"Standard mode. Settings, log and presets are kept in {_environment.DataDirectory}. To switch to portable mode, create an empty file named portable.txt next to the executable.");

        Action(mode, "Open settings folder", () => OpenFolder(_environment.DataDirectory));

        var transfer = Section(page, "Backup and transfer");
        Paragraph(transfer, "Export writes a readable JSON file with every setting. Import reads one back, after checking it.");
        Action(transfer, "Export settings…", ExportSettings);
        Action(transfer, "Import settings…", ImportSettings);

        return page;
    }

    private Panel BuildAboutPage()
    {
        var page = NewPage("Desktop Clock", "A minimal, native clock for Windows 11, made to sit on a second monitor while video plays fullscreen.");

        var version = Section(page, "Version");
        Paragraph(version, $"Version {_environment.ApplicationVersion}");
        Paragraph(version, (_environment.IsPortable ? "Portable mode. " : "Standard mode. ") + $"Settings and log: {_environment.DataDirectory}");

        var cost = Section(page, "What it costs");
        Paragraph(cost, "The clock renders into a single ARGB bitmap and repaints only when the drawn text actually changes: once a minute with seconds hidden, once a second with seconds shown, and not at all while the clock is hidden. There are no background threads, no network access and no telemetry.");

        var calendar = Section(page, "Calendar accuracy");
        Paragraph(calendar, "Persian dates use the Solar Hijri leap-year rule with its irregular 33-year cycles (the Borkowski / Jalaali algorithm). The supported range is 1799 to 2254, and the automated tests check it against reference dates on every build. It agrees with the browser's Persian calendar on every day of that range except two 22nd-23rd century years (see Known limitations, §4a).");

        var diagnostics = Section(page, "Diagnostics");
        Action(diagnostics, "Open log folder", () => OpenFolder(_environment.DataDirectory));

        Action(diagnostics, "Restore all defaults", () =>
        {
            if (MessageBox.Show(
                    this,
                    "Reset every setting to its default? Your saved appearance presets are kept.",
                    "Restore defaults",
                    MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question) != DialogResult.OK)
            {
                return;
            }

            DefaultSettings.RestoreDefaults(_edit);
            Changed();
            ReloadPage("About");
        });

        return page;
    }

    // ------------------------------------------------------------- operations

    private void Cancel()
    {
        // Dropping the clone is the cancel: the live settings were never touched,
        // so re-applying them restores the widget's previous appearance.
        PreviewChanged?.Invoke(_live);
        Close();
    }

    private void ApplyAndKeepOpen()
    {
        SettingsCloner.CopyInto(_edit, _live);
        Applied?.Invoke(_live);
        _statusText.Text = "Saved at " + DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + ".";
    }

    private void ApplyAndClose()
    {
        SettingsCloner.CopyInto(_edit, _live);
        Applied?.Invoke(_live);
        Close();
    }

    private void ReloadPage(string? title = null) => Navigate(title ?? _selectedPage);

    private void ExportSettings()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Export settings",
            FileName = "desktopclock-settings.json",
            Filter = "JSON settings (*.json)|*.json|All files (*.*)|*.*",
            AddExtension = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _store.Export(_edit, dialog.FileName);
            _statusText.Text = $"Exported to {dialog.FileName}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error($"Export to {dialog.FileName} failed.", ex);
            MessageBox.Show(this, $"The file could not be written.\n\n{ex.Message}", "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ImportSettings()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Import settings",
            Filter = "JSON settings (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var imported = _store.Import(dialog.FileName, out string? error, out IReadOnlyList<string> notes);
        if (imported is null)
        {
            MessageBox.Show(this, $"That file is not a valid settings file.\n\n{error}", "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SettingsCloner.CopyInto(imported, _edit);
        Changed();

        string summary = notes.Count == 0
            ? "Settings imported."
            : "Settings imported with repairs:\n\n" + string.Join('\n', notes.Take(6));
        MessageBox.Show(this, summary, "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
        ReloadPage("Startup");
    }

    private bool SafeGetRunAtLogin()
    {
        try
        {
            return _environment.GetRunAtLogin();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _log.Warn($"Could not read the startup registration: {ex.Message}");
            return false;
        }
    }

    private void OpenFolder(string path)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            _log.Warn($"Could not open {path}: {ex.Message}");
        }
    }

    private static string[] RunningProcessNames()
    {
        string[] names;
        try
        {
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            names = System.Diagnostics.Process.GetProcesses()
                .Select(process =>
                {
                    string name = process.ProcessName;
                    process.Dispose();
                    return name;
                })
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException)
        {
            names = [];
        }

        return names;
    }

    private static string DescribeWeight(int value) => value switch
    {
        <= 350 => "Light (300)",
        <= 450 => "Regular (400)",
        <= 650 => "Semi-bold (600)",
        <= 750 => "Bold (700)",
        _ => "Extra-bold (800)",
    };

    /// <summary>Height needed to wrap a label at a given width.</summary>
    private static int MeasureTextHeight(string text, int width, Font font)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 16;
        }

        Size proposed = TextRenderer.MeasureText(text, font, new Size(Math.Max(60, width), 0), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        return Math.Max(16, proposed.Height);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        // The window frame follows the app's dark theme so it does not flash white.
        NativeMethods.SetDarkTheme(Handle, dark: true);
        NativeMethods.SetRoundedWindowCorners(Handle, rounded: true);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        ClosedByUser?.Invoke();
    }

    private sealed record MonitorChoice(MonitorTarget Target, string? DeviceName, string Caption);

    private sealed record ComboItem<T>(T Value, string Caption);
}