using IdxMenu.Core.Catalog;
using IdxMenu.Core.Search;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.Services;

/// <summary>Everything the view models need, created once by <see cref="App"/>.</summary>
public sealed class AppServices
{
    public required AppSettings Settings { get; init; }
    public required AppCatalog Catalog { get; init; }
    public required UsageStore Usage { get; init; }
    public required IconCache Icons { get; init; }
    public required SearchService Search { get; init; }
    public required RecentFiles Recent { get; init; }
    public required CalendarService Calendar { get; init; }
    public required ThemeManager Theme { get; init; }

    /// <summary>Saves the settings (debounced by the owner).</summary>
    public required Action SaveSettings { get; init; }
    public required Action OpenSettings { get; init; }
    public required Action<string> ShowError { get; init; }
}
