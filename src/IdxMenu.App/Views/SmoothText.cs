using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace IdxMenu.App.Views;

/// <summary>
/// Text and symbols with really smooth edges. A <see cref="TextBlock"/> draws small characters with hard edges on
/// the dark glass, the more so with a high ClearType contrast in Windows; this draws their outlines as shapes.
/// Knows what the menu and the bar need: one color, wrapping, trimming, alignment.
/// </summary>
public sealed class SmoothText : FrameworkElement
{
    private const FrameworkPropertyMetadataOptions Layout =
        FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender;
    private const FrameworkPropertyMetadataOptions InheritedLayout = Layout | FrameworkPropertyMetadataOptions.Inherits;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SmoothText), new FrameworkPropertyMetadata(string.Empty, Layout));

    public static readonly DependencyProperty TextWrappingProperty = DependencyProperty.Register(
        nameof(TextWrapping), typeof(TextWrapping), typeof(SmoothText), new FrameworkPropertyMetadata(TextWrapping.NoWrap, Layout));

    public static readonly DependencyProperty TextTrimmingProperty = DependencyProperty.Register(
        nameof(TextTrimming), typeof(TextTrimming), typeof(SmoothText), new FrameworkPropertyMetadata(TextTrimming.None, Layout));

    public static readonly DependencyProperty TextAlignmentProperty = DependencyProperty.Register(
        nameof(TextAlignment), typeof(TextAlignment), typeof(SmoothText), new FrameworkPropertyMetadata(TextAlignment.Left, Layout));

    public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(
        typeof(SmoothText), new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, InheritedLayout));

    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(
        typeof(SmoothText), new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, InheritedLayout));

    public static readonly DependencyProperty FontWeightProperty = TextElement.FontWeightProperty.AddOwner(
        typeof(SmoothText), new FrameworkPropertyMetadata(FontWeights.Normal, InheritedLayout));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(SmoothText), new FrameworkPropertyMetadata(Brushes.Black,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    /// <summary>
    /// Makes letters stronger by this much (DIP), for everything inside the element it is set on: small smooth
    /// letters look thin and pale. Symbols stay as they are.
    /// </summary>
    public static readonly DependencyProperty StrengthProperty = DependencyProperty.RegisterAttached(
        "Strength", typeof(double), typeof(SmoothText),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public static double GetStrength(DependencyObject d) => (double)d.GetValue(StrengthProperty);
    public static void SetStrength(DependencyObject d, double value) => d.SetValue(StrengthProperty, value);

    // Outlines are slow to get, but the same few letters come again and again. Only used on the UI thread.
    // The wanted font belongs to the key: all weights of a variable font are in one file, and count as the same GlyphTypeface.
    private static readonly Dictionary<(Typeface Wanted, GlyphTypeface Font, ushort Glyph, double Size), Geometry> Outlines = [];
    private static readonly Dictionary<(string Font, FontWeight Weight), Typeface> Typefaces = [];

    private readonly List<(Geometry Shape, Point Place)> _letters = [];
    private FormattedText? _measured;
    private double _measuredWidth;

    public string? Text { get => (string?)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public TextWrapping TextWrapping { get => (TextWrapping)GetValue(TextWrappingProperty); set => SetValue(TextWrappingProperty, value); }
    public TextTrimming TextTrimming { get => (TextTrimming)GetValue(TextTrimmingProperty); set => SetValue(TextTrimmingProperty, value); }
    public TextAlignment TextAlignment { get => (TextAlignment)GetValue(TextAlignmentProperty); set => SetValue(TextAlignmentProperty, value); }
    public FontFamily FontFamily { get => (FontFamily)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }
    public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }
    public FontWeight FontWeight { get => (FontWeight)GetValue(FontWeightProperty); set => SetValue(FontWeightProperty, value); }
    public Brush? Foreground { get => (Brush?)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        var text = _measured = Format(available);
        _measuredWidth = available.Width;
        return new Size(Math.Min(Math.Ceiling(text.Width), available.Width), Math.Min(text.Height, available.Height));
    }

    protected override Size ArrangeOverride(Size size)
    {
        // Mostly the text of the measurement fits; half a pixel more, so that rounding does not cut off a letter.
        var text = _measured is { } m && (Math.Abs(_measuredWidth - size.Width) < 0.5 || IsPlain) ? m : Format(new Size(size.Width + 0.5, size.Height + 0.5));
        _measured = null;
        var left = IsPlain
            ? TextAlignment switch
            {
                TextAlignment.Center => (size.Width - text.Width) / 2,
                TextAlignment.Right => size.Width - text.Width,
                _ => 0,
            }
            : 0;
        // Letters stand on a whole pixel, which keeps their feet crisp.
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var top = Math.Round(text.Baseline * scale) / scale - text.Baseline;
        _letters.Clear();
        if (!string.IsNullOrEmpty(Text)) Collect(text, new Point(Math.Round(left * scale) / scale, top));
        InvalidateVisual();
        return size;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var brush = Foreground;
        Pen? pen = null;
        if (GetStrength(this) is > 0 and var strength && FontFamily.Source?.Contains("Icons", StringComparison.Ordinal) != true)
        {
            pen = new Pen(brush, strength) { LineJoin = PenLineJoin.Round };
            if (pen.CanFreeze) pen.Freeze();
        }
        foreach (var (shape, place) in _letters)
        {
            var move = new TranslateTransform(place.X, place.Y);
            move.Freeze();
            drawing.PushTransform(move);
            drawing.DrawGeometry(brush, pen, shape);
            drawing.Pop();
        }
    }

    /// <summary>One line at its natural width: the room does not change it.</summary>
    private bool IsPlain => TextTrimming == TextTrimming.None && TextWrapping == TextWrapping.NoWrap;

    /// <summary>Takes the finished layout apart into letters and their places.</summary>
    private void Collect(FormattedText text, Point origin)
    {
        var drawn = new DrawingGroup();
        using (var context = drawn.Open()) context.DrawText(text, origin);
        Collect(drawn);
    }

    private void Collect(DrawingGroup group)
    {
        foreach (var part in group.Children)
        {
            if (part is DrawingGroup inner) Collect(inner);
            else if (part is GlyphRunDrawing { GlyphRun: { } run }) Collect(run);
        }
    }

    private void Collect(GlyphRun run)
    {
        if (run.BidiLevel % 2 != 0 || run.IsSideways) // rare: as a whole
        {
            _letters.Add((run.BuildGeometry(), default));
            return;
        }
        var (x, y) = (run.BaselineOrigin.X, run.BaselineOrigin.Y);
        var wanted = Face();
        for (var i = 0; i < run.GlyphIndices.Count; i++)
        {
            var key = (wanted, run.GlyphTypeface, run.GlyphIndices[i], run.FontRenderingEmSize);
            if (!Outlines.TryGetValue(key, out var shape))
            {
                shape = run.GlyphTypeface.GetGlyphOutline(run.GlyphIndices[i], run.FontRenderingEmSize, run.FontRenderingEmSize);
                shape.Freeze();
                if (Outlines.Count > 5000) Outlines.Clear();
                Outlines[key] = shape;
            }
            var offset = run.GlyphOffsets is { Count: > 0 } offsets ? offsets[i] : default;
            if (!shape.IsEmpty()) _letters.Add((shape, new Point(x + offset.X, y - offset.Y)));
            x += run.AdvanceWidths[i];
        }
    }

    private Typeface Face()
    {
        var key = (FontFamily.Source ?? string.Empty, FontWeight);
        if (Typefaces.TryGetValue(key, out var face)) return face;
        return Typefaces[key] = new Typeface(FontFamily, FontStyles.Normal, FontWeight, FontStretches.Normal);
    }

    /// <summary>Clicks count on the whole area, as with a TextBlock, not only on the lines of the letters.</summary>
    protected override HitTestResult HitTestCore(PointHitTestParameters hit) => new PointHitTestResult(this, hit.HitPoint);

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private FormattedText Format(Size room)
    {
        var text = new FormattedText(Text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection,
            Face(), FontSize, Brushes.Black,
            VisualTreeHelper.GetDpi(this).PixelsPerDip) { Trimming = TextTrimming, TextAlignment = TextAlignment.Left };
        var wraps = TextWrapping != TextWrapping.NoWrap;
        if (IsPlain) return text;
        if (!wraps) text.MaxLineCount = 1;
        if (double.IsFinite(room.Width)) text.MaxTextWidth = Math.Max(1, room.Width);
        if (wraps && double.IsFinite(room.Height)) text.MaxTextHeight = Math.Max(text.Baseline + 1, room.Height);
        if (double.IsFinite(room.Width)) text.TextAlignment = TextAlignment;
        return text;
    }

    private sealed class Peer(SmoothText owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
        protected override string GetClassNameCore() => nameof(SmoothText);
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : ((SmoothText)Owner).Text ?? string.Empty;
    }
}
