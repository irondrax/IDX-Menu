using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IdxMenu.Core.Models;
using IdxMenu.Core.Motion;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

/// <summary>
/// Lets a window of the bar or the Start menu grow out of its symbol and close back into it (see <see cref="PopupGrowth"/>). The window has its final
/// size and place all the time, only what is seen in it changes; its glass lies below as a <see cref="PaneWindow"/>,
/// because the one of a window always fills it.
/// </summary>
/// <param name="surface">Takes the mouse; not while it closes.</param>
/// <param name="handle">The window with <paramref name="root"/>.</param>
/// <param name="pictures">Shows the live pictures of a preview at their final place, this strong (see <see cref="PictureCue"/>).</param>
/// <param name="gone">The window has closed into its symbol.</param>
internal sealed class WindowGrowth(UIElement surface, FrameworkElement root, Func<IntPtr> handle, Action gone, Action<double>? pictures = null) : IDisposable
{
    /// <summary>As Windows rounds its own ones.</summary>
    public const double WindowRadius = 8;

    private readonly Stopwatch _clock = new();
    private readonly MatrixTransform _transform = new();
    private PaneWindow? _pane;
    private PopupGrowth _growth;
    private Spring _x, _y;
    /// <summary>The last picture, and the one before it.</summary>
    private GrowthFrame _before, _earlier;
    private PictureCue _cue;
    private (int X, int Y, double Scale) _place;
    private bool _glass, _running, _settled, _first;
    private double _radius;

    /// <summary>Growing needs the setting "Animations", and the one of Windows.</summary>
    public static bool IsWanted(Core.Settings.AppSettings settings) => settings.Appearance.Animations && SystemParameters.ClientAreaAnimation;

    /// <summary>The window is shown this way.</summary>
    public bool IsOn { get; private set; }

    public bool IsClosing { get; private set; }

    /// <summary>How much is seen of the live pictures.</summary>
    public double PictureOpacity => _cue.Opacity;

    /// <summary>The live pictures are others now, or have other places.</summary>
    public void RestartPictures() => _cue.Restart();

    /// <summary>
    /// Gives a window its material and corners before it is shown. One that grows is transparent itself, with the glass below it.
    /// </summary>
    /// <param name="line">Drawn instead of the border of Windows, which is always around the whole window.</param>
    public void Dress(Border line, BackdropKind kind, bool dark, double radius, uint? border, bool grows)
    {
        var round = radius <= 0.5 ? 0 : radius <= 5 ? 4 : WindowRadius; // the ones Windows has, see Backdrop.Apply
        Backdrop.Apply(handle(), grows ? BackdropKind.Transparent : kind, dark, grows ? 0 : radius, grows ? null : border);
        if (root is Border panel) panel.CornerRadius = new CornerRadius(grows ? round : 0);
        line.CornerRadius = new CornerRadius(grows ? round : 0);
        line.Visibility = grows ? Visibility.Visible : Visibility.Collapsed;
        if (grows) Prepare(kind is not (BackdropKind.Solid or BackdropKind.Transparent), round);
        else End();
    }

    /// <summary>Nothing is seen until <see cref="Open"/>.</summary>
    /// <param name="glass">Frosted glass below it.</param>
    public void Prepare(bool glass, double radius)
    {
        _radius = radius;
        _glass = glass;
        IsClosing = false;
        if (glass) _pane ??= PaneWindow.Create(); // takes a moment, not on the way
        surface.IsHitTestVisible = true;
        if (IsOn) return;
        IsOn = true;
        _settled = false;
        _x.Set(0);
        _y.Set(0);
        root.RenderTransform = _transform;
        root.Opacity = 0;
        _before = _earlier = default;
    }

    /// <summary>Grows from where it is.</summary>
    /// <param name="place">The window in physical pixels, and its scale.</param>
    public void Open(PopupGrowth growth, (int X, int Y, double Scale) place)
    {
        (_growth, _place) = (growth, place);
        if (_settled)
        {
            _before = _earlier = growth.At(1, 1); // only its content or place has changed
            Draw(_before);
            Below(_before);
            if (pictures is null || _cue.Opacity >= 1) return;
            _settled = false;
        }
        Run();
    }

