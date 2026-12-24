using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using IdxMenu.App.Bar;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Bar;
using IdxMenu.App.Views.Styles;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Tests;

/// <summary>
/// The pictures in the README: the real views, but with invented apps, appointments and values. Nothing is read from
/// the computer and nothing is captured from a screen. Only drawn when IDX_DOCS names the folder for them.
/// </summary>
public sealed partial class XamlLoadTests
{
    private const double PictureScale = 1.5;

    private sealed record DemoApp(string Title, string Symbol, string Color, bool IsActive = false, int Windows = 0)
    {
        public string Name => Title;
        public string Glyph => Symbol;
        public ImageSource Icon { get; } = DemoIcon(Symbol, Color);
        public ImageSource LargeIcon => Icon;
        public ImageSource SmallIcon => Icon;
        public bool IsFolder => false;
        public string? HoverText => null;
        public string ToolTip => Title;
        public bool ShowTitle => false;
        public bool IsFlashing => false;
        public bool IsLeftEdge => false;
        public bool IsVertical { get; init; }
        public double ButtonSize => 40;
        public double IconSize => 28;
        public BarMark Mark => BarMark.For(new BarSettings(), Windows, IsActive);
    }

    private sealed record DemoFolder(string Title, IReadOnlyList<DemoApp> Preview)
    {
        public bool IsFolder => true;
        public string Glyph => string.Empty;
        public ImageSource? LargeIcon => null;
        public IReadOnlyList<DemoApp> Children => Preview;
    }

    private sealed class DemoMenu
    {
        public IReadOnlyList<object> Pins { get; init; } = [];
        public int TileColumns => 5;
        public bool HasPins => true;
        public bool IsSearching => false;
        public bool ShowAllApps { get; set; }
        public bool ShowMostUsed => false;
        public bool ShowRecommended => false;
        public object? OpenFolder { get; set; }
        public object? OpenCategory { get; set; }
        public string SearchText { get; set; } = string.Empty;
        public string UserInitial => "S";
        public string? UserPicture => null;
        public object[] QuickLinks { get; } = [new { Name = "Dokumente", Glyph = "\uE8A5" }, new { Name = "Einstellungen", Glyph = "\uE713" }];
    }

    private sealed record DemoTile(string Title, string Glyph, bool IsOn, string? Subtitle = null, bool ShowMore = false)
    {
        public bool IsShown => true;
        public string Tip => Title;
        public object Owner { get; } = new { IsEditing = false };
    }

    private sealed class DemoQuick
    {
        public string BatteryGlyph => "\uE83E";
        public string BatteryText => "82 %";
        public bool IsEditing { get; set; }
        public bool ShowPower => false;
        public bool HasVolume => true;
        public bool HasBrightness => true;
        public bool IsVolumePartial => false;
        public string VolumeGlyph => "\uE995";
        public int Volume { get; set; } = 64;
        public int Brightness { get; set; } = 78;
        public bool ShowAudioDevices { get; set; }
        public DemoTile[] Top { get; } = [new("Einstellungen", "\uE713", false), new("Sperren", "\uE72E", false), new("Energie", "\uE7E8", false)];
        public DemoTile[] Tiles { get; } =
        [
            new("WLAN", "\uE701", true, "Beispielnetz", true), new("Bluetooth", "\uE702", true, "2 Geräte", true),
            new("Nachtlicht", "\uE706", false), new("Energiemodus", "\uE945", false, "Ausbalanciert"),
            new("Nicht stören", "\uE708", false), new("Flugmodus", "\uE709", false),
        ];
    }

