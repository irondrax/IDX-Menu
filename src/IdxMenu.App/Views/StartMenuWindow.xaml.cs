using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using IdxMenu.App.Services;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Styles;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.Views;

public enum MenuTrigger { Keyboard, StartButton, Tray, Preview }

/// <summary>
/// The menu window. It is created once and only hidden/shown, so opening is instant. The content is
/// the view of the selected style; it is recreated only after the style or layout settings changed.
/// </summary>
public partial class StartMenuWindow : Window
{
    /// <summary>Between the preview and the settings window.</summary>
    private const double PreviewGapDip = 12;

    private readonly StartMenuViewModel _vm;
    private readonly AppServices _services;
    private IntPtr _hwnd;
    private IMenuView? _view;
    private MenuStyle _viewStyle;
    private string? _viewKey;
    private TaskbarEdge _edge = TaskbarEdge.Bottom;
    private DateTime _hiddenAt;
    private readonly DispatcherTimer _refresh;
    private readonly FocusGuard _focus;
    private Window? _previewOwner;
    private readonly DispatcherTimer _closing; // runs while the menu slides back to the edge

    public StartMenuWindow(StartMenuViewModel vm, AppServices services)
    {
        InitializeComponent();
        _vm = vm;
        _services = services;
        DataContext = vm;
        vm.RequestHide += (_, _) => HideMenu();
        _focus = new FocusGuard(this, CloseOnFocusLoss);
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewTextInput += OnPreviewTextInput;
        DpiChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(PositionWindow); };

        // Not the end of the animation: it may never come, e.g. when the computer is being locked.
        _closing = new DispatcherTimer(DispatcherPriority.Normal) { Interval = CloseTime };
        _closing.Tick += (_, _) => FinishHide();

