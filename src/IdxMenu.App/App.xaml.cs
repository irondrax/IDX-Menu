using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.App.Bar;
using IdxMenu.App.Services;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views;
using IdxMenu.Core.Catalog;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Search;
using IdxMenu.Core.Search.Providers;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Input;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Session;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Taskbar;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App;

/// <summary>
/// Composition root: creates the services, the hidden menu window, the tray icon and the input hooks,
/// and routes settings changes to everything that depends on them.
/// </summary>
public partial class App : Application
{
    private const string MutexName = @"Local\IDX-Menu.SingleInstance";
    private const string ShowSettingsEventName = @"Local\IDX-Menu.ShowSettings";

    private Mutex? _singleInstance;
    private EventWaitHandle? _showSettingsSignal;
    private SettingsStore _settingsStore = null!;
    private AppSettings _settings = null!;
    private AppServices _services = null!;
    private StaWorker _shellWorker = null!;
    private StaWorker _recentWorker = null!;
    private ShellMessageWindow _messageWindow = null!;
    private TrayIcon? _tray;
    private InputHook? _hook;
    private readonly InputHookOptions _hookOptions = new();
    private readonly StartButtonLocator _locator = new();
    private StartMenuWatcher? _watcher;
    private ITaskbarStyler _taskbar = new NullTaskbarStyler();
    private BarController? _bar;
    private UpdateService? _updates;
    private StartMenuWindow _menuWindow = null!;
    private StartMenuViewModel _menu = null!;
    private SettingsWindow? _settingsWindow;
    private DispatcherTimer _saveTimer = null!;
    private DispatcherTimer _trimTimer = null!;

    public static new App Current => (App)Application.Current;

