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
    public void Show(int left, int top, int width, int height)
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
            opacity = 255,
            fVisible = true,
            fSourceClientAreaOnly = false,
        };
        DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    /// <summary>
    /// The same in a window that is just growing: everything in it is scaled and moved, and only a part of it is seen.
    /// </summary>
    /// <param name="scale">Of the content of the window.</param>
    /// <param name="offset">Where the content begins (physical pixels).</param>
    /// <param name="seen">The part of the window that is seen (physical pixels).</param>
    public void Show(double left, double top, double width, double height, (double X, double Y) scale, (double X, double Y) offset,
        (double Left, double Top, double Right, double Bottom) seen, double opacity)
    {
        if (_thumb == IntPtr.Zero) return;
        var (sw, sh) = SourceSize;
        if (sw <= 0 || sh <= 0 || width <= 0 || height <= 0) return;
        var fit = Math.Min(width / sw, height / sh);
        var (w, h) = (sw * fit * scale.X, sh * fit * scale.Y);
        var x = offset.X + (left + (width - sw * fit) / 2) * scale.X;
        var y = offset.Y + (top + (height - sh * fit) / 2) * scale.Y;
        var (l, t) = (Math.Round(Math.Max(x, seen.Left)), Math.Round(Math.Max(y, seen.Top)));
        var (r, b) = (Math.Round(Math.Min(x + w, seen.Right)), Math.Round(Math.Min(y + h, seen.Bottom)));
        var props = new DWM_THUMBNAIL_PROPERTIES { dwFlags = DWM_TNP_VISIBLE };
        if (r > l && b > t && w > 0 && h > 0)
        {
            int Source(double at, double from, double size, int whole) => (int)Math.Round(Math.Clamp((at - from) / size, 0, 1) * whole);
            props.dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_RECTSOURCE | DWM_TNP_VISIBLE | DWM_TNP_OPACITY | DWM_TNP_SOURCECLIENTAREAONLY;
            props.rcDestination = new ScreenRect { Left = (int)l, Top = (int)t, Right = (int)r, Bottom = (int)b };
            props.rcSource = new ScreenRect { Left = Source(l, x, w, sw), Top = Source(t, y, h, sh), Right = Source(r, x, w, sw), Bottom = Source(b, y, h, sh) };
            props.opacity = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255);
            props.fVisible = true;
        }
        DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    public void Dispose()
    {
        if (_thumb == IntPtr.Zero) return;
        DwmUnregisterThumbnail(_thumb);
        _thumb = IntPtr.Zero;
    }
}
