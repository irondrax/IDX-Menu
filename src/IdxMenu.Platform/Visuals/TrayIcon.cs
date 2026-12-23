using System.Runtime.InteropServices;
using System.Windows.Threading;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Visuals;

/// <summary>A tray menu entry. Null entries in the list are rendered as separators.</summary>
public sealed record TrayMenuItem(string Text, Action Execute, bool IsChecked = false, bool IsDefault = false, bool IsEnabled = true);

/// <summary>
/// Notification area icon with a native context menu (lightweight, no WinForms).
/// Native menus also get the Windows 11 look (rounded, dark mode) for free.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly ShellMessageWindow _window;
    private readonly string _iconPath;
    private readonly Func<IReadOnlyList<TrayMenuItem?>> _menuFactory;
    private IntPtr _hicon;
    private bool _added;
    private string _tooltip;

    public TrayIcon(ShellMessageWindow window, string iconPath, string tooltip, Func<IReadOnlyList<TrayMenuItem?>> menuFactory)
    {
        _window = window;
        _iconPath = iconPath;
        _tooltip = tooltip;
        _menuFactory = menuFactory;
        _window.TrayMessage += OnTrayMessage;
        _window.TaskbarCreated += (_, _) => { _added = false; Show(); };
    }

    /// <summary>Left click / keyboard selection.</summary>
    public event EventHandler? Activated;

    public void Show()
    {
        if (_hicon == IntPtr.Zero)
        {
            var size = GetSystemMetrics(SM_CXSMICON);
            _hicon = LoadImage(IntPtr.Zero, _iconPath, IMAGE_ICON, size, size, LR_LOADFROMFILE);
        }
        var data = CreateData();
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP;
        if (_added)
        {
            Shell_NotifyIcon(NIM_MODIFY, ref data);
            return;
        }
        _added = Shell_NotifyIcon(NIM_ADD, ref data);
        if (_added)
        {
            data.uVersion = NOTIFYICON_VERSION_4;
            Shell_NotifyIcon(NIM_SETVERSION, ref data);
        }
    }

    public void SetTooltip(string tooltip)
    {
        _tooltip = tooltip;
        if (_added) Show();
    }

    private NOTIFYICONDATA CreateData() => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _window.Handle,
        uID = 1,
        uCallbackMessage = ShellMessageWindow.WM_TRAYICON,
        hIcon = _hicon,
        szTip = _tooltip.Length > 127 ? _tooltip[..127] : _tooltip,
        szInfo = string.Empty,
        szInfoTitle = string.Empty,
    };

    private void OnTrayMessage(object? sender, int message)
    {
        switch (message)
        {
            case NIN_SELECT:
            case NIN_KEYSELECT:
                Later(() => Activated?.Invoke(this, EventArgs.Empty));
                break;
            case WM_CONTEXTMENU:
                Later(ShowMenu);
                break;
        }
    }

    /// <summary>
    /// With the IDX bar this message arrives in the middle of a mouse event of the bar's own popup. A menu or window
    /// opened right there left the mouse captured by the closed popup, and clicks in the new window did nothing.
    /// </summary>
    private static void Later(Action action) => Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Input, action);

    private void ShowMenu()
    {
        var items = _menuFactory();
        var menu = CreatePopupMenu();
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item is null)
                {
                    AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                    continue;
                }
                var flags = MF_STRING | (item.IsChecked ? MF_CHECKED : 0) | (item.IsEnabled ? 0 : MF_GRAYED);
                AppendMenu(menu, flags, (UIntPtr)(uint)(i + 1), item.Text);
                if (item.IsDefault) SetMenuDefaultItem(menu, (uint)(i + 1), 0);
            }

            GetCursorPos(out var pt);
            // Required so the menu closes when clicking elsewhere (documented TrackPopupMenu quirk).
            SetForegroundWindow(_window.Handle);
            var command = TrackPopupMenuEx(menu, TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY, pt.X, pt.Y, _window.Handle, IntPtr.Zero);
            if (command > 0 && command <= items.Count) items[command - 1]?.Execute();
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = CreateData();
            Shell_NotifyIcon(NIM_DELETE, ref data);
            _added = false;
        }
        if (_hicon != IntPtr.Zero)
        {
            DestroyIcon(_hicon);
            _hicon = IntPtr.Zero;
        }
    }
}
