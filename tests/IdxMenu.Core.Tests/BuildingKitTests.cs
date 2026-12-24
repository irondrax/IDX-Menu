using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public class BuildingKitTests
{
    /// <summary>Whatever is chosen shows as chosen, in every combination and from every taskbar before.</summary>
    [Fact]
    public void EveryCombinationWorks()
    {
        foreach (var before in Enum.GetValues<KitBar>())
            foreach (var bar in Enum.GetValues<KitBar>())
                foreach (var floating in new[] { true, false })
                    foreach (var transparent in new[] { true, false })
                    {
                        var s = new AppSettings();
                        BuildingKit.SetBar(s, before);
                        BuildingKit.SetTransparent(s, transparent);
                        BuildingKit.SetBar(s, bar);
                        BuildingKit.SetFloating(s, floating);
                        SettingsStore.Sanitize(s);

                        Assert.Equal(bar, BuildingKit.Bar(s));
                        Assert.Equal(transparent, BuildingKit.IsTransparent(s)); // kept when the taskbar changes
                        Assert.Equal(bar is KitBar.Full or KitBar.Pills ? floating : bar == KitBar.Dock, BuildingKit.IsFloating(s));
                        Assert.Equal(transparent, MenuAppearance.LookFor(s).Backdrop != BackdropKind.Solid);
                    }
    }

    [Fact]
    public void FinerSettingsStay()
    {
        var s = new AppSettings();
        s.Taskbar.Mode = TaskbarMode.IdxBar;
        (s.Taskbar.Bar.Fill, s.Taskbar.Bar.Opacity, s.Taskbar.Bar.Color, s.Taskbar.Bar.Edge) = (BarFill.Transparent, 0.2, "#123456", BarEdge.Right);

        BuildingKit.SetBar(s, KitBar.Pills);
        Assert.Equal((BarFill.Transparent, 0.2, "#123456", BarEdge.Right), (s.Taskbar.Bar.Fill, s.Taskbar.Bar.Opacity, s.Taskbar.Bar.Color, s.Taskbar.Bar.Edge));

        BuildingKit.SetTransparent(s, false);
        BuildingKit.SetTransparent(s, true);
        Assert.Equal((BarFill.Glass, 0.2, "#123456"), (s.Taskbar.Bar.Fill, s.Taskbar.Bar.Opacity, s.Taskbar.Bar.Color));
    }

    /// <summary>After "Minimal" the opacity is 100 %: glass would look like no change at all.</summary>
    [Fact]
    public void TransparencyCanBeSeen()
    {
        var s = new AppSettings();
        Presets.Find("Minimal")!.Apply(s);
        s.Taskbar.Mode = TaskbarMode.IdxBar;
        BuildingKit.SetTransparent(s, true);
        Assert.True(s.Taskbar.Bar.Opacity <= 0.6);
    }
}
