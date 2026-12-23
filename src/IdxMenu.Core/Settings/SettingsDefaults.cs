using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Core.Settings;

/// <summary>"Restore defaults" per settings page. Never touches pins, groups or hidden apps.</summary>
public static class SettingsDefaults
{
    /// <summary>True when the page has a "Restore defaults" button.</summary>
    public static bool CanReset(SettingsPage page) => page is not (SettingsPage.Overview or SettingsPage.About);

    /// <summary>The page each setting of the IDX bar is on; null = never reset (pins and what the program remembers).</summary>
    public static SettingsPage? PageOf(string barSetting) => barSetting switch
    {
        nameof(BarSettings.Items) or nameof(BarSettings.ImportedWindowsPins) or nameof(BarSettings.SavedExplorerState) => null,
        nameof(BarSettings.Alignment) or nameof(BarSettings.IconSize) or nameof(BarSettings.AppSpacing) or nameof(BarSettings.ShowTitles)
            or nameof(BarSettings.GroupWindows) or nameof(BarSettings.OnlyWindowsOfMonitor) or nameof(BarSettings.Previews)
            or nameof(BarSettings.ActiveMark) or nameof(BarSettings.OpenMark) or nameof(BarSettings.ClosedMark)
            or nameof(BarSettings.ShowStartButton) or nameof(BarSettings.StartPlacement) or nameof(BarSettings.StartIcon)
            or nameof(BarSettings.StartIconFile) or nameof(BarSettings.StartLabel) => SettingsPage.BarApps,
        nameof(BarSettings.TraySpacing) or nameof(BarSettings.OwnQuickSettings) or nameof(BarSettings.QuickTop) or nameof(BarSettings.QuickTiles)
            or nameof(BarSettings.ShowTrayIcons) or nameof(BarSettings.TrayPins) or nameof(BarSettings.ShowSystemIcons)
            or nameof(BarSettings.ShowClock) or nameof(BarSettings.ShowDate) => SettingsPage.BarTray,
        nameof(BarSettings.OwnCalendar) or nameof(BarSettings.ReminderMinutes) or nameof(BarSettings.ShowNextAppointment)
            or nameof(BarSettings.CalendarMark)
            or nameof(BarSettings.CalendarMarkSize) => SettingsPage.Calendar,
        _ => SettingsPage.Taskbar,
    };

    private static void ResetBar(BarSettings bar, SettingsPage page)
    {
        var defaults = new BarSettings();
        foreach (var property in typeof(BarSettings).GetProperties().Where(p => p.CanWrite && PageOf(p.Name) == page))
            property.SetValue(bar, property.GetValue(defaults));
    }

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
                // The parts of the bar with a page of their own stay as they are, and so do pins.
                var bar = settings.Taskbar.Bar;
                settings.Taskbar = defaults.Taskbar;
                settings.Taskbar.Bar = bar;
                ResetBar(bar, page);
                break;

            case SettingsPage.BarApps or SettingsPage.BarTray or SettingsPage.Calendar:
                ResetBar(settings.Taskbar.Bar, page);
                break;

            case SettingsPage.Appearance:
                defaults.Appearance.SettingsWindowMatchesMenu = settings.Appearance.SettingsWindowMatchesMenu; // on the page "General"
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
                general.CheckForUpdates = defaults.General.CheckForUpdates;
                general.IncludePrereleases = defaults.General.IncludePrereleases;
                settings.Appearance.SettingsWindowMatchesMenu = defaults.Appearance.SettingsWindowMatchesMenu;
                break;
        }
        SettingsStore.Sanitize(settings);
    }
}
