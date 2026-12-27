using System.Runtime.InteropServices;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Visuals;

/// <summary>One rounded area, in pixels of the window.</summary>
public readonly record struct Pane(double Left, double Top, double Right, double Bottom, double Radius, double Opacity = 1);

/// <summary>
/// A window that shows nothing but rounded areas of frosted glass or color, drawn by Windows itself
/// (Windows.UI.Composition). The blur of <see cref="Backdrop"/> always fills a whole window and knows only small
/// corners, regions do not cut it; here every area has smooth edges and any radius. Moving the areas needs no
/// drawing and no change of the window, so nothing flickers. The mouse goes through it.
/// </summary>
public sealed unsafe class PaneWindow : IDisposable
{
    private static readonly Guid CompositorId = new("B403CA50-7F8C-4E83-985F-CC45060036D8");
    private static readonly Guid Compositor3Id = new("C9DD8EF0-6EB1-4E3C-A658-675D9C64D4AB");
    private static readonly Guid Compositor7Id = new("D3483FAD-9A12-53BA-BFC8-88B7FF7977C6");
    private static readonly Guid DesktopInteropId = new("29E691FA-4567-4DCA-B319-D0F207EB6807");
    private static readonly Guid TargetId = new("A1BEA8BA-D726-4663-8129-6B5E7927FFA6");
    private static readonly Guid VisualId = new("117E202D-A859-4C89-873B-C2AA566788E3");
    private static readonly Guid SpriteId = new("08E05581-1AD1-4F97-9757-402D76E4233B");
    private static readonly Guid ContainerId = new("02F6BC74-ED20-4773-AFE6-D49B4A93DB32");
    private static readonly Guid RectangleClipId = new("B3E7549E-00B4-5B53-8BE8-353F6C433101");
    private static readonly Guid BrushId = new("AB0D7608-30C0-40E9-B568-B60A6BD1FB46");
    private static readonly Guid ClipId = new("1CCD2A52-CFC7-4ACE-9983-146BB8EB6A3C");
    private static readonly Guid ColorBrushId = new("2B264C5E-BF35-4831-8642-CF70C20FFF2F");

    /// <summary>The compositor needs a dispatcher queue on its thread; one per thread, kept as long as the program runs.</summary>
    [ThreadStatic] private static IntPtr s_queue;

    private readonly List<Part> _parts = [];
    private IntPtr _hwnd, _compositor, _target, _root, _children, _glass, _color;
    private uint _argb;

    /// <summary>An area consists of the glass and the color on it, both cut by the same shape.</summary>
    private sealed record Part(IntPtr Glass, IntPtr Color, IntPtr Clip);

    private PaneWindow() { }

    public IntPtr Handle => _hwnd;

    /// <summary>Null when this Windows cannot do it.</summary>
    public static PaneWindow? Create()
    {
        var window = new PaneWindow();
        if (window.Start()) return window;
        window.Dispose();
        return null;
    }

