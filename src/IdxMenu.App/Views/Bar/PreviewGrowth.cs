using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Motion;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views.Bar;

/// <summary>
/// Lets a preview grow out of its symbol and close back into it (see <see cref="PopupGrowth"/>). The window has its final
/// size and place all the time, only what is seen in it changes; its glass lies below as a <see cref="PaneWindow"/>,
/// because the one of a window always fills it.
/// </summary>
/// <param name="show">Draws the pictures of the windows for a frame.</param>
/// <param name="gone">The window has closed into its symbol.</param>
internal sealed class PreviewGrowth(Window window, FrameworkElement root, Action<GrowthFrame> show, Action gone) : IDisposable
{
    public const double Radius = 8;

    private readonly Stopwatch _clock = new();
    private readonly MatrixTransform _transform = new();
    private PaneWindow? _pane;
    private PopupGrowth _growth;
    private Spring _x, _y;
    private GrowthFrame _before;
    private (int X, int Y, double Scale) _place;
    private bool _glass, _running, _settled;

    /// <summary>The window is shown this way.</summary>
    public bool IsOn { get; private set; }

    public bool IsClosing { get; private set; }

    /// <summary>What is seen now.</summary>
    public GrowthFrame Frame => _before;

    /// <summary>Nothing is seen until <see cref="Open"/>.</summary>
    /// <param name="glass">Frosted glass below it.</param>
    public void Prepare(bool glass)
    {
        _glass = glass;
        IsClosing = false;
        window.IsHitTestVisible = true;
        if (IsOn) return;
        IsOn = true;
        _settled = false;
        _x.Set(0);
        _y.Set(0);
        root.RenderTransform = _transform;
        root.Opacity = 0;
        _before = default;
    }

    /// <summary>Grows from where it is.</summary>
    /// <param name="place">The window in physical pixels, and its scale.</param>
    public void Open(PopupGrowth growth, (int X, int Y, double Scale) place)
    {
        (_growth, _place) = (growth, place);
        if (_settled)
        {
            _before = growth.At(1, 1); // only its content or place has changed
            Draw(_before);
            Below(_before);
            return;
        }
        Run();
    }

    public void Close()
    {
        if (!IsOn || IsClosing) return;
        IsClosing = true;
        _settled = false;
        window.IsHitTestVisible = false;
        Run();
    }

    private void Run()
    {
        if (_running) return;
        _running = true;
        _clock.Restart();
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var step = Math.Min(0.05, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        // Windows shows the glass and the pictures at once, but what is drawn here only a frame later.
        if (_before.Opacity > 0) Below(_before);

        double target = IsClosing ? 0 : 1;
        var duration = Spring.Duration(_growth.Distance);
        var width = _growth.WidthLeads(IsClosing);
        _x.Step(target, width ? duration * Spring.LeadingPart : duration, step);
        _y.Step(target, width ? duration : duration * Spring.LeadingPart, step);
        var frame = _growth.At(Math.Clamp(_x.Value, 0, 1), Math.Clamp(_y.Value, 0, 1));
        if (_x.IsAt(target, 0.002) && _y.IsAt(target, 0.002))
        {
            var last = _growth.At(target, target);
            if (_before == last || IsClosing)
            {
                Stop();
                if (IsClosing) gone();
                else _settled = true;
                return;
            }
            frame = last; // one more round for the glass
        }
        Draw(frame);
        _before = frame;
    }

    private void Draw(GrowthFrame f)
    {
        _transform.Matrix = new Matrix(f.ScaleX, 0, 0, f.ScaleY, f.ContentX, f.ContentY);
        root.Opacity = f.Opacity;
        var clip = new RectangleGeometry(
            new Rect((f.Area.X - f.ContentX) / f.ScaleX, (f.Area.Y - f.ContentY) / f.ScaleY, f.Area.Width / f.ScaleX, f.Area.Height / f.ScaleY),
            Corner(f) / f.ScaleX, Corner(f) / f.ScaleY);
        clip.Freeze();
        root.Clip = clip;
    }

    private static double Corner(GrowthFrame f) => Math.Min(Radius, Math.Min(f.Area.Width, f.Area.Height) / 4);

    private void Below(GrowthFrame f)
    {
        show(f);
        if (!_glass)
        {
            if (_pane is not null) WindowActivator.SetVisible(_pane.Handle, false);
            return;
        }
        if ((_pane ??= PaneWindow.Create()) is not { } pane) return;
        var s = _place.Scale;
        pane.Show([new Pane(f.Area.X * s, f.Area.Y * s, f.Area.Right * s, f.Area.Bottom * s, Corner(f) * s, f.Opacity)], 0, glass: true);
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        var (w, h) = ((int)Math.Ceiling(_growth.Width * s), (int)Math.Ceiling(_growth.Height * s));
        WindowActivator.SetVisible(pane.Handle, true);
        if (!WindowActivator.IsDirectlyBelow(pane.Handle, hwnd) || !WindowActivator.IsAt(pane.Handle, _place.X, _place.Y, w, h))
            WindowActivator.PlaceBelow(pane.Handle, hwnd, _place.X, _place.Y, w, h);
    }

    private void Stop()
    {
        if (_running) CompositionTarget.Rendering -= OnFrame;
        _running = false;
    }

    /// <summary>What lies below changed without a window moving: the glass still shows the old state.</summary>
    public void RefreshGlass()
    {
        if (_pane is not null) WindowActivator.RefreshBlur(_pane.Handle);
    }

    /// <summary>The window is hidden, or shown without all this.</summary>
    public void End()
    {
        Stop();
        if (!IsOn) return;
        IsOn = IsClosing = _settled = false;
        window.IsHitTestVisible = true;
        root.ClearValue(UIElement.RenderTransformProperty);
        root.ClearValue(UIElement.OpacityProperty);
        root.ClearValue(UIElement.ClipProperty);
        if (_pane is not null) WindowActivator.SetVisible(_pane.Handle, false);
    }

    public void Dispose()
    {
        End();
        _pane?.Dispose();
        _pane = null;
    }
}
