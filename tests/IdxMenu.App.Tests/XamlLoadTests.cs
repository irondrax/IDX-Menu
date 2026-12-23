using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Bar;
using IdxMenu.App.Views.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Tests;

/// <summary>
/// XAML errors (a missing resource, a wrong property) only show up when a view is loaded – at runtime, on
/// Windows. These tests load every page and view once, with the same application resources the app has,
/// so such errors fail the build instead of silently breaking a window.
/// </summary>
public class XamlLoadTests
{
    private static readonly Assembly AppAssembly = typeof(IdxMenu.App.App).Assembly;

    public static IEnumerable<object[]> Views() =>
        AppAssembly.GetTypes()
            .Where(t => typeof(UserControl).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(t => t.FullName)
            .Select(t => new object[] { t.FullName! });

    [Theory]
    [MemberData(nameof(Views))]
    public void ViewLoads(string typeName) => RunSta(() =>
    {
        EnsureApplication();
        var type = AppAssembly.GetType(typeName, throwOnError: true)!;
        var view = (FrameworkElement)Activator.CreateInstance(type)!;
        // Also apply templates and styles: measure inside a window-less layout pass.
        view.Measure(new Size(1000, 800));
        view.Arrange(new Rect(0, 0, 1000, 800));
    });

    [Fact]
    public void ColorPickerLoads() => RunSta(() =>
    {
        EnsureApplication();
        var picker = new ColorSwatchPicker { AllowAutomatic = true, SelectedColor = "#3478F6" };
        picker.SelectedColor = "#123456"; // not in the palette: opens the custom part
        picker.Measure(new Size(600, 400));
    });

    /// <summary>The settings window loads the Fluent theme itself (SettingsWindow.UseFluent): the files must exist.</summary>
    [Theory]
    [InlineData("Fluent.Light.xaml")]
    [InlineData("Fluent.Dark.xaml")]
    [InlineData("Fluent.HC.xaml")]
    public void FluentThemeLoads(string file) => RunSta(() =>
    {
        EnsureApplication();
        var theme = SettingsWindow.LoadFluent(file);
        Assert.IsType<Style>(theme[typeof(Window)]);
        Assert.NotNull(theme["TextFillColorPrimaryBrush"]);
    });

    /// <summary>
    /// WPF replaces a Fluent theme it recognizes in a window on every WM_SETTINGCHANGE (flicker, "cyclic reference").
    /// The way the settings window loads it must stay unnoticed.
    /// </summary>
    [Fact]
    public void WpfLeavesTheFluentThemeOfTheSettingsWindowAlone() => RunSta(() =>
    {
        EnsureApplication();
        var window = new Window();
        try
        {
            var theme = SettingsWindow.LoadFluent("Fluent.Dark.xaml");
            window.Resources.MergedDictionaries.Add(theme);
            new WindowInteropHelper(window).EnsureHandle(); // only then does WPF look after the theme
            var style = window.FindResource(typeof(TextBox));
            var manager = typeof(Window).Assembly.GetType("System.Windows.ThemeManager", throwOnError: true)!;
            var changed = manager.GetMethod("OnSystemThemeChanged", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.NotNull(changed);
            changed.Invoke(null, null);
            Assert.Same(theme, Assert.Single(window.Resources.MergedDictionaries));
            Assert.Same(style, window.FindResource(typeof(TextBox)));
        }
        finally
        {
            window.Close();
        }
    });

    /// <summary>
    /// The bar paints the chosen color itself, at the chosen strength. (What Windows shows behind it – blur or
    /// desktop – cannot be checked here.)
    /// </summary>
    [Theory]
    [InlineData(BarFill.Solid, 255)]
    [InlineData(BarFill.Glass, 128)]
    [InlineData(BarFill.Transparent, 128)]
    public void BarPaintsTheChosenColor(BarFill fill, byte alpha) => RunSta(() =>
    {
        EnsureApplication();
        var window = new IslandWindow(new Grid(), new object());
        try
        {
            foreach (var color in new[] { "#C04020", "#2040C0" }) // the second one: a change must show as well
            {
                var settings = new BarSettings { Fill = fill, Color = color, Opacity = 0.5 };
                window.ApplyMaterial(BarAppearance.LookFor(settings, maximized: false), BarAppearance.IsDarkSurface(settings));
                var root = (Border)window.FindName("Root");
                root.Measure(new Size(48, 200));
                root.Arrange(new Rect(0, 0, 48, 200));
                var bitmap = new RenderTargetBitmap(48, 200, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(root);
                var pixel = new byte[4];
                bitmap.CopyPixels(new Int32Rect(24, 100, 1, 1), pixel, 4, 0);
                var expected = (Color)ColorConverter.ConvertFromString(color);
                Assert.Equal(alpha, pixel[3]);
                Assert.InRange(pixel[2], expected.R * alpha / 255 - 1, expected.R * alpha / 255 + 1);
                Assert.InRange(pixel[0], expected.B * alpha / 255 - 1, expected.B * alpha / 255 + 1);
            }
        }
        finally
        {
            window.Close();
        }
    });

    /// <summary>The app resources as App.xaml has them, plus the settings styles (as the settings window adds them).</summary>
    private static void EnsureApplication()
    {
        if (Application.Current is not null) return;
        Application.ResourceAssembly ??= AppAssembly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(Load("Themes/Templates.xaml"));
        app.Resources.MergedDictionaries.Add(Load("Views/Settings/SettingsStyles.xaml"));
    }

    private static ResourceDictionary Load(string path) =>
        new() { Source = new Uri($"pack://application:,,,/IDX-Menu;component/{path}", UriKind.Absolute) };

    /// <summary>
    /// WPF objects belong to the thread that made them, and all tests share one Application – so every test
    /// runs on the same STA thread, one after another (the dispatcher queues them).
    /// </summary>
    private static readonly Lazy<Dispatcher> UiThread = new(() =>
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "WPF test thread" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    });

    private static void RunSta(Action action)
    {
        var call = UiThread.Value.InvokeAsync(action);
        if (!call.Task.Wait(TimeSpan.FromMinutes(1)))
            throw new TimeoutException("The view did not load within a minute.");
        call.Task.GetAwaiter().GetResult();
    }
}
