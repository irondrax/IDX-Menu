using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using IdxMenu.App.Views.Settings;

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
        var theme = new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/" + file, UriKind.Absolute),
        };
        Assert.IsType<Style>(theme[typeof(Window)]);
        Assert.NotNull(theme["TextFillColorPrimaryBrush"]);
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
