using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Models;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.ViewModels;

/// <summary>The looks on the overview page: the user's own and the ready-made ones.</summary>
public sealed partial class SettingsViewModel
{
    private readonly UserPresets _userPresets = new(Path.Combine(SettingsStore.DefaultDirectory, "presets"));

    public ObservableCollection<PresetItem> PresetItems { get; } = [];

    /// <summary>Why saving or applying did not work.</summary>
    [ObservableProperty] public partial string? PresetResult { get; private set; }

    internal bool IsOwnPresetActive => PresetItems.Any(p => p.Own?.IsActive(S) == true);

    private void RebuildPresets()
    {
        PresetItems.Clear();
        foreach (var own in _userPresets.Load()) PresetItems.Add(new PresetItem(own, this));
        foreach (var preset in Presets.All) PresetItems.Add(new PresetItem(preset, this));
    }

    internal void ApplyPreset(Preset preset)
    {
        preset.Apply(S);
        _app.OnSettingsChanged();
        RefreshAll();
    }

    /// <summary>Can be taken back like loading a file, see <see cref="UndoLoading"/>.</summary>
    internal void ApplyPreset(UserPreset preset)
    {
        if (preset.IsActive(S)) return;
        Use(preset.For(S), Loc.Format("Set_Backup_Loaded", preset.Name));
    }

    [RelayCommand]
    private void SavePreset()
    {
        if (GroupNameDialog.Ask(Loc.Get("Preset_OwnDefault"), "Preset_OwnName") is not { } name) return;
        var same = PresetItems.FirstOrDefault(p => p.Own is { } own && string.Equals(own.Name, name, StringComparison.CurrentCultureIgnoreCase))?.Own;
        if (same is not null && !Confirm("Preset_OwnReplaceConfirm", same.Name)) return;
        ChangePresets(() => _userPresets.Save(name, S, SettingsStore.DefaultDirectory, DateTime.Now, same?.Path));
    }

    internal void ReplacePreset(UserPreset preset)
    {
        if (!Confirm("Preset_OwnReplaceConfirm", preset.Name)) return;
        ChangePresets(() => _userPresets.Save(preset.Name, S, SettingsStore.DefaultDirectory, DateTime.Now, preset.Path));
    }

    internal void RenamePreset(UserPreset preset)
    {
        if (GroupNameDialog.Ask(preset.Name, "Preset_OwnName") is { } name) ChangePresets(() => UserPresets.Rename(preset, name));
    }

    internal void DeletePreset(UserPreset preset)
    {
        if (Confirm("Preset_OwnDeleteConfirm", preset.Name)) ChangePresets(() => UserPresets.Delete(preset));
    }

    private static bool Confirm(string key, string name) =>
        MessageBox.Show(Loc.Format(key, name), Loc.Get("App_Name"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void ChangePresets(Action change)
    {
        try
        {
            change();
            PresetResult = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            PresetResult = Loc.Get("Set_Backup_SaveFailed");
        }
        RebuildPresets();
    }
}

/// <summary>A look on the overview page, with a small drawn preview.</summary>
public sealed partial class PresetItem : ObservableObject
{
    private readonly SettingsViewModel _owner;
    private readonly Preset? _preset;
    private readonly AppSettings _sample;
    private readonly MenuLook _look;

    public PresetItem(Preset preset, SettingsViewModel owner)
    {
        _preset = preset;
        _owner = owner;
        _sample = new AppSettings();
        preset.Apply(_sample);
        _look = MenuAppearance.LookFor(_sample);
    }

    public PresetItem(UserPreset own, SettingsViewModel owner)
    {
        Own = own;
        _owner = owner;
        _sample = own.Settings;
        _look = MenuAppearance.LookFor(_sample);
    }

    /// <summary>Set for a look the user saved.</summary>
    public UserPreset? Own { get; }
    public bool IsOwn => Own is not null;

    public string Name => Own?.Name ?? Loc.Get(_preset!.NameKey);
    public string Description => Own is null ? Loc.Get(_preset!.DescriptionKey) : Loc.Format("Preset_OwnSaved", Own.SavedAt.ToString("d", Loc.Culture));

    /// <summary>A ready-made one only names style and material: an own one that fits exactly goes first.</summary>
    public bool IsActive
    {
        get
        {
            var settings = IdxMenu.App.App.Current.Settings;
            return Own?.IsActive(settings) ?? (_preset!.IsActive(settings) && !_owner.IsOwnPresetActive);
        }
    }

    /// <summary>
    /// Which bar the preview draws: "Windows", "Islands" (pills), "Dock" (with the slim bar at the top), "Floating" or "Full";
    /// "Left" and "Right" for an upright one.
    /// </summary>
    public string BarShape
    {
        get
        {
            var bar = _sample.Taskbar.Bar;
            if (_sample.Taskbar.Mode == TaskbarMode.Windows) return "Windows";
            if (bar.Form() == BarForm.Dock) return "Dock";
            if (bar.Edge is BarEdge.Left or BarEdge.Right) return bar.Edge.ToString();
            return bar.Form() switch { BarForm.Pills or BarForm.AttachedPills => "Islands", BarForm.Floating => "Floating", _ => "Full" };
        }
    }

    /// <summary>The pieces of an upright bar: three pills, or a single one.</summary>
    public bool IsPills => _sample.Taskbar.Bar.HasPills();

    /// <summary>The preview is drawn with the bar at the bottom and mirrored for one at the top.</summary>
    public double Mirror => _sample.Taskbar.Mode != TaskbarMode.Windows && BarShape != "Dock" && _sample.Taskbar.Bar.Edge == BarEdge.Top ? -1 : 1;

    public CornerRadius MenuCorner => new(Math.Min(6, _sample.Appearance.CornerRadius / 2));
    public CornerRadius BarCorner => new(BarShape switch
    {
        "Islands" => 6,
        "Dock" or "Floating" => 4,
        "Left" or "Right" when IsPills => 5,
        "Left" or "Right" when _sample.Taskbar.Bar.Floating => 3,
        _ => 0,
    });

    /// <summary>Fill of the bar and, where the menu follows it, of the menu.</summary>
    public Brush BarBrush => Fill(_sample.Taskbar.Bar.Color, _sample.Taskbar.Bar.Fill == BarFill.Solid ? 1 : _sample.Taskbar.Bar.Opacity);
    public Brush MenuBrush => _sample.Appearance.MatchBar ? BarBrush : Fill(_look.TintColor ?? "#1E1E1E", _look.TintAlpha);

    /// <summary>A little stronger than in reality: the bright picture is not blurred here, and the white signs must show.</summary>
    private static SolidColorBrush Fill(string color, double opacity)
    {
        var c = (Color)ColorConverter.ConvertFromString(color);
        var brush = new SolidColorBrush(Color.FromArgb((byte)(255 * (0.2 + 0.8 * opacity)), c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }

    public bool IsGlass => _look.Backdrop == BackdropKind.Glass;
    public bool TwoColumns => _sample.Style is MenuStyle.Windows7 or MenuStyle.Kickoff or MenuStyle.Tokamak;

    [RelayCommand]
    private void Apply()
    {
        if (Own is not null) _owner.ApplyPreset(Own);
        else _owner.ApplyPreset(_preset!);
    }

    [RelayCommand] private void Replace() => _owner.ReplacePreset(Own!);
    [RelayCommand] private void Rename() => _owner.RenamePreset(Own!);
    [RelayCommand] private void Delete() => _owner.DeletePreset(Own!);

    public void RefreshActive() => OnPropertyChanged(nameof(IsActive));
    public void Refresh() => OnPropertyChanged(string.Empty);
}
