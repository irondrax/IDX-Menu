using System.Diagnostics;
using System.Windows.Threading;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Taskbar;

/// <summary>State of the Explorer helper that hides the XAML background of the Windows 11 taskbar.</summary>
public enum TaskbarHelperState
{
    /// <summary>Not used (turned off, or Windows does not draw a XAML taskbar background).</summary>
    Off,
    /// <summary>IdxMenu.TaskbarTap.dll is not next to IDX-Menu.exe.</summary>
    Missing,
    Loading,
    Active,
    Failed,
}

/// <summary>
/// Loads IdxMenu.TaskbarTap.dll into explorer.exe with the documented XAML diagnostics entry point
/// (InitializeXamlDiagnosticsEx) and controls it through a message-only window. The DLL is copied to
/// %LocalAppData%\IDX-Menu\helper first so that updating IDX-Menu never fights a file locked by Explorer.
/// </summary>
internal sealed class ExplorerTap
{
    public const string DllName = "IdxMenu.TaskbarTap.dll";
    private const string WindowClass = "IdxMenu.TaskbarTap.1";
    private const uint WM_TAP_APPLY = WM_APP + 1;
    private const uint WM_TAP_OWNER = WM_APP + 2;
    private const int ERROR_NOT_FOUND_HR = unchecked((int)0x80070490);
    private static readonly Guid Clsid = new("E3B2A7C4-6F1D-4C8B-9A35-2D7F0B6C1E94");

    public const int ClearFill = 1;
    public const int HideStroke = 2;
    /// <summary>The IDX bar hid the Explorer taskbar: the helper shows it again if IDX-Menu dies.</summary>
    public const int HideTaskbar = 4;

    private readonly Dispatcher _dispatcher;
    private readonly string _sourceDll;
    private readonly string _cacheDirectory;
    private IntPtr _window;
    private int _sentFlags = -1;
    private int _wantedFlags;
    private int _restoreState;
    private int _sentRestoreState = -1;
    private bool _loading;
    private uint _failedForExplorer;

    /// <param name="sourceDll">Path of the x64 helper; on ARM64 Windows the ".arm64.dll" next to it is used.</param>
    public ExplorerTap(Dispatcher dispatcher, string sourceDll, string cacheDirectory)
    {
        _dispatcher = dispatcher;
        _sourceDll = ForExplorerArchitecture(sourceDll);
        _cacheDirectory = cacheDirectory;
    }

    public TaskbarHelperState State { get; private set; } = TaskbarHelperState.Off;
    public int LastError { get; private set; }
    public event EventHandler? StateChanged;

    /// <summary>Windows 11 22H2 (build 22621) and newer draw the taskbar background in XAML.</summary>
    public static bool IsRequired => Environment.OSVersion.Version.Build >= 22621;

    /// <summary>Sets the wanted flags (0 = original look). Loads the helper on first use.</summary>
    /// <param name="restoreState">App bar state (ABS_*) of the Explorer taskbar to restore after <see cref="HideTaskbar"/>.</param>
    public void Apply(int flags, int restoreState = 0)
    {
        _wantedFlags = flags;
        _restoreState = restoreState;
        var window = FindHelperWindow();
        if (window != IntPtr.Zero)
        {
            if (window != _window)
            {
                _window = window;
                _sentFlags = -1;
                PostMessage(window, WM_TAP_OWNER, (IntPtr)Environment.ProcessId, IntPtr.Zero);
                SetState(TaskbarHelperState.Active);
            }
            if (_sentFlags != flags || _sentRestoreState != restoreState)
            {
                PostMessage(window, WM_TAP_APPLY, (IntPtr)flags, (IntPtr)restoreState);
                _sentFlags = flags;
                _sentRestoreState = restoreState;
            }
            return;
        }

        _window = IntPtr.Zero;
        _sentFlags = -1;
        if (flags == 0)
        {
            // Nothing loaded means Explorer already shows its own background.
            if (State == TaskbarHelperState.Active) SetState(TaskbarHelperState.Off);
            return;
        }
        Load();
    }

    /// <summary>Called after Explorer restarted: the old helper is gone with the old process.</summary>
    public void Reset()
    {
        _window = IntPtr.Zero;
        _sentFlags = -1;
        _failedForExplorer = 0;
        if (State is TaskbarHelperState.Active or TaskbarHelperState.Failed) SetState(TaskbarHelperState.Off);
    }