    private sealed class DemoCalendar
    {
        public bool IsBarOnTop => false;
        public bool IsQuiet { get; set; }
        public bool IsAdding { get; set; }
        public bool IsConnected => true;
        public bool IsLocked => false;
        public bool IsEmpty => false;
        public bool IsElsewhere => false;
        public bool HasFailed => false;
        public bool HasNotifications => true;
        public bool HasNoAppointments => false;
        public string? NewProblem => null;
        public string NewTitle { get; set; } = string.Empty;
        public string NewFrom { get; set; } = string.Empty;
        public string NewTo { get; set; } = string.Empty;
        public bool NewIsAllDay { get; set; }
        public string Time => "10:24";
        public string LongDate => "Donnerstag, 14. Mai 2026";
        public string MonthTitle => "Mai 2026";
        public string DayTitle => "Heute";
        public CalendarMark Mark => CalendarMark.Lines;
        public int MarkSize => 6;
        public IReadOnlyList<string> WeekDays { get; } = ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"];
        public IReadOnlyList<CalendarDay> Days { get; }
        public IReadOnlyList<NotificationItem> Notifications { get; } =
        [
            new(new Platform.Shell.WindowsNotification(1, "", "Nachrichten", "Alex", "Bringst du später den Kuchen mit?", DateTime.Now), "10:12")
                { Icon = DemoIcon("\uE8BD", "#2E9E6B") },
        ];
        public IReadOnlyList<AppointmentItem> Appointments { get; }

        public DemoCalendar()
        {
            Brush blue = CalendarViewModel.BrushOf("#4C8DFF"), green = CalendarViewModel.BrushOf("#35B77A"), orange = CalendarViewModel.BrushOf("#FFB02E");
            Appointments = [new("11:00 – 11:30", "Teambesprechung", "Raum 2", false, blue), new("18:00 – 19:30", "Yoga", null, false, green)];
            Days = [.. Enumerable.Range(0, 42).Select(i =>
            {
                var date = new DateTime(2026, 4, 27).AddDays(i);
                Brush[] marks = date is not { Month: 5 } ? [] : date.Day switch
                {
                    14 => [blue, green], 5 or 12 or 19 or 26 => [blue], 7 or 21 or 28 => [green], 9 or 23 => [orange], 16 => [blue, orange], _ => [],
                };
                return new CalendarDay { Date = date, Number = date.Day.ToString(), IsOtherMonth = date.Month != 5, IsToday = date is { Month: 5, Day: 14 }, Marks = marks };
            })];
        }
    }