        _refresh = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(150) };
        _refresh.Tick += (_, _) => { _refresh.Stop(); RefreshView(); };

        // The app list changed (raised at the end of a rebuild): lay the menu out again before it is needed.
        vm.PropertyChanged += (_, e) =>
        {
            // Pinned or unpinned while the menu is open: the tiles style grows or shrinks with the pins.
            if (e.PropertyName == nameof(StartMenuViewModel.TileColumns) && IsVisible && _viewStyle == MenuStyle.Tiles)
                Dispatcher.BeginInvoke(() => { if (IsVisible) PositionWindow(); }, DispatcherPriority.Loaded);
            if (e.PropertyName != nameof(StartMenuViewModel.IsLoading)) return;
            _refresh.Stop();
            _refresh.Start();
        };

        // Create the native window now (hidden) so the first open is as fast as every other one.
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    /// <summary>
    /// Set while the IDX bar replaces the taskbar: where the menu should open for a pointer position
    /// (physical pixels). Null = follow the Windows taskbar.
    /// </summary>
    public Func<int, int, IdxMenu.App.Bar.MenuAnchor?>? AnchorProvider { get; set; }

    /// <summary>Raised after the menu was hidden (used to schedule memory trimming).</summary>
    public event EventHandler? Hidden;
    public event EventHandler? Shown;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(_hwnd) is { CompositionTarget: { } target })
            target.BackgroundColor = Colors.Transparent; // let the DWM backdrop shine through
        Backdrop.MakeToolWindow(_hwnd);
        ApplyAppearance();
    }

    /// <summary>Re-applies material/colors; when the change concerns the view, it is built again shortly after.</summary>
    public void ApplyAppearance()
    {
        if (_hwnd == IntPtr.Zero) return;
        var a = _services.Settings.Appearance;
        Backdrop.Apply(_hwnd, MenuAppearance.LookFor(_services.Settings).Backdrop, _services.Theme.IsDark, a.CornerRadius, a.ShowBorder ? _services.Theme.AccentRgb : null);

        // Not on every step of a slider: the old view stays until the changes pause for a moment.
        _refresh.Stop();
        _refresh.Start();
    }

    /// <summary>
    /// Builds an outdated view while nobody waits for it. When hidden it is also laid out once, which loads its
    /// templates and icons – otherwise the first open after a start or a change takes several times as long.
    /// </summary>
    private void RefreshView()
    {
        EnsureView();
        if (IsVisible)
        {
            PositionWindow();
            return;
        }
        var size = _view!.PreferredSize(_services.Settings);
        Root.Measure(size);
        Root.Arrange(new Rect(size));
        Root.UpdateLayout();
    }

    /// <summary>The menu is shown beside the settings window and follows every change.</summary>
    public bool IsPreview => _previewOwner is not null && IsVisible;

    /// <summary>Open for the user: a menu that is sliding out counts as closed.</summary>
    private bool IsOpen => IsVisible && !_closing.IsEnabled;

    /// <summary>
    /// Shows the menu beside <paramref name="owner"/> without taking the focus. It stays open while settings are
    /// changed. Returns false when there is no room for both.
    /// </summary>
    public bool ShowPreview(Window owner, bool mayMove = true)
    {
        if (IsPreview) return true;
        HideMenu(animate: false);
        EnsureView();
        if (PreviewBounds(owner, mayMove) is null) return false;
        _ = _vm.RefreshRecentAsync();
        _previewOwner = owner;
        PositionWindow();
        ShowActivated = false;
        Show();
        ShowActivated = true;
        PositionWindow();
        StopAnimation();
        return true;
    }

    /// <summary>The settings window was moved or resized.</summary>
    public void FollowOwner()
    {
        if (IsPreview) PositionWindow();
    }

    /// <summary>Place of the preview beside the settings window, in physical pixels.</summary>
    private (int X, int Y, int W, int H)? PreviewBounds(Window owner, bool mayMove)
    {
        var hwnd = new WindowInteropHelper(owner).Handle;
        if (_view is null || hwnd == IntPtr.Zero || owner.WindowState != WindowState.Normal || WindowActivator.BoundsOf(hwnd) is not { } o) return null;
        var (work, _, scale) = WindowActivator.MonitorAt((o.Left + o.Right) / 2, (o.Top + o.Bottom) / 2);
        _vm.DpiScale = scale;
        var gap = (int)Math.Round(PreviewGapDip * scale);
        var (w, h) = MenuSize(work.Width, work.Height, scale);
        if (PreviewPlacement.Beside(o.Left, o.Width, w, gap, work.Left, work.Right, mayMove) is not { } place) return null;
        if (place.SettingsLeft != o.Left) owner.Left += (place.SettingsLeft - o.Left) / scale;
        return (place.MenuLeft, Math.Clamp(o.Top, work.Top, Math.Max(work.Top, work.Bottom - h)), w, h);
    }

    /// <summary>Size of the menu in physical pixels, never larger than the work area.</summary>
    private (int W, int H) MenuSize(int workWidth, int workHeight, double scale)
    {
        var settings = _services.Settings;
        var a = settings.Appearance;
        var size = _view!.PreferredSize(settings);
        return ((int)Math.Round(Math.Min(size.Width * a.MenuScale * a.MenuWidth * scale, workWidth - 2 * a.MenuGap * scale)),
                (int)Math.Round(Math.Min(size.Height * a.MenuScale * a.MenuHeight * scale, workHeight - 2 * a.MenuGap * scale)));
    }

    public void Toggle(MenuTrigger trigger)
    {
        if (IsPreview) ShowMenu(trigger); // the real menu, at its own place
        else if (IsOpen) HideMenu();
        // A click on the start button deactivates the menu first (hiding it) – do not reopen right away.
        else if (trigger != MenuTrigger.StartButton || (DateTime.UtcNow - _hiddenAt).TotalMilliseconds > 250)
            ShowMenu(trigger);
    }

    public void ShowMenu(MenuTrigger trigger)
    {
        // A preview becomes the real menu without hiding.
        _previewOwner = null;
        if (_closing.IsEnabled) FinishHide();
        EnsureView();
        _ = _vm.RefreshRecentAsync();

        PositionWindow();
        _focus.Open(() =>
        {
            if (!IsVisible) Show();
            PositionWindow(); // second pass: DPI may have changed when moving to another monitor
        });
        FocusSearch();
        Animate();
        Shown?.Invoke(this, EventArgs.Empty);
    }

    /// <param name="animate">False when something else has to follow at once.</param>
    public void HideMenu(bool animate = true)
    {
        if (!IsVisible) return;
        if (IsOpen)
        {
            _focus.Stop();
            // A click on the start button also hides the preview, but then the menu has to open.
            if (_previewOwner is null) _hiddenAt = DateTime.UtcNow;
            if (animate && _previewOwner is null && Animated)
            {
                Root.IsHitTestVisible = false;
                AnimateBack();
                _closing.Start();
                return;
            }
        }
        else if (animate) return; // on its way
        FinishHide();
    }

    private void FinishHide()
    {
        _closing.Stop();
        if (IsVisible) Hide();
        StopAnimation();
        Root.IsHitTestVisible = true;
        _previewOwner = null;
        _vm.ResetView();
        Hidden?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The settings a view is built from. All others (the bar, the keyboard, updates …) leave it alone: a new view
    /// costs time and leaves several MB behind until the next collection.
    /// </summary>
    public static string ViewKey(AppSettings s)
    {
        var layout = JsonSerializer.SerializeToNode(s.Layout)!.AsObject();
        layout.Remove(nameof(s.Layout.AllAppsView)); // chosen in the menu itself, every view follows it
        return JsonSerializer.Serialize(new
        {
            s.Style, s.Language, layout, s.Appearance, s.General.ShowRecentFiles, s.General.ShowMostUsed,
        });
    }

    private void EnsureView()
    {
        var style = _services.Settings.Style;
        var key = ViewKey(_services.Settings);
        if (_view is not null && _viewKey == key) return;
        _viewStyle = style;
        _viewKey = key;
        UserControl view = style switch
        {
            MenuStyle.Windows11Current => new Windows11StyleView(),
            MenuStyle.Windows7 => new Windows7StyleView(),
            MenuStyle.Kickoff => new KickoffStyleView(),
            MenuStyle.Tiles => new TilesStyleView(),
            _ => new ModernStyleView(),
        };
        view.DataContext = _vm;
        Host.Content = view;
        _view = (IMenuView)view;
        // What is hidden is only known once the bindings have run. A layout before that would create everything there
        // is: all apps in each of their four views, with all their icons.
        Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
    }

    private void FocusSearch()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_view?.SearchBox is { } box)
            {
                box.Focus();
                Keyboard.Focus(box);
            }
        }, DispatcherPriority.Input);
    }

    /// <summary>With the look of the bar the menu is solid whenever the bar is.</summary>
    internal static void ShowSolid(FrameworkElement window, bool solid)
    {
        const string key = "Menu.Tint";
        if (!solid)
        {
            window.Resources.Remove(key);
            return;
        }
        if (Application.Current.Resources[key] is not SolidColorBrush tint) return;
        var c = tint.Color;
        var brush = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        brush.Freeze();
        window.Resources[key] = brush;
    }

    /// <summary>Places the window above the start button / taskbar of the monitor under the pointer.</summary>
    private void PositionWindow()
    {
        if (_view is null || _hwnd == IntPtr.Zero) return;
        if (_previewOwner is not null)
        {
            ShowSolid(this, false);
            if (PreviewBounds(_previewOwner, mayMove: false) is { } p) WindowActivator.PlaceTopmost(_hwnd, p.X, p.Y, p.W, p.H);
            else if (IsVisible) HideMenu(); // no room any more
            return;
        }
        var settings = _services.Settings;
        var (cx, cy) = WindowActivator.CursorPosition();
        var (work, _, scale) = WindowActivator.MonitorAt(cx, cy);
        _vm.DpiScale = scale;

        var anchor = AnchorProvider?.Invoke(cx, cy);
        ShowSolid(this, anchor is { BarIsSolid: true } && MenuAppearance.FollowsBar(settings));
        if (anchor is { } a)
        {
            (work, _, scale) = WindowActivator.MonitorAt((a.Start.Left + a.Start.Right) / 2, (a.Start.Top + a.Start.Bottom) / 2);
            _vm.DpiScale = scale;
            _edge = a.Edge switch
            {
                Core.Taskbar.Bar.BarEdge.Top => TaskbarEdge.Top,
                Core.Taskbar.Bar.BarEdge.Left => TaskbarEdge.Left,
                Core.Taskbar.Bar.BarEdge.Right => TaskbarEdge.Right,
                _ => TaskbarEdge.Bottom,
            };
            // The work area may include the bar (auto-hide, no reserved space): keep clear of it.
            switch (_edge)
            {
                case TaskbarEdge.Top: work.Top = Math.Max(work.Top, a.Start.Bottom); break;
                case TaskbarEdge.Left: work.Left = Math.Max(work.Left, a.Start.Right); break;
                case TaskbarEdge.Right: work.Right = Math.Min(work.Right, a.Start.Left); break;
                default: work.Bottom = Math.Min(work.Bottom, a.Start.Top); break;
            }
        }
        else
        {
            var taskbar = TaskbarInfo.Primary;
            _edge = taskbar?.Edge ?? TaskbarEdge.Bottom;
        }

        int x, y;
        var (w, h) = MenuSize(work.Width, work.Height, scale);
        var gap = (int)Math.Round(settings.Appearance.MenuGap * scale);

        var centered = settings.Appearance.Placement switch
        {
            MenuPlacement.Center => true,
            MenuPlacement.Left => false,
            // With the IDX bar: above the start island, except for a centered dock.
            _ when anchor is not null => settings.Taskbar.Bar.Layout == Core.Taskbar.Bar.BarLayoutKind.Dock,
            _ => TaskbarInfo.IsCentered,
        };
        var startX = anchor is { } sa ? Math.Max(work.Left + gap, sa.Start.Left) : work.Left + gap;

        switch (_edge)
        {
            case TaskbarEdge.Top:
                y = work.Top + gap;
                x = centered ? work.Left + (work.Width - w) / 2 : startX;
                break;
            case TaskbarEdge.Left:
                x = work.Left + gap;
                y = work.Top + gap;
                break;
            case TaskbarEdge.Right:
                x = work.Right - w - gap;
                y = work.Top + gap;
                break;
            default:
                y = work.Bottom - h - gap;
                x = centered ? work.Left + (work.Width - w) / 2 : startX;
                break;
        }
        // "Center" is the middle of the bar on every edge. Otherwise, with the Start button between the apps, the
        // menu opens centered at it or at the bar (see MenuAnchor); "left" wins on a horizontal bar.
        if (_edge is TaskbarEdge.Left or TaskbarEdge.Right)
        {
            if (settings.Appearance.Placement == MenuPlacement.Center)
                y = anchor is { } bar ? (bar.Monitor.Top + bar.Monitor.Bottom - h) / 2 : work.Top + (work.Height - h) / 2;
            else if (anchor is { CenterOnStart: true } at)
                y = (at.Start.Top + at.Start.Bottom - h) / 2;
        }
        else if (anchor is { CenterOnStart: true } at && settings.Appearance.Placement == MenuPlacement.FollowTaskbar)
        {
            x = (at.Start.Left + at.Start.Right - w) / 2;
        }
        x = Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - w));
        y = Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - h));

        WindowActivator.PlaceTopmost(_hwnd, x, y, w, h);
    }

    /// <summary>Where the menu comes from: the edge with the taskbar or the bar.</summary>
    public static Vector SlideFrom(TaskbarEdge edge) => edge switch
    {
        TaskbarEdge.Left => new(-SlideDistance, 0),
        TaskbarEdge.Top => new(0, -SlideDistance),
        TaskbarEdge.Right => new(SlideDistance, 0),
        _ => new(0, SlideDistance),
    };

    private const double SlideDistance = 64;
    private static readonly TimeSpan CloseTime = TimeSpan.FromMilliseconds(150);

    private bool Animated => _services.Settings.Appearance.Animations && SystemParameters.ClientAreaAnimation;

    private void Animate()
    {
        StopAnimation(); // the edge may have changed since the last time
        if (!Animated) return;
        var from = SlideFrom(_edge);
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase() });
        Slide.BeginAnimation(TranslateTransform.XProperty, Move(from.X));
        Slide.BeginAnimation(TranslateTransform.YProperty, Move(from.Y));

        static DoubleAnimation Move(double start) =>
            new(start, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } };
    }

    /// <summary>The same way back, from wherever the menu is: it may still be sliding in.</summary>
    private void AnimateBack()
    {
        var to = SlideFrom(_edge);
        Root.BeginAnimation(OpacityProperty, Back(0));
        Slide.BeginAnimation(TranslateTransform.XProperty, Back(to.X));
        Slide.BeginAnimation(TranslateTransform.YProperty, Back(to.Y));

        static DoubleAnimation Back(double end) =>
            new(end, CloseTime) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
    }

    private void StopAnimation()
    {
        Root.BeginAnimation(OpacityProperty, null);
        Slide.BeginAnimation(TranslateTransform.XProperty, null);
        Slide.BeginAnimation(TranslateTransform.YProperty, null);
    }

    private void CloseOnFocusLoss()
    {
        if (_services.Settings.General.CloseOnFocusLoss && !IsPreview) HideMenu();
    }

    /// <summary>The bar was clicked beside the Start button. It never takes the focus, so the menu has to be told.</summary>
    public void OnBarClicked() => CloseOnFocusLoss();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                if (_vm.IsPowerMenuOpen) _vm.IsPowerMenuOpen = false;
                else if (_vm.IsFolderOpen) _vm.OpenFolder = null;
                else if (_vm.IsCategoryOpen) _vm.OpenCategory = null;
                else if (_vm.IsSearching) _vm.SearchText = string.Empty;
                else if (_vm.ShowAllApps) _vm.ShowAllApps = false;
                else if (_vm.ShowAllPrograms) _vm.ShowAllPrograms = false;
                else HideMenu();
                e.Handled = true;
                break;
            case Key.Down when _vm.IsSearching:
                _vm.MoveSelection(1);
                e.Handled = true;
                break;
            case Key.Up when _vm.IsSearching:
                _vm.MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter when _vm.IsSearching:
                _vm.ExecuteSelectedCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Up or Key.Down or Key.Left or Key.Right:
                e.Handled = ArrowKeys.Move(e.Key, Host, _view?.SearchBox, _vm);
                break;
            case Key.PageDown when !_vm.IsSearching:
                _vm.ChangePinPage(1);
                break;
            case Key.PageUp when !_vm.IsSearching:
                _vm.ChangePinPage(-1);
                break;
        }
    }

    /// <summary>Typing anywhere in the menu goes to the search box (like the Windows start menu).</summary>
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (_view?.SearchBox is not { } box || Keyboard.FocusedElement is TextBox || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]))
            return;
        box.Focus();
        box.Text += e.Text;
        box.CaretIndex = box.Text.Length;
        e.Handled = true;
    }
}