    private void Load()
    {
        if (_loading) return;
        if (!File.Exists(_sourceDll))
        {
            SetState(TaskbarHelperState.Missing);
            return;
        }

        var explorer = ExplorerProcessId();
        if (explorer == 0 || explorer == _failedForExplorer) return; // do not retry endlessly for the same Explorer

        _loading = true;
        SetState(TaskbarHelperState.Loading);
        Task.Run(() => Inject(explorer)).ContinueWith(t =>
        {
            _dispatcher.BeginInvoke(() =>
            {
                _loading = false;
                if (t.Exception is { } failed) ErrorSink.Log(failed.GetBaseException());
                LastError = t.IsCompletedSuccessfully ? t.Result : -1;
                if (LastError == 0 && FindHelperWindow() != IntPtr.Zero)
                {
                    Apply(_wantedFlags, _restoreState);
                }
                else
                {
                    _failedForExplorer = explorer;
                    SetState(TaskbarHelperState.Failed);
                }
            });
        }, TaskScheduler.Default);
    }

    /// <summary>Runs on a worker thread. Returns an HRESULT.</summary>
    private int Inject(uint explorerPid)
    {
        try
        {
            var dll = CopyToCache();
            int hr = 0;
            for (var attempt = 0; attempt < 10; attempt++)
            {
                hr = InitializeXamlDiagnosticsEx("VisualDiagConnection1", explorerPid, string.Empty, dll, Clsid,
                    Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (hr != ERROR_NOT_FOUND_HR) break; // "element not found": the taskbar XAML is not up yet
                Thread.Sleep(500);
            }
            if (hr < 0) return hr;

            // The helper creates its control window when it receives the visual tree.
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 5000)
            {
                if (FindHelperWindow() != IntPtr.Zero) return 0;
                Thread.Sleep(100);
            }
            return unchecked((int)0x800705B4); // HRESULT_FROM_WIN32(ERROR_TIMEOUT)
        }
        catch (Exception ex)
        {
            // Any failure here only means "no helper": the taskbar keeps its Windows background.
            Debug.WriteLine($"Taskbar helper: {ex.Message}");
            return ex.HResult == 0 ? -1 : ex.HResult;
        }
    }

    /// <summary>
    /// IDX-Menu is x64 and runs emulated on ARM64 Windows, but explorer.exe is native there and can only load
    /// an ARM64 helper. The package therefore carries IdxMenu.TaskbarTap.arm64.dll as well.
    /// </summary>
    internal static string ForExplorerArchitecture(string x64Dll)
    {
        if (!IsArm64Windows()) return x64Dll;
        return Path.Combine(Path.GetDirectoryName(x64Dll) ?? string.Empty,
            Path.GetFileNameWithoutExtension(x64Dll) + ".arm64.dll");
    }

    private static bool IsArm64Windows()
    {
        try
        {
            return IsWow64Process2(GetCurrentProcess(), out _, out var native) && native == IMAGE_FILE_MACHINE_ARM64;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    private string CopyToCache()
    {
        var source = new FileInfo(_sourceDll);
        var version = FileVersionInfo.GetVersionInfo(source.FullName).FileVersion;
        var folder = Path.Combine(_cacheDirectory, $"{source.Length:x}-{source.LastWriteTimeUtc.Ticks:x}{(string.IsNullOrEmpty(version) ? "" : "-" + version)}");
        var target = Path.Combine(folder, DllName);
        if (!File.Exists(target))
        {
            Directory.CreateDirectory(folder);
            var temp = target + ".tmp";
            File.Copy(source.FullName, temp, true);
            File.Move(temp, target, true);
        }
        return target;
    }

    private static uint ExplorerProcessId()
    {
        var tray = WindowInfo.FindExplorerTray();
        return tray == IntPtr.Zero ? 0 : WindowInfo.ProcessId(tray);
    }

    private static IntPtr FindHelperWindow()
    {
        var explorer = ExplorerProcessId();
        if (explorer == 0) return IntPtr.Zero;
        var window = IntPtr.Zero;
        while ((window = FindWindowEx(HWND_MESSAGE, window, WindowClass, null)) != IntPtr.Zero)
        {
            if (WindowInfo.ProcessId(window) == explorer) return window;
        }
        return IntPtr.Zero;
    }

    private void SetState(TaskbarHelperState state)
    {
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
