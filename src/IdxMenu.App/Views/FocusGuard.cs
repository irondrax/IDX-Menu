using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

/// <summary>
/// Tells when a window that closes itself on a click elsewhere lost the focus. <see cref="Window.Deactivated"/> alone
/// is not reliable: while the window opens, Windows passes the activation back and forth, and now and then the real
/// loss is not reported.
/// </summary>
internal sealed class FocusGuard
{
    private readonly Window _window;
    private readonly Action _lost;
    private readonly DispatcherTimer _check;
    private bool _opening;
    private bool _hadFocus;
    private IntPtr? _openedOver; // the active window, when Windows did not let this one become it

    public FocusGuard(Window window, Action lost)
    {
        _window = window;
        _lost = lost;
        _check = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(100) };
        _check.Tick += (_, _) => Check();
        window.Deactivated += (_, _) =>
        {
            // When it is a false alarm, Check notices the real one.
            if (!_opening && !WindowActivator.IsForeground(Handle)) _lost();
        };
    }

    private IntPtr Handle => new WindowInteropHelper(_window).Handle;

    /// <summary>Shows the window with <paramref name="show"/>, gives it the focus and starts watching.</summary>
    public void Open(Action show)
    {
        _opening = true;
        try
        {
            show();
            WindowActivator.Activate(Handle);
            _window.Activate();
        }
        finally
        {
            _opening = false;
        }
        _hadFocus = WindowActivator.IsForeground(Handle);
        _openedOver = null;
        _check.Start();
    }

    public void Stop() => _check.Stop();

    private void Check()
    {
        if (!_window.IsVisible) _check.Stop();
        else if (WindowActivator.IsForeground(Handle)) _hadFocus = true;
        else if (_hadFocus) _lost();
        else if (_openedOver is null)
        {
            // Did not get the focus when it opened: one more try, then leave the others alone.
            WindowActivator.Activate(Handle);
            _openedOver = WindowActivator.Foreground;
        }
        else if (WindowActivator.Foreground != _openedOver) _lost();
    }
}
