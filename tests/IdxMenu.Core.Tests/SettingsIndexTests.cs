using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Tests;

public class SettingsIndexTests
{
    [Fact]
    public void AllTitlesExist()
    {
        foreach (var e in SettingsIndex.All) Assert.True(Loc.Exists(e.TitleKey), e.TitleKey);
    }

    [Fact]
    public void FindsByTitleAndByKeyword()
    {
        static string En(string key) => Loc.Get(key);
        Assert.Equal("Set_Backdrop", SettingsIndex.Search("glass", En).First().TitleKey);
        Assert.Contains(SettingsIndex.Search("transparent", En), e => e.Page == SettingsPage.Taskbar);
        Assert.Contains(SettingsIndex.Search("Sprache", En), e => e.TitleKey == "Set_Language");
        Assert.Empty(SettingsIndex.Search("  ", En));
    }
}
