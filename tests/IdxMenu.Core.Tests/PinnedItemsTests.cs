using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;

namespace IdxMenu.Core.Tests;

public class PinnedItemsTests
{
    private static AppEntry App(string id, string name, string? path = null) =>
        new() { Id = id, Name = name, LaunchTarget = id, TargetPath = path };

    [Fact]
    public void FindsPinsInFoldersAndSecondEntries()
    {
        var steam = App("steam", "Steam", @"C:\Steam\steam.exe");
        var word = App("word", "Word", @"C:\Office\winword.exe");
        var reddit = App("reddit", "Reddit", @"C:\Firefox\firefox.exe");
        var folder = PinEntry.Folder("Office");
        folder.Children!.Add(PinEntry.ForApp("word"));
        AppEntry[] apps = [steam, word, reddit];
        var pinned = new PinnedItems([PinEntry.ForApp("STEAM"), folder, PinEntry.ForApp("reddit"), PinEntry.ForApp("gone")],
            id => apps.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)));

        Assert.True(pinned.Contains(steam));
        Assert.True(pinned.Contains(word));
        Assert.True(pinned.Contains(App("steam2", "Steam", @"c:\steam\STEAM.exe")));
        Assert.True(pinned.Contains(@"c:\office\winword.exe"));

        // Another web app of the same browser, an app without a known file and an unrelated document.
        Assert.False(pinned.Contains(App("mail", "Mail", @"C:\Firefox\firefox.exe")));
        Assert.False(pinned.Contains(App("store", "Steam")));
        Assert.False(pinned.Contains(@"C:\Dokumente\Brief.docx"));
    }
}
