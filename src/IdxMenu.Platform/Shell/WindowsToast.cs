using IdxMenu.Platform.Interop;
using Microsoft.Win32;

namespace IdxMenu.Platform.Shell;

/// <summary>Shows a notification of Windows in the name of IDX-Menu.</summary>
public static unsafe class WindowsToast
{
    public const string AppId = "IDX-Menu.Calendar";
    private static readonly Guid ManagerId = new("50AC103F-D235-4598-BBEF-98FE4D1A3AD4");
    private static readonly Guid FactoryId = new("04124B20-82C6-4229-B109-FD9ED4662B53");
    private static readonly Guid XmlIoId = new("6CD0E74E-EE65-4489-9EBF-CA43E87BA637");
    private static readonly Guid XmlDocumentId = new("F7F3A506-1E87-42D6-BCFB-B8C809FA5494");

    /// <summary>Name and icon that Windows shows for our notifications; a program without installer has to say so itself.</summary>
    public static void Register(string name, string iconPath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId);
            key.SetValue("DisplayName", name);
            if (File.Exists(iconPath)) key.SetValue("IconUri", iconPath);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            // Without it Windows shows the id instead of the name.
        }
    }

    /// <summary>False when Windows refused the notification.</summary>
    public static bool Show(string xml)
    {
        IntPtr document = default, io = default, typed = default, factory = default, toast = default, manager = default, notifier = default;
        try
        {
            document = WinRt.Create("Windows.Data.Xml.Dom.XmlDocument");
            io = WinRt.Query(document, XmlIoId);
            typed = WinRt.Query(document, XmlDocumentId);
            if (io == default || typed == default) return false;
            var text = WinRt.Text(xml);
            var loaded = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)WinRt.Slot(io, 6))(io, text);
            WinRt.Free(text);
            if (loaded < 0) return false;

            factory = WinRt.Factory("Windows.UI.Notifications.ToastNotification", FactoryId);
            if (factory == default
                || ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)WinRt.Slot(factory, 6))(factory, typed, &toast) < 0) return false;

            manager = WinRt.Factory("Windows.UI.Notifications.ToastNotificationManager", ManagerId);
            if (manager == default) return false;
            var id = WinRt.Text(AppId);
            var created = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)WinRt.Slot(manager, 7))(manager, id, &notifier);
            WinRt.Free(id);
            return created >= 0 && ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)WinRt.Slot(notifier, 6))(notifier, toast) >= 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
        finally
        {
            WinRt.Release(notifier, manager, toast, factory, typed, io, document);
        }
    }
}
