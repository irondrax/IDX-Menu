using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using IdxMenu.App.Bar;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.App.Views.Bar;

/// <summary>What an element of the dock does when the dock grows (attached property <see cref="DockMotion.PartProperty"/>).</summary>
public enum DockPart
{
    None,
    /// <summary>Makes room along the dock.</summary>
    Cell,
    /// <summary>The symbol: gets larger, away from the screen edge.</summary>
    Symbol,
    /// <summary>The area behind a group: gets longer.</summary>
    Area,
}

/// <summary>
/// Moves the symbols of the dock (see <see cref="DockWave"/>). Only transforms change, never the layout: nothing has to
/// be measured again while the pointer moves, and no work is left when the dock rests.
/// </summary>
internal sealed class DockMotion : IDisposable
{
    public static readonly DependencyProperty PartProperty =
        DependencyProperty.RegisterAttached("Part", typeof(DockPart), typeof(DockMotion), new PropertyMetadata(DockPart.None));
    public static DockPart GetPart(DependencyObject d) => (DockPart)d.GetValue(PartProperty);
    public static void SetPart(DependencyObject d, DockPart value) => d.SetValue(PartProperty, value);

    /// <summary>How far the dock is behind the pointer and behind its size: enough that no jolt of the hand is seen.</summary>
    private const double PointerSeconds = 0.035, GrowSeconds = 0.07, ShrinkSeconds = 0.1;
    /// <summary>Between two large symbols the pointer is beside the dock for a moment.</summary>
    private const double LeaveSeconds = 0.06;

    private readonly Window _window;
    private readonly ItemsControl _items;
    private readonly BarViewModel _bar;
    private readonly Func<double> _room;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _running, _pointed;
    private (double Before, double After) _next;
    private double _pointer, _at, _atSpeed, _amount, _amountSpeed, _last, _leftAt;

    /// <param name="room">How much longer the dock may get.</param>
    public DockMotion(Window window, AppsIslandView apps, BarViewModel bar, Func<double> room)
    {
        _window = window;
        _items = apps.Items;
        _bar = bar;
        _room = room;
        window.MouseMove += OnMove;
        window.MouseLeave += OnLeave;
        window.PreviewDragEnter += OnDrag;
        bar.StartingApp += OnStarting;
    }

    /// <summary>How far the symbols may stand out of the dock (DIP).</summary>
    public static double StandOut(double iconSize) => Math.Ceiling(iconSize * (DockWave.FullGrowth + DockWave.JumpHeight));

    /// <summary>
    /// How much longer the dock is at its beginning and at its end. One frame behind the symbols: Windows shows the area
    /// at once, but the window with the symbols only a frame later, so both are seen together.
    /// </summary>
    public (double Before, double After) Longer { get; private set; }

    /// <summary><see cref="Longer"/> changed.</summary>
    public event EventHandler? Changed;

    private void OnMove(object sender, MouseEventArgs e)
    {
        // Pressed: an app may be dragged to another place, that needs a dock at rest.
        if (e.LeftButton == MouseButtonState.Pressed) return;
        var p = e.GetPosition(_items);
        _pointer = _bar.IsVertical ? p.Y : p.X;
        _pointed = true;
        Run();
    }

    private void OnLeave(object sender, MouseEventArgs e) => Leave();
    private void OnDrag(object sender, DragEventArgs e) => Leave();
    private void OnStarting(object? sender, EventArgs e) => Run();

    private void Leave()
    {
        if (!_pointed) return;
        _pointed = false;
        _leftAt = _clock.Elapsed.TotalSeconds;
        Run();
    }

