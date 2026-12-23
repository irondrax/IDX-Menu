using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IdxMenu.App.Bar;
using IdxMenu.App.Views;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    private sealed record LoadSample(int Cpu, int Memory, bool IsShown = true)
    {
        public LoadLevel CpuLevel => SystemLoad.LevelOf(Cpu);
        public LoadLevel MemoryLevel => SystemLoad.LevelOf(Memory);
        public string Summary => "Auslastung";
        public string CpuText => Cpu + " %";
        public string MemoryText => Memory + " % · 20,1 von 31,7 GB";
        public ProgramRow[] Busiest => [new("Beispiel mit einem sehr langen Namen, der nicht passt", "9 %"), new("Beta", "3 %"), new("Gamma", "unter 1 %")];
        public ProgramRow[] Largest => [new("Alpha", "3,1 GB"), new("Beta", "1,2 GB"), new("Gamma", "640 MB")];
    }

    private static void Shot(string name, params FrameworkElement[] parts)
    {
        if (Environment.GetEnvironmentVariable("IDX_SHOTS") is not { } folder) return;
        var picture = new DrawingVisual();
        double x = 8, height = parts.Max(p => p.ActualHeight) + 16;
        using (var dc = picture.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(3, 3));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x50, 0x3C, 0x30)), null, new Rect(0, 0, parts.Sum(p => p.ActualWidth + 12) + 16, height));
            foreach (var part in parts)
            {
                var bounds = VisualTreeHelper.GetDescendantBounds(part);
                dc.DrawRectangle(new VisualBrush(part), null, new Rect(x + bounds.X, 8 + bounds.Y, bounds.Width, bounds.Height));
                x += part.ActualWidth + 12;
            }
        }
        var bitmap = new RenderTargetBitmap((int)(x + 8) * 3, (int)height * 3, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    [Theory]
    [InlineData(true, 42)]
    [InlineData(true, 48)]
    [InlineData(false, 48)]
    public void LoadFitsOnTheBar(bool vertical, int bar) => RunSta(() =>
    {
        EnsureApplication();
        LoadView View(LoadSample load)
        {
            var view = new LoadView
            {
                DataContext = new
                {
                    Tray = new { Load = load }, Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal, IsVertical = vertical,
                    ButtonSize = bar - 8.0, ToolTipSide = System.Windows.Controls.Primitives.PlacementMode.Left,
                },
            };
            view.Measure(new Size(400, 400));
            view.Arrange(new Rect(view.DesiredSize));
            view.UpdateLayout();
            return view;
        }
        LoadView[] shown = [View(new(3, 58)), View(new(85, 95)), View(new(0, 100))];
        Assert.Equal(new Size(), View(new(1, 1, IsShown: false)).DesiredSize);
        foreach (var view in shown)
        {
            Assert.True((vertical ? view.ActualWidth : view.ActualHeight) <= bar - 4, view.RenderSize.ToString());
            var bars = Descendants<LoadBar>(view).ToList();
            Assert.Equal(2, bars.Count);
            Assert.All(bars, b => Assert.InRange(b.ActualWidth, 24, 40));
            Assert.Equal(bars[0].ActualWidth, bars[1].ActualWidth);
        }
        Shot($"last-{vertical}-{bar}", [.. shown.Select(v => (FrameworkElement)v.Content)]);

        var tip = (ToolTip)((EdgeButton)shown[0].FindName("Load")).ToolTip;
        var content = (FrameworkElement)tip.Content;
        content.DataContext = shown[0].DataContext;
        content.Measure(new Size(400, 400));
        content.Arrange(new Rect(content.DesiredSize));
        content.UpdateLayout();
        Assert.Equal(["3 %", "Prozessor", "9 %"], Texts(content).Take(3).Select(t => t == "Processor" ? "Prozessor" : t));
        Assert.Contains("640 MB", Texts(content));
        Shot($"last-tipp-{vertical}-{bar}", content);
    });

    [Fact]
    public void TheLoadOfThisComputerIsRead()
    {
        var before = SystemLoadReader.Cpu();
        var first = SystemLoadReader.Processes();
        var until = Environment.TickCount64 + 300;
        while (Environment.TickCount64 < until) { } // keeps one processor busy
        var second = SystemLoadReader.Processes();
        Assert.InRange(SystemLoad.CpuPercent(before, SystemLoadReader.Cpu()), 0.1, 100);
        var memory = SystemLoadReader.Memory();
        Assert.InRange(memory.Percent, 1, 100);

        // This very process: found, busy, and as large as .NET says.
        var own = second.Single(p => p.Id == Environment.ProcessId);
        Assert.InRange(own.CpuTicks - first.Single(p => p.Id == own.Id).CpuTicks, TimeSpan.FromMilliseconds(100).Ticks, long.MaxValue);
        Assert.InRange(own.Memory, 5L << 20, System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 * 2);
        Assert.InRange(second.Sum(p => p.Memory), 100L << 20, memory.Total);
        Assert.False(string.IsNullOrEmpty(SystemLoadReader.DisplayName(own.Id)));
        Assert.Null(SystemLoadReader.DisplayName(-1));
    }
}
