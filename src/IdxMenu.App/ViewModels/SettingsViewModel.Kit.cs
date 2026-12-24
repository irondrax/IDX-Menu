using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.ViewModels;

/// <summary>First page: the building kit. The start menu is <see cref="Style"/>.</summary>
public sealed partial class SettingsViewModel
{
    public IReadOnlyList<KitBar> KitBars { get; } = Enum.GetValues<KitBar>();

    public KitBar KitBar { get => BuildingKit.Bar(S); set => Build(value, BuildingKit.Bar, BuildingKit.SetBar); }
    public bool KitFloating { get => BuildingKit.IsFloating(S); set => Build(value, BuildingKit.IsFloating, BuildingKit.SetFloating); }
    public bool KitTransparent { get => BuildingKit.IsTransparent(S); set => Build(value, BuildingKit.IsTransparent, BuildingKit.SetTransparent); }
    public bool CanChooseFloating => BuildingKit.CanChooseFloating(S);

    public string KitFloatingText => Loc.Get(KitBar switch
    {
        KitBar.Windows => "Kit_Floating_Windows",
        KitBar.Full => "Kit_Floating_Desc",
        _ => "Kit_Floating_Always",
    });

    private void Build<T>(T value, Func<AppSettings, T> getter, Action<AppSettings, T> setter)
    {
        if (EqualityComparer<T>.Default.Equals(getter(S), value)) return;
        setter(S, value);
        _app.OnSettingsChanged(rebuildMenu: false);
        RefreshAll(); // one brick is several settings of the other pages
    }

    /// <summary>The other pages change the same settings.</summary>
    private void RefreshKit()
    {
        OnPropertyChanged(nameof(KitBar));
        OnPropertyChanged(nameof(KitFloating));
        OnPropertyChanged(nameof(KitTransparent));
        OnPropertyChanged(nameof(CanChooseFloating));
        OnPropertyChanged(nameof(KitFloatingText));
    }
}
