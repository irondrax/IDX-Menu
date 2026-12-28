using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using IdxMenu.App.Services;
using IdxMenu.App.ViewModels;
using IdxMenu.App.Views.Styles;
using IdxMenu.Core.Models;
using IdxMenu.Core.Settings;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Interop;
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
    private readonly WindowGrowth _growth;
    private IdxMenu.App.Bar.MenuAnchor _anchor;
    private bool _solid;
    private readonly Veil _veil;

    public StartMenuWindow(StartMenuViewModel vm, AppServices services)
    {
        InitializeComponent();
        _vm = vm;
        _services = services;
        DataContext = vm;
        vm.RequestHide += (_, _) => { if (!vm.KeepOpen) HideMenu(); };
        _focus = new FocusGuard(this, CloseOnFocusLoss);
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewTextInput += OnPreviewTextInput;
        DpiChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(PositionWindow); };

        _growth = new WindowGrowth(this, Root, () => _hwnd, FinishHide);
        Activated += (_, _) => _growth.KeepGlassBelow();
        _veil = new Veil(() => _services.Settings);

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

    /// <summary>The Start button of the Windows taskbar on a monitor; the menu grows out of it.</summary>
    public Func<ScreenRect, ScreenRect?>? WindowsStartButton { get; set; }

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
        Dress(_growth.IsOn);

        // Not on every step of a slider: the old view stays until the changes pause for a moment.
        _refresh.Stop();
        _refresh.Start();
    }

    private void Dress(bool grows)
    {
        if (_growth.IsClosing) return;
        var a = _services.Settings.Appearance;
        _growth.Dress(Line, _solid ? BackdropKind.Solid : MenuAppearance.LookFor(_services.Settings).Backdrop, _services.Theme.IsDark, a.CornerRadius,
            a.ShowBorder ? _services.Theme.AccentRgb : null, grows);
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

    /// <summary>The menu is shown at the taskbar, clear of the settings window, and follows every change.</summary>
    public bool IsPreview => _previewOwner is not null && IsVisible;

    /// <summary>Open for the user: a menu that is closing counts as closed.</summary>
    private bool IsOpen => IsVisible && !_growth.IsClosing;

    /// <summary>
    /// Shows the menu where it opens at the taskbar, without taking the focus; <paramref name="owner"/> makes room. It stays open while settings are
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
        Dress(grows: false);
        ShowActivated = false;
        Show();
        ShowActivated = true;
        PositionWindow();
        return true;
    }

    /// <summary>The settings window was moved or resized.</summary>
    public void FollowOwner()
    {
        if (IsPreview) PositionWindow();
    }

    /// <summary>Place of the preview at the taskbar, in physical pixels; null when it would cover the settings window.</summary>
    private (int X, int Y, int W, int H)? PreviewBounds(Window owner, bool mayMove)
    {
        var hwnd = new WindowInteropHelper(owner).Handle;
        if (_view is null || hwnd == IntPtr.Zero || owner.WindowState != WindowState.Normal || WindowActivator.BoundsOf(hwnd) is not { } o) return null;
        var (cx, cy) = ((o.Left + o.Right) / 2, (o.Top + o.Bottom) / 2);
        var (x, y, w, h) = MenuBounds(cx, cy);
        var (work, _, scale) = WindowActivator.MonitorAt(cx, cy);
        if (y >= o.Bottom || y + h <= o.Top) return (x, y, w, h);
        var gap = (int)Math.Round(PreviewGapDip * scale);
        var alongBar = _edge is TaskbarEdge.Top or TaskbarEdge.Bottom;
        if (PreviewPlacement.AtBar(x, w, alongBar, o.Left, o.Width, gap, work.Left, work.Right, mayMove) is not { } place) return null;
        if (place.SettingsLeft != o.Left) owner.Left += (place.SettingsLeft - o.Left) / scale;
        return (place.MenuLeft, y, w, h);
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
        if (_growth.IsClosing) FinishHide();
        EnsureView();
        _ = _vm.RefreshRecentAsync();

        PositionWindow();
        Dress(WindowGrowth.IsWanted(_services.Settings));
        _focus.Open(() =>
        {
            if (!IsVisible) Show();
            PositionWindow(); // second pass: DPI may have changed when moving to another monitor
        });
        FocusSearch();
        Shown?.Invoke(this, EventArgs.Empty);
    }

    /// <param name="animate">False when something else has to follow at once.</param>
    public void HideMenu(bool animate = true)
    {
        if (!IsVisible) return;
        if (IsOpen)
        {
            _focus.Stop();
            _veil.Hide();
            // A click on the start button also hides the preview, but then the menu has to open.
            if (_previewOwner is null) _hiddenAt = DateTime.UtcNow;
            if (animate && _previewOwner is null && _growth.IsOn)
            {
                _growth.Close();
                return;
            }
        }
        else if (animate) return; // on its way
        FinishHide();
    }

    private void FinishHide()
    {
        if (IsVisible) Hide();
        _growth.End();
        _veil.Hide();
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
            MenuStyle.Tokamak => new TokamakStyleView(),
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
            if (PreviewBounds(_previewOwner, mayMove: false) is { } p) WindowActivator.PlaceTopmost(_hwnd, p.X, p.Y, p.W, p.H);
            else if (IsVisible) HideMenu(); // no room any more
            return;
        }
        var (cx, cy) = WindowActivator.CursorPosition();
        var (x, y, w, h) = MenuBounds(cx, cy);
        WindowActivator.PlaceTopmost(_hwnd, x, y, w, h);
        if (!IsOpen) return;
        var place = new ScreenRect { Left = x, Top = y, Right = x + w, Bottom = y + h };
        _veil.Show(_hwnd, place, _services.Settings.Appearance.CornerRadius);
        if (!_growth.IsOn) return;
        _growth.Open(_anchor.GrowthOf(place, _vm.DpiScale), (x, y, _vm.DpiScale));
    }

    /// <summary>Where the menu opens on the monitor with this point: at the start button or taskbar there (physical pixels).</summary>
    private (int X, int Y, int W, int H) MenuBounds(int cx, int cy)
    {
        var settings = _services.Settings;
        var (work, monitor, scale) = WindowActivator.MonitorAt(cx, cy);
        _vm.DpiScale = scale;

        var anchor = AnchorProvider?.Invoke(cx, cy);
        _solid = anchor is { BarIsSolid: true } && MenuAppearance.FollowsBar(settings);
        ShowSolid(this, _solid);
        if (anchor is { } a)
        {
            (work, _, scale) = WindowActivator.MonitorAt((a.Start.Left + a.Start.Right) / 2, (a.Start.Top + a.Start.Bottom) / 2);
            _vm.DpiScale = scale;
            _edge = a.Edge switch
            {
                BarEdge.Top => TaskbarEdge.Top,
                BarEdge.Left => TaskbarEdge.Left,
                BarEdge.Right => TaskbarEdge.Right,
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
        _anchor = anchor ?? new IdxMenu.App.Bar.MenuAnchor(_edge switch
        {
            TaskbarEdge.Top => BarEdge.Top,
            TaskbarEdge.Left => BarEdge.Left,
            TaskbarEdge.Right => BarEdge.Right,
            _ => BarEdge.Bottom,
        }, default, monitor, centered, false)
        {
            Symbol = WindowsStartButton?.Invoke(monitor)
                // Not known: at the beginning of the menu, or at its middle.
                ?? (centered ? null : new ScreenRect { Left = x, Top = y, Right = x + (int)(48 * scale), Bottom = y + (int)(48 * scale) }),
        };
        return (x, y, w, h);
    }

    private void CloseOnFocusLoss()
    {
        if (_services.Settings.General.CloseOnFocusLoss && !IsPreview && !_vm.KeepOpen) HideMenu();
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