    private bool Start()
    {
        if (s_queue == default)
        {
            var options = new QueueOptions { Size = sizeof(QueueOptions), Thread = 2 }; // for the current thread
            if (CreateDispatcherQueueController(options, out s_queue) < 0) return false;
        }
        const int popup = unchecked((int)0x80000000);
        const int noRedirection = 0x00200000, toolWindow = 0x80, noActivate = 0x08000000, transparent = 0x20, layered = 0x00080000, topmost = 0x8;
        _hwnd = CreateWindowEx(noRedirection | toolWindow | noActivate | transparent | layered | topmost, "Static", "IDX panes", popup,
            -32000, -32000, 1, 1, default, default, default, default);
        if (_hwnd == default) return false;
        WindowPeek.Exclude(_hwnd);
        var on = 1;
        if (NativeMethods.DwmSetWindowAttribute(_hwnd, 17, ref on, sizeof(int)) < 0) return false; // host backdrop brush

        var instance = WinRt.Create("Windows.UI.Composition.Compositor");
        _compositor = WinRt.Query(instance, CompositorId);
        var interop = WinRt.Query(instance, DesktopInteropId);
        IntPtr target = default;
        if (interop != default) _ = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, IntPtr*, int>)WinRt.Slot(interop, 3))(interop, _hwnd, 0, &target);
        _target = WinRt.Query(target, TargetId);
        var compositor3 = WinRt.Query(instance, Compositor3Id);
        var glass = WinRt.Get(compositor3, 6);
        _glass = WinRt.Query(glass, BrushId);
        IntPtr color = default;
        if (_compositor != default) color = WinRt.Get(_compositor, 7);
        _color = WinRt.Query(color, ColorBrushId);
        var root = WinRt.Get(_compositor, 9);
        _root = WinRt.Query(root, VisualId);
        var container = WinRt.Query(root, ContainerId);
        _children = WinRt.Get(container, 6);
        var ready = _target != default && _glass != default && _color != default && _root != default && _children != default && Put(_target, 7, _root);
        WinRt.Release(instance, interop, target, compositor3, glass, color, root, container);
        return ready;
    }

    /// <param name="argb">The color on the glass (or on nothing), with its strength.</param>
    public void Show(IReadOnlyList<Pane> panes, uint argb, bool glass)
    {
        if (_hwnd == default) return;
        while (_parts.Count < panes.Count && Add() is { } part) _parts.Add(part);
        if (argb != _argb)
        {
            _argb = argb;
            // Windows.UI.Color: the bytes A, R, G, B in this order.
            var bytes = BitConverter.IsLittleEndian ? System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(argb) : argb;
            _ = ((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)WinRt.Slot(_color, 7))(_color, bytes);
        }
        for (var i = 0; i < _parts.Count; i++)
        {
            var part = _parts[i];
            var shown = i < panes.Count;
            SetVisible(part.Glass, shown && glass);
            SetVisible(part.Color, shown);
            if (!shown) continue;
            var p = panes[i];
            PutSingle(part.Glass, 23, p.Opacity);
            PutSingle(part.Color, 23, p.Opacity);
            var radius = new Pair((float)p.Radius, (float)p.Radius);
            PutSingle(part.Clip, 13, p.Left);
            PutSingle(part.Clip, 17, p.Top);
            PutSingle(part.Clip, 15, p.Right);
            PutSingle(part.Clip, 7, p.Bottom);
            foreach (var corner in (ReadOnlySpan<int>)[9, 11, 19, 21]) PutPair(part.Clip, corner, radius);
        }
    }

    private Part? Add()
    {
        var compositor7 = WinRt.Query(_compositor, Compositor7Id);
        var clip = WinRt.Get(compositor7, 8);
        var shape = WinRt.Query(clip, RectangleClipId);
        var cut = WinRt.Query(clip, ClipId);
        var glass = Sprite(_glass, cut);
        var color = Sprite(_color, cut);
        WinRt.Release(compositor7, clip, cut);
        if (shape != default && glass != default && color != default) return new Part(glass, color, shape);
        WinRt.Release(shape, glass, color);
        return null;
    }

    /// <summary>An area as large as any bar; what is seen of it, the clip decides.</summary>
    private IntPtr Sprite(IntPtr brush, IntPtr clip)
    {
        var instance = WinRt.Get(_compositor, 22);
        var sprite = WinRt.Query(instance, SpriteId);
        var visual = WinRt.Query(instance, VisualId);
        var plain = WinRt.Query(brush, BrushId);
        if (sprite != default && visual != default && plain != default)
        {
            Put(sprite, 7, plain);
            Put(visual, 15, clip);
            PutPair(visual, 36, new Pair(16000, 16000));
            Put(_children, 9, visual);
        }
        WinRt.Release(instance, sprite, plain);
        return visual;
    }

    private static bool Put(IntPtr instance, int slot, IntPtr value) =>
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)WinRt.Slot(instance, slot))(instance, value) >= 0;

    private static void PutSingle(IntPtr instance, int slot, double value) =>
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, float, int>)WinRt.Slot(instance, slot))(instance, (float)value);

    private static void PutPair(IntPtr instance, int slot, Pair value) =>
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, Pair, int>)WinRt.Slot(instance, slot))(instance, value);

    private static void SetVisible(IntPtr visual, bool visible) =>
        _ = ((delegate* unmanaged[Stdcall]<IntPtr, byte, int>)WinRt.Slot(visual, 19))(visual, visible ? (byte)1 : (byte)0);

    public void Dispose()
    {
        foreach (var part in _parts) WinRt.Release(part.Glass, part.Color, part.Clip);
        _parts.Clear();
        WinRt.Release(_children, _root, _glass, _color, _target, _compositor);
        _children = _root = _glass = _color = _target = _compositor = default;
        if (_hwnd != default) DestroyWindow(_hwnd);
        _hwnd = default;
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Pair(float X, float Y);
    [StructLayout(LayoutKind.Sequential)] private struct QueueOptions { public int Size, Thread, Apartment; }

    [DllImport("CoreMessaging.dll")] private static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string name, int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr module, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
}
