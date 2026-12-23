using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Controls;
using IdxMenu.Platform.Session;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.ViewModels;

/// <summary>A switch of the quick settings.</summary>
/// <param name="toggle">Gets the wanted state; runs in the background and returns false when Windows refused.</param>
/// <param name="page">Windows page with more about it, opened by the arrow.</param>
/// <param name="isSwitch">False = only starts something and is never "on".</param>
public sealed partial class QuickTile(QuickSettingsViewModel owner, string glyph, string title, Func<bool, bool> toggle, string? page = null, bool isSwitch = true) : ObservableObject
{
    public string Glyph { get; } = glyph;
    public string Title { get; } = title;
    public bool HasMore => page is not null;
    [ObservableProperty] public partial string? Subtitle { get; set; }
    [ObservableProperty] public partial bool IsOn { get; set; }
    [ObservableProperty] public partial bool IsAvailable { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }

    [RelayCommand]
    private async Task Toggle()
    {
        if (IsBusy) return;
        if (!isSwitch)
        {
            toggle(true);
            return;
        }
        IsBusy = true;
        var on = !IsOn;
        IsOn = on; // show it at once; Refresh corrects it when Windows refused
        try { await Task.Run(() => toggle(on)); }
        finally { IsBusy = false; }
        await owner.RefreshAsync();
    }

    [RelayCommand]
    private void More()
    {
        if (page is null) return;
        owner.Close();
        Launcher.Launch(page);
    }
}

public sealed record PowerChoice(PowerAction Action, string Title, string Glyph);

