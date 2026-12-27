using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using IdxMenu.App.ViewModels;
using IdxMenu.Core.Models;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>
/// Shows the current letter next to the scroll bar while an alphabetical list is scrolled, as phones do.
/// Finds the scroll viewer around the list itself, so it works in every menu style.
/// </summary>
public sealed class ScrollLetter
{
    private const double BubbleSize = 48;

    private readonly FrameworkElement _list;
    private readonly Func<ScrollViewer, string?> _letterAt;
    private ScrollViewer? _viewer;
    private Bubble? _bubble;

    /// <param name="list">The element holding the lists; the hidden ones are ignored.</param>
    /// <param name="letterAt">For a list that knows its letters itself.</param>
    public ScrollLetter(FrameworkElement list, Func<ScrollViewer, string?>? letterAt = null)
    {
        _list = list;
        _letterAt = letterAt ?? (viewer => LetterAt(list, viewer));
        if (list.IsLoaded) Attach();
        list.Loaded += (_, _) => Attach();
        list.Unloaded += (_, _) => Detach();
        list.IsVisibleChanged += (_, e) => { if (e.NewValue is false) _bubble?.Hide(); };
    }

    private void Attach()
    {
        Detach();
        for (var p = VisualTreeHelper.GetParent(_list); p is not null && _viewer is null; p = VisualTreeHelper.GetParent(p))
            _viewer = p as ScrollViewer;
        if (_viewer is not null) _viewer.ScrollChanged += OnScrollChanged;
    }

    private void Detach()
    {
        if (_viewer is not null) _viewer.ScrollChanged -= OnScrollChanged;
        _viewer = null;
        _bubble?.Remove();
        _bubble = null;
    }

    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // Only real scrolling, not a list that changed its length.
        if (_viewer is null || !ReferenceEquals(e.OriginalSource, _viewer) || e.VerticalChange == 0 || e.ExtentHeightChange != 0) return;
        if (!_list.IsVisible || _letterAt(_viewer) is not { } letter)
        {
            _bubble?.Hide();
            return;
        }
        if (_bubble is null)
        {
            if (AdornerLayer.GetAdornerLayer(_viewer) is not { } layer) return;
            _bubble = new Bubble(_viewer, layer);
        }
        _bubble.Show(letter);
    }

    /// <summary>
    /// The letter beside the scroll bar's thumb: at the top of the visible part when scrolled to the start, at its
    /// bottom when scrolled to the end, so the last letters come up too. Null outside of the list.
    /// </summary>
    public static string? LetterAt(DependencyObject list, ScrollViewer viewer)
    {
        if (viewer.ScrollableHeight <= 0) return null;
        var line = viewer.VerticalOffset / viewer.ScrollableHeight * viewer.ViewportHeight;
        string? letter = null;
        foreach (var section in Sections(list))
        {
            if (section.TranslatePoint(default, viewer).Y > line + 1) break;
            letter = section switch
            {
                GroupItem { Content: CollectionViewGroup group } => group.Name?.ToString(),
                _ => section.DataContext is ProgramNodeViewModel node ? AppEntry.LetterOf(node.Name) : null,
            };
        }
        return letter;
    }

    /// <summary>The letter groups (grid, list) or the top entries (folders) from top to bottom; categories have none.</summary>
    private static IEnumerable<FrameworkElement> Sections(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { Visibility: not Visibility.Visible } or ContentPresenter) continue;
            if (child is GroupItem or TreeViewItem) yield return (FrameworkElement)child;
            else foreach (var section in Sections(child)) yield return section;
        }
    }

    private sealed class Bubble : Adorner
    {
        private readonly ScrollViewer _viewer;
        private readonly AdornerLayer _layer;
        private readonly Border _border;
        private readonly SmoothText _text;

        public Bubble(ScrollViewer viewer, AdornerLayer layer) : base(viewer)
        {
            _viewer = viewer;
            _layer = layer;
            IsHitTestVisible = false;
            Opacity = 0;
            _text = new SmoothText
            {
                FontSize = 22, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            _text.SetResourceReference(SmoothText.ForegroundProperty, "Accent.Foreground");
            _text.SetResourceReference(SmoothText.FontFamilyProperty, "DisplayFont");
            // A drop pointing at the scroll bar.
            _border = new Border
            {
                Width = BubbleSize, Height = BubbleSize, Child = _text,
                CornerRadius = new CornerRadius(BubbleSize / 2, BubbleSize / 2, 6, BubbleSize / 2),
            };
            _border.SetResourceReference(Border.BackgroundProperty, "Accent");
            AddVisualChild(_border);
            layer.Add(this);
        }

        public void Show(string letter)
        {
            _text.Text = letter;
            InvalidateArrange();
            var fade = new DoubleAnimationUsingKeyFrames();
            fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(800))));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1050))));
            BeginAnimation(OpacityProperty, fade);
        }

        public void Hide()
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = 0;
        }

        public void Remove()
        {
            Hide();
            _layer.Remove(this);
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _border;

        protected override Size MeasureOverride(Size constraint)
        {
            _border.Measure(new Size(BubbleSize, BubbleSize));
            return _viewer.RenderSize;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var height = _viewer.ActualHeight;
            var fraction = _viewer.ScrollableHeight > 0 ? _viewer.VerticalOffset / _viewer.ScrollableHeight : 0;
            var thumb = _viewer.ExtentHeight > 0 ? height * _viewer.ViewportHeight / _viewer.ExtentHeight : 0;
            // The tip of the drop at the middle of the thumb.
            var y = thumb / 2 + fraction * (height - thumb) - BubbleSize;
            _border.Arrange(new Rect(_viewer.ActualWidth - BubbleSize - 14, Math.Clamp(y, 0, Math.Max(0, height - BubbleSize)), BubbleSize, BubbleSize));
            return finalSize;
        }
    }
}
