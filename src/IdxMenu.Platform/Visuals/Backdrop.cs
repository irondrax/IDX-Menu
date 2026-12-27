using System.Runtime.InteropServices;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Visuals;

/// <summary>
/// Applies Windows 11 window materials (Acrylic, Mica), classic blur, dark title mode and rounded corners
/// to a window handle. The WPF side must render a transparent background for the material to show.
/// </summary>
public static class Backdrop
{
    /// <summary>True on Windows 11 22H2 (build 22621) and newer, where DWMWA_SYSTEMBACKDROP_TYPE exists.</summary>
    public static bool SupportsSystemBackdrop => Environment.OSVersion.Version.Build >= 22621;

    public static void Apply(IntPtr hwnd, BackdropKind kind, bool dark, double cornerRadius, uint? borderColorRgb)
    {
        if (hwnd == IntPtr.Zero) return;

        var darkValue = dark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkValue, sizeof(int));

        var corner = cornerRadius <= 0.5 ? DWMWCP_DONOTROUND : cornerRadius <= 5 ? DWMWCP_ROUNDSMALL : DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

        // DWM border color is COLORREF (0x00BBGGRR).
        var border = borderColorRgb is { } rgb
            ? ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF)
            : DWMWA_COLOR_NONE;
        DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(uint));

        if (kind is BackdropKind.Acrylic or BackdropKind.Mica && !SupportsSystemBackdrop)
            kind = BackdropKind.Blur; // Windows 11 21H2: fall back to the classic blur

        switch (kind)
        {
            case BackdropKind.Acrylic:
            case BackdropKind.Mica:
                SetAccent(hwnd, AccentState.ACCENT_DISABLED, 0);
                ExtendFrame(hwnd, true);
                var type = kind == BackdropKind.Mica ? DWMSBT_MAINWINDOW : DWMSBT_TRANSIENTWINDOW;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref type, sizeof(int));
                break;

            case BackdropKind.Transparent:
                SetSystemBackdropNone(hwnd);
                ExtendFrame(hwnd, false);
                SetAccent(hwnd, AccentState.ACCENT_ENABLE_TRANSPARENTGRADIENT, 0);
                break;

            case BackdropKind.Blur:
            case BackdropKind.Glass:
                // Glass = plain gaussian blur; tint, edges and sheen are drawn by the WPF content.
                SetSystemBackdropNone(hwnd);
                ExtendFrame(hwnd, false);
                SetAccent(hwnd, AccentState.ACCENT_ENABLE_BLURBEHIND, 0, useColor: kind == BackdropKind.Glass); // see ApplyLook
                break;

            default:
                SetSystemBackdropNone(hwnd);
                ExtendFrame(hwnd, false);
                SetAccent(hwnd, AccentState.ACCENT_DISABLED, 0);
                break;
        }
    }

    /// <summary>Color of the title bar; Windows makes it black above a solid dark window otherwise.</summary>
    public static void SetCaptionColor(IntPtr hwnd, byte r, byte g, byte b)
    {
        var color = (uint)(b << 16 | g << 8 | r);
        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref color, sizeof(uint));
    }

    private static void SetSystemBackdropNone(IntPtr hwnd)
    {
        if (!SupportsSystemBackdrop) return;
        var none = DWMSBT_NONE;
        DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
    }

    private static void ExtendFrame(IntPtr hwnd, bool extend)
    {
        var margins = extend
            ? new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 }
            : new MARGINS();
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    /// <summary>Sets the (undocumented) accent policy, also used for the taskbar in milestone 2.</summary>
    internal static void SetAccent(IntPtr hwnd, AccentState state, uint abgrColor, bool useColor = true)
    {
        var accent = new AccentPolicy { AccentState = state, AccentFlags = state == AccentState.ACCENT_DISABLED || !useColor ? 0u : 2u, GradientColor = abgrColor };
        var size = Marshal.SizeOf<AccentPolicy>();
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, ptr, false);
            var data = new WindowCompositionAttributeData { Attribute = WCA_ACCENT_POLICY, Data = ptr, SizeOfData = size };
            SetWindowCompositionAttribute(hwnd, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    /// <summary>
    /// Applies a taskbar look (clear / blur / acrylic / opaque with tint) to one of IDX-Menu's own windows – used by
    /// the IDX bar for the "appearance by situation" rules.
    /// </summary>
    public static void ApplyLook(IntPtr hwnd, Core.Taskbar.TaskbarLook look)
    {
        if (hwnd == IntPtr.Zero) return;
        SetSystemBackdropNone(hwnd);
        ExtendFrame(hwnd, false);
        var state = look.Effect switch
        {
            TaskbarEffect.Clear => AccentState.ACCENT_ENABLE_TRANSPARENTGRADIENT,
            TaskbarEffect.Opaque => AccentState.ACCENT_ENABLE_GRADIENT,
            TaskbarEffect.Blur => AccentState.ACCENT_ENABLE_BLURBEHIND,
            TaskbarEffect.Acrylic => AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
            _ => AccentState.ACCENT_DISABLED,
        };
        // Blur without a tint must not use the accent color at all: a transparent black one still darkens it.
        SetAccent(hwnd, state, look.AccentColor, useColor: look.Effect != TaskbarEffect.Blur || look.A > 0);
    }

    /// <summary>Makes a window click-through-safe for focus: it never takes activation (bars, previews).</summary>
    public static void MakeNoActivate(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style | WS_EX_NOACTIVATE));
    }

    /// <summary>The mouse, also while it drags something, reaches what lies below the window. It has to be a layered one.</summary>
    public static void MakeMouseTransparent(IntPtr hwnd)
    {
        const long transparent = 0x20;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() | transparent));
    }

    /// <summary>Hides a window from Alt+Tab and the taskbar; it also stays while another one is shown (see <see cref="WindowPeek"/>).</summary>
    public static void MakeToolWindow(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        style = (style | WS_EX_TOOLWINDOW) & ~(long)WS_EX_APPWINDOW;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
        WindowPeek.Exclude(hwnd);
    }
}
