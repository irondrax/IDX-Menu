# Architecture

IDX-Menu is a single WPF process (.NET 10) split into three assemblies.

```
IdxMenu.App  ──►  IdxMenu.Platform  ──►  IdxMenu.Core
 (WPF UI)          (Win32/COM/DWM)        (pure .NET, unit tested)
                        │
                        └─ loads into explorer.exe ─►  IdxMenu.TaskbarTap.dll (C++/WinRT)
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
- **Taskbar** – see below.

## Taskbar customisation

```
WinEvent hooks ─► DesktopWatcher ─► per-monitor MonitorActivity ─► TaskbarRules (Core) ─► TaskbarLook
                                                                                          │
                     SetWindowCompositionAttribute on Shell_(Secondary)TrayWnd ◄──────────┤
                     ExplorerTap → IdxMenu.TaskbarTap.dll (hide XAML background) ◄────────┘
```

- `DesktopWatcher` listens to foreground, show/hide, move, minimize and cloak events (`SetWinEventHook`,
  out of context, on the UI thread, debounced to 60 ms) and enumerates top-level windows to find visible and
  maximized ones per monitor. The Windows start menu and search are detected as uncloaked `CoreWindow`s of
  `StartMenuExperienceHost.exe` / `SearchHost.exe`; task view as an `XamlExplorerHostIslandWindow` in the foreground.
  IDX-Menu's own menu reports itself directly.
- `TaskbarRules` (Core, unit tested) picks the appearance: task view > search > start menu > maximized window >
  visible window > desktop, skipping states the user disabled.
- `TaskbarStyler` applies the accent policy and re-applies it at a low interval (default 250 ms, only while a
  custom look is active) because Explorer resets it from time to time.
- Windows 11 22H2+ paints the taskbar background as XAML (`Taskbar.TaskbarBackground` with the rectangles
  `BackgroundFill` and `BackgroundStroke`). `ExplorerTap` copies `IdxMenu.TaskbarTap.dll` to
  `%LocalAppData%\IDX-Menu\helper` and calls `InitializeXamlDiagnosticsEx` for the Explorer process. The DLL's
  COM object receives the visual tree (`IVisualTreeServiceCallback2`), tracks those two rectangles and sets their
  `Fill` to transparent on request; the original value is restored afterwards. It is controlled through a
  message-only window (`IdxMenu.TaskbarTap.1`) and watches the IDX-Menu process, restoring the background when
  IDX-Menu exits or crashes.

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
