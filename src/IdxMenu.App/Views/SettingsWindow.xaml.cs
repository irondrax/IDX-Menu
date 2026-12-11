using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

/// <summary>
/// Settings window. Uses the WPF Fluent theme (ThemeMode) so it looks like a native Windows 11 app;
/// every change is applied live through <see cref="SettingsViewModel"/>.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;

    public SettingsWindow(SettingsViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        DataContext = vm;
        vm.RefreshMemoryCommand.Execute(null);
        Loc.CultureChanged += OnCultureChanged;
        Closed += (_, _) =>
        {
            Loc.CultureChanged -= OnCultureChanged;
            vm.Detach();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !Backdrop.SupportsSystemBackdrop) return;

        // Mica behind the Fluent theme: the window background must be transparent for it to show.
        Background = Brushes.Transparent;
        if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: { } target })
            target.BackgroundColor = Colors.Transparent;
        Backdrop.Apply(hwnd, BackdropKind.Mica, SystemTheme.IsAppsDark, 8, null);
    }

    private void OnCultureChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(_vm.RefreshAll);

    /// <summary>Lets the outer ScrollViewer scroll while the pointer is over the (non-scrolling) style list.</summary>
    private void OnListMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        var args = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = sender };
        ((UIElement)((FrameworkElement)sender).Parent).RaiseEvent(args);
    }
}
