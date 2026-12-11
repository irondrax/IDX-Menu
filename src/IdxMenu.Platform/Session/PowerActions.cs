using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Shell;

namespace IdxMenu.Platform.Session;

public enum PowerAction { Lock, SignOut, Sleep, Hibernate, Restart, ShutDown }

/// <summary>Session and power actions, same as in the original start menu.</summary>
public static class PowerActions
{
    public static bool IsHibernateAvailable
    {
        get
        {
            try { return NativeMethods.IsPwrHibernateAllowed(); }
            catch (EntryPointNotFoundException) { return false; }
        }
    }

    public static void Execute(PowerAction action)
    {
        switch (action)
        {
            case PowerAction.Lock:
                NativeMethods.LockWorkStation();
                break;
            case PowerAction.SignOut:
                NativeMethods.ExitWindowsEx(NativeMethods.EWX_LOGOFF, 0);
                break;
            case PowerAction.Sleep:
                NativeMethods.SetSuspendState(false, false, false);
                break;
            case PowerAction.Hibernate:
                NativeMethods.SetSuspendState(true, false, false);
                break;
            case PowerAction.Restart:
                // shutdown.exe handles the shutdown privilege for us.
                Launcher.Launch("shutdown.exe", "/r /t 0");
                break;
            case PowerAction.ShutDown:
                // /hybrid keeps "Fast startup" behaviour identical to the original start menu.
                Launcher.Launch("shutdown.exe", "/s /hybrid /t 0");
                break;
        }
    }

    public static string Glyph(PowerAction action) => action switch
    {
        PowerAction.Lock => "",
        PowerAction.SignOut => "",
        PowerAction.Sleep => "",
        PowerAction.Hibernate => "",
        PowerAction.Restart => "",
        PowerAction.ShutDown => "",
        _ => "",
    };
}
