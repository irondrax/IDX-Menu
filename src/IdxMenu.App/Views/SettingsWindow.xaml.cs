using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Settings;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

/// <summary>
/// Settings window. Uses the WPF Fluent theme so it looks like a native Windows 11 app;
/// every change is applied live through <see cref="SettingsViewModel"/>. Pages are created on first visit.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;
    private readonly Dictionary<SettingsPage, FrameworkElement> _pages = new();

    public SettingsWindow(SettingsViewModel vm)
    {
        _vm = vm;
        EnsureStyles();
        UseFluent(SystemTheme.IsAppsDark);
        InitializeComponent();
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height - 40));
        DataContext = vm;
        vm.RefreshMemoryCommand.Execute(null);
        ShowPage();

        vm.PropertyChanged += OnViewModelChanged;
        vm.HighlightRequested += OnHighlightRequested;
        App.Current.Services.Theme.Changed += OnThemeChanged;
        Loc.CultureChanged += OnCultureChanged;
        Closed += (_, _) =>
        {
            Loc.CultureChanged -= OnCultureChanged;
            vm.PropertyChanged -= OnViewModelChanged;
            vm.HighlightRequested -= OnHighlightRequested;
            App.Current.Services.Theme.Changed -= OnThemeChanged;
            vm.Detach();
        };
    }

    /// <summary>
    /// The pages are created in code before they are part of this window, so their StaticResource lookups only
    /// reach the application resources. The settings styles go there – on first use, to keep start-up lean.
    /// Checked by key (not a flag), so the styles are there whatever happened to the resources in between.
    /// </summary>
    private static void EnsureStyles()
    {
        if (Application.Current.TryFindResource("GroupTitle") is Style) return;
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Views/Settings/SettingsStyles.xaml", UriKind.Absolute),
        });
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyMaterial();
    }

    /// <summary>
    /// Always solid, whatever the menu looks like. Light or dark is the choice of Windows for apps, for the texts
    /// (Fluent theme) and the background alike.
    /// </summary>
    private void ApplyMaterial()
    {
        var dark = SystemTheme.IsAppsDark;
        UseFluent(dark);

        var hwnd = new WindowInteropHelper(this).Handle;
        // Every settings click raises Theme.Changed: only touch the window when something changed, or it flickers.
        if (hwnd == IntPtr.Zero || _appliedDark == dark) return;
        _appliedDark = dark;

        var color = SystemParameters.HighContrast ? SystemColors.WindowColor : dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3);
        Background = new SolidColorBrush(color);
        if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: { } target }) target.BackgroundColor = color;
        Backdrop.Apply(hwnd, BackdropKind.Solid, dark, 8, null);
        if (!SystemParameters.HighContrast) Backdrop.SetCaptionColor(hwnd, color.R, color.G, color.B);
    }

    private void OnThemeChanged(object? sender, EventArgs e) => ApplyMaterial();

    private const string SecondaryText = "TextFillColorSecondaryBrush";
    private bool? _appliedDark;
    private ResourceDictionary? _fluent;
    private bool? _fluentDark;
    private bool _fluentHighContrast;

    /// <summary>
    /// Loads the WPF Fluent theme into this window by hand instead of setting <c>ThemeMode</c>: WPF re-applies the
    /// theme of every ThemeMode window on each WM_SETTINGCHANGE – including the work area changes the IDX bar
    /// causes – which replaced the whole style (flicker), reset the material to Mica and sometimes failed with
    /// "cyclic reference … TextBox". A window without ThemeMode is left alone; the theme changes only here.
    /// </summary>
    private void UseFluent(bool dark)
    {
        var highContrast = SystemParameters.HighContrast;
        if (_fluentDark == dark && _fluentHighContrast == highContrast && _fluent is not null) return;
        var file = highContrast ? "Fluent.HC.xaml" : dark ? "Fluent.Dark.xaml" : "Fluent.Light.xaml";
        var theme = LoadFluent(file);
        var merged = Resources.MergedDictionaries;
        var index = _fluent is null ? -1 : merged.IndexOf(_fluent);
        if (index >= 0) merged[index] = theme;
        else merged.Insert(0, theme);
        _fluent = theme;
        Resources[typeof(ComboBox)] = FieldStyle(theme);
        // The second color of the theme is too pale for the many explanations here.
        if (highContrast) Resources.Remove(SecondaryText);
        else
        {
            var secondary = new SolidColorBrush(dark ? Color.FromRgb(0xDC, 0xDC, 0xDC) : Color.FromRgb(0x40, 0x40, 0x40));
            secondary.Freeze();
            Resources[SecondaryText] = secondary;
        }
        _fluentDark = dark;
        _fluentHighContrast = highContrast;
        if (ReadLocalValue(StyleProperty) == DependencyProperty.UnsetValue)
            SetResourceReference(StyleProperty, typeof(Window));
        _appliedDark = null; // the window style may have reset the background
    }

    /// <summary>The combo boxes of the theme, with their list at the field (<see cref="FieldMenu"/>).</summary>
    public static Style FieldStyle(ResourceDictionary theme)
    {
        EnsureStyles();
        return new(typeof(ComboBox), (Style)theme[typeof(ComboBox)]) 
        {
            Setters =
            {
                new Setter(FieldMenu.AtFieldProperty, true),
                new Setter(TemplateProperty, Application.Current.FindResource("FieldTemplate")),
                new Setter(ItemsControl.ItemContainerStyleProperty, Application.Current.FindResource("FieldRow")),
            },
        };
    }

    /// <summary>
    /// The theme inside another dictionary: WPF recognizes a Fluent file directly in the window's resources and
    /// then treats the window like one with <c>ThemeMode</c>, with all the trouble described above.
    /// </summary>
    public static ResourceDictionary LoadFluent(string file)
    {
        var wrapper = new ResourceDictionary();
        wrapper.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/" + file, UriKind.Absolute),
        });
        return wrapper;
    }

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.PageIndex)) ShowPage();
    }

    private void ShowPage()
    {
        var page = _vm.Page;
        if (!_pages.TryGetValue(page, out var view))
        {
            view = page switch
            {
                SettingsPage.Overview => new OverviewPage(),
                SettingsPage.Presets => new PresetsPage(),
                SettingsPage.StartMenu => new StartMenuPage(),
                SettingsPage.Taskbar => new TaskbarPage(),
                SettingsPage.BarApps => new BarAppsPage(),
                SettingsPage.BarTray => new BarTrayPage(),
                SettingsPage.Calendar => new CalendarPage(),
                SettingsPage.Appearance => new LookPage(),
                SettingsPage.Search => new SearchPage(),
                SettingsPage.General => new GeneralPage(),
                _ => new AboutPage(),
            };
            _pages[page] = view;
        }
        if (!ReferenceEquals(PageHost.Content, view))
        {
            PageHost.Content = view;
            PageScroller.ScrollToTop();
        }
    }

    /// <summary>Settings search: after the page is shown, scroll to the card and make it light up.</summary>
    private void OnHighlightRequested(object? sender, string key)
    {
        ShowPage();
        Dispatcher.BeginInvoke(() =>
        {
            if (FindCard(PageHost, key) is { } card) card.Highlight();
            else FindTagged(PageHost, key)?.BringIntoView(); // section titles carry their search key in Tag
        }, DispatcherPriority.Loaded);
    }

    private static SettingCard? FindCard(DependencyObject root, string key)
    {
        if (root is SettingCard card && card.Key == key && card.IsVisible) return card;
        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject d && FindCard(d, key) is { } found) return found;
        }
        // Card footers are not in the logical children of every panel type: check the visual tree too.
        var count = root is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetChildrenCount(root) : 0;
        for (var i = 0; i < count; i++)
        {
            if (FindCard(VisualTreeHelper.GetChild(root, i), key) is { } found) return found;
        }
        return null;
    }

    private static FrameworkElement? FindTagged(DependencyObject root, string key)
    {
        if (root is FrameworkElement { IsVisible: true } element && Equals(element.Tag, key)) return element;
        var count = root is Visual ? VisualTreeHelper.GetChildrenCount(root) : 0;
        for (var i = 0; i < count; i++)
        {
            if (FindTagged(VisualTreeHelper.GetChild(root, i), key) is { } found) return found;
        }
        return null;
    }

    /// <summary>Enter opens the first hit, Escape clears the search.</summary>
    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _vm.IsSearching)
        {
            _vm.SearchQuery = string.Empty;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _vm.SearchResults.FirstOrDefault() is { } first)
        {
            first.OpenCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnCultureChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(_vm.RefreshAll);
}
