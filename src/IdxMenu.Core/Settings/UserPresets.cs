using System.Text.Json;

namespace IdxMenu.Core.Settings;

/// <summary>
/// A look of the user's own: all settings as they were when it was saved. Like the ready-made ones it leaves the
/// content alone – pinned, grouped and hidden apps, tray icons – and what belongs to the computer.
/// </summary>
public sealed class UserPreset(string path, SettingsBackup backup)
{
    private readonly string _fingerprint = UserPresets.Fingerprint(backup.Settings!);

    public string Path { get; } = path;
    public string Name => string.IsNullOrWhiteSpace(backup.Name) ? System.IO.Path.GetFileNameWithoutExtension(Path) : backup.Name;
    public DateTime SavedAt => backup.SavedAt;
    public AppSettings Settings => backup.Settings!;

    /// <summary>Everything to take over into <paramref name="current"/>, as a copy: this preset stays as it is.</summary>
    public SettingsBackup For(AppSettings current)
    {
        var settings = UserPresets.Copy(Settings);
        settings.Language = current.Language;
        settings.General.StartWithWindows = current.General.StartWithWindows;
        settings.General.LastUpdateCheck = current.General.LastUpdateCheck;
        settings.Pins = current.Pins;
        settings.HiddenApps = current.HiddenApps;
        settings.CategoryOverrides = current.CategoryOverrides;
        settings.Taskbar.Bar.Items = current.Taskbar.Bar.Items;
        settings.Taskbar.Bar.TrayPins = current.Taskbar.Bar.TrayPins;
        settings.Taskbar.Bar.TrayPinsAtBeginning = current.Taskbar.Bar.TrayPinsAtBeginning;
        settings.Taskbar.Bar.AllMonitors = current.Taskbar.Bar.AllMonitors;
        settings.Taskbar.Bar.HiddenMonitors = current.Taskbar.Bar.HiddenMonitors;
        SettingsStore.Sanitize(settings);
        return new SettingsBackup { Settings = settings, StartIcon = backup.StartIcon };
    }

    /// <summary>True while every setting it holds is as saved.</summary>
    public bool IsActive(AppSettings current) => UserPresets.Fingerprint(current) == _fingerprint;
}

/// <summary>The user's own looks, one file each.</summary>
public sealed class UserPresets(string directory)
{
    /// <param name="settingsDirectory">Where the Start icon lies.</param>
    public void Save(string name, AppSettings settings, string settingsDirectory, DateTime now, string? path = null) =>
        SettingsBackup.Write(path ?? Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json"), WithoutContent(settings), settingsDirectory, now, name);

    public static void Rename(UserPreset preset, string name)
    {
        if (SettingsBackup.Read(preset.Path) is not { } backup) return;
        backup.Name = name;
        JsonStore.Save(preset.Path, backup);
    }

    public static void Delete(UserPreset preset) => File.Delete(preset.Path);

    /// <summary>Oldest first; files that hold no settings are left out.</summary>
    public IReadOnlyList<UserPreset> Load()
    {
        try
        {
            if (!Directory.Exists(directory)) return [];
            return Directory.GetFiles(directory, "*.json")
                .Select(path => SettingsBackup.Read(path) is { } backup ? new UserPreset(path, backup) : null)
                .OfType<UserPreset>().OrderBy(p => p.SavedAt).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    internal static AppSettings Copy(AppSettings settings) =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.SerializeToUtf8Bytes(settings, JsonStore.Options), JsonStore.Options)!;

    private static AppSettings WithoutContent(AppSettings settings)
    {
        var copy = Copy(settings);
        var bar = copy.Taskbar.Bar;
        copy.Version = AppSettings.CurrentVersion;
        copy.Language = "auto";
        copy.FirstRun = false;
        copy.General.StartWithWindows = true;
        copy.General.LastUpdateCheck = null;
        copy.Pins = [];
        copy.HiddenApps = [];
        copy.CategoryOverrides = [];
        bar.Items = [];
        bar.TrayPins = [];
        bar.TrayPinsAtBeginning = [];
        bar.AllMonitors = true;
        bar.HiddenMonitors = [];
        bar.SavedExplorerState = null;
        bar.AdoptedWindowsEdge = bar.ImportedWindowsPins = true;
        SettingsStore.Sanitize(copy);
        bar.Items = []; // the Start button gets a new id each time
        return copy;
    }

    internal static string Fingerprint(AppSettings settings) => JsonSerializer.Serialize(WithoutContent(settings), JsonStore.Options);
}
