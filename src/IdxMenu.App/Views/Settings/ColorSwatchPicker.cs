using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using IdxMenu.App.Localization;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views.Settings;

/// <summary>
/// Color choice without hex codes: a row of color dots, an optional "Automatic" dot and "Custom color"
/// with hue and brightness sliders (the hex field is still there for people who want it).
/// <see cref="SelectedColor"/> is "#RRGGBB", or null for automatic.
/// </summary>
public sealed class ColorSwatchPicker : StackPanel
{
    private static readonly string[] Palette =
    [
        "#0078D4", "#3478F6", "#30B0C7", "#34C759", "#FFCC00", "#FF9500",
        "#FF3B30", "#FF2D55", "#AF52DE", "#8E8E93", "#1C1C1C", "#F3F3F3",
    ];

    public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
        nameof(SelectedColor), typeof(string), typeof(ColorSwatchPicker),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((ColorSwatchPicker)d).SyncFromValue()));

    public static readonly DependencyProperty AllowAutomaticProperty = DependencyProperty.Register(
        nameof(AllowAutomatic), typeof(bool), typeof(ColorSwatchPicker), new PropertyMetadata(false, (d, _) => ((ColorSwatchPicker)d).Build()));

    public string? SelectedColor { get => (string?)GetValue(SelectedColorProperty); set => SetValue(SelectedColorProperty, value); }
    public bool AllowAutomatic { get => (bool)GetValue(AllowAutomaticProperty); set => SetValue(AllowAutomaticProperty, value); }

    private readonly WrapPanel _swatches = new();
    private readonly StackPanel _custom = new() { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
    private readonly Slider _hue = new() { Minimum = 0, Maximum = 360, Width = 260, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider _brightness = new() { Minimum = 0.1, Maximum = 1, Width = 260, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _hex = new() { Width = 96, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _preview = new() { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1) };
    private readonly List<(string? Hex, ToggleButton Button)> _buttons = new();
    private ToggleButton? _customButton;
    private bool _syncing;
    private const double PaleLimit = 0.85;

    public ColorSwatchPicker()
    {
        Children.Add(_swatches);
        Children.Add(_custom);
        _preview.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");

        // Hue slider shows the rainbow, so "Farbton" needs no explanation.
        var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        for (var i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(FromHsv(i * 60, 1, 1), i / 6.0));
        _custom.Children.Add(Row("Set_Hue", new Grid
        {
            Children =
            {
                new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = rainbow, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
                _hue,
            },
        }));
        _custom.Children.Add(Row("Set_Brightness", _brightness));
        var hexRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        hexRow.Children.Add(_preview);
        hexRow.Children.Add(new FrameworkElement { Width = 12 });
        hexRow.Children.Add(_hex);
        _custom.Children.Add(hexRow);

        _hue.ValueChanged += (_, _) => OnSliders();
        _brightness.ValueChanged += (_, _) => OnSliders();
        _hex.TextChanged += (_, _) =>
        {
            if (_syncing || !ColorUtil.TryParse(_hex.Text, out var c)) return;
            Commit(new ColorUtil.Argb(255, c.R, c.G, c.B).ToString());
        };
        Build();
    }

    private static FrameworkElement Row(string key, FrameworkElement control)
    {
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var label = new SmoothText { Width = 90, VerticalAlignment = VerticalAlignment.Center };
        label.SetBinding(SmoothText.TextProperty, new Binding($"[{key}]") { Source = LocalizationSource.Instance });
        row.Children.Add(label);
        row.Children.Add(control);
        return row;
    }

    private void Build()
    {
        _swatches.Children.Clear();
        _buttons.Clear();
        if (AllowAutomatic) Add(null, AutomaticBrush(), "Set_AutomaticColor");
        foreach (var hex in Palette) Add(hex, new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)), null);

        var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        for (var i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(FromHsv(i * 60, 0.8, 1), i / 6.0));
        _customButton = Swatch(rainbow, "Set_CustomColor", glyph: "");
        OnToggled(_customButton, () =>
        {
            _custom.Visibility = _customButton.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            if (_custom.Visibility == Visibility.Visible && SelectedColor is null) OnSliders();
            SyncFromValue();
        });
        _swatches.Children.Add(_customButton);
        SyncFromValue();
    }

    private void Add(string? hex, Brush brush, string? toolTipKey)
    {
        var button = Swatch(brush, toolTipKey, glyph: hex is null ? "" : null);
        if (hex is not null) button.ToolTip = hex;
        OnToggled(button, () =>
        {
            _custom.Visibility = Visibility.Collapsed;
            Commit(hex);
        });
        _buttons.Add((hex, button));
        _swatches.Children.Add(button);
    }

    /// <summary>
    /// Runs the action when the user switches the button. Not the Click event: screen readers and other accessibility
    /// tools toggle the button without a click, and the color was not applied.
    /// </summary>
    private void OnToggled(ToggleButton button, Action action)
    {
        void Toggled(object sender, RoutedEventArgs e)
        {
            if (!_syncing) action();
        }
        button.Checked += Toggled;
        button.Unchecked += Toggled;
    }

    /// <summary>A round color button; the check mark shows when it is the current color.</summary>
    private static ToggleButton Swatch(Brush fill, string? toolTipKey, string? glyph)
    {
        var dot = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = fill,
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80)),
            Child = glyph is null ? null : new SmoothText
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brushes.White,
            },
        };
        var ring = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(2),
            Child = dot,
        };
        var template = new ControlTemplate(typeof(ToggleButton));
        var factory = new FrameworkElementFactory(typeof(ContentPresenter));
        template.VisualTree = factory;
        var button = new ToggleButton
        {
            Content = ring,
            Template = template,
            Margin = new Thickness(0, 0, 6, 6),
            Cursor = Cursors.Hand,
            Focusable = true,
        };
        if (toolTipKey is not null)
            button.SetBinding(FrameworkElement.ToolTipProperty, new Binding($"[{toolTipKey}]") { Source = LocalizationSource.Instance });
        button.Checked += (_, _) => ring.SetResourceReference(Border.BorderBrushProperty, "AccentFillColorDefaultBrush");
        button.Unchecked += (_, _) => ring.BorderBrush = Brushes.Transparent;
        ring.BorderBrush = Brushes.Transparent;
        return button;
    }

    private static Brush AutomaticBrush()
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0xF3, 0xF3, 0xF3), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x20, 0x20, 0x20), 0.5));
        return brush;
    }

    private void OnSliders()
    {
        if (_syncing) return;
        // Brightness: 0..0.5 = dark → full color, 0.5..1 = full color → pale.
        var b = _brightness.Value;
        var c = b <= 0.5 ? FromHsv(_hue.Value, 1, b * 2) : FromHsv(_hue.Value, 1 - (b - 0.5) * 2 * PaleLimit, 1);
        Commit($"#{c.R:X2}{c.G:X2}{c.B:X2}");
    }

    private void Commit(string? hex)
    {
        if (string.Equals(SelectedColor, hex, StringComparison.OrdinalIgnoreCase)) SyncFromValue();
        else SelectedColor = hex;
    }

    /// <summary>Marks the current color and fills the custom fields.</summary>
    private void SyncFromValue()
    {
        if (_customButton is null) return;
        _syncing = true;
        try
        {
            var value = SelectedColor;
            var match = false;
            foreach (var (hex, button) in _buttons)
            {
                var on = string.Equals(hex, value, StringComparison.OrdinalIgnoreCase);
                button.IsChecked = on;
                match |= on;
            }
            if (!match && value is not null) _custom.Visibility = Visibility.Visible;
            var customOpen = _custom.Visibility == Visibility.Visible;
            _customButton.IsChecked = customOpen;
            if (customOpen) foreach (var (_, button) in _buttons) button.IsChecked = false;

            if (value is not null && ColorUtil.TryParse(value, out var c))
            {
                var color = Color.FromRgb(c.R, c.G, c.B);
                _preview.Background = new SolidColorBrush(color);
                if (!_hex.IsKeyboardFocusWithin) _hex.Text = c.ToString();
                if (!_hue.IsMouseCaptureWithin && !_brightness.IsMouseCaptureWithin)
                {
                    var (h, s, v) = ToHsv(color);
                    if (s > 0.01) _hue.Value = h;
                    _brightness.Value = v < 0.999 ? v / 2 : 0.5 + (1 - s) / (2 * PaleLimit);
                }
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    internal static Color FromHsv(double h, double s, double v)
    {
        h = (h % 360 + 360) % 360;
        var c = v * s;
        var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        var m = v - c;
        var (r, g, b) = h switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    internal static (double H, double S, double V) ToHsv(Color color)
    {
        double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var d = max - min;
        double h = 0;
        if (d > 0)
        {
            if (max == r) h = 60 * ((g - b) / d % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }
}
