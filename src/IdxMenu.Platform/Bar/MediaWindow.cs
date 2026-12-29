using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Bar;

/// <summary>
/// The media buttons of a window. Windows hands those of the taskbar only to its own one, so a player that wants them
/// here leaves its state in a window property; a click is the message Windows would send.
/// </summary>
public static class MediaWindow
{
    private const string Property = "MediaTaskbarState";
    private const uint WM_COMMAND = 0x0111;
    private const int THBN_CLICKED = 0x1800;

    public static PlayerState? StateOf(long window) => PlayerState.From(NativeMethods.GetProp((IntPtr)window, Property).ToInt64());

    /// <summary>Only for a window that offers this right now.</summary>
    public static void Send(long window, MediaCommand command)
    {
        if (StateOf(window)?.Can(command) == true)
            NativeMethods.PostMessage((IntPtr)window, WM_COMMAND, (THBN_CLICKED << 16) | (int)command, IntPtr.Zero);
    }
}
