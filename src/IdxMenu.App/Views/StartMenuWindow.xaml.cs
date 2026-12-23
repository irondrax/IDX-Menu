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
    private TaskbarEdge _edge = TaskbarEdge.Bottom;
    private DateTime _hiddenAt;
    private readonly DispatcherTimer _refresh;
    private bool _viewOutdated;
    private readonly DispatcherTimer _focusCheck;
    private bool _opening;
    private bool _hadFocus;
    private IntPtr? _openedOver; // the active window, when Windows did not let the menu become it
    private Window? _previewOwner;

    public StartMenuWindow(StartMenuViewModel vm, AppServices services)
    {
        InitializeComponent();
        _vm = vm;
        _services = services;
        DataContext = vm;
        vm.RequestHide += (_, _) => HideMenu();
        Deactivated += OnDeactivated;
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewTextInput += OnPreviewTextInput;
        DpiChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(PositionWindow); };

        _refresh = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(150) };
        _refresh.Tick += (_, _) => { _refresh.Stop(); RefreshView(); };

        // Windows does not always report that the menu lost the focus (see OnDeactivated).
        _focusCheck = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(100) };
        _focusCheck.Tick += (_, _) => CheckFocus();

        // The app list changed (raised at the end of a rebuild): lay the menu out again before it is needed.
        vm.PropertyChanged += (_, e) =>
        {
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

    /// <summary>Re-applies material/colors and builds the view again (shortly after) so layout changes take effect.</summary>
    public void ApplyAppearance()
    {
        if (_hwnd == IntPtr.Zero) return;
        var a = _services.Settings.Appearance;
        Backdrop.Apply(_hwnd, MenuAppearance.LookFor(_services.Settings).Backdrop, _services.Theme.IsDark, a.CornerRadius, a.ShowBorder ? _services.Theme.AccentRgb : null);

        // Not on every step of a slider: the old view stays until the changes pause for a moment.
        _viewOutdated = true;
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

    /// <summary>
    /// Shows the menu beside <paramref name="owner"/> without taking the focus. It stays open while settings are
    /// changed. Returns false when there is no room for both.
    /// </summary>
    public bool ShowPreview(Window owner, bool mayMove = true)
    {
        if (IsPreview) return true;
        HideMenu();
        EnsureView();
        if (PreviewBounds(owner, mayMove) is null) return false;
        _ = _vm.RefreshRecentAsync();
        _previewOwner = owner;
        PositionWindow();
        ShowActivated = false;
        Show();
        ShowActivated = true;
        PositionWindow();
        Root.BeginAnimation(OpacityProperty, null);
        Slide.BeginAnimation(TranslateTransform.YProperty, null);
        Root.Opacity = 1;
        Slide.Y = 0;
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
        else if (IsVisible) HideMenu();
        // A click on the start button deactivates the menu first (hiding it) – do not reopen right away.
        else if (trigger != MenuTrigger.StartButton || (DateTime.UtcNow - _hiddenAt).TotalMilliseconds > 250)
            ShowMenu(trigger);
    }

    public void ShowMenu(MenuTrigger trigger)
    {
        // A preview becomes the real menu without hiding.
        _previewOwner = null;
        EnsureView();
        _ = _vm.RefreshRecentAsync();

        PositionWindow();
        _opening = true;
        try
        {
            if (!IsVisible) Show();
            PositionWindow(); // second pass: DPI may have changed when moving to another monitor
            WindowActivator.Activate(_hwnd);
            Activate();
        }
        finally
        {
            _opening = false;
        }
        _hadFocus = WindowActivator.IsForeground(_hwnd);
        _openedOver = null;
        _focusCheck.Start();
        FocusSearch();
        Animate();
        Shown?.Invoke(this, EventArgs.Empty);
    }

    public void HideMenu()
    {
        if (!IsVisible) return;
        _focusCheck.Stop();
        Hide();
        // A click on the start button also hides the preview, but then the menu has to open.
        if (_previewOwner is null) _hiddenAt = DateTime.UtcNow;
        _previewOwner = null;
        _vm.ResetView();
        Hidden?.Invoke(this, EventArgs.Empty);
    }

    private void EnsureView()
    {
        var style = _services.Settings.Style;
        if (_view is not null && _viewStyle == style && !_viewOutdated) return;
        _viewStyle = style;
        _viewOutdated = false;
        UserControl view = style switch
        {
            MenuStyle.Windows11Current => new Windows11StyleView(),
            MenuStyle.Windows7 => new Windows7StyleView(),
            MenuStyle.Kickoff => new KickoffStyleView(),
            _ => new ModernStyleView(),
        };
        view.DataContext = _vm;
        Host.Content = view;
        _view = (IMenuView)view;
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
    private void ShowSolid(bool solid)
    {
        const string key = "Menu.Tint";
        if (!solid)
        {
            Resources.Remove(key);
            return;
        }
        if (Application.Current.Resources[key] is not SolidColorBrush tint) return;
        var c = tint.Color;
        var brush = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        brush.Freeze();
        Resources[key] = brush;
    }

    /// <summary>Places the window above the start button / taskbar of the monitor under the pointer.</summary>
    private void PositionWindow()
    {
        if (_view is null || _hwnd == IntPtr.Zero) return;
        if (_previewOwner is not null)
        {
            ShowSolid(false);
            if (PreviewBounds(_previewOwner, mayMove: false) is { } p) WindowActivator.PlaceTopmost(_hwnd, p.X, p.Y, p.W, p.H);
            else if (IsVisible) HideMenu(); // no room any more
            return;
        }
        var settings = _services.Settings;
        var (cx, cy) = WindowActivator.CursorPosition();
        var (work, _, scale) = WindowActivator.MonitorAt(cx, cy);
        _vm.DpiScale = scale;

        var anchor = AnchorProvider?.Invoke(cx, cy);
        ShowSolid(anchor is { BarIsSolid: true } && MenuAppearance.FollowsBar(settings));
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

    private void Animate()
    {
        if (!_services.Settings.Appearance.Animations || SystemParameters.ClientAreaAnimation == false)
        {
            Root.Opacity = 1;
            Slide.Y = 0;
            return;
        }
        var offset = _edge == TaskbarEdge.Top ? -24 : 24;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
        Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(offset, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        // While the menu opens, Windows passes the activation back and forth: closing here made the menu vanish at
        // once, and the hidden window kept the focus. When it is a false alarm, CheckFocus notices the real one.
        if (_opening || WindowActivator.IsForeground(_hwnd)) return;
        CloseOnFocusLoss();
    }

    private void CheckFocus()
    {
        if (!IsVisible || IsPreview) _focusCheck.Stop();
        else if (WindowActivator.IsForeground(_hwnd)) _hadFocus = true;
        else if (_hadFocus) CloseOnFocusLoss();
        else if (_openedOver is null)
        {
            // Did not get the focus when it opened: one more try, then leave the others alone.
            WindowActivator.Activate(_hwnd);
            _openedOver = WindowActivator.Foreground;
        }
        else if (WindowActivator.Foreground != _openedOver) CloseOnFocusLoss();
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
