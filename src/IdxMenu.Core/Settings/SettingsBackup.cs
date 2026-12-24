using System.Text.Json;

namespace IdxMenu.Core.Settings;

/// <summary>All settings in one file, to keep or to take to another computer.</summary>
public sealed class SettingsBackup
{
    public const string AppName = "IDX-Menu";
    private const long MaxBytes = 64 * 1024 * 1024;

    public string App { get; set; } = AppName;
    public DateTime SavedAt { get; set; }
    public AppSettings? Settings { get; set; }

    /// <summary>Only for a look of the user's own, see <see cref="UserPresets"/>.</summary>
    public string? Name { get; set; }

    /// <summary>The user's own Start icon; it lies beside the settings, not in them.</summary>
    public byte[]? StartIcon { get; set; }

    /// <param name="directory">Where the settings and the Start icon lie.</param>
    public static void Write(string path, AppSettings settings, string directory, DateTime now, string? name = null)
    {
        var backup = new SettingsBackup { SavedAt = now, Settings = settings, Name = name };
        if (settings.Taskbar.Bar.StartIconFile is { } file)
        {
            var icon = Path.Combine(directory, Path.GetFileName(file));
            if (File.Exists(icon)) backup.StartIcon = File.ReadAllBytes(icon);
        }
        JsonStore.Save(path, backup);
    }

    /// <summary>Reads a saved file, or a plain copy of settings.json. Null if it is neither.</summary>
    public static SettingsBackup? Read(string path)
    {
        try
        {
            if (new FileInfo(path).Length > MaxBytes) return null;
            var bytes = File.ReadAllBytes(path);
            var json = bytes.AsMemory(bytes.AsSpan().StartsWith("\uFEFF"u8) ? 3 : 0);
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            SettingsBackup? backup = null;
            if (root.TryGetProperty("app", out var app))
            {
                if (app.ValueKind == JsonValueKind.String && app.GetString() == AppName) backup = root.Deserialize<SettingsBackup>(JsonStore.Options);
            }
            else if (root.TryGetProperty("version", out _) && root.TryGetProperty("layout", out _) && root.TryGetProperty("appearance", out _))
            {
                backup = new SettingsBackup { Settings = root.Deserialize<AppSettings>(JsonStore.Options) };
            }
            if (backup?.Settings is null) return null;
            SettingsStore.Sanitize(backup.Settings);
            return backup;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Takes over every setting into the object the whole app works with. What describes this computer and not a
    /// wish of the user stays: the state in which the Windows taskbar was found.
    /// </summary>
    public static void Apply(AppSettings current, AppSettings loaded)
    {
        var bar = loaded.Taskbar.Bar;
        bar.SavedExplorerState = current.Taskbar.Bar.SavedExplorerState;
        // The first-start steps would change what was just loaded.
        bar.AdoptedWindowsEdge = true;
        bar.ImportedWindowsPins = true;
        loaded.FirstRun = false;
        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p is { CanRead: true, CanWrite: true }))
            property.SetValue(current, property.GetValue(loaded));
        current.Version = AppSettings.CurrentVersion;
    }
}
