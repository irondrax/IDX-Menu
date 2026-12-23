using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Bar;

public partial class CalendarView : UserControl
{
    /// <summary>The letters are this much larger than in the menu: this window is read at a glance, from further away.</summary>
    public const double Enlarge = 1.15;

    /// <summary>Width of the window, with room for the larger letters.</summary>
    public const double WindowWidth = 440;

    /// <summary>Follows the font size of the design, which the user can change while the window exists.</summary>
    private static readonly DependencyProperty DesignSizeProperty = DependencyProperty.Register("DesignSize", typeof(double), typeof(CalendarView),
        new PropertyMetadata(0.0, (d, _) => ((CalendarView)d).SetFontSizes()));

    public CalendarView()
    {
        InitializeComponent();
        SetResourceReference(DesignSizeProperty, "Font.Base");
        SetFontSizes();
    }

    /// <summary>Everything inside the page finds the larger sizes under the usual names.</summary>
    private void SetFontSizes()
    {
        foreach (var name in (string[])["Font.Small", "Font.Base", "Font.Huge"])
            if (TryFindResource(name) is double size) Page.Resources[name] = Math.Round(size * Enlarge);
        if (Page.Resources["Font.Small"] is double small) Page.Resources["Calendar.ThreeLines"] = Math.Ceiling(small * 1.4 * 3);
    }

    private void OnMonthWheel(object sender, MouseWheelEventArgs e)
    {
        (DataContext as CalendarViewModel)?.Move(e.Delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    /// <summary>The form opened: type at once.</summary>
    private void OnFormVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => NewTitle.Focus());
    }
}
