using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Bar;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    // Same property names as the view models, without a running bar.
    private sealed record App(string Title, bool IsRunning, bool IsActive, bool IsFlashing, int Windows, bool IsVertical)
    {
        public Core.Taskbar.Bar.BarMark Mark => Core.Taskbar.Bar.BarMark.For(new Core.Taskbar.Bar.BarSettings(), Windows, IsActive);
        public string? HoverText => null;
        public string ToolTip => Title;
        public double ButtonSize => 40;
        public double IconSize => 24;
        public bool IsLeftEdge => false;
    }

    [Theory]
    [InlineData(false, PlacementMode.Top)]
    [InlineData(true, PlacementMode.Left)]
    public void BarShowsActiveAppAndSeveralWindows(bool vertical, PlacementMode side) => RunSta(() =>
    {
        EnsureApplication();
        var view = new AppsIslandView
        {
            DataContext = new
            {
                Items = new[]
                {
                    new App("Off", false, false, false, 0, vertical), new App("One", true, false, false, 1, vertical),
                    new App("Active", true, true, false, 2, vertical), new App("Calls", true, false, true, 3, vertical),
                },
                Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
                IsVertical = vertical,
                ToolTipSide = side,
            },
        };
        view.Measure(new Size(600, 600));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();

        var buttons = Descendants<EdgeButton>(view).ToList();
        Assert.Equal(["Off", "One", "Active", "Calls"], buttons.Select(System.Windows.Automation.AutomationProperties.GetName));
        Assert.All(buttons, b => Assert.Equal(side, ToolTipService.GetPlacement(b)));
        Assert.All(buttons, b => Assert.Equal(40, b.ActualHeight));

        static byte Alpha(Control c) => ((SolidColorBrush)c.Background).Color.A;
        Assert.Equal(0, Alpha(buttons[0]));
        Assert.Equal(0, Alpha(buttons[1]));
        Assert.True(Alpha(buttons[2]) > 100); // clearly seen
        Assert.Equal(0, buttons[2].BorderThickness.Top);
        Assert.Equal(2, buttons[3].BorderThickness.Top); // an app that calls has a frame, the active one does not
        Assert.NotEqual(((SolidColorBrush)buttons[2].Background).Color, ((SolidColorBrush)buttons[3].Background).Color);

        // The line and its pieces: length along the bar, none for an app that does not run.
        double Length(EdgeButton b) => Descendants<StackPanel>(b).Single(p => p.Name == "Line") is { Visibility: Visibility.Visible } line
            ? vertical ? line.ActualHeight : line.ActualWidth : 0;
        Assert.Equal([0, 12, 18, 26], buttons.Select(Length));
    });

    [Fact]
    public void QuickSettingsSlidersAreAligned() => RunSta(() =>
    {
        EnsureApplication();
        var view = new QuickSettingsView { Width = 400, DataContext = new Sliders() };
        view.Measure(new Size(400, 1000));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        var sliders = Descendants<Slider>(view).ToList();
        Assert.Equal(2, sliders.Count);
        Assert.Equal(sliders[0].ActualWidth, sliders[1].ActualWidth);
        Assert.Equal(sliders[0].TranslatePoint(default, view).X, sliders[1].TranslatePoint(default, view).X);
        Assert.Contains("30 %", Texts(view));
        Assert.Contains("70 %", Texts(view));
    });

    [Fact]
    public void AClickOnTheLineTakesHoldOfTheThumb() => RunSta(() =>
    {
        EnsureApplication();
        var view = new QuickSettingsView { Width = 400, DataContext = new Sliders() };
        view.Measure(new Size(400, 1000));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        foreach (var slider in Descendants<Slider>(view))
        {
            var thumb = Descendants<System.Windows.Controls.Primitives.Thumb>(slider).Single();
            Assert.False(thumb.IsDragging);
            slider.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            Assert.True(thumb.IsDragging);
            thumb.CancelDrag();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CalendarIsAsHighAsItsContent_AndTheMonthStaysAtTheBar(bool top) => RunSta(() =>
    {
        EnsureApplication();
        double Height(CalendarSample sample)
        {
            var view = new CalendarView { Width = CalendarView.WindowWidth, DataContext = sample };
            view.Measure(new Size(CalendarView.WindowWidth, 2000));
            view.Arrange(new Rect(view.DesiredSize));
            view.UpdateLayout();
            var texts = Texts(view).ToList();
            var number = Descendants<Button>(view).First(b => b.DataContext is CalendarDay { Number: "15" });
            Assert.Equal(42, Descendants<Button>(view).Count(b => b.DataContext is CalendarDay && b.ActualHeight > 0));
            var y = number.TranslatePoint(default, view).Y;
            Assert.True(top ? y < 330 : view.ActualHeight - y < 330, $"{y} of {view.ActualHeight}");
            foreach (var n in sample.Notifications) Assert.Contains(n.Title, texts);
            return view.ActualHeight;
        }
        NotificationItem Note(uint id) => new(new IdxMenu.Platform.Shell.WindowsNotification(id, "", "App", "Titel " + id, "Text", DateTime.Now), "16:28");
        var none = Height(new CalendarSample { IsBarOnTop = top });
        var one = Height(new CalendarSample { IsBarOnTop = top, Notifications = [Note(1)] });
        var many = Height(new CalendarSample { IsBarOnTop = top, Notifications = [.. Enumerable.Range(1, 20).Select(i => Note((uint)i))] });
        Assert.InRange(one - none, 45, 115);
        Assert.InRange(many - none, 200, 310);
    });

    [Theory]
    [InlineData(Core.Taskbar.Bar.CalendarMark.Dots, 4)]
    [InlineData(Core.Taskbar.Bar.CalendarMark.Dots, 8)]
    [InlineData(Core.Taskbar.Bar.CalendarMark.Lines, 6)]
    [InlineData(Core.Taskbar.Bar.CalendarMark.Area, 6)]
    public void DaysAreMarkedInTheColorsOfTheirCalendars(Core.Taskbar.Bar.CalendarMark mark, int size) => RunSta(() =>
    {
        EnsureApplication();
        Brush[] colors = [CalendarViewModel.BrushOf("#FF0000"), CalendarViewModel.BrushOf("#00FF00"), CalendarViewModel.BrushOf("#0000FF")];
        var sample = new CalendarSample
        {
            Mark = mark, MarkSize = size,
            Notifications =
            [
                new(new IdxMenu.Platform.Shell.WindowsNotification(1, "", "Beispiel-App", "Neue Nachricht", "Das ist ein erfundener Text, der so lang ist, dass er in mehrere Zeilen umbricht und das Ende zeigt, wenn er noch länger wird als drei ganze Zeilen in diesem Fenster.", DateTime.Now), "16:28"),
                new(new IdxMenu.Platform.Shell.WindowsNotification(2, "", "Beispiel-App", "Kurz", "Text", DateTime.Now), "09:05"),
            ],
            Appointments = [.. colors.Select((c, i) => new AppointmentItem("18:00", "Beispiel " + (i + 1), null, false, c))],
        };
        for (var i = 0; i < 3; i++) sample.Days[7 + i].Marks = colors[..(i + 1)];
        sample.Days[14].IsToday = sample.Days[15].IsToday = true;
        sample.Days[15].Marks = colors;
        var view = new CalendarView { Width = CalendarView.WindowWidth, DataContext = sample };
        view.Measure(new Size(CalendarView.WindowWidth, 2000));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        // The lists only have their content now: once more with the final height.
        view.Measure(new Size(CalendarView.WindowWidth, 2000));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)CalendarView.WindowWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        if (Environment.GetEnvironmentVariable("IDX_SHOTS") is { } folder)
        {
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            var dark = new DrawingVisual();
            using (var dc = dark.RenderOpen())
            {
                var all = new Rect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight);
                dc.DrawRectangle(Brushes.Black, null, all);
                dc.DrawImage(bitmap, all);
            }
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(bitmap.PixelWidth, bitmap.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            picture.Render(dark);
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
            using var file = System.IO.File.Create(System.IO.Path.Combine(folder, $"mark-{mark}-{size}.png"));
            encoder.Save(file);
        }

        var marks = Descendants<DayMarks>(view).ToList();
        Assert.Equal(42, marks.Count);
        Assert.Equal([0, 1, 2, 3], Enumerable.Range(6, 4).Select(ColorsIn));
        Assert.Equal(3, ColorsIn(15));

        // The number is in the middle of the marked square, whatever the marks (the first day has none).
        var (offX, offY) = OffCenter(marks[0]);
        if (Environment.GetEnvironmentVariable("IDX_SHOTS") is { } log) System.IO.File.WriteAllText(System.IO.Path.Combine(log, $"mitte-{mark}-{size}.txt"), $"{mark} {size}: {offX} {offY} | " + string.Join(" ", new[] { 5, 17, 19, 21, 29, 37 }.Select(i => $"{i + 1}:{OffCenter(marks[i])}")) + "\n");
        Assert.InRange(offX, -1, 1);
        Assert.InRange(offY, -0.5, 0.5);

        // How far the middle of the number is from the middle of its field.
        (double X, double Y) OffCenter(FrameworkElement field)
        {
            var at = field.TranslatePoint(default, view);
            var (width, height) = ((int)field.ActualWidth, (int)field.ActualHeight);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(new Int32Rect((int)Math.Round(at.X), (int)Math.Round(at.Y), width, height), pixels, width * 4, 0);
            var ink = Enumerable.Range(0, width * height).Where(i => pixels[i * 4 + 3] > 100).Select(i => (X: i % width, Y: i / width)).ToList();
            return ((ink.Min(p => p.X) + ink.Max(p => p.X) + 1 - width) / 2.0, (ink.Min(p => p.Y) + ink.Max(p => p.Y) + 1 - height) / 2.0);
        }

        // How many of the three colors are to be seen in the field of this day.
        int ColorsIn(int day)
        {
            var at = marks[day].TranslatePoint(default, view);
            var (width, height) = ((int)marks[day].ActualWidth, (int)marks[day].ActualHeight);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(new Int32Rect((int)at.X, (int)at.Y, width, height), pixels, width * 4, 0);
            var seen = new HashSet<int>();
            for (var i = 0; i < pixels.Length; i += 4)
                for (var channel = 0; channel < 3; channel++)
                    if (pixels[i + channel] > 80 && pixels[i + (channel + 1) % 3] < 40 && pixels[i + (channel + 2) % 3] < 40) seen.Add(channel);
            return seen.Count;
        }
    });

    [Fact]
    public void CalendarHasLargerLettersThanTheMenu_AndFollowsTheFontSizeOfTheDesign() => RunSta(() =>
    {
        EnsureApplication();
        var view = new CalendarView { DataContext = new CalendarSample { Notifications = [new(new IdxMenu.Platform.Shell.WindowsNotification(1, "", "App", "Titel", "Text", DateTime.Now), "16:28")] } };
        var host = new Grid { Children = { view } };
        void Layout() { host.Measure(new Size(CalendarView.WindowWidth, 2000)); host.Arrange(new Rect(host.DesiredSize)); host.UpdateLayout(); }
        double SizeOf(string text) => Descendants<IdxMenu.App.Views.SmoothText>(view).First(t => t.Text == text).FontSize;
        Layout();
        Assert.Equal(14, SizeOf("Text"));
        Assert.Equal(16, SizeOf("Titel"));
        Assert.Equal(16, SizeOf("15"));
        host.Resources["Font.Small"] = 15.0;
        host.Resources["Font.Base"] = 17.5;
        Layout();
        Assert.Equal(17, SizeOf("Text"));
        Assert.Equal(20, SizeOf("Titel"));
    });

    private sealed class CalendarSample
    {
        public bool IsBarOnTop { get; init; }
        public IReadOnlyList<NotificationItem> Notifications { get; init; } = [];
        public bool HasNotifications => Notifications.Count > 0;
        public bool IsEmpty => !HasNotifications;
        public bool IsQuiet { get; set; }
        public bool IsConnected => true;
        public bool IsAdding { get; set; }
        public bool HasNoAppointments => true;
        public string DayTitle => "Heute";
        public Core.Taskbar.Bar.CalendarMark Mark { get; init; }
        public int MarkSize { get; init; } = 6;
        public IReadOnlyList<AppointmentItem> Appointments { get; init; } = [];
        public IReadOnlyList<string> WeekDays { get; } = ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"];
        public IReadOnlyList<CalendarDay> Days { get; } = [.. Enumerable.Range(1, 42).Select(i => new CalendarDay { Number = i.ToString() })];
    }

    private sealed class Sliders
    {
        public bool HasVolume => true;
        public int Volume { get; set; } = 30;
        public bool HasBrightness => true;
        public int Brightness { get; set; } = 70;
        public bool ShowAudioDevices { get; set; }
        public bool IsEditing { get; set; }
    }
}
