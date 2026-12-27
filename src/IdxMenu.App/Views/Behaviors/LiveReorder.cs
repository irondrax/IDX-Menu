using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Layout;
using IdxMenu.Core.Motion;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>
/// One drag over a list whose items make way (<c>b:DragReorder.IsLive</c>). Only transforms change until the drop. An
/// item takes the dragged one in when the pointer rests on its middle, a folder at once.
/// </summary>
internal sealed class LiveReorder
{
    private static readonly TimeSpan MoveTime = TimeSpan.FromMilliseconds(160);
    private const long RestTime = 400;
    private const double ScrollZone = 28;

    private readonly ItemsControl _list;
    private readonly IDragDropHost _host;
    private readonly object _dragged;
    private readonly int _from;  // -1: comes from another list
    private int _held;
    private int _resting = -1;   // place whose middle the pointer is on
    private long _restingSince;
    private (int Place, bool After)? _beside; // for an item from another list
    private readonly Dictionary<TranslateTransform, Shift> _shifts = [];
    private readonly Stopwatch _clock = new();
    private bool _running;

    /// <summary>An item on its way to make room.</summary>
    private sealed class Shift
    {
        public Spring X, Y;
        public Point To;
        public double Duration;
    }

    public LiveReorder(ItemsControl list, IDragDropHost host, object dragged)
    {
        (_list, _host, _dragged) = (list, host, dragged);
        _from = _held = list.Items.IndexOf(dragged);
    }

    public ItemsControl List => _list;

    /// <summary>The place of the dragged item, once it was dropped; -1 when it came from another list.</summary>
    public int Landing { get; private set; } = -1;

    /// <summary>The list was made anew during the drag (e.g. an app was installed): its places mean nothing any more.</summary>
    private bool IsStale => _from >= 0 && (_from >= _list.Items.Count || !ReferenceEquals(_list.Items[_from], _dragged));

    /// <summary>The item that would form a folder with the dragged one.</summary>
    public FrameworkElement? Merge { get; private set; }

    /// <summary>The item an app from another list would be put beside.</summary>
    public (FrameworkElement Item, bool After)? Mark { get; private set; }

    /// <returns>False when nothing can be dropped here.</returns>
    public bool Over(DragEventArgs e)
    {
        (Merge, Mark, _beside) = (null, null, null);
        if (IsStale) return false;
        var count = _list.Items.Count;
        if (count == 0 || Container(0) is null && Container(_held) is null) return _host.CanDrop(_dragged, null);
        ScrollAtEdge(e);

        var place = PlaceAt(e, out var part);
        if (place < 0)
        {
            _resting = -1;
            return _host.CanDrop(_dragged, null);
        }
        if (_from >= 0 && place == _held)
        {
            _resting = -1;
            return true;
        }

        var index = _from < 0 ? place : DragOrder.ItemAt(place, _from, _held);
        var item = _list.Items[index];
        if (!_host.CanDrop(_dragged, item)) return false;

        if (part == DropPart.Middle && _host.CanMerge(_dragged, item))
        {
            if (_resting != place) (_resting, _restingSince) = (place, Environment.TickCount64);
            if (item is PinItemViewModel { IsFolder: true } || Environment.TickCount64 - _restingSince >= RestTime)
                Merge = Container(index);
            else if (_from < 0)
                PutBeside(index, false);
            return true;
        }

        _resting = -1;
        var after = part == DropPart.After || part == DropPart.Middle && place > _held;
        if (_from < 0) PutBeside(index, after);
        else Hold(DragOrder.Beside(place, _held, after));
        return true;
    }

    /// <summary>What the drop does; run it when the drag has ended.</summary>
    public Action? Finish(string? zone)
    {
        if (IsStale) return null;
        var (host, dragged) = (_host, _dragged);
        if (Merge?.DataContext is { } into) return () => host.Drop(dragged, into, true, zone);
        if (_from < 0)
        {
            if (_beside is not { } beside) return () => host.Drop(dragged, null, false, zone);
            var next = _list.Items[beside.Place];
            return () => host.Place(dragged, next, beside.After);
        }
        // Dropped on an app without resting there: it takes that place.
        var to = _resting >= 0 ? _resting : _held;
        Landing = to;
        if (to == _from) return null;
        var last = to == _list.Items.Count - 1;
        var neighbor = _list.Items[DragOrder.ItemAt(last ? to - 1 : to + 1, _from, to)];
        return () => host.Place(dragged, neighbor, last);
    }

    /// <summary>The pointer has left the list.</summary>
    public void Leave()
    {
        (Merge, Mark, _beside, _resting) = (null, null, null, -1);
        Hold(_from);
    }

    /// <summary>At once: the new order is shown in the same frame.</summary>
    public void Reset()
    {
        Stop();
        _shifts.Clear();
        for (var i = 0; i < _list.Items.Count; i++) Container(i)?.ClearValue(UIElement.RenderTransformProperty);
    }