/// <summary>IDX-Menu's own quick settings (see <see cref="BarSettings.OwnQuickSettings"/>).</summary>
public sealed partial class QuickSettingsViewModel : ObservableObject, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly AudioVolume _audio = new();
    private readonly QuickTile _wifi, _bluetooth, _power, _night, _dark, _quiet, _airplane;
    private readonly HashSet<RadioKind> _beforeAirplane = [];
    private bool _reading; // values come from Windows: do not send them back
    private int? _wantedBrightness;
    private bool _settingBrightness;

    public QuickSettingsViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _audio.Changed += OnAudioChanged;
        _wifi = new(this, "\uE701", Loc.Get("Quick_Wifi"), on => Radios.Set(RadioKind.WiFi, on), "ms-settings:network-wifi");
        _bluetooth = new(this, "\uE702", Loc.Get("Quick_Bluetooth"), on => Radios.Set(RadioKind.Bluetooth, on), "ms-settings:bluetooth");
        _power = new(this, "\uEC4A", Loc.Get("Quick_PowerMode"), _ => NextPowerMode(), "ms-settings:powersleep");
        _night = new(this, "\uE708", Loc.Get("Quick_NightLight"), NightLight.Set, "ms-settings:nightlight");
        _dark = new(this, "\uE793", Loc.Get("Quick_DarkStyle"), SystemTheme.SetDark);
        _quiet = new(this, "\uE7ED", Loc.Get("Quick_DoNotDisturb"), DoNotDisturb.Set);
        _airplane = new(this, "\uE709", Loc.Get("Quick_Airplane"), SetAirplane);
        var windows = new QuickTile(this, "\uE712", Loc.Get("Quick_Windows"), _ =>
        {
            Close();
            BarShell.ShowQuickSettings();
            return true;
        }, isSwitch: false) { IsAvailable = true };
        Tiles = [_wifi, _bluetooth, _power, _night, _dark, _quiet, _airplane, windows];
        PowerChoices = new[] { PowerAction.Sleep, PowerAction.Hibernate, PowerAction.Restart, PowerAction.ShutDown, PowerAction.SignOut }
            .Where(a => a != PowerAction.Hibernate || PowerActions.IsHibernateAvailable)
            .Select(a => new PowerChoice(a, Loc.Get("Power_" + a), PowerActions.Glyph(a)))
            .ToList();
    }

    public event EventHandler? CloseRequested;

    public IReadOnlyList<QuickTile> Tiles { get; }
    public IReadOnlyList<PowerChoice> PowerChoices { get; }
    public ObservableCollection<AudioDevice> AudioDeviceList { get; } = [];

    [ObservableProperty] public partial string? BatteryGlyph { get; private set; }
    [ObservableProperty] public partial string? BatteryText { get; private set; }
    [ObservableProperty] public partial bool HasVolume { get; private set; }
    [ObservableProperty] public partial int Volume { get; set; }
    [ObservableProperty] public partial string VolumeGlyph { get; private set; } = VolumeSymbol.Muted;
    [ObservableProperty] public partial bool HasBrightness { get; private set; }
    [ObservableProperty] public partial int Brightness { get; set; }
    [ObservableProperty] public partial bool ShowAudioDevices { get; set; }
    [ObservableProperty] public partial bool ShowPower { get; set; }

    internal void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Called before the window opens.</summary>
    public Task OpenAsync()
    {
        ShowAudioDevices = ShowPower = false;
        ReadAudio();
        return RefreshAsync();
    }

    /// <summary>Reads everything from Windows; the slow parts in the background.</summary>
    public async Task RefreshAsync()
    {
        var status = SystemStatus.Read();
        BatteryGlyph = status.BatteryGlyph;
        BatteryText = status.BatteryGlyph is null ? null : $"{status.BatteryPercent} %";

        var (brightness, mode, night, quiet) = await Task.Run(() => (DisplayBrightness.Read(), PowerMode.Read(), NightLight.IsOn, DoNotDisturb.IsOn));
        _reading = true;
        HasBrightness = brightness is not null;
        if (brightness is { } b && !_settingBrightness) Brightness = b;
        _reading = false;
        Show(_power, mode is null ? null : mode != PowerModeKind.Balanced);
        _power.Subtitle = mode is null ? null : Loc.Get("Quick_PowerMode_" + mode);
        Show(_night, night);
        Show(_dark, SystemTheme.IsAppsDark);
        Show(_quiet, quiet);

        var radios = await Task.Run(Radios.Read);
        Show(_wifi, radios.TryGetValue(RadioKind.WiFi, out var wifi) ? wifi : null);
        Show(_bluetooth, radios.TryGetValue(RadioKind.Bluetooth, out var bluetooth) ? bluetooth : null);
        Show(_airplane, radios.Count == 0 ? null : !radios.Values.Any(on => on));
    }

    private static void Show(QuickTile tile, bool? state)
    {
        tile.IsAvailable = state is not null;
        if (!tile.IsBusy) tile.IsOn = state == true;
    }

    private static bool NextPowerMode() => PowerMode.Set(PowerMode.Read() switch
    {
        PowerModeKind.Efficiency => PowerModeKind.Balanced,
        PowerModeKind.Balanced => PowerModeKind.Performance,
        _ => PowerModeKind.Efficiency,
    });

    /// <summary>Switches all radios off, and those that were on before on again.</summary>
    private bool SetAirplane(bool on)
    {
        var radios = Radios.Read();
        if (on)
        {
            _beforeAirplane.Clear();
            _beforeAirplane.UnionWith(radios.Where(r => r.Value).Select(r => r.Key));
            return _beforeAirplane.All(kind => Radios.Set(kind, false));
        }
        var wanted = _beforeAirplane.Count > 0 ? _beforeAirplane : radios.Keys.ToHashSet();
        return wanted.All(kind => Radios.Set(kind, true));
    }

    // ------------------------------------------------------------------ sound
    private void OnAudioChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(ReadAudio);

    private void ReadAudio()
    {
        var (percent, muted) = _audio.Read();
        _reading = true;
        HasVolume = percent is not null;
        Volume = percent ?? 0;
        VolumeGlyph = VolumeSymbol.Glyph(percent, muted);
        _reading = false;
    }

    partial void OnVolumeChanged(int value)
    {
        if (_reading) return;
        if (_audio.Read().Muted) _audio.SetMuted(false);
        _audio.SetLevel(value);
    }

    [RelayCommand] private void ToggleMute() => _audio.SetMuted(!_audio.Read().Muted);

    partial void OnShowAudioDevicesChanged(bool value)
    {
        if (!value) return;
        AudioDeviceList.Clear();
        foreach (var device in AudioDevices.Read()) AudioDeviceList.Add(device);
    }

    [RelayCommand]
    private void UseAudioDevice(AudioDevice device)
    {
        AudioDevices.Use(device.Id);
        ShowAudioDevices = false;
        ReadAudio();
    }

    // ------------------------------------------------------------------ brightness
    partial void OnBrightnessChanged(int value)
    {
        if (_reading) return;
        _wantedBrightness = value;
        if (!_settingBrightness) _ = SendBrightness();
    }

    /// <summary>Only the newest value: the slider is faster than the display.</summary>
    private async Task SendBrightness()
    {
        _settingBrightness = true;
        try
        {
            while (_wantedBrightness is { } value)
            {
                _wantedBrightness = null;
                await Task.Run(() => DisplayBrightness.Set(value));
            }
        }
        finally
        {
            _settingBrightness = false;
        }
    }

    // ------------------------------------------------------------------ buttons
    [RelayCommand] private void Screenshot() => Start("ms-screenclip:");
    [RelayCommand] private void OpenSettings() => Start("ms-settings:");
    [RelayCommand] private void OpenBattery() => Start("ms-settings:powersleep");

    [RelayCommand]
    private void Lock()
    {
        Close();
        PowerActions.Execute(PowerAction.Lock);
    }

    [RelayCommand]
    private void Power(PowerChoice choice)
    {
        Close();
        PowerActions.Execute(choice.Action);
    }

    private void Start(string target)
    {
        Close();
        Launcher.Launch(target);
    }

    public void Dispose()
    {
        _audio.Changed -= OnAudioChanged;
        _audio.Dispose();
    }
}
