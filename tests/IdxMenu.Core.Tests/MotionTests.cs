using IdxMenu.Core.Motion;
using IdxMenu.Core.Taskbar.Bar;
using Xunit;

namespace IdxMenu.Core.Tests;

public class MotionTests
{
    /// <summary>It arrives in the given time and never goes beyond the target, however often it is drawn.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(165)]
    public void SpringArrivesInTimeWithoutOvershoot(int frames)
    {
        var spring = new Spring(0);
        var steps = (int)Math.Round(0.2 * frames);
        for (var i = 0; i < steps; i++)
        {
            spring.Step(100, 0.2, 1.0 / frames);
            Assert.InRange(spring.Value, 0, 100);
        }
        Assert.InRange(spring.Value, 98.7, 99.3);
    }

    [Fact]
    public void SpringGoesOnFromWhereItIsWhenTheTargetChanges()
    {
        var spring = new Spring(0);
        for (var i = 0; i < 6; i++) spring.Step(100, 0.2, 1 / 120.0);
        var (value, speed) = (spring.Value, spring.Speed);
        spring.Step(0, 0.2, 1 / 1000.0);
        Assert.InRange(spring.Value, value, value + speed / 1000); // still going the old way, only slower
        for (var i = 0; i < 100; i++) spring.Step(0, 0.2, 1 / 120.0);
        Assert.True(spring.IsAt(0, 0.01));
    }

    public static TheoryData<BarEdge> Edges => new(Enum.GetValues<BarEdge>());

    [Theory]
    [MemberData(nameof(Edges))]
    public void PopupGrowsOutOfItsButton(BarEdge edge)
    {
        var upright = edge is BarEdge.Left or BarEdge.Right;
        var growth = new PopupGrowth(edge, 480, 180, Center: 60, Length: 40);
        var start = growth.At(0, 0);
        // As wide as the button, in the middle of it, at the side of the bar, and undistorted.
        Assert.Equal(40, upright ? start.Area.Height : start.Area.Width, 6);
        Assert.Equal(60, upright ? start.Area.Y + 20 : start.Area.X + 20, 6);
        Assert.Equal(start.ScaleX, start.ScaleY, 6);
        Assert.Equal(0, start.Opacity);
        switch (edge)
        {
            case BarEdge.Left: Assert.Equal(0, start.Area.X, 6); break;
            case BarEdge.Right: Assert.Equal(480, start.Area.Right, 6); break;
            case BarEdge.Top: Assert.Equal(0, start.Area.Y, 6); break;
            default: Assert.Equal(180, start.Area.Bottom, 6); break;
        }

        Assert.Equal(new GrowthFrame(new LayoutRect(0, 0, 480, 180), 1, 1, 0, 0, 1), growth.At(1, 1));
        Assert.Equal(1, growth.At(0.5, 0.5).Opacity);
        Assert.Equal(upright, growth.WidthLeads(closing: false));
        Assert.Equal(!upright, growth.WidthLeads(closing: true));

        // On the way the content always fills the area and stays inside of the window.
        for (var x = 0.0; x <= 1; x += 0.1)
            for (var y = 0.0; y <= 1; y += 0.1)
            {
                var f = growth.At(x, y);
                Assert.InRange(f.Area.X, -1e-9, 480);
                Assert.InRange(f.Area.Bottom, 0, 180 + 1e-9);
                Assert.True(f.ContentX <= f.Area.X + 1e-9 && f.ContentX + 480 * f.ScaleX >= f.Area.Right - 1e-9);
                Assert.True(f.ContentY <= f.Area.Y + 1e-9 && f.ContentY + 180 * f.ScaleY >= f.Area.Bottom - 1e-9);
            }
    }

    /// <summary>A button at the end of the screen, where the window had to be pushed back.</summary>
    [Fact]
    public void PopupStartsInsideOfItsWindow()
    {
        var start = new PopupGrowth(BarEdge.Right, 300, 200, Center: 195, Length: 40).Start;
        Assert.Equal(200, start.Bottom, 6);
        Assert.Equal(new LayoutRect(0, 0, 30, 20), new PopupGrowth(BarEdge.Left, 30, 20, 10, 400).Start); // smaller than the button
    }

    /// <summary>Whatever the PC shows late: the frame stands for a moment before a picture comes, and until it is gone.</summary>
    [Theory]
    [InlineData(0.006)]
    [InlineData(0.016)]
    [InlineData(0.05)]
    public void LivePicturesWaitForTheirFrameAndGoBeforeIt(double step)
    {
        var growth = new PopupGrowth(BarEdge.Right, 250, 190, 95, 42);
        var cue = new PictureCue();
        for (var x = 0.0; x < 0.95; x += 0.05)
        {
            var frame = growth.At(x, x * x);
            if (!PictureCue.HasRoom(frame, 250, 190)) cue.Open(false, step);
            Assert.Equal(0, cue.Opacity);
        }
        Assert.True(PictureCue.HasRoom(growth.At(1, 1), 250, 190));
        var (stood, rounds) = (0.0, 0);
        while (cue.Opacity <= 0)
        {
            cue.Open(true, step);
            if (cue.Opacity <= 0) (stood, rounds) = (stood + step, rounds + 1);
        }
        Assert.True(stood >= 0.04 && rounds >= 3);
        while (cue.Opacity < 1) cue.Open(true, step);

        while (!cue.Close(step)) { }
        Assert.Equal(0, cue.Opacity);
        cue.Open(true, step); // opened again: waits again
        Assert.Equal(0, cue.Opacity);
    }

    [Fact]
    public void VeilFadesOutEvenly()
    {
        var layers = VeilShape.Layers(60, 12);
        Assert.Equal(60, layers[0].Reach);
        var (clear, before) = (1.0, 0.0);
        foreach (var (reach, opacity) in layers)
        {
            Assert.InRange(opacity, 0, 0.6);
            Assert.InRange(reach, 0.1, 60);
            clear *= 1 - opacity;
            Assert.InRange(1 - clear - before, 0, 0.14); // no visible step
            before = 1 - clear;
        }
        Assert.Equal(VeilShape.Strength, 1 - clear, 6);
        Assert.Equal(layers.OrderByDescending(l => l.Reach), layers);
    }
}
