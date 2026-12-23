using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Tests;

public sealed class SettingsBackupTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("idx-tests-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string At(string name) => Path.Combine(_dir, name);

    private static AppSettings Custom()
    {
        var s = new AppSettings { Style = MenuStyle.Tiles, Language = "de", FirstRun = false, Pins = [PinEntry.ForApp("app1")], HiddenApps = ["x"] };
        s.Taskbar.Bar.Edge = BarEdge.Right;
        s.Taskbar.Bar.Items = [BarItem.ForApp("app2", null)];
        s.Taskbar.Bar.QuickTiles = [QuickButton.Calculator];
        SettingsStore.Sanitize(s);
        return s;
    }

    [Fact]
    public void SavedSettingsComeBackCompletely()
    {
        var saved = Custom();
        SettingsBackup.Write(At("a.json"), saved, _dir, DateTime.Now);
        var current = new AppSettings();
        SettingsBackup.Apply(current, SettingsBackup.Read(At("a.json"))!.Settings!);
        // First-start steps must not run again; apart from them every setting is the same.
        saved.Taskbar.Bar.AdoptedWindowsEdge = saved.Taskbar.Bar.ImportedWindowsPins = true;
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(saved, JsonStore.Options), System.Text.Json.JsonSerializer.Serialize(current, JsonStore.Options));
    }

    [Fact]
    public void StateOfTheWindowsTaskbarStaysThatOfThisComputer()
    {
        var saved = Custom();
        saved.Taskbar.Bar.SavedExplorerState = 1;
        var current = new AppSettings();
        current.Taskbar.Bar.SavedExplorerState = 2;
        SettingsBackup.Apply(current, saved);
        Assert.Equal(2, (int)current.Taskbar.Bar.SavedExplorerState!);
    }

    [Fact]
    public void OwnStartIconIsPartOfTheFile()
    {
        var saved = Custom();
        File.WriteAllBytes(At("start-icon-1.png"), [1, 2, 3]);
        saved.Taskbar.Bar.StartIconFile = "start-icon-1.png";
        saved.Taskbar.Bar.StartIcon = BarStartIcon.Custom;
        SettingsBackup.Write(At("a.json"), saved, _dir, DateTime.Now);
        Assert.Equal(new byte[] { 1, 2, 3 }, SettingsBackup.Read(At("a.json"))!.StartIcon);
    }

    [Fact]
    public void PlainCopyOfTheSettingsFileWorksToo()
    {
        JsonStore.Save(At("settings.json"), Custom());
        Assert.Equal(MenuStyle.Tiles, SettingsBackup.Read(At("settings.json"))!.Settings!.Style);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no json")]
    [InlineData("[1]")]
    [InlineData("{}")]
    [InlineData("""{"app":"Other","settings":{}}""")]
    [InlineData("""{"app":"IDX-Menu"}""")]
    [InlineData("""{"app":"IDX-Menu","settings":{"style":"FromTheFuture","layout":5}}""")]
    public void OtherFilesAreRefused(string content)
    {
        File.WriteAllText(At("a.json"), content);
        Assert.Null(SettingsBackup.Read(At("a.json")));
        Assert.Null(SettingsBackup.Read(At("missing.json")));
        Assert.Single(Directory.GetFiles(_dir)); // nothing is left beside the user's file
    }
}
