using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Views.Bar;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;
using IdxMenu.Platform.Bar;
using IdxMenu.Platform.Controls;
using IdxMenu.Platform.Session;
using IdxMenu.Platform.Shell;
using IdxMenu.Platform.Visuals;

namespace IdxMenu.App.ViewModels;

/// <summary>A button of the quick settings, as tile or round button.</summary>
/// <param name="toggle">Gets the wanted state; runs in the background and returns false when Windows refused.</param>
/// <param name="page">Windows page with more about it, opened by the arrow.</param>
/// <param name="isSwitch">False = only starts something and is never "on".</param>
public sealed partial class QuickTile(QuickSettingsViewModel owner, QuickButton kind, string glyph, string title, Func<bool, bool> toggle, string? page = null, bool isSwitch = true) : ObservableObject
{
    public QuickButton Kind { get; } = kind;
    public QuickSettingsViewModel Owner => owner;
    public string Glyph { get; } = glyph;
    public string Title { get; } = title;
    public bool HasMore => page is not null;
    /// <summary>Name of the arrow for screen readers.</summary>
    public string MoreName => $"{Title}: {Loc.Get("Quick_More")}";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Tip))] public partial string? Subtitle { get; set; }

    /// <summary>Everything in full: the tile cuts long names off, the round button has no text at all.</summary>
    public string Tip => Subtitle is null ? Title : $"{Title}\n{Subtitle}";
    [ObservableProperty] public partial bool IsOn { get; set; }

    /// <summary>False = this computer does not have it (e.g. no Bluetooth).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsShown))] public partial bool IsAvailable { get; set; } = !isSwitch;

    /// <summary>While arranging, buttons this computer does not have are shown too.</summary>
    public bool IsShown => IsAvailable || owner.IsEditing;

    /// <summary>The arrow for more; while arranging, the button moves as a whole.</summary>
    public bool ShowMore => HasMore && !owner.IsEditing;

    internal void EditingChanged()
    {
        OnPropertyChanged(nameof(IsShown));
        OnPropertyChanged(nameof(ShowMore));
    }

    [RelayCommand] private void Remove() => owner.Remove(this);
    [RelayCommand] private void Add() => owner.Add(this);

    [ObservableProperty] public partial bool IsBusy { get; set; }

    /// <summary>Goes through several states: whether it is on afterwards is not known before.</summary>
    public bool HasSteps { get; init; }

    [RelayCommand]
    private async Task Toggle()
    {
        if (IsBusy || owner.IsEditing) return;
        if (!isSwitch)
        {
            toggle(true);
            return;
        }
        IsBusy = true;
        var on = !IsOn;
        if (!HasSteps) IsOn = on; // show it at once; Refresh corrects it when Windows refused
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
public sealed partial class QuickSettingsViewModel : ObservableObject, IBarPopupContent, IDragDropHost
{
    private readonly Dispatcher _dispatcher;
    private readonly AudioVolume _audio = new();
    private readonly QuickTile _wifi, _bluetooth, _power, _night, _dark, _quiet, _airplane;
    private readonly Dictionary<QuickButton, QuickTile> _all;
    private readonly Func<BarSettings> _settings;
    private readonly Action _save;
    private readonly HashSet<RadioKind> _beforeAirplane = [];
    private bool _reading; // values come from Windows: do not send them back
    private int? _wantedBrightness;
    private bool _settingBrightness;
    private readonly DispatcherTimer _connectionTimer;
    private bool _readingConnections;

    public QuickSettingsViewModel(Dispatcher dispatcher, Func<BarSettings> settings, Action save)
    {
        _settings = settings;
        _save = save;
        _dispatcher = dispatcher;
        _audio.Changed += OnAudioChanged;
        // Devices connect while the window is open, and Wi-Fi takes a moment after it was switched on.
        _connectionTimer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, async (_, _) =>
        {
            await ReadPowerAsync(); // other programs switch it too
            await ReadConnectionsAsync();
        }, dispatcher);
        _connectionTimer.Stop();
        _wifi = new(this, QuickButton.Wifi, "\uE701", Loc.Get("Quick_Wifi"), on => Radios.Set(RadioKind.WiFi, on), "ms-settings:network-wifi");
        _bluetooth = new(this, QuickButton.Bluetooth, "\uE702", Loc.Get("Quick_Bluetooth"), on => Radios.Set(RadioKind.Bluetooth, on), "ms-settings:bluetooth");
        _power = new(this, QuickButton.PowerMode, "\uEC4A", Loc.Get("Quick_PowerMode"), _ => NextPowerMode(),
            PowerPlans.Read().Count > 1 ? PowerOptions : "ms-settings:powersleep") { HasSteps = true };
        _night = new(this, QuickButton.NightLight, "\uE708", Loc.Get("Quick_NightLight"), NightLight.Set, "ms-settings:nightlight");
        _dark = new(this, QuickButton.DarkStyle, "\uE793", Loc.Get("Quick_DarkStyle"), SystemTheme.SetDark);
        _quiet = new(this, QuickButton.DoNotDisturb, "\uE7ED", Loc.Get("Quick_DoNotDisturb"), DoNotDisturb.Set);
        _airplane = new(this, QuickButton.Airplane, "\uE709", Loc.Get("Quick_Airplane"), SetAirplane);
        QuickTile[] all =
        [
            _wifi, _bluetooth, _power, _night, _dark, _quiet, _airplane,
            Starter(QuickButton.Windows, "\uE712", "Quick_Windows", () => { Close(); BarShell.ShowQuickSettings(); }),
            Starter(QuickButton.Screenshot, "\uE722", "Quick_Screenshot", () => Start("ms-screenclip:")),
            Starter(QuickButton.Settings, "\uE713", "Quick_Settings", () => Start("ms-settings:")),
            Starter(QuickButton.Lock, "\uE72E", "Power_Lock", () => { Close(); PowerActions.Execute(PowerAction.Lock); }),
            Starter(QuickButton.Power, "\uE7E8", "Menu_Power", () => ShowPower = !ShowPower),
            Starter(QuickButton.Project, "\uE7F4", "Quick_Project", () => Start("DisplaySwitch.exe")),
            Starter(QuickButton.Cast, "\uEC15", "Quick_Cast", () => Start("ms-settings-connectabledevices:devicediscovery")),
            Starter(QuickButton.Hotspot, "\uE88A", "Quick_Hotspot", () => Start("ms-settings:network-mobilehotspot")),
            Starter(QuickButton.Accessibility, "\uE776", "Quick_Accessibility", () => Start("ms-settings:easeofaccess")),
            Starter(QuickButton.TaskManager, "\uE9D9", "Quick_TaskManager", () => Start("taskmgr.exe")),
            Starter(QuickButton.Calculator, "\uE8EF", "Quick_Calculator", () => Start("calculator:")),
        ];
        _all = all.ToDictionary(t => t.Kind);
        Arrange();
        PowerChoices = new[] { PowerAction.Sleep, PowerAction.Hibernate, PowerAction.Restart, PowerAction.ShutDown, PowerAction.SignOut }
            .Where(a => a != PowerAction.Hibernate || PowerActions.IsHibernateAvailable)
            .Select(a => new PowerChoice(a, Loc.Get("Power_" + a), PowerActions.Glyph(a)))
            .ToList();
    }

    public event EventHandler? CloseRequested;


    /// <summary>Round buttons in the first row.</summary>
    public ObservableCollection<QuickTile> Top { get; } = [];
    public ObservableCollection<QuickTile> Tiles { get; } = [];

    /// <summary>Buttons that can be added while arranging.</summary>
    public ObservableCollection<QuickTile> Unused { get; } = [];
    public bool HasUnused => Unused.Count > 0;

    /// <summary>The buttons can be moved, removed and added; they do nothing else meanwhile.</summary>
    [ObservableProperty] public partial bool IsEditing { get; set; }
    public IReadOnlyList<PowerChoice> PowerChoices { get; }
    public ObservableCollection<AudioDevice> AudioDeviceList { get; } = [];

    [ObservableProperty] public partial string? BatteryGlyph { get; private set; }
    [ObservableProperty] public partial string? BatteryText { get; private set; }
    [ObservableProperty] public partial bool HasVolume { get; private set; }
    [ObservableProperty] public partial int Volume { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsVolumePartial))] public partial string VolumeGlyph { get; private set; } = VolumeSymbol.Muted;
    public bool IsVolumePartial => VolumeSymbol.IsPartial(VolumeGlyph);
    /// <summary>What a click on the speaker does.</summary>
    [ObservableProperty] public partial string MuteText { get; private set; } = Loc.Get("Quick_Mute");
    [ObservableProperty] public partial bool HasBrightness { get; private set; }
    [ObservableProperty] public partial int Brightness { get; set; }
    [ObservableProperty] public partial bool ShowAudioDevices { get; set; }
    [ObservableProperty] public partial bool ShowPower { get; set; }

    internal void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Called before the window opens.</summary>
    public Task OpenAsync()
    {
        IsEditing = ShowAudioDevices = ShowPower = false;
        Arrange();
        ReadAudio();
        return RefreshAsync();
    }

    /// <summary>Keeps the connections up to date while the window is open.</summary>
    public bool IsOpen { set => _connectionTimer.IsEnabled = value; }

    /// <summary>What Wi-Fi and Bluetooth are connected with.</summary>
    private async Task ReadConnectionsAsync()
    {
        if (_readingConnections) return;
        _readingConnections = true;
        try
        {
            var (network, devices) = await Task.Run(() => (NetworkStatus.WifiName(), BluetoothDevices.Connected()));
            _wifi.Subtitle = _wifi.IsOn ? ConnectionText.Wifi(network) : null;
            _bluetooth.Subtitle = _bluetooth.IsOn ? ConnectionText.Bluetooth(devices) : null;
        }
        finally
        {
            _readingConnections = false;
        }
    }

    /// <summary>The power plan, or the power mode where there is only one plan.</summary>
    private async Task ReadPowerAsync()
    {
        var (plans, mode) = await Task.Run(() => (PowerPlans.Read(), PowerMode.Read()));
        if (_power.IsBusy) return;
        if (plans.Count > 1 && plans.FirstOrDefault(p => p.IsActive) is { } plan)
        {
            Show(_power, !plan.IsBalanced);
            _power.Subtitle = plan.Name;
            return;
        }
        Show(_power, mode is null ? null : mode != PowerModeKind.Balanced);
        _power.Subtitle = mode is null ? null : Loc.Get("Quick_PowerMode_" + mode);
    }

    /// <summary>Reads everything from Windows; the slow parts in the background.</summary>
    public async Task RefreshAsync()
    {
        var status = SystemStatus.Read();
        BatteryGlyph = status.BatteryGlyph;
        BatteryText = status.BatteryGlyph is null ? null : $"{status.BatteryPercent} %";

        var (brightness, night, quiet) = await Task.Run(() => (DisplayBrightness.Read(), NightLight.IsOn, DoNotDisturb.IsOn));
        _reading = true;
        HasBrightness = brightness is not null;
        if (brightness is { } b && !_settingBrightness) Brightness = b;
        _reading = false;
        await ReadPowerAsync();
        Show(_night, night);
        Show(_dark, SystemTheme.IsAppsDark);
        Show(_quiet, quiet);

        var radios = await Task.Run(Radios.Read);
        Show(_wifi, radios.TryGetValue(RadioKind.WiFi, out var wifi) ? wifi : null);
        Show(_bluetooth, radios.TryGetValue(RadioKind.Bluetooth, out var bluetooth) ? bluetooth : null);
        Show(_airplane, radios.Count == 0 ? null : !radios.Values.Any(on => on));
        await ReadConnectionsAsync();
    }

    // ------------------------------------------------------------------ arranging the buttons
    private QuickTile Starter(QuickButton kind, string glyph, string titleKey, Action start) =>
        new(this, kind, glyph, Loc.Get(titleKey), _ => { start(); return true; }, isSwitch: false);

    /// <summary>Fills the rows as set.</summary>
    private void Arrange()
    {
        var settings = _settings();
        Fill(Top, settings.QuickTop);
        Fill(Tiles, settings.QuickTiles);
        Fill(Unused, QuickButtons.Unused(settings));
        OnPropertyChanged(nameof(HasUnused));

        void Fill(ObservableCollection<QuickTile> row, IEnumerable<QuickButton> kinds)
        {
            var wanted = kinds.Select(k => _all[k]).ToList();
            if (row.SequenceEqual(wanted)) return;
            row.Clear();
            foreach (var tile in wanted) row.Add(tile);
        }
    }

    private void Change(Action<BarSettings> change)
    {
        change(_settings());
        _save();
        Arrange();
    }

    internal void Remove(QuickTile tile) => Change(s => QuickButtons.Remove(s, tile.Kind));
    internal void Add(QuickTile tile) => Change(s => QuickButtons.Place(s, tile.Kind, top: false, null));
    [RelayCommand] private void ResetButtons() => Change(QuickButtons.Reset);
    [RelayCommand] private void FinishEditing() => IsEditing = false;

    partial void OnIsEditingChanged(bool value)
    {
        if (value) ShowAudioDevices = ShowPower = false;
        foreach (var tile in _all.Values) tile.EditingChanged();
    }

    public bool FloatsDrag => Floats?.Invoke() == true;

    /// <summary>The setting "Making room".</summary>
    internal Func<bool>? Floats { get; init; }

    public bool CanDrop(object dragged, object? target) => IsEditing && dragged is QuickTile && target is QuickTile or null;

    /// <summary>Marks the button whose place the dragged one takes.</summary>
    public bool CanMerge(object dragged, object? target) =>
        IsEditing && dragged is QuickTile && target is QuickTile t && !ReferenceEquals(dragged, t) && !Unused.Contains(t);

    public void Drop(object dragged, object? target, bool intoTarget, string? zone)
    {
        if (dragged is not QuickTile tile) return;
        if (zone == "unused") Remove(tile);
        else Change(s => QuickButtons.Place(s, tile.Kind, zone == "top", (target as QuickTile)?.Kind));
    }

    private static void Show(QuickTile tile, bool? state)
    {
        tile.IsAvailable = state is not null;
        if (!tile.IsBusy) tile.IsOn = state == true;
    }

    /// <summary>The page of the power plans; the settings do not show them.</summary>
    private const string PowerOptions = "shell:::{025A5937-A6BE-4686-A844-36FE4BEC8B6D}";

    private static bool NextPowerMode() => PowerPlans.Next() || PowerMode.Set(PowerMode.Read() switch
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
            return SetAll(_beforeAirplane, false);
        }
        var wanted = _beforeAirplane.Count > 0 ? _beforeAirplane : radios.Keys.ToHashSet();
        return SetAll(wanted, true);

        // Every one, also after Windows refused one of them.
        static bool SetAll(IEnumerable<RadioKind> kinds, bool on) => kinds.Select(kind => Radios.Set(kind, on)).ToList().TrueForAll(ok => ok);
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
        MuteText = Loc.Get(muted ? "Quick_Unmute" : "Quick_Mute");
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
    [RelayCommand] private void OpenBattery() => Start("ms-settings:powersleep");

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
        _connectionTimer.Stop();
        _audio.Changed -= OnAudioChanged;
        _audio.Dispose();
    }
}
