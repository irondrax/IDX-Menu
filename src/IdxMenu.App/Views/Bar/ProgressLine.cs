using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>A narrow bar for the progress of a window. Takes no room and draws nothing while there is none.</summary>
public sealed class ProgressLine : FrameworkElement
{
    private static readonly Brush Paused = Frozen(0xFF, 0xF2, 0xB2, 0x00), Error = Frozen(0xFF, 0xE8, 0x3B, 0x3B),
        Track = Frozen(0x90, 0x80, 0x80, 0x80), Ground = Frozen(0xC0, 0x20, 0x20, 0x20);

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(WindowProgress), typeof(ProgressLine),
        new FrameworkPropertyMetadata(default(WindowProgress), FrameworkPropertyMetadataOptions.AffectsRender,
            (d, e) => ((ProgressLine)d).Visibility = ((WindowProgress)e.NewValue).IsShown ? Visibility.Visible : Visibility.Collapsed));

    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(nameof(Accent), typeof(Brush), typeof(ProgressLine),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>It lies on a symbol: dark around it, so that it is seen on any picture.</summary>
    public static readonly DependencyProperty IsOnPictureProperty = DependencyProperty.Register(nameof(IsOnPicture), typeof(bool), typeof(ProgressLine),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public ProgressLine()
    {
        Visibility = Visibility.Collapsed;
        IsHitTestVisible = false;
        SetResourceReference(AccentProperty, "Accent");
    }

    public WindowProgress Value { get => (WindowProgress)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush? Accent { get => (Brush?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public bool IsOnPicture { get => (bool)GetValue(IsOnPictureProperty); set => SetValue(IsOnPictureProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var line = new Rect(RenderSize);
        if (!Value.IsShown || line.Width <= 2 || line.Height <= 2) return;
        if (IsOnPicture)
        {
            dc.DrawRoundedRectangle(Ground, null, line, line.Height / 2, line.Height / 2);
            line.Inflate(-1, -1);
        }
        var radius = line.Height / 2;
        dc.DrawRoundedRectangle(Track, null, line, radius, radius);
        var brush = Value.Kind switch { ProgressKind.Paused => Paused, ProgressKind.Error => Error, _ => Accent };
        if (Value.Kind == ProgressKind.Unknown)
        {
            // It is busy, nobody knows how long: half as strong over the whole length. Nothing moves, that would cost all the time.
            dc.PushOpacity(0.5);
            dc.DrawRoundedRectangle(brush, null, line, radius, radius);
            dc.Pop();
            return;
        }
        if (Value.Part <= 0) return;
        line.Width = Math.Max(line.Height, line.Width * Value.Part);
        dc.DrawRoundedRectangle(brush, null, line, radius, radius);
    }

    private static Brush Frozen(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
