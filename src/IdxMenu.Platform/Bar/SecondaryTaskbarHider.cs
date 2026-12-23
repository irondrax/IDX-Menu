using IdxMenu.Platform.Taskbar;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// Keeps the Windows taskbars of the additional monitors hidden. ManagedShell hides them when the bar starts, but
/// Explorer shows them again when the space at the screen edge changes (e.g. another bar height): they then lay
/// behind the IDX bar and shone through. Create and use on a thread with a message loop.
/// </summary>
internal sealed class SecondaryTaskbarHider
{
    private const string TaskbarClass = "Shell_SecondaryTrayWnd";

    private readonly WinEventProc _callback;
    private IntPtr _hook;

    public SecondaryTaskbarHider() => _callback = OnShown;

    public void Start()
    {
        if (_hook == IntPtr.Zero)
            _hook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        var window = IntPtr.Zero;
        while ((window = FindWindowEx(IntPtr.Zero, window, TaskbarClass, null)) != IntPtr.Zero) Hide(window);
    }

    public void Stop()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }

    private void OnShown(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        // Events queued before Stop may still arrive after it.
        if (_hook == IntPtr.Zero || hwnd == IntPtr.Zero || idObject != OBJID_WINDOW || idChild != CHILDID_SELF) return;
        if (WindowInfo.ClassName(hwnd) == TaskbarClass) Hide(hwnd);
    }

    private static void Hide(IntPtr window)
    {
        if (IsWindowVisible(window)) ShowWindow(window, SW_HIDE);
    }
}
