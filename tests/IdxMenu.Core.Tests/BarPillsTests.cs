using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BarPillsTests
{
    private static readonly LayoutRect Monitor = new(-1920, 0, 1920, 1080);
    private static readonly BarSpan[] Parts = [new(16, 96), new(400, 700), new(860, 1064)];

    [Theory]
    [InlineData(BarEdge.Bottom)]
    [InlineData(BarEdge.Top)]
    [InlineData(BarEdge.Left)]
    [InlineData(BarEdge.Right)]
    public void WithAMaximizedWindowItIsTheNormalBarInOnePiece(BarEdge edge)
    {
        var bar = Assert.Single(BarPills.Compute(edge, Monitor, 42, Parts, 0));
        Assert.Equal(BarFloating.Panel(edge, Monitor, 42, 0), bar);
        Assert.Equal(0, BarPills.Radius(42, 0, 100));
    }

    [Fact]
    public void PillsFloatAroundTheirContent()
    {
        var pills = BarPills.Compute(BarEdge.Right, Monitor, 42, Parts, 1);
        Assert.Equal([new(-50, 8, 42, 96), new(-50, 392, 42, 316), new(-50, 852, 42, 220)], pills);
        Assert.Equal(21, BarPills.Radius(42, 1, 100));
        Assert.Equal(10.5, BarPills.Radius(42, 1, 50));
        Assert.Equal(0, BarPills.Radius(42, 1, 0));
        Assert.InRange(BarPills.DockRadius(42, 100), 10, 15); // never half circles
    }

    [Theory]
    [InlineData(BarEdge.Bottom)]
    [InlineData(BarEdge.Left)]
    [InlineData(BarEdge.Right)]
    public void TheDockKeepsItsSizeAndLeavesAcrossTheEdge(BarEdge edge)
    {
        var place = BarPills.Dock(edge, Monitor, 42, Parts[1], 1);
        Assert.Equal(BarPills.Compute(edge, Monitor, 42, [Parts[1]], 1)[0], place);
        foreach (var shown in new[] { 0.7, 0.3, 0 })
        {
            var dock = BarPills.Dock(edge, Monitor, 42, Parts[1], shown);
            Assert.Equal((place.Width, place.Height), (dock.Width, dock.Height));
        }
        var gone = BarPills.Dock(edge, Monitor, 42, Parts[1], 0);
        Assert.True(gone.X >= Monitor.Right || gone.Right <= Monitor.X || gone.Y >= Monitor.Bottom);
    }

    [Fact]
    public void PartsWithoutContentGetNoPill()
    {
        var pills = BarPills.Compute(BarEdge.Bottom, Monitor, 42, [new(0, 0), new(900, 1000), new(1900, 1900)], 1);
        Assert.Equal(new LayoutRect(-1028, 1030, 116, 42), Assert.Single(pills));
    }

    [Fact]
    public void ASingleSymbolGetsACircle()
    {
        var pill = Assert.Single(BarPills.Compute(BarEdge.Bottom, Monitor, 60, [new(100, 120)], 1));
        Assert.Equal((60, 60), (pill.Width, pill.Height));
        Assert.Equal(-1920 + 110, pill.X + pill.Width / 2);
    }

    [Fact]
    public void OnTheWayTheMiddleOneGrowsAndTakesInTheOthers()
    {
        var atRest = BarPills.Compute(BarEdge.Right, Monitor, 42, Parts, 1);
        var before = atRest;
        for (var amount = 0.95; amount > 0.001; amount -= 0.05)
        {
            var now = BarPills.Compute(BarEdge.Right, Monitor, 42, Parts, amount);
            Assert.True(now.Count <= before.Count);
            for (var i = 1; i < now.Count; i++) Assert.True(now[i].Y > now[i - 1].Bottom);
            Assert.All(now, p => Assert.True(p.X > before[0].X)); // towards the screen edge
            // The outer ones wait at their place until they are reached.
            var middle = now.Single(p => p.Y <= 392 && p.Bottom >= 708);
            Assert.All(now.Where(p => p != middle), p => Assert.Contains(atRest, r => r.Y == p.Y && r.Height == p.Height));
            before = now;
        }
        var last = Assert.Single(before);
        Assert.InRange(last.Y, 0, 25);
        Assert.InRange(last.Bottom, 1055, 1080);
    }

    [Theory]
    [InlineData(BarAlignment.Start, 400)]
    [InlineData(BarAlignment.Center, 400)]
    [InlineData(BarAlignment.Center, 5000)]
    public void NeighborsKeepTheirDistance(BarAlignment alignment, double apps)
    {
        var p = BarContentLayout.Compute(1000, 350, apps, 200, alignment, BarPills.PartGap);
        Assert.True(p.AppsOffset - 350 >= BarPills.PartGap);
        Assert.True(p.TrayOffset - (p.AppsOffset + p.AppsLength) >= BarPills.PartGap);
    }

    [Fact]
    public void NothingNextToTheAppsNeedsNoDistance() =>
        Assert.Equal(1000, BarContentLayout.AppsSpace(1000, 0, 0, BarPills.PartGap));

    [Theory]
    [InlineData(BarForm.Attached)]
    [InlineData(BarForm.Floating)]
    [InlineData(BarForm.Pills)]
    [InlineData(BarForm.AttachedPills)]
    [InlineData(BarForm.Dock)]
    public void EveryFormSurvivesSaving(BarForm form)
    {
        var settings = new AppSettings();
        settings.Taskbar.Bar.SetForm(form);
        SettingsStore.Sanitize(settings);
        Assert.Equal(form, settings.Taskbar.Bar.Form());
    }

    [Fact]
    public void TheDockLeavesTheTopToTheSlimBar()
    {
        var bar = new BarSettings { Edge = BarEdge.Top };
        Assert.Equal(BarEdge.Top, bar.AppsEdge());
        bar.SetForm(BarForm.Dock);
        Assert.Equal(BarEdge.Bottom, bar.AppsEdge());
        bar.Edge = BarEdge.Left;
        Assert.Equal(BarEdge.Left, bar.AppsEdge());
    }

    [Fact]
    public void PillsCanStayAtTheScreenEdge()
    {
        var monitor = new LayoutRect(0, 0, 1920, 1080);
        var pills = BarPills.Compute(BarEdge.Right, monitor, 42, [new BarSpan(8, 60), new BarSpan(400, 700), new BarSpan(900, 1072)], 1, gap: 0);

        Assert.Equal(3, pills.Count);
        Assert.All(pills, p => Assert.Equal(1920, p.Right));
        Assert.Equal((0, 1080), (pills[0].Y, pills[2].Bottom));
    }
}