    public void Close()
    {
        if (!IsOn || IsClosing) return;
        IsClosing = true;
        _settled = false;
        surface.IsHitTestVisible = false;
        Run();
    }

    private void Run()
    {
        if (_running) return;
        _running = _first = true;
        // Scales a picture of the content: drawing a whole menu again for every step is too slow, it stays behind its glass.
        root.CacheMode = new BitmapCache();
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        if (_first)
        {
            // The first picture of the content takes long; that is not a part of the way. Without any opacity it would not be drawn.
            _first = false;
            _clock.Restart();
            if (_before.Opacity <= 0 && !IsClosing)
            {
                Draw(_growth.At(0, 0));
                root.Opacity = 0.005;
                return;
            }
        }
        var step = Math.Min(0.05, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        if (pictures is not null)
        {
            var seen = _cue.Opacity;
            var moves = true;
            if (IsClosing) moves = _cue.Close(step);
            else _cue.Open(PictureCue.HasRoom(_earlier, _growth.Width, _growth.Height), step);
            if (_cue.Opacity != seen) pictures(_cue.Opacity);
            if (!moves) return;
        }
        // Windows shows the glass at once, but what is drawn here only two frames later; the little in a preview after one.
        var glass = pictures is null ? _earlier : _before;
        if (glass.Opacity > 0) Below(glass);

        double target = IsClosing ? 0 : 1;
        var duration = Spring.Duration(_growth.Distance);
        var width = _growth.WidthLeads(IsClosing);
        _x.Step(target, width ? duration * Spring.LeadingPart : duration, step);
        _y.Step(target, width ? duration : duration * Spring.LeadingPart, step);
        var frame = _growth.At(Math.Clamp(_x.Value, 0, 1), Math.Clamp(_y.Value, 0, 1));
        var near = IsClosing ? 0.02 : 0.002; // as good as invisible
        if (_x.IsAt(target, near) && _y.IsAt(target, near))
        {
            var last = _growth.At(target, target);
            if (IsClosing || (_earlier == last && (pictures is null || _cue.Opacity >= 1)))
            {
                Stop();
                if (IsClosing) gone();
                else _settled = true;
                return;
            }
            frame = last; // two more rounds for the glass, and some for the pictures
        }
        if (frame != _before) Draw(frame);
        (_earlier, _before) = (_before, frame);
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

    private double Corner(GrowthFrame f) => Math.Min(_radius, Math.Min(f.Area.Width, f.Area.Height) / 4);

    private void Below(GrowthFrame f)
    {
        if (!_glass)
        {
            if (_pane is not null) WindowActivator.SetVisible(_pane.Handle, false);
            return;
        }
        if ((_pane ??= PaneWindow.Create()) is not { } pane) return;
        var s = _place.Scale;
        pane.Show([new Pane(f.Area.X * s, f.Area.Y * s, f.Area.Right * s, f.Area.Bottom * s, Corner(f) * s, f.Opacity)], 0, glass: true);
        var hwnd = handle();
        var (w, h) = ((int)Math.Ceiling(_growth.Width * s), (int)Math.Ceiling(_growth.Height * s));
        WindowActivator.SetVisible(pane.Handle, true);
        if (!WindowActivator.IsDirectlyBelow(pane.Handle, hwnd) || !WindowActivator.IsAt(pane.Handle, _place.X, _place.Y, w, h))
            WindowActivator.PlaceBelow(pane.Handle, hwnd, _place.X, _place.Y, w, h);
    }

    private void Stop()
    {
        if (_running) CompositionTarget.Rendering -= OnFrame;
        _running = false;
        root.CacheMode = null;
    }

    /// <summary>The window came to the top, its glass follows.</summary>
    public void KeepGlassBelow()
    {
        if (_settled) Below(_before);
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
        _cue.Restart();
        pictures?.Invoke(0);
        surface.IsHitTestVisible = true;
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
