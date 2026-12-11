# Architecture

IDX-Menu is a single WPF process (.NET 10) split into three assemblies.

```
IdxMenu.App  ──►  IdxMenu.Platform  ──►  IdxMenu.Core
 (WPF UI)          (Win32/COM/DWM)        (pure .NET, unit tested)
```

## IdxMenu.Core (`net10.0`)

Platform independent and covered by `tests/IdxMenu.Core.Tests`.

- **Models** – `AppEntry`, `PinEntry` (pins and pin folders), `TileGroup`/`TileEntry`, `QuickLink`, enums
  for style, theme, backdrop, placement and taskbar effects.
- **Settings** – `AppSettings` (one JSON document), `JsonStore` (atomic writes, corrupt files are moved aside),
  `SettingsStore` (paths + sanitising), `UsageStore` (frecency with a 14 day half-life).
- **Search** – `FuzzyMatcher` (exact → prefix → word prefix → acronym → substring → subsequence),
  `SearchService` aggregating `ISearchProvider`s: apps, calculator (`ExpressionEvaluator`),
  commands/paths/URLs, Windows settings pages, web search.
- **Categories** – `CategoryClassifier` maps apps to KDE-like categories from folder, name and executable,
  user overrides win.
- **Catalog** – `AppCatalog` keeps the app list, a JSON cache for instant start, folder tree and categories.
  The actual enumeration is behind `IAppIndexer`.
- **Localization** – `Strings.resx` / `Strings.de.resx`, `Loc` with runtime language switching.

## IdxMenu.Platform (`net10.0-windows`)

- **Input** – `InputHook` installs `WH_KEYBOARD_LL` and `WH_MOUSE_LL` on a dedicated thread.
  A lone Win key press is detected on key-up; the original menu is suppressed by injecting a
  neutral key (VK 0xE8) before the Win key is released. Clicks on the Start button are swallowed;
  `StartButtonLocator` finds the button through UI Automation (`StartButton` in `Shell_TrayWnd`).
- **Shell** – `WindowsAppIndexer` enumerates `shell:AppsFolder` (Win32 + packaged apps) and the
  Start Menu `.lnk` folders on an STA worker; `IconCache` (LRU) uses `IShellItemImageFactory`;
  `Launcher` (normal / elevated / file location / uninstall); `StartMenuWatcher`; `RecentFiles`.
- **Session** – power actions, user name and picture, autostart (HKCU Run), memory trimming.
- **Visuals** – `Backdrop` (DWM system backdrop, Acrylic/Mica, corners, border colour,
  `SetWindowCompositionAttribute` blur fallback), `SystemTheme`, `TaskbarInfo`, `TrayIcon`,
  `ShellMessageWindow` (WM_SETTINGCHANGE, display changes, TaskbarCreated).
- **Taskbar** – `ITaskbarStyler` interface with a no-op implementation (milestone 2).

## IdxMenu.App (`net10.0-windows`, WPF)

- `App.xaml.cs` is the composition root: single instance, settings, catalog, hooks, tray, timers.
- `StartMenuViewModel` is shared by all styles; each style is a `UserControl` in `Views/Styles`
  that only arranges the same data differently. Only the active style is instantiated.
- `StartMenuWindow` is created once and hidden/shown; it positions itself next to the Start button
  (or centred/left), applies the backdrop and handles keyboard navigation.
- `ThemeManager` writes all colours, radii and sizes as dynamic resources, so appearance changes
  apply live.
- `SettingsWindow` uses the WPF Fluent theme (`ThemeMode`) and binds to `SettingsViewModel`;
  every change is saved (debounced) and applied immediately.

## Memory

Workstation, non-concurrent GC; ReadyToRun for fast start; icons are decoded at the exact
size, frozen and cached in an LRU; after the menu has been hidden for a configurable time the
non-pinned icons are released and the working set is trimmed (`EmptyWorkingSet`).
There are no polling loops – everything is event driven.