    private static DrawingImage DemoIcon(string glyph, string color)
    {
        var fill = (Color)ColorConverter.ConvertFromString(color);
        var light = Color.FromRgb((byte)(fill.R + (255 - fill.R) * 0.35), (byte)(fill.G + (255 - fill.G) * 0.35), (byte)(fill.B + (255 - fill.B) * 0.35));
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRoundedRectangle(new LinearGradientBrush(light, fill, 60), null, new Rect(0, 0, 64, 64), 15, 15);
            var text = new FormattedText(glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 36, Brushes.White, 1);
            var shape = text.BuildGeometry(default);
            shape.Transform = new TranslateTransform(32 - shape.Bounds.X - shape.Bounds.Width / 2, 32 - shape.Bounds.Y - shape.Bounds.Height / 2);
            dc.DrawGeometry(Brushes.White, null, shape);
        }
        group.Freeze();
        return new DrawingImage(group);
    }

    private static readonly (string Title, string Glyph, string Color)[] DemoApps =
    [
        ("Browser", "\uE774", "#2F6FED"), ("E-Mail", "\uE715", "#C2410C"), ("Dateien", "\uE8B7", "#D99A1C"), ("Kalender", "\uE787", "#B4235A"), ("Musik", "\uE8D6", "#7C3AED"),
        ("Fotos", "\uE91B", "#0E9AA7"), ("Notizen", "\uE70B", "#CA8A04"), ("Rechner", "\uE8EF", "#475569"), ("Karten", "\uE707", "#2E9E6B"), ("Videos", "\uE714", "#DC2626"),
        ("Nachrichten", "\uE8BD", "#2E9E6B"), ("Kamera", "\uE722", "#334155"), ("Aufgaben", "\uE73A", "#2563EB"), ("Editor", "\uE943", "#0F766E"),
    ];

    private static DemoApp Demo(int index, int windows = 0, bool active = false, bool vertical = false)
    {
        var (title, glyph, color) = DemoApps[index];
        return new DemoApp(title, glyph, color, active, windows) { IsVertical = vertical };
    }

    /// <summary>A window of the shell on the drawn background.</summary>
    private static Border DemoWindow(FrameworkElement content, double radius = 12) => new()
    {
        CornerRadius = new CornerRadius(radius), Background = new SolidColorBrush(Color.FromArgb(0xF4, 0x2A, 0x1B, 0x22)),
        BorderBrush = new SolidColorBrush(Color.FromArgb(0x38, 255, 255, 255)), BorderThickness = new Thickness(1), Child = content,
    };

    private static Border DemoBar(bool vertical, double length)
    {
        var data = new
        {
            Tray = new
            {
                Time = "10:24", Date = "14.05.2026", ShortDate = "14.05.", LongDate = "", ShowClock = true, ShowDate = true, ShowSystemIcons = true, ShowTrayIcons = true,
                NetworkGlyph = "\uE701", VolumeGlyph = "\uE995", IsVolumePartial = false, BatteryGlyph = "\uE83E", HasBattery = true, Load = new LoadSample(23, 46),
            },
            Items = new[] { Demo(0, 2, true, vertical), Demo(1, 1, false, vertical), Demo(2, 1, false, vertical), Demo(3, 0, false, vertical), Demo(4, 1, false, vertical), Demo(5, 0, false, vertical) },
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical, ButtonSize = 40.0, IconSize = 28.0,
            ToolTipSide = PlacementMode.Top, StartIcon = BarStartIcon.Idx, StartIconFile = (string?)null, StartLabel = "", HasStartLabel = false, OverflowGlyph = vertical ? "\uE76B" : "\uE70E",
            IsStartOpen = false, IsCalendarOpen = false, IsQuickSettingsOpen = false,
        };
        var start = new StackPanel { Orientation = data.Orientation, Children = { new StartIslandView { DataContext = data }, new LoadView { DataContext = data } } };
        var panel = new BarPanel(start, new AppsIslandView { DataContext = data }, new TrayIslandView { DataContext = data }, vertical, BarAlignment.Center)
        {
            Margin = vertical ? new Thickness(0, 6, 0, 6) : new Thickness(6, 0, 6, 0),
        };
        var bar = DemoWindow(panel, 14);
        bar.Resources["Bar.AppMargin"] = vertical ? new Thickness(0, 4, 0, 4) : new Thickness(4, 0, 4, 0);
        (bar.Width, bar.Height) = vertical ? (50.0, length) : (length, 50.0);
        return bar;
    }

    /// <summary>A drawn landscape: a sun over hills.</summary>
    private static DrawingBrush DemoBackground(double width, double height)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));
            dc.DrawRectangle(new LinearGradientBrush([new(Color.FromRgb(0x3A, 0x1C, 0x3F), 0), new(Color.FromRgb(0xB2, 0x3A, 0x32), 0.55), new(Color.FromRgb(0xFF, 0xB0, 0x2E), 1)], 90),
                null, new Rect(0, 0, width, height));
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x90, 0xFF, 0xE2, 0xA0), Color.FromArgb(0, 0xFF, 0xE2, 0xA0)), null, new Point(width * 0.5, height * 0.66), height * 0.5, height * 0.5);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0xE2, 0xA0)), null, new Point(width * 0.5, height * 0.66), height * 0.14, height * 0.14);
            Hill(0.74, 0.62, 0.80, "#7A2A3A");
            Hill(0.84, 0.90, 0.74, "#4A1D33");
            Hill(0.95, 0.84, 0.93, "#2A1226");

            void Hill(double left, double middle, double right, string color)
            {
                var shape = new PathGeometry([new PathFigure(new Point(0, height * left),
                    [new BezierSegment(new Point(width * 0.3, height * (middle - 0.08)), new Point(width * 0.6, height * (middle + 0.18)), new Point(width, height * right), false),
                     new LineSegment(new Point(width, height), false), new LineSegment(new Point(0, height), false)], true)]);
                dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)), null, shape);
            }
        }
        return new DrawingBrush(group) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) };
    }

    private static void SavePicture(string name, double width, double height, params (FrameworkElement Part, double X, double Y)[] parts)
    {
        var canvas = new Canvas { Width = width, Height = height, Background = DemoBackground(width, height), UseLayoutRounding = true };
        System.Windows.Documents.TextElement.SetFontFamily(canvas, (FontFamily)Application.Current.FindResource("TextFont"));
        System.Windows.Documents.TextElement.SetForeground(canvas, Brushes.White);
        canvas.Resources["Accent"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x2E));
        canvas.Resources["Accent.Foreground"] = Brushes.Black;
        canvas.Resources["Accent.Area"] = new SolidColorBrush(Color.FromArgb(0x73, 0xFF, 0xB0, 0x2E));
        foreach (var (part, x, y) in parts)
        {
            Canvas.SetLeft(part, x);
            Canvas.SetTop(part, y);
            part.Measure(new Size(width, height));
            canvas.Children.Add(part);
        }
        for (var i = 0; i < 2; i++) // the lists have their content only after the first pass
        {
            canvas.Measure(new Size(width, height));
            canvas.Arrange(new Rect(0, 0, width, height));
            canvas.UpdateLayout();
        }
        // The shadow is a shape of its own: an effect on the window would blur its letters.
        foreach (var (part, x, y) in parts)
        {
            var shadow = new Border { Width = part.ActualWidth, Height = part.ActualHeight, CornerRadius = new CornerRadius(12), Background = Brushes.Black, Opacity = 0.45, Effect = new BlurEffect { Radius = 30 } };
            Canvas.SetLeft(shadow, x);
            Canvas.SetTop(shadow, y + 6);
            canvas.Children.Insert(0, shadow);
        }
        canvas.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)(width * PictureScale), (int)(height * PictureScale), 96 * PictureScale, 96 * PictureScale, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(Environment.GetEnvironmentVariable("IDX_DOCS")!, name + ".png"));
        encoder.Save(file);
    }

    /// <summary>
    /// An opened folder has the material of the menu: see-through, with the menu blurred behind it and sharp again after.
    /// </summary>
    [Fact]
    public void OpenedFolderIsAPaneOfTheMenu() => RunSta(() =>
    {
        EnsureApplication();
        var folder = new DemoFolder("Browser", [Demo(0), Demo(1), Demo(8), Demo(5)]);
        object[] pins = [.. Enumerable.Range(0, DemoApps.Length).Select(i => (object)Demo(i)), folder];
        var view = new TilesStyleView { DataContext = new DemoMenu { Pins = pins, OpenFolder = folder } };
        var window = DemoWindow(view);
        window.Background = new SolidColorBrush(Color.FromArgb(0x90, 0x20, 0x20, 0x20));
        (window.Width, window.Height) = (560, 384);
        if (Environment.GetEnvironmentVariable("IDX_DOCS") is not null) SavePicture("ordner", 640, 464, (window, 40, 40));
        else
        {
            window.Measure(new Size(560, 384));
            window.Arrange(new Rect(0, 0, 560, 384));
            window.UpdateLayout();
        }

        var page = (Grid)((ScrollViewer)view.FindName("Page")).Parent;
        var overlay = ((Grid)page.Parent).Children.OfType<FolderOverlay>().Single();
        Assert.IsType<BlurEffect>(page.Effect);
        Assert.InRange(((SolidColorBrush)overlay.FindResource("Overlay.Card")).Color.A, 1, 254);
        overlay.Opened = null;
        Assert.Null(page.Effect);
    });

    [Fact]
    public void PicturesOfTheReadme() => RunSta(() =>
    {
        if (Environment.GetEnvironmentVariable("IDX_DOCS") is null) return;
        EnsureApplication();
        Core.Localization.Loc.SetLanguage("de");
        Border Menu()
        {
            object[] pins = [.. Enumerable.Range(0, DemoApps.Length).Select(i => (object)Demo(i)), new DemoFolder("Büro", [Demo(12), Demo(6), Demo(7), Demo(13)])];
            var window = DemoWindow(new TilesStyleView { DataContext = new DemoMenu { Pins = pins } });
            (window.Width, window.Height) = (560, 384);
            return window;
        }
        Border Quick() { var w = DemoWindow(new QuickSettingsView { DataContext = new DemoQuick() }); w.Width = 400; return w; }
        Border Calendar() { var w = DemoWindow(new CalendarView { DataContext = new DemoCalendar() }); w.Width = CalendarView.WindowWidth; return w; }

        SavePicture("uebersicht", 1200, 675, (Menu(), 320, 211), (DemoBar(false, 1176), 12, 613));
        SavePicture("kalender", CalendarView.WindowWidth + 80, 880, (Calendar(), 40, 40));
        SavePicture("leiste-seitlich", 1200, 675, (DemoBar(true, 651), 1138, 12), (Quick(), 726, 300));
    });
}
