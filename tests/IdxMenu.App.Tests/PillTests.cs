using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Tests;

public sealed partial class XamlLoadTests
{
    [Fact]
    public void TheBarReportsWhereItsPartsAre() => RunSta(() =>
    {
        var apps = new Border { Height = 300, Width = 30 };
        var panel = new BarPanel(new Border(), apps, new Border { Height = 200, Width = 30 }, vertical: true, BarAlignment.Center, BarPills.PartGap);
        var changes = 0;
        panel.PartsChanged += (_, _) => changes++;
        Arrange();
        Assert.Equal([new BarSpan(0, 0), new BarSpan(350, 650), new BarSpan(800, 1000)], panel.Parts);
        Arrange();
        Assert.Equal(1, changes);
        apps.Height = 340; // one more app
        panel.UpdateLayout();
        Arrange();
        Assert.Equal(new BarSpan(330, 670), panel.Parts[1]);
        Assert.True(changes > 1);

        void Arrange()
        {
            panel.InvalidateMeasure();
            panel.Measure(new Size(42, 1000));
            panel.Arrange(new Rect(0, 0, 42, 1000));
        }
    });

    [Fact]
    public void PaneWindowsCanBeMadeAndRemovedAgain() => RunSta(() =>
    {
        for (var i = 0; i < 3; i++)
        {
            using var window = PaneWindow.Create();
            if (window is null) return; // Windows without composition: the bar floats in one piece
            window.Show([new Pane(0, 0, 42, 90, 21), new Pane(0, 200, 42, 500, 21)], 0x331C1C1C, glass: true);
            window.Show([new Pane(0, 0, 42, 1080, 0)], 0xFF1C1C1C, glass: false);
        }
    });
}
