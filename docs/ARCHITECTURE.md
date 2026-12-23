# Architecture

Shimsho Shell is a single WPF process (.NET 10) split into three assemblies.

```
IdxMenu.App  ──►  IdxMenu.Platform  ──►  IdxMenu.Core
 (WPF UI)          (Win32/COM/DWM)        (pure .NET, unit tested)
                        │
                        └─ loads into explorer.exe ─►  IdxMenu.TaskbarTap.dll (C++/WinRT)
```

## IdxMenu.Core (`net10.0`)

Platform independent and covered by `tests/IdxMenu.Core.Tests`.

- **Models** – `AppEntry`, `PinEntry` (pins and pin folders), `QuickLink`, enums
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
- **Shimsho bar** (`Taskbar/Bar`) – `BarSettings` (mode, layout, edge, sizes, pinned `BarItem`s and named groups),
  `BarModel` (merges pins, groups and running windows by AppUserModelID or executable path),
  `BarLayout` (bar rectangle per monitor), `BarAppearance` (bar look → window effect), `BarItemsEditor` (pin, group, move).
- **Settings UI support** – `Presets` (ready-made looks), `SettingsIndex` (settings search),
  `SettingsDefaults` ("restore defaults" per page).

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
- **Update** – `Updater` asks the GitHub releases API (`UpdateFeed` in Core picks the newest release with
  an `Shimsho Shell-<tag>.zip` asset on a github.com / githubusercontent.com URL), downloads the ZIP, checks it
  against `SHA256SUMS.txt` (required) and unpacks it to `%LocalAppData%\IDX-Menu\update`. Installing
  needs no helper process: Windows lets a running program rename its own files, so each file is renamed to
  `*.old-update` and the new one copied in its place (rolled back on any error). The new process is started
  with `--wait-for <pid>` and removes the old files on start-up. `UpdateService` (App) schedules the daily
  check and drives the settings UI and the tray entry.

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
  Shimsho Shell's own menu reports itself directly.
- `TaskbarRules` (Core, unit tested) picks the appearance: task view > search > start menu > maximized window >
  visible window > desktop, skipping states the user disabled.
- `TaskbarStyler` applies the accent policy and re-applies it at a low interval (default 250 ms, only while a
  custom look is active) because Explorer resets it from time to time.
- Windows 11 22H2+ paints the taskbar background as XAML (`Taskbar.TaskbarBackground` with the rectangles
  `BackgroundFill` and `BackgroundStroke`). `ExplorerTap` copies `IdxMenu.TaskbarTap.dll` to
  `%LocalAppData%\IDX-Menu\helper` and calls `InitializeXamlDiagnosticsEx` for the Explorer process. The DLL's
  COM object receives the visual tree (`IVisualTreeServiceCallback2`), tracks those two rectangles and sets their
  `Fill` to transparent on request; the original value is restored afterwards. It is controlled through a
  message-only window (`IdxMenu.TaskbarTap.1`) and watches the Shimsho Shell process, restoring the background when
  Shimsho Shell exits or crashes.
- Only one package is shipped: the app is x64 and runs emulated on ARM64 Windows, but explorer.exe is native
  there. `ExplorerTap.ForExplorerArchitecture` asks `IsWow64Process2` for the native machine and then loads
  `IdxMenu.TaskbarTap.arm64.dll` instead of the x64 helper.

## Shimsho bar

```
ManagedShell (window list, tray, hide Explorer taskbar) ─► BarShell ─► BarController ─► BarHost per monitor
                                                                         │                 └─ IslandWindow ×1–3
                         BarModel / BarLayout (Core) ◄───────────────────┘                    (Start · Apps · Tray)
```

- `BarShell` (Platform) is the only place that touches ManagedShell (Apache-2.0). It turns
  `ApplicationWindow`s into Core `RunningWindow`s (debounced), forwards tray icon mouse input,
  hides/shows the Explorer taskbar and reports full-screen apps. ManagedShell's tray service creates its own
  `Shell_TrayWnd` in our process, so Explorer lookups use `WindowInfo.FindExplorerTray()`.
- `BarController` (App) starts/stops the bar for `TaskbarMode.IdxBar`, rebuilds it only when bar settings change,
  handles clicks, pins, groups, drag & drop and the live preview (`PreviewController`, DWM thumbnails via
  `WindowThumbnail`). The start menu asks it for a `MenuAnchor` to open above the start island.
  The Start button stands at the beginning of the bar or, as a `BarItemKind.Start` item, between the apps; the
  menu then opens centered at it. An own Start icon is copied next to the settings (`StartIconStore`).
- `BarHost` places one window over the whole edge in physical pixels, keeps maximized windows clear of it with
  `WorkAreaReservation`, which sets the work area (`SPI_SETWORKAREA`, computed by `WorkAreaPlan` in Core) and does not
  register an app bar or announce the change – Explorer would reserve the band of its hidden taskbar again –, auto-hides and hides for full-screen apps. (Islands and dock were
  removed: they resized with their content and flickered.) The window (`IslandWindow`, `WS_EX_TOOLWINDOW |
  WS_EX_NOACTIVATE`) gets the bar's own look from `BarAppearance` (Core): an accent-policy effect in the bar
  color – acrylic, solid or clear – and text colors that match it; solid while a window is maximized
  (`BarLookWatcher`). The look is re-applied only when it changes.
- The settings window loads the WPF Fluent theme dictionary itself instead of setting `ThemeMode`: WPF re-applies
  the theme of ThemeMode windows on every `WM_SETTINGCHANGE` (including the work area changes of the bar),
  which made the window flicker, reset its material and sometimes threw "cyclic reference … TextBox".
- Crash safety: while the bar runs, `TaskbarStyler` sets the `TapHideTaskbar` flag in the Explorer helper with
  the original auto-hide state. When the flag is cleared or the Shimsho Shell process disappears, the helper shows
  `Shell_TrayWnd`/`Shell_SecondaryTrayWnd` again and restores the state. `ProcessExit`/`UnhandledException`
  also restore it.

## IdxMenu.App (`net10.0-windows`, WPF)

- `App.xaml.cs` is the composition root: single instance, settings, catalog, hooks, tray, timers.
- `StartMenuViewModel` is shared by all styles; each style is a `UserControl` in `Views/Styles`
  that only arranges the same data differently. Only the active style is instantiated.
- `StartMenuWindow` is created once and hidden/shown; it positions itself next to the Start button
  (or centred/left), applies the backdrop and handles keyboard navigation.
- `ThemeManager` writes all colours, radii and sizes as dynamic resources, so appearance changes
  apply live.
- `SettingsWindow` uses the WPF Fluent theme (`ThemeMode`) and binds to `SettingsViewModel`;
  every change is saved (debounced) and applied immediately. Pages live in `Views/Settings` and are created on
  first visit. Each option is a `SettingCard` (title/description keys, `IsAdvanced`); an inherited
  `SettingCard.ShowAdvanced` flag switches between the simple and the advanced view. The search jumps to the card
  whose `Key` matches the `SettingsIndex` entry. `ColorSwatchPicker` replaces hex input.

## Memory

Workstation, non-concurrent GC; ReadyToRun for fast start; icons are decoded at the exact
size, frozen and cached in an LRU; after the menu has been hidden for a configurable time the
non-pinned icons are released and the working set is trimmed (`EmptyWorkingSet`).
There are no polling loops – everything is event driven.
