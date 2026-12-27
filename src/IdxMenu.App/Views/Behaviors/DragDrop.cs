using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using IdxMenu.App.ViewModels;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>
/// Attached behavior that makes the items of an ItemsControl draggable and the control a drop target.
/// Usage: <c>b:DragReorder.Host="{Binding}"</c> (an <see cref="IDragDropHost"/>), optional
/// <c>b:DragReorder.Zone="folder"</c> and <c>b:DragReorder.IsSource="False"</c>.
/// </summary>
public static class DragReorder
{
    private const string Format = "IDX-Menu.Item";

    public static readonly DependencyProperty HostProperty = DependencyProperty.RegisterAttached(
        "Host", typeof(IDragDropHost), typeof(DragReorder), new PropertyMetadata(null, OnHostChanged));

    public static readonly DependencyProperty ZoneProperty = DependencyProperty.RegisterAttached(
        "Zone", typeof(string), typeof(DragReorder), new PropertyMetadata(null));

    public static readonly DependencyProperty IsSourceProperty = DependencyProperty.RegisterAttached(
        "IsSource", typeof(bool), typeof(DragReorder), new PropertyMetadata(true));

    public static readonly DependencyProperty IsTargetProperty = DependencyProperty.RegisterAttached(
        "IsTarget", typeof(bool), typeof(DragReorder), new PropertyMetadata(true));

    /// <summary>The items make way while one is dragged over them, see <see cref="LiveReorder"/>.</summary>
    public static readonly DependencyProperty IsLiveProperty = DependencyProperty.RegisterAttached(
        "IsLive", typeof(bool), typeof(DragReorder), new PropertyMetadata(false));

    public static bool GetIsLive(DependencyObject d) => (bool)d.GetValue(IsLiveProperty);
    public static void SetIsLive(DependencyObject d, bool value) => d.SetValue(IsLiveProperty, value);

    private static LiveReorder? _live;

    private static readonly DependencyProperty StartPointProperty = DependencyProperty.RegisterAttached(
        "StartPoint", typeof(Point?), typeof(DragReorder), new PropertyMetadata(null));

    private static readonly DependencyProperty StartItemProperty = DependencyProperty.RegisterAttached(
        "StartItem", typeof(object), typeof(DragReorder), new PropertyMetadata(null));

    public static IDragDropHost? GetHost(DependencyObject d) => (IDragDropHost?)d.GetValue(HostProperty);
    public static void SetHost(DependencyObject d, IDragDropHost? value) => d.SetValue(HostProperty, value);
    public static string? GetZone(DependencyObject d) => (string?)d.GetValue(ZoneProperty);
    public static void SetZone(DependencyObject d, string? value) => d.SetValue(ZoneProperty, value);
    public static bool GetIsSource(DependencyObject d) => (bool)d.GetValue(IsSourceProperty);
    public static void SetIsSource(DependencyObject d, bool value) => d.SetValue(IsSourceProperty, value);
    public static bool GetIsTarget(DependencyObject d) => (bool)d.GetValue(IsTargetProperty);
    public static void SetIsTarget(DependencyObject d, bool value) => d.SetValue(IsTargetProperty, value);

