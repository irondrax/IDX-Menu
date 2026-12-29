using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using IdxMenu.App.Services;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>Draws the Start icon (on the bar and in the settings).</summary>
public partial class StartIconView : UserControl
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(BarStartIcon), typeof(StartIconView), new PropertyMetadata(BarStartIcon.Idx, OnChanged));

    public static readonly DependencyProperty FileProperty = DependencyProperty.Register(
        nameof(File), typeof(string), typeof(StartIconView), new PropertyMetadata(null, OnChanged));

    private static readonly Uri IdxLogo = new("pack://application:,,,/IDX-Menu;component/Assets/idx.png", UriKind.Absolute);
    private static readonly Brush WindowsBlue = Frozen(new LinearGradientBrush(
        Color.FromRgb(0x5B, 0xCB, 0xFF), Color.FromRgb(0x00, 0x78, 0xD4), 45));

    private static readonly Brush Gold = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x2E)));

    public StartIconView()
    {
        InitializeComponent();
        Show();
    }

    public BarStartIcon Kind { get => (BarStartIcon)GetValue(KindProperty); set => SetValue(KindProperty, value); }

    /// <summary>File name of the own picture (see <see cref="StartIconStore"/>).</summary>
    public string? File { get => (string?)GetValue(FileProperty); set => SetValue(FileProperty, value); }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((StartIconView)d).Show();

    private void Show()
    {
        var own = Kind == BarStartIcon.Custom ? StartIconStore.Load(File) : null;
        // A picture that is gone: the IDX icon, never an empty button.
        var kind = Kind == BarStartIcon.Custom && own is null ? BarStartIcon.Idx : Kind;
        Picture.Source = own ?? (kind == BarStartIcon.Idx ? new BitmapImage(IdxLogo) : null);
        Windows.Visibility = kind is BarStartIcon.Windows or BarStartIcon.WindowsPlain ? Visibility.Visible : Visibility.Collapsed;
        ShowShimsho(kind);
        Dots.Visibility = kind == BarStartIcon.Dots ? Visibility.Visible : Visibility.Collapsed;
        if (kind == BarStartIcon.Windows) Windows.Fill = WindowsBlue;
        else Windows.SetBinding(Shape.FillProperty, new Binding(nameof(Foreground)) { Source = this });
    }

    private void ShowShimsho(BarStartIcon kind)
    {
        Shimsho.Visibility = kind is BarStartIcon.ShimshoShades or BarStartIcon.ShimshoGold or BarStartIcon.ShimshoAccent ? Visibility.Visible : Visibility.Collapsed;
        ShimshoSquare.Visibility = kind == BarStartIcon.ShimshoSquare ? Visibility.Visible : Visibility.Collapsed;
        SecondHalf.Opacity = kind == BarStartIcon.ShimshoShades ? 0.55 : 1;
        if (kind == BarStartIcon.ShimshoGold) SecondHalf.Fill = Gold;
        else if (kind == BarStartIcon.ShimshoAccent) SecondHalf.SetResourceReference(Shape.FillProperty, "Accent");
        else SecondHalf.SetBinding(Shape.FillProperty, new Binding(nameof(Foreground)) { Source = this });
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
