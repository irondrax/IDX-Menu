using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using IdxMenu.Core.Motion;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Interop;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

/// <summary>
/// The veil around an open window of the program (setting <see cref="AppearanceSettings.Veil"/>): what lies around it
/// gets a little blurred and gray, less and less with the distance. See <see cref="VeilShape"/>.
/// </summary>
internal sealed class Veil(Func<AppSettings> settings) : IDisposable
{
    private const double Reach = 72, FadeSeconds = 0.2;
    private const int LayerCount = 14;
    /// <summary>Takes away some of the color; Windows offers no real way to do that behind a window.</summary>
    private const uint Gray = 0x48808080;

    private static readonly IReadOnlyList<(double Reach, double Opacity)> Layers = VeilShape.Layers(Reach, LayerCount);

    private readonly Stopwatch _clock = new();
    private PaneWindow? _pane;
    private (double Left, double Top, double Right, double Bottom, double Scale, double Radius) _shape;
    private Spring _shown;
    private bool _wanted, _running;

    /// <summary>Where the window lies in the order: below this one, so that the bar stays clear. Set by the bar.</summary>
    public static Func<int, int, IntPtr>? BarAt { get; set; }

    /// <summary>Shows it around a window, or follows the window to a new place.</summary>
    /// <param name="around">Physical pixels.</param>
    public void Show(IntPtr window, ScreenRect around, double radius)
    {
        if (!settings().Appearance.Veil || around.Width < 1 || around.Height < 1)
        {
            Dispose(); // switched off
            return;
        }
        if ((_pane ??= PaneWindow.Create()) is not { } pane) return;
        var (x, y) = ((around.Left + around.Right) / 2, (around.Top + around.Bottom) / 2);
        var (_, monitor, scale) = WindowActivator.MonitorAt(x, y);
        // Never on the next monitor.
        var reach = (int)Math.Ceiling(Reach * scale);
        var left = Math.Max(monitor.Left, around.Left - reach);
        var top = Math.Max(monitor.Top, around.Top - reach);
        var (right, bottom) = (Math.Min(monitor.Right, around.Right + reach), Math.Min(monitor.Bottom, around.Bottom + reach));
        _shape = (around.Left - left, around.Top - top, around.Right - left, around.Bottom - top, scale, radius);
        _wanted = true;
        Draw();
        WindowActivator.SetVisible(pane.Handle, true);
        // After showing it: that puts a window on top.
        var bar = BarAt?.Invoke(x, y) ?? IntPtr.Zero;
        if (bar == IntPtr.Zero) bar = WindowActivator.TaskbarAt(x, y);
        WindowActivator.PlaceBelow(pane.Handle, bar == IntPtr.Zero ? window : bar, left, top, right - left, bottom - top);
        Run();
    }

    /// <summary>What lies below changed without a window moving: the glass still shows the old state.</summary>
    public void RefreshGlass()
    {
        if (_pane is not null) WindowActivator.RefreshBlur(_pane.Handle);
    }

    public void Hide()
    {
        if (!_wanted) return;
        _wanted = false;
        Run();
    }

    private void Run()
    {
        if (!settings().Appearance.Animations || !SystemParameters.ClientAreaAnimation)
        {
            Stop();
            _shown.Set(_wanted ? 1 : 0);
            Finish();
            return;
        }
        if (_running) return;
        _running = true;
        _clock.Restart();
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var step = Math.Min(0.05, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        double target = _wanted ? 1 : 0;
        _shown.Step(target, FadeSeconds, step);
        if (!_shown.IsAt(target, 0.004))
        {
            Draw();
            return;
        }
        _shown.Set(target);
        Stop();
        Finish();
    }

    private void Finish()
    {
        if (_wanted) Draw();
        else if (_pane is not null) WindowActivator.SetVisible(_pane.Handle, false);
    }

    private void Stop()
    {
        if (_running) CompositionTarget.Rendering -= OnFrame;
        _running = false;
    }

    private void Draw()
    {
        var s = _shape;
        _pane?.Show([.. Layers.Select(l =>
        {
            var d = l.Reach * s.Scale;
            return new Pane(s.Left - d, s.Top - d, s.Right + d, s.Bottom + d, s.Radius * s.Scale + d, l.Opacity * Math.Clamp(_shown.Value, 0, 1));
        })], Gray, glass: true);
    }

    public void Dispose()
    {
        Stop();
        _wanted = false;
        _shown.Set(0);
        _pane?.Dispose();
        _pane = null;
    }
}