    private static void OnHostChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;
        element.PreviewMouseLeftButtonDown -= OnMouseDown;
        element.PreviewMouseMove -= OnMouseMove;
        element.PreviewMouseLeftButtonUp -= OnMouseUp;
        element.DragOver -= OnDragOver;
        element.DragLeave -= OnDragLeave;
        element.Drop -= OnDrop;
        if (e.NewValue is null) return;
        element.PreviewMouseLeftButtonDown += OnMouseDown;
        element.PreviewMouseMove += OnMouseMove;
        element.PreviewMouseLeftButtonUp += OnMouseUp;
        element.DragOver += OnDragOver;
        element.DragLeave += OnDragLeave;
        element.Drop += OnDrop;
        element.AllowDrop = true;
    }

    private static void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (!GetIsSource(element)) return;
        var item = ItemAt(element, e.OriginalSource as DependencyObject);
        element.SetValue(StartItemProperty, item);
        element.SetValue(StartPointProperty, item is null ? null : e.GetPosition(element));
    }

    private static void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.SetValue(StartPointProperty, null);
        element.SetValue(StartItemProperty, null);
    }

    private static void OnMouseMove(object sender, MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (e.LeftButton != MouseButtonState.Pressed || element.GetValue(StartPointProperty) is not Point start) return;
        var item = element.GetValue(StartItemProperty);
        if (item is null) return;

        var delta = e.GetPosition(element) - start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance * 2)
            return;

        element.SetValue(StartPointProperty, null);
        element.SetValue(StartItemProperty, null);
        // Release the button's capture so it does not stay "pressed" or click after the drop.
        Mouse.Capture(null);
        var source = ContainerAt(element, e.OriginalSource as DependencyObject);
        if (!ReferenceEquals(source?.DataContext, item)) source = (element as ItemsControl)?.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
        var floats = GetHost(element)?.FloatsDrag == true;
        _card = floats && source is not null ? DragCard.Lift(source) : null;
        _drop = null;
        // Its place stays free. In a list that does not change by dragging, it stays.
        if (source is not null) source.Opacity = _card is not null && GetIsLive(element) ? 0 : 0.4;
        if (_card is not null) element.GiveFeedback += OnGiveFeedback;
        GetHost(element)?.DragStarts();
        try
        {
            DragDrop.DoDragDrop(element, new DataObject(Format, item), DragDropEffects.Move);
        }
        finally
        {
            element.GiveFeedback -= OnGiveFeedback;
            var (card, drop) = (_card, _drop);
            (_card, _drop) = (null, null);
            source?.ClearValue(UIElement.OpacityProperty);
            _live?.Reset();
            _live = null;
            ShowMark(null);
            ShowMerge(null);
            if (card is not null)
            {
                // Nowhere: back to where it was.
                if (drop is null && GetIsLive(element) && element is ItemsControl own) drop = new Dropped(own, own.Items.IndexOf(item), null);
                // After the drop has done its work: the lists are made anew by it.
                element.Dispatcher.BeginInvoke(() => Land(card, item, drop));
            }
        }
    }

    private static DragCard? _card;
    private static Dropped? _drop;

    /// <summary>Where the floating item was dropped.</summary>
    /// <param name="Into">The item that took it in.</param>
    private sealed record Dropped(ItemsControl? List, int Index, FrameworkElement? Into);

    /// <summary>The floating item says enough: no other pointer beside it.</summary>
    private static void OnGiveFeedback(object sender, GiveFeedbackEventArgs e)
    {
        if (e.Effects == DragDropEffects.None) return;
        e.UseDefaultCursors = false;
        Mouse.SetCursor(Cursors.Arrow);
        e.Handled = true;
    }

    private static void Land(DragCard card, object item, Dropped? drop)
    {
        drop?.List?.UpdateLayout();
        // The list was made anew: another container may stand for the folder now.
        var into = drop?.List is { } made && drop.Into is not null ? made.ItemContainerGenerator.ContainerFromIndex(drop.Index) as FrameworkElement : drop?.Into;
        if (into is not null && PresentationSource.FromVisual(into) is not null)
        {
            card.LandOn(into, fades: true, () => { });
            return;
        }
        if (drop?.List is not { } list || drop.Into is not null || Hide(list, list.Items.IndexOf(item) is >= 0 and var same ? same : drop.Index) is not { } place)
        {
            card.Vanish();
            return;
        }
        card.LandOn(place, fades: false, () => place.ClearValue(UIElement.OpacityProperty));
    }

    /// <summary>The place of an item once the dragged one has left the list for it.</summary>
    private static int PlaceAfter(ItemsControl list, FrameworkElement folder, object dragged)
    {
        int at = list.ItemContainerGenerator.IndexFromContainer(folder), from = list.Items.IndexOf(dragged);
        return from >= 0 && from < at ? at - 1 : at;
    }

    /// <summary>Not seen until the floating item has arrived.</summary>
    private static FrameworkElement? Hide(ItemsControl list, int index)
    {
        if (index < 0 || index >= list.Items.Count || list.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement place
            || PresentationSource.FromVisual(place) is null) return null;
        place.Opacity = 0;
        return place;
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var host = GetHost(element);
        var dragged = e.Data.GetData(Format);
        if (GetIsLive(element) && element is ItemsControl list && host is not null && dragged is not null)
        {
            if (!ReferenceEquals(_live?.List, list))
            {
                _live?.Reset();
                _live = new LiveReorder(list, host, dragged);
            }
            e.Effects = _live!.Over(e) ? DragDropEffects.Move : DragDropEffects.None;
            ShowMerge(_live.Merge);
            ShowMark(_live.Mark);
            e.Handled = true;
            return;
        }
        var container = ContainerAt(element, e.OriginalSource as DependencyObject);
        var target = container?.DataContext ?? OwnContext(element, host);
        e.Effects = GetIsTarget(element) && host is not null && dragged is not null && host.CanDrop(dragged, target)
            ? DragDropEffects.Move
            : DragDropEffects.None;
        ShowMerge(e.Effects != DragDropEffects.None && container is not null && IsInto(container, e.GetPosition(container))
                  && host!.CanMerge(dragged!, target) ? container : null);
        e.Handled = true;
    }

    private static void OnDragLeave(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (ReferenceEquals(_live?.List, element))
        {
            // Also comes when the pointer goes from one item to the next.
            if (new Rect(element.RenderSize).Contains(e.GetPosition(element))) return;
            _live!.Leave();
            ShowMark(null);
        }
        ShowMerge(null);
    }

    private static void OnDrop(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var host = GetHost(element);
        var dragged = e.Data.GetData(Format);
        if (host is null || dragged is null || !GetIsTarget(element)) return;
        if (ReferenceEquals(_live?.List, element))
        {
            e.Handled = true;
            var finish = _live!.Over(e) ? _live.Finish(GetZone(element)) : null;
            _drop = new Dropped(_live.List, _live.Merge is { } folder ? PlaceAfter(_live.List, folder, dragged) : _live.Landing, _live.Merge);
            ShowMerge(null);
            if (finish is not null) element.Dispatcher.BeginInvoke(finish);
            return;
        }

        var container = ContainerAt(element, e.OriginalSource as DependencyObject);
        var target = container?.DataContext ?? OwnContext(element, host);
        if (!host.CanDrop(dragged, target)) return;

        var into = container is not null && IsInto(container, e.GetPosition(container));
        ShowMerge(null);
        _drop = new Dropped(null, -1, into ? container : null);
        e.Handled = true;
        // Let the drag loop finish before the collections are rebuilt.
        element.Dispatcher.BeginInvoke(() => host.Drop(dragged, target, into, GetZone(element)));
    }

    /// <summary>
    /// The middle of an item takes the dragged one in, its edges only change the order. A row of a list has its edges
    /// above and below, whatever the horizontal position.
    /// </summary>
    public static bool IsInto(FrameworkElement container, Point p)
    {
        double w = container.ActualWidth, h = container.ActualHeight;
        if (w > h * 3) return p.Y > h * 0.25 && p.Y < h * 0.75;
        return p.X > w * 0.2 && p.X < w * 0.8 && p.Y > h * 0.12 && p.Y < h * 0.88;
    }

    private static MergeAdorner? _merge;

    /// <summary>Marks the item that would form a folder with the dragged one (null = none).</summary>
    private static void ShowMerge(FrameworkElement? target)
    {
        if (ReferenceEquals(_merge?.AdornedElement, target)) return;
        _card?.StepBack(target is not null);
        if (_merge is not null) (VisualTreeHelper.GetParent(_merge) as AdornerLayer)?.Remove(_merge);
        _merge = null;
        if (target is null || AdornerLayer.GetAdornerLayer(target) is not { } layer) return;
        layer.Add(_merge = new MergeAdorner(target));
    }

    private static MarkAdorner? _mark;

    /// <summary>Marks where an app from another list would be put (null = nowhere).</summary>
    private static void ShowMark((FrameworkElement Item, bool After)? at)
    {
        if (_mark is not null && at is { } same && ReferenceEquals(_mark.AdornedElement, same.Item) && _mark.After == same.After) return;
        if (_mark is not null) (VisualTreeHelper.GetParent(_mark) as AdornerLayer)?.Remove(_mark);
        _mark = null;
        if (at is not { } place || AdornerLayer.GetAdornerLayer(place.Item) is not { } layer) return;
        layer.Add(_mark = new MarkAdorner(place.Item, place.After));
    }

    private sealed class MarkAdorner : Adorner
    {
        public MarkAdorner(FrameworkElement target, bool after) : base(target) => (After, IsHitTestVisible) = (after, false);

        public bool After { get; }

        protected override void OnRender(DrawingContext dc)
        {
            var element = (FrameworkElement)AdornedElement;
            var accent = element.TryFindResource("Accent") as Brush ?? SystemParameters.WindowGlassBrush;
            double w = element.ActualWidth, h = element.ActualHeight;
            var line = LiveReorder.Column(element) ?? w > h * 3 ? new Rect(6, After ? h - 1.5 : -1.5, w - 12, 3) : new Rect(After ? w - 1.5 : -1.5, 6, 3, h - 12);
            dc.DrawRoundedRectangle(accent, null, line, 1.5, 1.5);
        }
    }

    private sealed class MergeAdorner : Adorner
    {
        public MergeAdorner(FrameworkElement target) : base(target) => IsHitTestVisible = false;

        protected override void OnRender(DrawingContext dc)
        {
            var element = (FrameworkElement)AdornedElement;
            var accent = (element.TryFindResource("Accent") as SolidColorBrush)?.Color ?? SystemParameters.WindowGlassColor;
            var fill = new SolidColorBrush(accent) { Opacity = 0.28 };
            var bounds = new Rect(element.RenderSize);
            if (bounds.Width > 6 && bounds.Height > 6) bounds.Inflate(-2, -2);
            dc.DrawRoundedRectangle(fill, new Pen(new SolidColorBrush(accent), 2), bounds, 8, 8);
        }
    }

    /// <summary>
    /// Dropping on the empty area of a nested list (e.g. an open folder) targets that list's own data context.
    /// </summary>
    private static object? OwnContext(FrameworkElement element, IDragDropHost? host) =>
        element.DataContext is { } dc && !ReferenceEquals(dc, host) ? dc : null;

    private static object? ItemAt(FrameworkElement root, DependencyObject? source) =>
        ContainerAt(root, source)?.DataContext;

    /// <summary>The item container (direct child generated by the ItemsControl) under the pointer.</summary>
    private static FrameworkElement? ContainerAt(FrameworkElement root, DependencyObject? source)
    {
        if (root is not ItemsControl items) return null;
        var current = source;
        while (current is not null && current != root)
        {
            if (current is FrameworkElement fe and not GroupItem && items.ItemContainerGenerator.ItemFromContainer(fe) != DependencyProperty.UnsetValue)
                return fe;
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return null;
    }
}
