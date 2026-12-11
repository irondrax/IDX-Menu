using IdxMenu.Core.Categories;
using IdxMenu.Core.Models;

namespace IdxMenu.Core.Tests;

public class CategoryClassifierTests
{
    [Theory]
    [InlineData("Visual Studio Code", AppCategory.Development)]
    [InlineData("Windows PowerShell", AppCategory.Development)]
    [InlineData("Steam", AppCategory.Games)]
    [InlineData("Microsoft Word", AppCategory.Office)]
    [InlineData("LibreOffice Calc", AppCategory.Office)]
    [InlineData("GIMP 2.10", AppCategory.Graphics)]
    [InlineData("VLC media player", AppCategory.Multimedia)]
    [InlineData("Spotify", AppCategory.Multimedia)]
    [InlineData("Mozilla Firefox", AppCategory.Internet)]
    [InlineData("Discord", AppCategory.Internet)]
    [InlineData("Einstellungen", AppCategory.Settings)]
    [InlineData("Task Manager", AppCategory.System)]
    [InlineData("Geräte-Manager", AppCategory.System)]
    [InlineData("7-Zip File Manager", AppCategory.Utilities)]
    [InlineData("Rechner", AppCategory.Utilities)]
    [InlineData("Some Unknown Thing", AppCategory.Other)]
    public void ClassifiesByName(string name, AppCategory expected)
    {
        Assert.Equal(expected, CategoryClassifier.ClassifyText(name));
    }

    [Fact]
    public void FallsBackToFolderAndExecutable()
    {
        var classifier = new CategoryClassifier();
        var byFolder = new AppEntry { Id = "a", Name = "Zork", LaunchTarget = "a", Folder = "Games" };
        var byExe = new AppEntry { Id = "b", Name = "Foo", LaunchTarget = "b", TargetPath = @"C:\Tools\obs64.exe" };
        Assert.Equal(AppCategory.Games, classifier.Classify(byFolder));
        Assert.Equal(AppCategory.Multimedia, classifier.Classify(byExe));
    }

    [Fact]
    public void UserOverrideWins()
    {
        var classifier = new CategoryClassifier(new Dictionary<string, AppCategory> { ["steam"] = AppCategory.Office });
        var app = new AppEntry { Id = "steam", Name = "Steam", LaunchTarget = "steam" };
        Assert.Equal(AppCategory.Office, classifier.Classify(app));
    }

    [Fact]
    public void WordsAreNotMatchedInsideOtherWords()
    {
        // "word" must not match "Password Safe", "git" must not match "Digital".
        Assert.NotEqual(AppCategory.Office, CategoryClassifier.ClassifyText("Password Safe"));
        Assert.NotEqual(AppCategory.Development, CategoryClassifier.ClassifyText("Digital Clock"));
    }
}
