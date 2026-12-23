using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace IdxMenu.Platform.Visuals;

/// <summary>
/// Tells when to redraw glass after the desktop background changed. Windows keeps showing the blurred old picture
/// behind a window until that window moves. Most changes send no message at all, but every one is written to the
/// registry shortly before the new picture is drawn, so <see cref="Refresh"/> is raised repeatedly from then on.
/// </summary>
public sealed class WallpaperWatcher : IDisposable
{
    private static readonly string[] Keys = [@"Control Panel\Desktop", @"Control Panel\Colors"];

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _since = new();
    private readonly List<(IntPtr Key, AutoResetEvent Signal, RegisteredWaitHandle Wait)> _watched = [];
    private bool _disposed;

    public WallpaperWatcher(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _timer = new DispatcherTimer(DispatcherPriority.Render, dispatcher);
        _timer.Tick += (_, _) => Tick();
        foreach (var name in Keys) Watch(name);
    }

    /// <summary>The picture behind the windows may just have changed. Raised on the dispatcher.</summary>
    public event EventHandler? Refresh;

    /// <summary>Time until the next refresh; null = done. Dense while the picture appears, then sparse for slow or fading ones.</summary>
    public static TimeSpan? NextAfter(TimeSpan sinceChange) => sinceChange.TotalMilliseconds switch
    {
        < 1000 => TimeSpan.FromMilliseconds(40),
        < 3000 => TimeSpan.FromMilliseconds(200),
        _ => null,
    };

    private void Watch(string name)
    {
        if (RegOpenKeyEx(HKEY_CURRENT_USER, name, 0, KEY_NOTIFY, out var key) != 0) return;
        var signal = new AutoResetEvent(false);
        if (!Arm(key, signal))
        {
            RegCloseKey(key);
            signal.Dispose();
            return;
        }
        var wait = ThreadPool.RegisterWaitForSingleObject(signal,
            (_, _) => _dispatcher.BeginInvoke(DispatcherPriority.Render, () => OnChanged(key, signal)), null, Timeout.Infinite, executeOnlyOnce: false);
        _watched.Add((key, signal, wait));
    }

    private static bool Arm(IntPtr key, AutoResetEvent signal) =>
        RegNotifyChangeKeyValue(key, false, REG_NOTIFY_CHANGE_LAST_SET | REG_NOTIFY_THREAD_AGNOSTIC, signal.SafeWaitHandle, true) == 0;

    private void OnChanged(IntPtr key, AutoResetEvent signal)
    {
        if (_disposed) return;
        Arm(key, signal); // one notification per call
        _since.Restart();
        Tick();
    }

    private void Tick()
    {
        _timer.Stop();
        if (_disposed) return;
        Refresh?.Invoke(this, EventArgs.Empty);
        if (NextAfter(_since.Elapsed) is not { } next) return;
        _timer.Interval = next;
        _timer.Start();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        foreach (var (key, signal, wait) in _watched)
        {
            wait.Unregister(null);
            RegCloseKey(key);
            signal.Dispose();
        }
        _watched.Clear();
    }

    private static readonly IntPtr HKEY_CURRENT_USER = new(unchecked((int)0x80000001));
    private const uint KEY_NOTIFY = 0x0010, REG_NOTIFY_CHANGE_LAST_SET = 4, REG_NOTIFY_THREAD_AGNOSTIC = 0x10000000;

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegOpenKeyExW")]
    private static extern int RegOpenKeyEx(IntPtr key, string name, uint options, uint access, out IntPtr result);

    [DllImport("advapi32.dll")]
    private static extern int RegNotifyChangeKeyValue(IntPtr key, [MarshalAs(UnmanagedType.Bool)] bool subtree, uint filter,
        Microsoft.Win32.SafeHandles.SafeWaitHandle signal, [MarshalAs(UnmanagedType.Bool)] bool asynchronous);

    [DllImport("advapi32.dll")]
    private static extern int RegCloseKey(IntPtr key);
}
