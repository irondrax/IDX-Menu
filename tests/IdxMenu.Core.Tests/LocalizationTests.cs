using System.Globalization;
using System.Text.RegularExpressions;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;

namespace IdxMenu.Core.Tests;

public class LocalizationTests
{
    private static readonly IReadOnlyDictionary<string, string> English = Loc.All(CultureInfo.InvariantCulture);
    private static readonly IReadOnlyDictionary<string, string> German = Loc.All(CultureInfo.GetCultureInfo("de"));

    [Fact]
    public void BothLanguagesHaveTheSameKeys()
    {
        Assert.NotEmpty(English);
        Assert.Equal(English.Keys.Order(), German.Keys.Order());
    }

    [Fact]
    public void PlaceholdersMatch()
    {
        foreach (var (key, en) in English)
        {
            var enArgs = Regex.Matches(en, @"\{\d").Select(m => m.Value).Order();
            var deArgs = Regex.Matches(German[key], @"\{\d").Select(m => m.Value).Order();
            Assert.True(enArgs.SequenceEqual(deArgs), $"Placeholder mismatch in {key}");
        }
    }

    [Fact]
    public void EnumsHaveTexts()
    {
        foreach (var c in Enum.GetValues<AppCategory>()) Assert.True(Loc.Exists(AppCategories.ResourceKey(c)), c.ToString());
        foreach (var q in Enum.GetValues<QuickLinkKind>()) Assert.True(Loc.Exists("QuickLink_" + q), q.ToString());
        foreach (var s in Enum.GetValues<MenuStyle>())
        {
            Assert.True(Loc.Exists("Style_" + s), s.ToString());
            Assert.True(Loc.Exists("Style_" + s + "_Desc"), s.ToString());
        }
        foreach (var t in Enum.GetValues<TaskbarEffect>()) Assert.True(Loc.Exists("Effect_" + t), t.ToString());
        foreach (var c in Enum.GetValues<IdxMenu.Core.Taskbar.TaskbarCondition>()) Assert.True(Loc.Exists("TaskbarState_" + c), c.ToString());
        // Mirrors IdxMenu.Platform.Taskbar.TaskbarHelperState (the test project only references Core).
        foreach (var h in new[] { "Off", "Missing", "Loading", "Active", "Failed" }) Assert.True(Loc.Exists("TaskbarHelper_" + h), h);
        foreach (var b in Enum.GetValues<BackdropKind>()) Assert.True(Loc.Exists("Backdrop_" + b), b.ToString());
        foreach (var t in Enum.GetValues<ThemeMode>()) Assert.True(Loc.Exists("Theme_" + t), t.ToString());
        foreach (var p in Enum.GetValues<MenuPlacement>()) Assert.True(Loc.Exists("Placement_" + p), p.ToString());
        foreach (var m in Enum.GetValues<OriginalMenuModifier>()) Assert.True(Loc.Exists("Mod_" + m), m.ToString());
        foreach (var z in Enum.GetValues<TileSize>()) Assert.True(Loc.Exists("Size_" + z), z.ToString());
        foreach (var m in Enum.GetValues<IdxMenu.Core.Taskbar.Bar.TaskbarMode>())
        {
            Assert.True(Loc.Exists("TaskbarMode_" + m), m.ToString());
            Assert.True(Loc.Exists("TaskbarMode_" + m + "_Desc"), m.ToString());
        }
        foreach (var f in Enum.GetValues<IdxMenu.Core.Taskbar.Bar.BarFill>())
        {
            Assert.True(Loc.Exists("BarFill_" + f), f.ToString());
            Assert.True(Loc.Exists("BarFill_" + f + "_Desc"), f.ToString());
        }
        foreach (var b in Enum.GetValues<BackdropKind>()) Assert.True(Loc.Exists("Backdrop_" + b + "_Desc"), b.ToString());
        foreach (var e in Enum.GetValues<IdxMenu.Core.Taskbar.Bar.BarEdge>()) Assert.True(Loc.Exists("BarEdge_" + e), e.ToString());
        foreach (var a in Enum.GetValues<IdxMenu.Core.Taskbar.Bar.BarAlignment>()) Assert.True(Loc.Exists("BarAlignment_" + a), a.ToString());
        foreach (var p in Enum.GetValues<IdxMenu.Core.Taskbar.Bar.BarStartPlacement>()) Assert.True(Loc.Exists("BarStartPlacement_" + p), p.ToString());
        foreach (var i in Enum.GetValues<IdxMenu.Core.Taskbar.Bar.BarStartIcon>()) Assert.True(Loc.Exists("BarStartIcon_" + i), i.ToString());
        foreach (var v in Enum.GetValues<AllAppsView>()) Assert.True(Loc.Exists("AllAppsView_" + v), v.ToString());
        foreach (var l in Loc.SupportedLanguages) Assert.True(Loc.Exists("Lang_" + l), l);
    }

    [Fact]
    public void SwitchesLanguageAtRuntime()
    {
        var raised = 0;
        void Handler(object? s, EventArgs e) => raised++;
        Loc.CultureChanged += Handler;
        try
        {
            Loc.SetLanguage("de");
            Assert.Equal("Angeheftet", Loc.Get("Menu_Pinned"));
            Loc.SetLanguage("en");
            Assert.Equal("Pinned", Loc.Get("Menu_Pinned"));
            Assert.Equal("[Does_Not_Exist]", Loc.Get("Does_Not_Exist"));
            Assert.True(raised >= 1);
        }
        finally
        {
            Loc.CultureChanged -= Handler;
        }
    }
}