    private FrameworkElement? Container(int index) =>
        index < 0 ? null : _list.ItemContainerGenerator.ContainerFromIndex(index) as FrameworkElement;

    /// <summary>The place of an item in the layout, whatever moves above it.</summary>
    private Rect? PlaceRect(int place) =>
        Container(place) is { } c ? new Rect((Point)VisualTreeHelper.GetOffset(c), c.RenderSize) : null;

    private int PlaceAt(DragEventArgs e, out DropPart part)
    {
        part = DropPart.After;
        Rect? end = null;
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (PlaceRect(i) is not { } r) continue;
            var p = e.GetPosition((IInputElement)VisualTreeHelper.GetParent(Container(i)!));
            if (r.Contains(p))
            {
                part = DragOrder.PartAt(p.X - r.X, p.Y - r.Y, r.Width, r.Height, Column(Container(i)!));
                return i;
            }
            end = i == _list.Items.Count - 1 && (p.Y > r.Bottom || p.Y >= r.Top && p.X > r.Right) ? r : null;
        }
        return end is null ? -1 : _list.Items.Count - 1; // the empty rest of the last row
    }

    /// <summary>The items stand one above the other (false: side by side, null: in a grid).</summary>
    public static bool? Column(FrameworkElement item) =>
        VisualTreeHelper.GetParent(item) is StackPanel panel ? panel.Orientation == Orientation.Vertical : null;

    private void PutBeside(int index, bool after)
    {
        _beside = (index, after);
        if (Container(index) is { } item) Mark = (item, after);
    }

    private void Hold(int place)
    {
        if (_from < 0 || place == _held || IsStale) return;
        _held = place;
        var animated = SystemParameters.ClientAreaAnimation && _host.AnimatesDrag;
        var line = Container(_from) is { } first ? Column(first) : null;
        var shifts = line is null ? null : DragOrder.Shifts([.. Enumerable.Range(0, _list.Items.Count)
            .Select(i => PlaceRect(i) is { } r ? line.Value ? r.Height : r.Width : 0)], _from, _held);
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (Container(i) is not { } item || PlaceRect(i) is not { } own || PlaceRect(DragOrder.PlaceOf(i, _from, _held)) is not { } to) continue;
            if (shifts is not null) to = Rect.Offset(own, line!.Value ? 0 : shifts[i], line.Value ? shifts[i] : 0);
            if (item.RenderTransform is not TranslateTransform { IsFrozen: false } shift)
            {
                if (own == to) continue;
                item.RenderTransform = shift = new TranslateTransform();
            }
            if (animated && _host.FloatsDrag)
            {
                Send(shift, new Point(to.X - own.X, to.Y - own.Y));
                continue;
            }
            Move(shift, TranslateTransform.XProperty, to.X - own.X, animated);
            Move(shift, TranslateTransform.YProperty, to.Y - own.Y, animated);
        }
    }

    /// <summary>On a spring: an item that has to turn back on its way does so without a jerk.</summary>
    private void Send(TranslateTransform item, Point to)
    {
        if (!_shifts.TryGetValue(item, out var shift)) _shifts[item] = shift = new Shift();
        if (shift.To == to) return;
        shift.Duration = Spring.Duration((to - new Point(shift.X.Value, shift.Y.Value)).Length);
        shift.To = to;
        if (_running) return;
        _running = true;
        _clock.Restart();
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var step = Math.Min(0.05, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        var moving = false;
        foreach (var (item, shift) in _shifts)
        {
            shift.X.Step(shift.To.X, shift.Duration, step);
            shift.Y.Step(shift.To.Y, shift.Duration * Spring.LeadingPart, step); // from row to row on an arc
            if (shift.X.IsAt(shift.To.X, 0.1) && shift.Y.IsAt(shift.To.Y, 0.1))
            {
                shift.X.Set(shift.To.X);
                shift.Y.Set(shift.To.Y);
            }
            else moving = true;
            (item.X, item.Y) = (shift.X.Value, shift.Y.Value);
        }
        if (!moving) Stop();
    }

    private void Stop()
    {
        if (_running) CompositionTarget.Rendering -= OnFrame;
        _running = false;
    }

    private static void Move(TranslateTransform shift, DependencyProperty axis, double to, bool animated) =>
        shift.BeginAnimation(axis, new DoubleAnimation(to, animated ? MoveTime : TimeSpan.Zero)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });

    /// <summary>A list that is longer than its window scrolls when the pointer comes near the end.</summary>
    private void ScrollAtEdge(DragEventArgs e)
    {
        DependencyObject? up = _list;
        while (up is not null and not ScrollViewer) up = VisualTreeHelper.GetParent(up);
        if (up is not ScrollViewer { ScrollableHeight: > 0 } scroll) return;
        var y = e.GetPosition(scroll).Y;
        if (y < ScrollZone) scroll.LineUp();
        else if (y > scroll.ActualHeight - ScrollZone) scroll.LineDown();
    }
}
