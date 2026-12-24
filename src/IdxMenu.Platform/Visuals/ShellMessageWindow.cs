using System.Windows.Interop;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Visuals;

/// <summary>
/// Hidden top-level window that receives shell broadcasts (theme/settings changes, display changes,
/// Explorer restarts) and the tray icon callbacks. A message-only window would not get broadcasts.
/// Must be created on the UI thread.
/// </summary>
public sealed class ShellMessageWindow : IDisposable
{
    public const int WM_TRAYICON = 0x8000 + 0x42; // WM_APP + n
    private const int WM_SETTINGCHANGE = 0x001A;
    private const int WM_TIMECHANGE = 0x001E;
    private const int WM_DISPLAYCHANGE = 0x007E;
    private const int WM_DPICHANGED = 0x02E0;
    private const int WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320;
    private const int WM_THEMECHANGED = 0x031A;

    private readonly HwndSource _source;
    private readonly uint _taskbarCreated;

    public ShellMessageWindow()
    {
        var parameters = new HwndSourceParameters("IDX-Menu.ShellMessageWindow")
        {
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP, never shown
            ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        _taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
    }

    public IntPtr Handle => _source.Handle;

    /// <summary>Theme, accent color or other user settings changed (argument: the setting area, may be null).</summary>
    public event EventHandler<string?>? SettingsChanged;

    /// <summary>
    /// A taskbar or app bar took or freed screen space. Kept apart from <see cref="SettingsChanged"/>: it says nothing
    /// about the theme, and the IDX bar causes it itself.
    /// </summary>
    public event EventHandler? WorkAreaChanged;

    /// <summary>The clock was set or the time zone changed.</summary>
    public event EventHandler? TimeChanged;

    /// <summary>Monitors, resolution or DPI changed.</summary>
    public event EventHandler? DisplayChanged;

    /// <summary>Explorer (re)started; tray icons must be re-added and the taskbar re-inspected.</summary>
    public event EventHandler? TaskbarCreated;

    /// <summary>Tray icon callback (lParam low word = mouse/notification message).</summary>
    public event EventHandler<int>? TrayMessage;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_SETTINGCHANGE when wParam.ToInt64() == NativeMethods.SPI_SETWORKAREA:
                WorkAreaChanged?.Invoke(this, EventArgs.Empty);
                break;
            case WM_SETTINGCHANGE:
                string? area = null;
                if (lParam != IntPtr.Zero)
                {
                    try { area = System.Runtime.InteropServices.Marshal.PtrToStringUni(lParam); }
                    catch (AccessViolationException) { }
                }
                SettingsChanged?.Invoke(this, area);
                break;
            case WM_DWMCOLORIZATIONCOLORCHANGED:
            case WM_THEMECHANGED:
                SettingsChanged?.Invoke(this, "ImmersiveColorSet");
                break;
            case WM_TIMECHANGE:
                TimeChanged?.Invoke(this, EventArgs.Empty);
                break;
            case WM_DISPLAYCHANGE:
            case WM_DPICHANGED:
                DisplayChanged?.Invoke(this, EventArgs.Empty);
                break;
            case WM_TRAYICON:
                TrayMessage?.Invoke(this, (int)((long)lParam & 0xFFFF));
                handled = true;
                break;
            default:
                if (_taskbarCreated != 0 && msg == (int)_taskbarCreated)
                    TaskbarCreated?.Invoke(this, EventArgs.Empty);
                break;
        }
        return IntPtr.Zero;
    }

    public void Dispose() => _source.Dispose();
}
