using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Bar;

/// <summary>A live DWM preview of a window, drawn into another (top-level) window.</summary>
public sealed class WindowThumbnail : IDisposable
{
    private IntPtr _thumb;

    private WindowThumbnail(IntPtr thumb) => _thumb = thumb;

    /// <summary>Registers a thumbnail of <paramref name="source"/> inside <paramref name="destination"/>; null on failure.</summary>
    public static WindowThumbnail? Create(IntPtr destination, IntPtr source)
    {
        if (destination == IntPtr.Zero || source == IntPtr.Zero) return null;
        return DwmRegisterThumbnail(destination, source, out var thumb) == 0 && thumb != IntPtr.Zero ? new WindowThumbnail(thumb) : null;
    }

    /// <summary>Size of the source window in physical pixels.</summary>
    public (int Width, int Height) SourceSize =>
        _thumb != IntPtr.Zero && DwmQueryThumbnailSourceSize(_thumb, out var size) == 0 ? (size.cx, size.cy) : (0, 0);

    /// <summary>
    /// Shows the preview fitted (aspect ratio kept, centered) into the box given in physical pixels relative to
    /// the destination window's client area.
    /// </summary>
    public void Show(int left, int top, int width, int height, double opacity = 1)
    {
        if (_thumb == IntPtr.Zero) return;
        var (sw, sh) = SourceSize;
        if (sw <= 0 || sh <= 0 || width <= 0 || height <= 0) return;
        var scale = Math.Min((double)width / sw, (double)height / sh);
        var w = (int)Math.Round(sw * scale);
        var h = (int)Math.Round(sh * scale);
        var x = left + (width - w) / 2;
        var y = top + (height - h) / 2;
        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_VISIBLE | DWM_TNP_OPACITY | DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = new ScreenRect { Left = x, Top = y, Right = x + w, Bottom = y + h },
            opacity = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255),
            fVisible = opacity > 0,
            fSourceClientAreaOnly = false,
        };
        DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    public void Dispose()
    {
        if (_thumb == IntPtr.Zero) return;
        DwmUnregisterThumbnail(_thumb);
        _thumb = IntPtr.Zero;
    }
}
