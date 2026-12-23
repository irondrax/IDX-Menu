using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IdxMenu.App.Bar;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Calendars;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    private sealed record AppointmentTray(BarAppointment? Appointment);

    [Theory]
    [InlineData(true, 48)]
    [InlineData(true, 36)]
    [InlineData(false, 48)]
    public void NextAppointmentFitsOnTheBar(bool vertical, int bar) => RunSta(() =>
    {
        EnsureApplication();
        string[] texts = ["14:30", "20 min", "Jetzt", "10:30 PM", "09:15"];
        var row = new StackPanel { Orientation = vertical ? Orientation.Horizontal : Orientation.Vertical, Background = new SolidColorBrush(Color.FromRgb(0x70, 0x50, 0x38)) };
        row.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Text.Primary");
        AppointmentView View(BarAppointment? a)
        {
            var view = new AppointmentView
            {
                DataContext = new
                {
                    Tray = new AppointmentTray(a), Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical,
                    IsAppointmentOpen = false, ButtonSize = bar - 8.0, IconSize = 24.0, ToolTipSide = System.Windows.Controls.Primitives.PlacementMode.Left,
                },
            };
            row.Children.Add(view);
            return view;
        }
        var shown = texts.Select((t, i) => View(new BarAppointment((8 + i * 5).ToString(), i == 4 ? "Di" : null, t, "Beispiel", CalendarViewModel.BrushOf(i % 2 == 0 ? "#3478F6" : "#34C759"), DateTime.Today))).ToList();
        var none = View(null);
        row.Measure(new Size(1000, 1000));
        row.Arrange(new Rect(row.DesiredSize));
        row.UpdateLayout();

        Assert.Equal(0, vertical ? none.DesiredSize.Height : none.DesiredSize.Width); // no empty button
        Assert.All(shown, v => Assert.True(vertical ? v.DesiredSize.Width <= bar : v.DesiredSize.Height <= bar, $"{v.DesiredSize}"));
        // The day is complete: nothing of it is cut off by the sheet.
        Assert.All(shown.SelectMany(Descendants<CalendarLeaf>), leaf =>
        {
            var day = VisualTreeHelper.GetDescendantBounds(leaf.Child);
            var place = leaf.Child.TransformToAncestor(leaf).TransformBounds(day);
            Assert.InRange(place.Top, 7, 24);
            Assert.InRange(place.Bottom, 7, 23);
            Assert.InRange((place.Top + place.Bottom) / 2, 15, 16); // the middle of the white part
        });
        Assert.Equal(2, Descendants<IdxMenu.App.Views.SmoothText>(shown[4]).Count(t => t.Text is "Di" or "09:15" && !VisualTreeHelper.GetDescendantBounds(t).IsEmpty));
        Assert.Equal(texts, shown.Select(v => Texts(v).Last()));
        if (Environment.GetEnvironmentVariable("IDX_SHOTS") is not { } folder) return;
        var picture = new DrawingVisual();
        var size = new Rect(0, 0, row.ActualWidth * 4, row.ActualHeight * 4);
        using (var dc = picture.RenderOpen())
        {
            dc.DrawRectangle(row.Background, null, size);
            dc.PushTransform(new ScaleTransform(4, 4));
            foreach (var view in shown)
            {
                var one = VisualTreeHelper.GetDescendantBounds(view);
                one.Offset(VisualTreeHelper.GetOffset(view));
                dc.DrawRectangle(new VisualBrush(view), null, one);
            }
            dc.Pop();
        }
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, $"termin-{vertical}-{bar}.png"));
        encoder.Save(file);
    });

    [Fact]
    public void NextAppointmentIsDescribedWithoutItsTitle()
    {
        var now = new DateTime(2026, 12, 23, 14, 0, 0);
        Appointment At(double hours, bool allDay = false) => new("1", "Geheim", "Raum 1", allDay ? now.Date.AddDays(hours) : now.AddHours(hours), allDay ? now.Date.AddDays(hours + 3) : now.AddHours(hours + 1), allDay);
        var later = TrayViewModel.Describe(At(3), now);
        Assert.Equal(("23", now.AddHours(3).ToString("t")), (later.Day, later.Text));
        var tomorrow = now.AddDays(1);
        Assert.Equal((tomorrow.ToString("ddd"), tomorrow.ToString("t")), (TrayViewModel.Describe(At(24), now).Weekday, TrayViewModel.Describe(At(24), now).Text)); // not taken for today
        Assert.Null(later.Weekday);
        Assert.Contains(now.AddDays(12).Day.ToString(), TrayViewModel.Describe(At(24 * 12), now).Details.Split((char)10)[1]);
        Assert.StartsWith("Geheim\n", later.Details);
        Assert.EndsWith("\nRaum 1", later.Details);
        Assert.Contains("20", TrayViewModel.Describe(At(1 / 3.0), now).Text);
        Assert.Equal("24", TrayViewModel.Describe(At(1, allDay: true), now).Day);
        Assert.Equal("23", TrayViewModel.Describe(At(-1, allDay: true), now).Day); // began yesterday, shows today
        var today = TrayViewModel.Today(now);
        Assert.Equal(("23", now.ToString("ddd"), now.Date), (today.Day, today.Text, today.Date));
        Assert.All([later, TrayViewModel.Describe(At(0), now), TrayViewModel.Describe(At(1, allDay: true), now)], a => Assert.DoesNotContain("Geheim", a.Day + a.Text));
    }
}