    public AppSettings Settings => _settings;
    public AppServices Services => _services;
    public ITaskbarStyler Taskbar => _taskbar;
    /// <summary>The IDX bar (own taskbar); runs only while <c>Taskbar.Mode</c> is <c>IdxBar</c>.</summary>
    public BarController? Bar => _bar;
    /// <summary>Update check and installation (see Info page and tray menu).</summary>
    public UpdateService Updates => _updates!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Record every crash: without this, errors on background threads end the process without a trace.
        AppDomain.CurrentDomain.UnhandledException += OnFatalException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogError(args.Exception, "unobserved task");
            args.SetObserved();
        };
        Platform.ErrorSink.Report = ex => LogError(ex, "background");

        // The setup program replaces or removes the files: end the running instance, nothing else.
        if (e.Args.Contains("--quit", StringComparer.OrdinalIgnoreCase))
        {
            Environment.Exit(Installation.CloseOthers("IDX-Menu", TimeSpan.FromSeconds(20)) ? 0 : 1);
            return;
        }

        // Started by an update: wait until the old version has ended, then take over.
        var wait = Array.IndexOf(e.Args, "--wait-for");
        if (wait >= 0 && wait + 1 < e.Args.Length && int.TryParse(e.Args[wait + 1], out var oldPid))
        {
            try
            {
                using var old = Process.GetProcessById(oldPid);
                old.WaitForExit(TimeSpan.FromSeconds(20));
            }
            catch (ArgumentException) { } // already gone
        }

        _singleInstance = new Mutex(true, MutexName, out var isFirst);
        if (!isFirst)
        {
            // Second start (e.g. from the start menu or a shortcut): show the settings of the running instance.
            try { EventWaitHandle.OpenExisting(ShowSettingsEventName).Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;

        _settingsStore = new SettingsStore(Path.Combine(SettingsStore.DefaultDirectory, "settings.json"));
        _settings = _settingsStore.Load();
        Loc.SetLanguage(_settings.Language);

        var theme = new ThemeManager();
        theme.Apply(_settings);

        _shellWorker = new StaWorker("IDX shell worker");
        _recentWorker = new StaWorker("IDX recent files");
        var usage = new UsageStore(Path.Combine(SettingsStore.DefaultDirectory, "usage.json"));
        var catalog = new AppCatalog(new WindowsAppIndexer(_shellWorker),
            Path.Combine(SettingsStore.CacheDirectory, "apps.json"), () => _settings);
        catalog.LoadCache();

        var search = new SearchService(
        [
            new AppSearchProvider(() => catalog.Apps, usage, () => _settings.Search.Apps),
            new SystemSettingsProvider(() => _settings.Search.SystemSettings),
            new CalculatorProvider(() => _settings.Search.Calculator),
            new CommandProvider(() => _settings.Search.Commands),
            new WebSearchProvider(() => _settings.Search.WebSearchUrl, () => _settings.Search.WebSearch),
        ]);

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
        _trimTimer = new DispatcherTimer();
        _trimTimer.Tick += (_, _) => { _trimTimer.Stop(); TrimMemory(); };

        _services = new AppServices
        {
            Settings = _settings,
            Catalog = catalog,
            Usage = usage,
            Icons = new IconCache(),
            Search = search,
            // Not on the shell worker: it is busy for seconds while the apps are indexed.
            Recent = new RecentFiles(_recentWorker),
            Theme = theme,
            Calendar = new CalendarService(Dispatcher, SettingsStore.DefaultDirectory, SettingsStore.CacheDirectory,
                () => _settings.Taskbar.Bar.OwnCalendar ? _settings.Taskbar.Bar.ReminderMinutes : -1),
            SaveSettings = ScheduleSave,
            OpenSettings = ShowSettings,
            ShowError = message => MessageBox.Show(message, Loc.Get("App_Name"), MessageBoxButton.OK, MessageBoxImage.Warning),
        };

        _ = _services.Calendar.StartAsync();
        Platform.Shell.LaunchPlacer.Applies = Platform.Shell.TilingManager.IsOn;
        Platform.Shell.LaunchPlacer.WatchGames(Platform.Shell.Games.IsGame);

        _menu = new StartMenuViewModel(_services);
        _menu.Rebuild();
        _menuWindow = new StartMenuWindow(_menu, _services);
        _menuWindow.Hidden += (_, _) =>
        {
            _taskbar.SetStartMenuOpen(false, IntPtr.Zero);
            _bar?.SetStartMenuOpen(IntPtr.Zero);
            ScheduleTrim();
        };
        _menuWindow.Shown += (_, _) =>
        {
            var handle = new WindowInteropHelper(_menuWindow).Handle;
            _taskbar.SetStartMenuOpen(true, handle);
            _bar?.SetStartMenuOpen(handle);
        };

        _menuWindow.Deactivated += (_, _) => HideUnusedPreview();

        _messageWindow = new ShellMessageWindow();
        _messageWindow.SettingsChanged += OnSystemSettingsChanged;
        _messageWindow.TimeChanged += (_, _) =>
        {
            TimeZoneInfo.ClearCachedData();
            _bar?.Tray?.Refresh();
            _ = _services.Calendar.OnTimeChangedAsync();
        };
        _messageWindow.WorkAreaChanged += (_, _) => FindStartButton(); // the Windows taskbar may have moved
        _messageWindow.DisplayChanged += (_, _) =>
        {
            FindStartButton();
            _taskbar.Refresh();
            _bar?.OnDisplayChanged();
        };
        _messageWindow.TaskbarCreated += (_, _) =>
        {
            FindStartButton();
            _taskbar.Refresh(); // Explorer restarted: new taskbar windows, helper must be loaded again
            _bar?.OnExplorerRestarted();
        };

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "idx.ico");
        _tray = new TrayIcon(_messageWindow, iconPath, Loc.Get("Tray_Tooltip"), BuildTrayMenu);
        _tray.Activated += (_, _) => ShowSettings();
        _tray.Show();

        ApplyHookOptions();
        FindStartButton();
        _hook = new InputHook(_hookOptions, _locator);
        _hook.StartKeyPressed += (_, _) => Dispatcher.BeginInvoke(() => _menuWindow.Toggle(MenuTrigger.Keyboard));
        _hook.StartButtonClicked += (_, _) => Dispatcher.BeginInvoke(() => _menuWindow.Toggle(MenuTrigger.StartButton));
        _hook.OriginalMenuRequested += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            _menuWindow.HideMenu(animate: false);
            Launcher.OpenWindowsStartMenu();
        });
        _hook.Start();
        if (!_hook.IsActive) _services.ShowError(Loc.Get("Error_Hooks"));

        _watcher = new StartMenuWatcher(TimeSpan.FromSeconds(2));
        _watcher.Changed += (_, _) => _ = RefreshCatalogAsync();

        Autostart.Apply(_settings.General.StartWithWindows, Environment.ProcessPath ?? string.Empty);
        _taskbar = new TaskbarStyler(Dispatcher,
            Path.Combine(AppContext.BaseDirectory, TaskbarStyler.HelperDllName),
            Path.Combine(SettingsStore.CacheDirectory, "helper"));
        _taskbar.Apply(_settings.Taskbar);

        _bar = new BarController(_services, _taskbar, Dispatcher, isRestart: e.Args.Contains("--bar-restart", StringComparer.OrdinalIgnoreCase));
        _bar.RestartRequired += (_, _) => RestartForBar();
        _bar.StartRequested += (_, _) => _menuWindow.Toggle(MenuTrigger.StartButton);
        _bar.Clicked += (_, _) => _menuWindow.OnBarClicked();
        _bar.Failed += (_, message) =>
        {
            ApplyHookOptions();
            _services.ShowError(message);
        };
        _menuWindow.AnchorProvider = (x, y) => _bar.IsRunning ? _bar.AnchorAt(x, y) : null;
        _menuWindow.WindowsStartButton = _locator.ButtonOn;
        // Whatever happens, the Windows taskbar must come back when IDX-Menu goes away.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _bar?.EmergencyRestore();
        _bar.Apply();

        _updates = new UpdateService(_settings, ScheduleSave, ExitApp, Dispatcher);
        _updates.Start();
        Installation.RefreshVersion(AppContext.BaseDirectory, Version);

        _showSettingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        var signalThread = new Thread(() =>
        {
            while (_showSettingsSignal.WaitOne())
                Dispatcher.BeginInvoke(ShowSettings);
        }) { IsBackground = true, Name = "IDX single instance signal" };
        signalThread.Start();

        _ = RefreshCatalogAsync();
        ScheduleTrim(); // reading all apps and starting the bar leaves a lot behind

        var firstStart = !e.Args.Contains("--autostart", StringComparer.OrdinalIgnoreCase);
        var page = Array.IndexOf(e.Args, "--show-settings");
        if (page >= 0 && page + 1 < e.Args.Length && Enum.TryParse<SettingsPage>(e.Args[page + 1], true, out var reopen))
            Dispatcher.BeginInvoke(() => ShowSettings(reopen), DispatcherPriority.ApplicationIdle);
        else if (_settings.FirstRun && firstStart) Dispatcher.BeginInvoke(ShowSettings, DispatcherPriority.ApplicationIdle);
    }

    private async Task RefreshCatalogAsync()
    {
        try
        {
            await _services.Catalog.RefreshAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Debug.WriteLine("Indexing failed: " + ex);
        }
        if (_settings.FirstRun && _services.Catalog.Apps.Count > 0)
        {
            await Dispatcher.InvokeAsync(ApplyFirstRunDefaults);
        }
    }

    /// <summary>Pins a sensible set of apps the first time IDX-Menu runs.</summary>
    private void ApplyFirstRunDefaults()
    {
        if (!_settings.FirstRun) return;
        string[] candidates =
        [
            "Microsoft.Windows.Explorer",
            "MSEdge",
            "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel",
            "Microsoft.WindowsStore_8wekyb3d8bbwe!App",
            "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App",
            "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App",
            "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
            "Microsoft.Paint_8wekyb3d8bbwe!App",
            "Microsoft.Windows.Photos_8wekyb3d8bbwe!App",
            "Microsoft.ScreenSketch_8wekyb3d8bbwe!App",
            "Microsoft.WindowsCamera_8wekyb3d8bbwe!App",
            "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",
        ];
        var found = candidates.Select(id => _services.Catalog.Find(id)).Where(a => a is not null).Select(a => a!.Id).ToList();

        if (_settings.Pins.Count == 0)
            _settings.Pins.AddRange(found.Select(PinEntry.ForApp));

        _settings.FirstRun = false;
        SaveNow();
        _menu.Rebuild();
    }

    // ------------------------------------------------------------------ settings pipeline
    /// <summary>Called by the settings window after any change (live preview).</summary>
    public void OnSettingsChanged(bool rebuildMenu = true)
    {
        SettingsStore.Sanitize(_settings);
        Loc.SetLanguage(_settings.Language);
        _services.Theme.Apply(_settings);
        ApplyHookOptions();
        Autostart.Apply(_settings.General.StartWithWindows, Environment.ProcessPath ?? string.Empty);
        _taskbar.Apply(_settings.Taskbar);
        _bar?.Apply();
        _bar?.ApplyAppearance();
        _services.Catalog.Reapply();
        // The style decides about the size, too.
        var sizes = (_settings.Appearance.IconSize, _menu.GridIconSize);
        if (_iconSizes != sizes) _menu.ReleaseIcons();
        _iconSizes = sizes;
        if (rebuildMenu) _menu.Rebuild();
        _menuWindow.ApplyAppearance();
        ScheduleSave();
        ScheduleTrim();
    }

    private (int Small, int Grid) _iconSizes;

    private void ApplyHookOptions()
    {
        _hookOptions.ReplaceWinKey = _settings.General.ReplaceWinKey;
        // With the IDX bar there is no Windows start button to intercept.
        var button = _settings.General.ReplaceStartButton && _settings.Taskbar.Mode == TaskbarMode.Windows;
        var changed = _hookOptions.ReplaceStartButton != button;
        _hookOptions.ReplaceStartButton = button;
        _hookOptions.ReplaceCtrlEsc = _settings.General.ReplaceCtrlEsc;
        _hookOptions.OriginalModifier = _settings.General.OriginalMenuModifier;
        if (!changed) return;
        _hook?.Update();
        FindStartButton();
    }

    /// <summary>Asking Explorer is slow, so only when its button is used.</summary>
    private void FindStartButton()
    {
        if (_hookOptions.ReplaceStartButton) _locator.RefreshAsync();
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveNow()
    {
        try { _settingsStore.Save(_settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine("Saving settings failed: " + ex.Message);
        }
    }

    private void OnSystemSettingsChanged(object? sender, string? area)
    {
        // Theme or accent color changed in Windows.
        if (area is null or "ImmersiveColorSet" or "WindowsThemeElement")
        {
            _services.Theme.Apply(_settings);
            _menuWindow.ApplyAppearance();
            _bar?.ApplyAppearance(force: true);
        }
        if (area is "TraySettings" or null) FindStartButton();
    }

    // ------------------------------------------------------------------ memory
    private void ScheduleTrim()
    {
        var seconds = _settings.General.TrimMemoryAfterSeconds;
        if (seconds <= 0) return;
        _trimTimer.Stop();
        _trimTimer.Interval = TimeSpan.FromSeconds(seconds);
        _trimTimer.Start();
    }

    private void TrimMemory()
    {
        if (_menuWindow.IsVisible) return; // when it closes, the time starts again
        if (_settingsWindow is not null)
        {
            // Changing settings leaves the most behind, but the icons are still needed.
            MemoryTrimmer.Trim();
            return;
        }
        // Keep icons of the start page so it opens instantly; everything else reloads lazily.
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pin in _settings.Pins)
        {
            if (pin.Target is not null) keep.Add(_services.Catalog.Find(pin.Target)?.LaunchTarget ?? pin.Target);
        }
        _services.Icons.Trim(keep);
        _menu.ReleaseIcons();
        MemoryTrimmer.Trim();
    }

    // ------------------------------------------------------------------ windows & tray
    public void ShowSettings() => ShowSettings(null);

    /// <summary>Opens the settings window, optionally on a given page.</summary>
    public void ShowSettings(SettingsPage? page)
    {
        if (_settingsWindow is null)
        {
            try
            {
                var vm = new SettingsViewModel(this);
                if (page is { } p) vm.PageIndex = (int)p;
                _settingsWindow = new SettingsWindow(vm);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Never fail silently: the settings are the only way to fix things for most people.
                LogError(ex);
                _services.ShowError(Loc.Format("Error_Settings", ex.GetBaseException().Message));
                return;
            }
            _settingsWindow.Closed += (_, _) =>
            {
                _settingsWindow = null;
                if (_menuWindow.IsPreview) _menuWindow.HideMenu();
                _bar?.SetSettingsInUse(false);
                SaveNow();
                ScheduleTrim();
            };
            ConnectPreview(_settingsWindow);
            // Maximized it is a window like any other: the floating bar goes to the edge.
            var window = _settingsWindow;
            void InUse(object? sender, EventArgs e) => _bar?.SetSettingsInUse(window.IsActive && window.WindowState != WindowState.Maximized);
            window.Activated += InUse;
            window.Deactivated += InUse;
            window.StateChanged += InUse;
            _settingsWindow.Show();
        }
        else if (page is { } p && _settingsWindow.DataContext is SettingsViewModel open)
        {
            open.PageIndex = (int)p;
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    /// <summary>Shows the menu beside the settings, or like the Win key when there is no room for both.</summary>
    public void ShowMenuPreview()
    {
        if (_settingsWindow is null || !_menuWindow.ShowPreview(_settingsWindow)) _menuWindow.ShowMenu(MenuTrigger.Preview);
    }

    /// <summary>
    /// The pages "Start menu" and "Menu look" change nothing in the settings window itself, so the menu is shown
    /// beside it – as long as one of the two windows is in use.
    /// </summary>
    private void ConnectPreview(SettingsWindow window)
    {
        if (window.DataContext is not SettingsViewModel vm) return;
        bool Wanted() => vm.Page is SettingsPage.StartMenu or SettingsPage.Appearance;
        vm.PropertyChanged += (_, e) =>
        {
            // The building kit does not cover the screen with the menu before a style is chosen there.
            if (e.PropertyName == nameof(SettingsViewModel.Style) && vm.Page == SettingsPage.Overview) _menuWindow.ShowPreview(window);
            if (e.PropertyName != nameof(SettingsViewModel.Page)) return;
            if (Wanted()) _menuWindow.ShowPreview(window);
            else if (_menuWindow.IsPreview) _menuWindow.HideMenu();
        };
        window.Activated += (_, _) => { if (Wanted()) Dispatcher.BeginInvoke(() => { if (window.IsActive) _menuWindow.ShowPreview(window); }); };
        window.Deactivated += (_, _) => HideUnusedPreview();
        window.LocationChanged += (_, _) => Follow();
        window.SizeChanged += (_, _) => Follow();

        void Follow()
        {
            if (_menuWindow.IsPreview) _menuWindow.FollowOwner();
            else if (Wanted() && window.IsActive) _menuWindow.ShowPreview(window, mayMove: false);
        }
    }

    /// <summary>The menu stays on top of everything, so the preview goes when another app is used.</summary>
    private void HideUnusedPreview() => Dispatcher.BeginInvoke(() =>
    {
        if (_menuWindow.IsPreview && !_menuWindow.IsActive && _settingsWindow is not { IsActive: true }) _menuWindow.HideMenu();
    }, DispatcherPriority.Input);

    public void ReloadApps() => _ = RefreshCatalogAsync();

    private IReadOnlyList<TrayMenuItem?> BuildTrayMenu() =>
    [
        .. (_updates?.Available is { } update
            ? new TrayMenuItem?[]
            {
                new TrayMenuItem(Loc.Format("Tray_InstallUpdate", update.Version), () => _ = _updates.InstallAsync(), IsEnabled: !_updates.IsBusy),
                null,
            }
            : []),
        new TrayMenuItem(Loc.Get("Tray_OpenMenu"), () => _menuWindow.ShowMenu(MenuTrigger.Tray)),
        new TrayMenuItem(Loc.Get("Tray_OpenWindowsStart"), Launcher.OpenWindowsStartMenu),
        null,
        new TrayMenuItem(Loc.Get("Tray_Settings"), ShowSettings, IsDefault: true),
        new TrayMenuItem(Loc.Get("Tray_Reload"), () =>
        {
            ReloadApps();
            _taskbar.Refresh(); // also retries the Explorer helper
            _bar?.Rebuild();
        }),
        new TrayMenuItem(Loc.Get("Tray_Pause"), () => _hookOptions.Paused = !_hookOptions.Paused, IsChecked: _hookOptions.Paused),
        null,
        new TrayMenuItem(Loc.Get("Tray_Exit"), ExitApp),
    ];

    private bool _reopeningSettings;

    private void ReopenSettings()
    {
        if (_reopeningSettings || _settingsWindow?.DataContext is not SettingsViewModel open) return;
        _reopeningSettings = true;
        try
        {
            var page = (SettingsPage)open.PageIndex;
            var bounds = _settingsWindow.RestoreBounds;
            var state = _settingsWindow.WindowState;
            _settingsWindow.Close(); // Closed sets _settingsWindow to null
            ShowSettings(page);
            if (_settingsWindow is { } fresh && !bounds.IsEmpty)
            {
                fresh.Left = bounds.Left;
                fresh.Top = bounds.Top;
                fresh.Width = bounds.Width;
                fresh.Height = bounds.Height;
                if (state == WindowState.Maximized) fresh.WindowState = state;
            }
        }
        finally
        {
            _reopeningSettings = false;
        }
    }

    /// <summary>
    /// The IDX bar can only start in a new process (ManagedShell works once per process): start IDX-Menu again,
    /// with the settings window on the same page if it is open, and end this instance.
    /// </summary>
    private void RestartForBar()
    {
        var arguments = "--bar-restart";
        if (_settingsWindow?.DataContext is SettingsViewModel open)
            arguments += " --show-settings " + (SettingsPage)open.PageIndex;
        SaveNow();
        try
        {
            Platform.Update.Updater.Restart(Platform.Update.Updater.InstallDirectory, arguments);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            LogError(ex);
            _bar?.GiveUp(ex);
            return;
        }
        Shutdown();
    }

    public void ExitApp()
    {
        SaveNow();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hook?.Dispose();
        _tray?.Dispose();
        _watcher?.Dispose();
        _bar?.Dispose(); // shows the Windows taskbar again before the styler restores its look
        // The bar just forgot the saved taskbar state; the delayed save no longer runs, so write it now.
        if (_bar is not null) SaveNow();
        _taskbar.Restore();
        _taskbar.Dispose();
        _services?.Calendar.Dispose();
        _services?.Icons.Dispose();
        _shellWorker?.Dispose();
        _recentWorker?.Dispose();
        _showSettingsSignal?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // A start menu must never crash the session: log and keep running.
        LogError(e.Exception);
        e.Handled = true;
        // WPF's own Fluent theme update (Windows switched light/dark or the accent color) can fail half-way
        // ("cyclic reference ... Style ... TextBox") and leave the settings window inconsistent: open it afresh.
        if (_settingsWindow is not null && e.Exception.StackTrace?.Contains("System.Windows.ThemeManager", StringComparison.Ordinal) == true)
            Dispatcher.BeginInvoke(ReopenSettings, DispatcherPriority.Background);
    }

    private void OnFatalException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex) LogError(ex, e.IsTerminating ? "fatal, IDX-Menu ends" : "unhandled");
        else LogError(new InvalidOperationException("Unhandled non-exception object: " + e.ExceptionObject), "fatal");
        // Whatever happens, the Windows taskbar must come back when IDX-Menu goes away.
        _bar?.EmergencyRestore();
    }

    private static readonly string Version =
        typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <summary>Appends to %LocalAppData%\IDX-Menu\error.log (kept below 512 KB).</summary>
    internal static void LogError(Exception exception) => LogError(exception, null);

    internal static void LogError(Exception exception, string? kind)
    {
        try
        {
            var log = Path.Combine(SettingsStore.CacheDirectory, "error.log");
            Directory.CreateDirectory(SettingsStore.CacheDirectory);
            var info = new FileInfo(log);
            if (info.Exists && info.Length > 512 * 1024) File.Move(log, log + ".old", overwrite: true);
            var thread = Thread.CurrentThread.Name ?? "thread " + Environment.CurrentManagedThreadId;
            var head = $"[{DateTime.Now:O}] IDX-Menu {Version}, {thread}{(kind is null ? "" : ", " + kind)}";
            File.AppendAllText(log, $"{head}\n{exception}\n\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
