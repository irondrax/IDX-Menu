using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Shell;

/// <summary>One notification in the notification centre of Windows.</summary>
/// <param name="AppId">AppUserModelId, to show the icon and to open the app.</param>
public sealed record WindowsNotification(uint Id, string AppId, string AppName, string Title, string Text, DateTime Time);

/// <summary>
/// Reads and removes the notifications of Windows (UserNotificationListener). Windows asks nobody for a desktop app,
/// but the user can forbid it in the privacy settings. Everything here waits, so not on the UI thread.
/// </summary>
public static unsafe class WindowsNotifications
{
    private static readonly Guid StaticsId = new("FF6123CF-4386-4AA3-B73D-B804E5B63B23");
    private const int Allowed = 1, Toasts = 1;

    /// <summary>Newest first; null when Windows does not let us read them.</summary>
    public static IReadOnlyList<WindowsNotification>? Read()
    {
        IntPtr listener = default, operation = default, list = default;
        try
        {
            listener = Listener();
            int access;
            if (listener == default
                || ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)WinRt.Slot(listener, 7))(listener, &access) < 0
                || access != Allowed) return null;
            if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)WinRt.Slot(listener, 10))(listener, Toasts, &operation) < 0
                || !WinRt.Wait(operation)) return null;
            list = WinRt.Get(operation, 8);
            if (list == default) return null;
            var result = new List<WindowsNotification>();
            foreach (var item in WinRt.Items(list))
            {
                if (ReadOne(item) is { } notification) result.Add(notification);
                WinRt.Release(item);
            }
            return result.OrderByDescending(n => n.Time).ThenByDescending(n => n.Id).ToList();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
        finally
        {
            WinRt.Release(list, operation, listener);
        }
    }

    public static void Remove(uint id)
    {
        var listener = Listener();
        if (listener == default) return;
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)WinRt.Slot(listener, 13))(listener, id);
        WinRt.Release(listener);
    }

    private static IntPtr Listener()
    {
        var factory = WinRt.Factory("Windows.UI.Notifications.Management.UserNotificationListener", StaticsId);
        var listener = WinRt.Get(factory, 6);
        WinRt.Release(factory);
        return listener;
    }

    private static WindowsNotification? ReadOne(IntPtr item)
    {
        uint id;
        long time;
        if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)WinRt.Slot(item, 8))(item, &id) < 0) return null;
        if (((delegate* unmanaged[Stdcall]<IntPtr, long*, int>)WinRt.Slot(item, 9))(item, &time) < 0) return null;

        var app = WinRt.Get(item, 7);
        var display = WinRt.Get(app, 8);
        var appId = app == default ? null : WinRt.GetText(app, 7);
        var appName = display == default ? null : WinRt.GetText(display, 6);
        WinRt.Release(display, app);

        var texts = new List<string>();
        var notification = WinRt.Get(item, 6);
        var visual = WinRt.Get(notification, 8);
        if (visual != default)
        {
            var name = WinRt.Text("ToastGeneric");
            IntPtr binding = default;
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)WinRt.Slot(visual, 9))(visual, name, &binding);
            WinRt.Free(name);
            var elements = WinRt.Get(binding, 11);
            foreach (var element in WinRt.Items(elements))
            {
                if (WinRt.GetText(element, 6) is { } text && !string.IsNullOrWhiteSpace(text)) texts.Add(text.Trim());
                WinRt.Release(element);
            }
            WinRt.Release(elements, binding);
        }
        WinRt.Release(visual, notification);
        if (texts.Count == 0) return null;
        return new WindowsNotification(id, appId ?? string.Empty, appName ?? string.Empty, texts[0],
            string.Join("\n", texts.Skip(1)), DateTime.FromFileTime(time));
    }
}
