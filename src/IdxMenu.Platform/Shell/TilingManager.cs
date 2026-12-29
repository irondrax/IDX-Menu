using System.Text.Json;

namespace IdxMenu.Platform.Shell;

/// <summary>The separate program that arranges windows side by side. Only with it the shell decides where programs open.</summary>
public static class TilingManager
{
    private const string RunningEvent = @"Local\TilingManager.OpenMenu";

    private static readonly string s_settings = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TilingManager", "settings.json");

    private static (DateTime Written, bool IsOn) s_last;

    /// <summary>It runs and is switched on.</summary>
    public static bool IsOn()
    {
        if (!EventWaitHandle.TryOpenExisting(RunningEvent, out var running)) return false;
        running.Dispose();
        try
        {
            var written = File.GetLastWriteTimeUtc(s_settings);
            if (written != s_last.Written) s_last = (written, IsSwitchedOn(File.ReadAllText(s_settings)));
            return s_last.IsOn;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true; // nothing saved yet: it starts switched on
        }
    }

    /// <param name="settings">Content of its settings file.</param>
    public static bool IsSwitchedOn(string settings)
    {
        try
        {
            using var json = JsonDocument.Parse(settings);
            return json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("Enabled", out var enabled)
                   || enabled.ValueKind != JsonValueKind.False;
        }
        catch (JsonException)
        {
            return true; // it starts with its defaults then
        }
    }
}
