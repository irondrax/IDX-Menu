namespace IdxMenu.Core.Settings;

/// <summary>"Restore defaults" per settings page. Never touches pins, groups, tiles or hidden apps.</summary>
public static class SettingsDefaults
{
    /// <summary>True when the page has a "Restore defaults" button.</summary>
    public static bool CanReset(SettingsPage page) => page is not (SettingsPage.Overview or SettingsPage.About);

    public static void Reset(AppSettings settings, SettingsPage page)
    {
        var defaults = new AppSettings();
        switch (page)
        {
            case SettingsPage.StartMenu:
                settings.Style = defaults.Style;
                settings.Layout = defaults.Layout;
                settings.QuickLinks = defaults.QuickLinks;
                settings.General.ShowRecentFiles = defaults.General.ShowRecentFiles;
                settings.General.ShowMostUsed = defaults.General.ShowMostUsed;
                settings.General.SwitchCategoryOnHover = defaults.General.SwitchCategoryOnHover;
                settings.General.HideUninstallers = defaults.General.HideUninstallers;
                break;

            case SettingsPage.Taskbar:
                // Keep what the user pinned and the one-time import marker.
                var items = settings.Taskbar.Bar.Items;
                var imported = settings.Taskbar.Bar.ImportedWindowsPins;
                settings.Taskbar = defaults.Taskbar;
                settings.Taskbar.Bar.Items = items;
                settings.Taskbar.Bar.ImportedWindowsPins = imported;
                break;

            case SettingsPage.Appearance:
                settings.Appearance = defaults.Appearance;
                break;

            case SettingsPage.Search:
                settings.Search = defaults.Search;
                break;

            case SettingsPage.General:
                var general = settings.General;
                settings.Language = defaults.Language;
                general.StartWithWindows = defaults.General.StartWithWindows;
                general.ReplaceWinKey = defaults.General.ReplaceWinKey;
                general.ReplaceStartButton = defaults.General.ReplaceStartButton;
                general.ReplaceCtrlEsc = defaults.General.ReplaceCtrlEsc;
                general.OriginalMenuModifier = defaults.General.OriginalMenuModifier;
                general.CloseOnFocusLoss = defaults.General.CloseOnFocusLoss;
                general.TrimMemoryAfterSeconds = defaults.General.TrimMemoryAfterSeconds;
                break;
        }
        SettingsStore.Sanitize(settings);
    }
}
