using System.Diagnostics;
using System.Reflection;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Update;
using IdxMenu.Platform.Update;

namespace IdxMenu.App.Services;

public enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Installing, Failed }

/// <summary>
/// Update check (automatic once a day, or on request) and installation with restart.
/// Lives as long as the app; the settings window and the tray menu read its state.
/// </summary>
public sealed partial class UpdateService : ObservableObject
{
    private static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(20);

    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Action _exit;
    private readonly Updater _updater = new(Path.Combine(SettingsStore.CacheDirectory, "update"));
    private readonly DispatcherTimer _timer;

    public UpdateService(AppSettings settings, Action save, Action exit, Dispatcher dispatcher)
    {
        _settings = settings;
        _save = save;
        _exit = exit;
        // First automatic check a little after start-up, then every few hours (it only asks GitHub once a day).
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(45), DispatcherPriority.Background, async (_, _) =>
        {
            _timer!.Interval = TimeSpan.FromHours(3);
            await AutoCheckAsync();
        }, dispatcher);
    }

    public static AppVersion CurrentVersion
    {
        get
        {
            var v = Assembly.GetEntryAssembly()?.GetName().Version;
            return v is null ? default : new AppVersion(v.Major, v.Minor, Math.Max(0, v.Build), null);
        }
    }

    [ObservableProperty] public partial UpdateState State { get; private set; }
    [ObservableProperty] public partial UpdateInfo? Available { get; private set; }
    [ObservableProperty] public partial double Progress { get; private set; }
    [ObservableProperty] public partial string? Error { get; private set; }

    public bool IsBusy => State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

    partial void OnStateChanged(UpdateState value) => OnPropertyChanged(nameof(IsBusy));

    /// <summary>Removes the leftovers of the previous update. Call once at start-up.</summary>
    public void Start()
    {
        Task.Run(() => _updater.CleanUp(Updater.InstallDirectory));
        _timer.Start();
    }

    private async Task AutoCheckAsync()
    {
        if (!_settings.General.CheckForUpdates || IsBusy || Available is not null) return;
        if (_settings.General.LastUpdateCheck is { } last && DateTime.UtcNow - last < AutoCheckInterval) return;
        await CheckAsync(quiet: true);
    }

    /// <summary>Asks GitHub for a newer version. <paramref name="quiet"/>: no error state for automatic checks.</summary>
    public async Task CheckAsync(bool quiet = false)
    {
        if (IsBusy) return;
        State = UpdateState.Checking;
        Error = null;
        try
        {
            Available = await _updater.CheckAsync(CurrentVersion, _settings.General.IncludePrereleases);
            State = Available is null ? UpdateState.UpToDate : UpdateState.Available;
            _settings.General.LastUpdateCheck = DateTime.UtcNow;
            _save();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Debug.WriteLine("Update check failed: " + ex);
            Error = Loc.Format("Update_CheckFailed", ex.GetBaseException().Message);
            State = quiet ? UpdateState.Idle : UpdateState.Failed;
        }
    }

    /// <summary>Downloads, verifies and installs the available update, then restarts IDX-Menu.</summary>
    public async Task InstallAsync()
    {
        if (Available is not { } update || IsBusy) return;
        Error = null;
        Progress = 0;
        State = UpdateState.Downloading;
        try
        {
            var progress = new Progress<double>(p => Progress = p);
            var staging = await _updater.DownloadAsync(update, progress);
            State = UpdateState.Installing;
            var folder = Updater.InstallDirectory;
            await Task.Run(() => Updater.Install(staging, folder));
            Updater.Restart(folder);
            _exit();
        }
        catch (UnauthorizedAccessException)
        {
            Error = Loc.Format("Update_NoAccess", Updater.InstallDirectory);
            State = UpdateState.Failed;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Debug.WriteLine("Update failed: " + ex);
            Error = Loc.Format("Update_Failed", ex.GetBaseException().Message);
            State = UpdateState.Failed;
        }
    }
}
