using System.Runtime.InteropServices;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Visuals;

/// <summary>
/// Shows a window at its place on the desktop for a moment, even a minimized or covered one, while all others turn to
/// glass: what the Windows taskbar does when the pointer rests on a preview. Nothing about the windows changes.
/// </summary>
public static class WindowPeek
{
    private const int FromThumbnail = 3;
    private const int ExcludedFromPeek = 12; // DWMWA_EXCLUDED_FROM_PEEK

    private static IntPtr s_shown;

    public static bool IsOn => s_shown != IntPtr.Zero;

    /// <param name="window">The window to show; instead of another one that is shown.</param>
    /// <param name="preview">Stays above it.</param>
    public static void Show(IntPtr window, IntPtr preview)
    {
        if (window == s_shown) return;
        if (Activate(true, window, preview)) s_shown = window;
        else Hide();
    }

    public static void Hide()
    {
        if (s_shown == IntPtr.Zero) return;
        Activate(false, s_shown, IntPtr.Zero);
        s_shown = IntPtr.Zero;
    }

    /// <summary>The window stays as it is while another one is shown.</summary>
    public static void Exclude(IntPtr hwnd)
    {
        var on = 1;
        NativeMethods.DwmSetWindowAttribute(hwnd, ExcludedFromPeek, ref on, sizeof(int));
    }

    private static bool Activate(bool on, IntPtr window, IntPtr preview)
    {
        // Not documented, but the same since Windows 8.1.
        try { return DwmpActivateLivePreview(on, window, preview, FromThumbnail, IntPtr.Zero) >= 0; }
        catch (EntryPointNotFoundException) { return false; }
    }

    [DllImport("dwmapi.dll", EntryPoint = "#113")]
    private static extern int DwmpActivateLivePreview([MarshalAs(UnmanagedType.Bool)] bool on, IntPtr window, IntPtr topmost, int trigger, IntPtr reserved);
}