    private void Run()
    {
        if (_running) return;
        _running = true;
        _last = _clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed.TotalSeconds;
        var step = Math.Min(0.05, now - _last);
        _last = now;
        if (_next != Longer)
        {
            Longer = _next;
            Changed?.Invoke(this, EventArgs.Empty);
        }
        // The wave begins where the pointer comes in, it does not run there from its last place.
        if (_amount == 0) (_at, _atSpeed) = (_pointer, 0);
        (_at, _atSpeed) = DockWave.Follow(_at, _atSpeed, _pointer, PointerSeconds, step);
        double target = _pointed || now - _leftAt <= LeaveSeconds ? 1 : 0;
        if (_pointed || target == 0) (_amount, _amountSpeed) = DockWave.Follow(_amount, _amountSpeed, target, _pointed ? GrowSeconds : ShrinkSeconds, step);
        _amount = Math.Clamp(_amount, 0, 1);

        var still = Math.Abs(_amount - target) < 0.002 && Math.Abs(_at - _pointer) < 0.1;
        if (still) (_at, _atSpeed, _amount, _amountSpeed) = (_pointer, 0, target, 0);
        var jumping = Place(_amount);
        // With the pointer still, the next move starts it again.
        if (jumping || !still || _next != Longer || target != (_pointed ? 1 : 0)) return;
        _running = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    /// <returns>True while a symbol jumps.</returns>
    private bool Place(double amount)
    {
        var settings = _bar.Settings;
        var length = _bar.IsVertical ? _items.ActualHeight : _items.ActualWidth;
        var reach = 2.5 * (_bar.ButtonSize + settings.AppSpacing);
        var wave = new DockWave(Math.Clamp(_at, 0, length), reach, amount * DockWave.GrowthFor(_room(), reach));
        var jumping = PlaceChildren(_items, 0, 0, wave);

        _next = (-wave.Map(0), wave.Map(length) - length);
        return jumping;
    }

    /// <param name="at">Where the parent begins on the dock at rest.</param>
    /// <param name="moved">How far the parent has been moved already.</param>
    private bool PlaceChildren(DependencyObject parent, double at, double moved, DockWave wave)
    {
        var jumping = false;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            if (VisualTreeHelper.GetChild(parent, i) is not FrameworkElement child) continue;
            var offset = VisualTreeHelper.GetOffset(child); // without the transforms
            var from = at + (_bar.IsVertical ? offset.Y : offset.X);
            var size = _bar.IsVertical ? child.ActualHeight : child.ActualWidth;
            var shift = moved;
            switch (GetPart(child))
            {
                case DockPart.Cell:
                    shift = wave.Map(from + size / 2) - (from + size / 2);
                    Move(child, 1, 1, shift - moved, 0);
                    break;
                case DockPart.Area:
                    var (begin, end) = (wave.Map(from), wave.Map(from + size));
                    Move(child, size > 0 ? (end - begin) / size : 1, 1, (begin + end) / 2 - (from + size / 2) - moved, 0);
                    break;
                case DockPart.Symbol:
                    var scale = wave.Scale(from + size / 2);
                    var jump = child.DataContext is BarButtonViewModel vm ? vm.Jump() : null;
                    jumping |= jump is not null;
                    Move(child, scale, scale, 0, (jump ?? 0) * DockWave.JumpHeight * _bar.IconSize);
                    continue; // nothing in it moves by itself
            }
            jumping |= PlaceChildren(child, from, shift, wave);
        }
        return jumping;
    }

    /// <param name="inward">Away from the screen edge.</param>
    private void Move(FrameworkElement element, double scaleAlong, double scaleAcross, double along, double inward)
    {
        if (element.RenderTransform is not MatrixTransform { IsFrozen: false } transform)
        {
            if (scaleAlong == 1 && along == 0 && inward == 0) return;
            element.RenderTransformOrigin = scaleAcross == 1 && scaleAlong != 1 ? new Point(0.5, 0.5) : _bar.Edge switch
            {
                BarEdge.Left => new Point(0, 0.5),
                BarEdge.Right => new Point(1, 0.5),
                _ => new Point(0.5, 1),
            };
            element.RenderTransform = transform = new MatrixTransform();
        }
        transform.Matrix = _bar.Edge switch
        {
            BarEdge.Left => new Matrix(scaleAcross, 0, 0, scaleAlong, inward, along),
            BarEdge.Right => new Matrix(scaleAcross, 0, 0, scaleAlong, -inward, along),
            _ => new Matrix(scaleAlong, 0, 0, scaleAcross, along, -inward),
        };
    }

    public void Dispose()
    {
        if (_running) CompositionTarget.Rendering -= OnFrame;
        _running = false;
        _window.MouseMove -= OnMove;
        _window.MouseLeave -= OnLeave;
        _window.PreviewDragEnter -= OnDrag;
        _bar.StartingApp -= OnStarting;
    }
}
