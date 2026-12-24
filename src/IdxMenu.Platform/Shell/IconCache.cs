using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Shell;

/// <summary>
/// Loads shell icons (apps, files, folders, shell: locations) at the exact pixel size needed and keeps
/// them in a bounded LRU cache. Icons are decoded on a background STA thread and frozen, so they can
/// be used from any thread.
/// </summary>
public sealed class IconCache : IDisposable
{
    private readonly StaWorker _worker = new("IDX icon loader");
    private readonly Lock _gate = new();
    private readonly Dictionary<string, LinkedListNode<(string Key, ImageSource? Image)>> _map = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<(string Key, ImageSource? Image)> _lru = new();
    private readonly Dictionary<string, Task<ImageSource?>> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _capacity;

    public IconCache(int capacity = 600)
    {
        _capacity = capacity;
    }

    /// <summary>Number of cached icons (for diagnostics).</summary>
    public int Count
    {
        get { lock (_gate) return _map.Count; }
    }

    /// <summary>Returns the cached icon or null without loading.</summary>
    public ImageSource? TryGet(string parsingName, int pixelSize)
    {
        var key = Key(parsingName, pixelSize);
        lock (_gate)
        {
            if (!_map.TryGetValue(key, out var node)) return null;
            _lru.Remove(node);
            _lru.AddFirst(node);
            return node.Value.Image;
        }
    }

    public Task<ImageSource?> GetAsync(string parsingName, int pixelSize)
    {
        var key = Key(parsingName, pixelSize);
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                return Task.FromResult(node.Value.Image);
            }
            if (_pending.TryGetValue(key, out var running)) return running;

            var task = _worker.Invoke(() => Load(parsingName, pixelSize));
            _pending[key] = task;
            task.ContinueWith(t =>
            {
                lock (_gate)
                {
                    _pending.Remove(key);
                    if (t.IsCompletedSuccessfully) AddUnlocked(key, t.Result);
                }
            }, TaskScheduler.Default);
            return task;
        }
    }

    /// <summary>Drops all icons except those whose parsing name is in <paramref name="keep"/>.</summary>
    public void Trim(IReadOnlySet<string>? keep = null)
    {
        lock (_gate)
        {
            var node = _lru.First;
            while (node is not null)
            {
                var next = node.Next;
                var name = node.Value.Key[..node.Value.Key.LastIndexOf('|')];
                if (keep is null || !keep.Contains(name))
                {
                    _map.Remove(node.Value.Key);
                    _lru.Remove(node);
                }
                node = next;
            }
        }
    }

    private void AddUnlocked(string key, ImageSource? image)
    {
        if (_map.ContainsKey(key)) return;
        var node = _lru.AddFirst((key, image));
        _map[key] = node;
        while (_map.Count > _capacity && _lru.Last is { } last)
        {
            _map.Remove(last.Value.Key);
            _lru.RemoveLast();
        }
    }

    private static string Key(string parsingName, int size) => parsingName + "|" + size;

    private static ImageSource? Load(string parsingName, int size)
    {
        var item = ShellApi.CreateItem(parsingName);
        if (item is null) return null;
        try
        {
            if (item is not IShellItemImageFactory factory) return null;
            var hr = factory.GetImage(new SIZE { cx = size, cy = size }, SIIGBF.ICONONLY | SIIGBF.BIGGERSIZEOK, out var hbitmap);
            if (hr != 0 || hbitmap == IntPtr.Zero)
            {
                hr = factory.GetImage(new SIZE { cx = size, cy = size }, SIIGBF.RESIZETOFIT, out hbitmap);
                if (hr != 0 || hbitmap == IntPtr.Zero) return null;
            }
            var icon = Take(hbitmap);
            // For some packaged apps Windows only finds a white sheet, but still has the picture of their tile.
            if (icon is null || !parsingName.Contains('!') || !IconPixels.IsBlankSheet(PixelsOf(icon))) return icon;
            var larger = size * 4 / 3; // the tile has a margin
            return factory.GetImage(new SIZE { cx = larger, cy = larger }, SIIGBF.RESIZETOFIT, out hbitmap) == 0 && hbitmap != IntPtr.Zero
                && Take(hbitmap) is { } tile && PixelsOf(tile) is var pixels && !IconPixels.IsBlankSheet(pixels)
                ? Crop(tile, pixels)
                : icon;
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(item);
        }
    }

    private static BitmapSource? Take(IntPtr hbitmap)
    {
        try { return ToBitmapSource(hbitmap); }
        finally { NativeMethods.DeleteObject(hbitmap); }
    }

    private static byte[] PixelsOf(BitmapSource image)
    {
        var pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        image.CopyPixels(pixels, image.PixelWidth * 4, 0);
        return pixels;
    }

    /// <summary>Without the margin, so it is as large as the other icons.</summary>
    private static BitmapSource Crop(BitmapSource image, byte[] pixels)
    {
        var (x, y, size) = IconPixels.ContentSquare(pixels, image.PixelWidth, image.PixelHeight);
        var part = new byte[size * size * 4];
        image.CopyPixels(new Int32Rect(x, y, size, size), part, size * 4, 0);
        var result = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, part, size * 4);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// Converts a 32bpp HBITMAP with (premultiplied) alpha into a frozen <see cref="BitmapSource"/>.
    /// Imaging.CreateBitmapSourceFromHBitmap drops the alpha channel, hence the manual copy.
    /// </summary>
    private static BitmapSource? ToBitmapSource(IntPtr hbitmap)
    {
        if (NativeMethods.GetObject(hbitmap, Marshal.SizeOf<NativeMethods.BITMAP>(), out var bmp) == 0) return null;
        var width = bmp.bmWidth;
        var height = Math.Abs(bmp.bmHeight);
        var header = new NativeMethods.BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
            biWidth = width,
            biHeight = -height, // top-down
            biPlanes = 1,
            biBitCount = 32,
            biCompression = 0, // BI_RGB
        };
        var stride = width * 4;
        var pixels = new byte[stride * height];
        var hdc = NativeMethods.GetDC(IntPtr.Zero);
        try
        {
            if (NativeMethods.GetDIBits(hdc, hbitmap, 0, (uint)height, pixels, ref header, 0) == 0) return null;
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, hdc);
        }

        // Some icons come without alpha (all zero): make them opaque instead of invisible.
        var hasAlpha = false;
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0) { hasAlpha = true; break; }
        }
        if (!hasAlpha)
        {
            for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        }
        IconPixels.EnsurePremultiplied(pixels);

        var source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        source.Freeze();
        return source;
    }

    public void Dispose() => _worker.Dispose();
}
