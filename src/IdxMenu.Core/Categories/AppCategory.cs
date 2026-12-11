namespace IdxMenu.Core.Models;

/// <summary>Application categories, modelled after the KDE/freedesktop main categories.</summary>
public enum AppCategory
{
    Development,
    Education,
    Games,
    Graphics,
    Internet,
    Multimedia,
    Office,
    Science,
    Settings,
    System,
    Utilities,
    Other,
}

public static class AppCategories
{
    /// <summary>Segoe Fluent Icons glyph for a category.</summary>
    public static string Glyph(AppCategory c) => c switch
    {
        AppCategory.Development => "",
        AppCategory.Education => "",
        AppCategory.Games => "",
        AppCategory.Graphics => "",
        AppCategory.Internet => "",
        AppCategory.Multimedia => "",
        AppCategory.Office => "",
        AppCategory.Science => "",
        AppCategory.Settings => "",
        AppCategory.System => "",
        AppCategory.Utilities => "",
        _ => "",
    };

    /// <summary>Resource key of the localized category name.</summary>
    public static string ResourceKey(AppCategory c) => "Category_" + c;
}
