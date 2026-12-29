using Microsoft.Win32;

namespace IdxMenu.Platform.Shell;

/// <summary>
/// Recognizes games: Windows keeps a list of those that were played, and the shops have a folder for theirs, so a new
/// one is known the first time.
/// </summary>
public static class Games
{
    private const string List = @"System\GameConfigStore\Children";
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);

    private static readonly string[] s_folders =
    [
        @"\steamapps\common\", @"\Epic Games\", @"\XboxGames\", @"\Origin Games\", @"\EA Games\", @"\GOG Galaxy\Games\", @"\GOG Games\",
        @"\Ubisoft Game Launcher\games\", @"\Riot Games\",
    ];

    /// <summary>The shops themselves.</summary>
    private static readonly string[] s_shops = [@"\Epic Games\Launcher\", @"\Riot Games\Riot Client\"];

    private static HashSet<string> s_known = [];
    private static DateTime s_read;

    /// <param name="exe">Path of the program.</param>
    public static bool IsGame(string exe)
    {
        if (DateTime.UtcNow - s_read > Fresh) (s_known, s_read) = (ReadList(), DateTime.UtcNow);
        return IsGame(exe, s_known);
    }

    /// <param name="known">Those that Windows knows.</param>
    public static bool IsGame(string exe, IReadOnlySet<string> known)
    {
        if (known.Contains(exe)) return true;
        if (s_shops.Any(s => exe.Contains(s, StringComparison.OrdinalIgnoreCase))) return false;
        return s_folders.Any(f => exe.Contains(f, StringComparison.OrdinalIgnoreCase))
               || (Path.GetDirectoryName(exe) is { Length: > 0 } folder && File.Exists(Path.Combine(folder, "MicrosoftGame.config")));
    }

    private static HashSet<string> ReadList()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var list = Registry.CurrentUser.OpenSubKey(List);
            foreach (var name in list?.GetSubKeyNames() ?? [])
            {
                using var game = list!.OpenSubKey(name);
                if (game?.GetValue("MatchedExeFullPath") is string { Length: > 0 } path) result.Add(path);
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // Then only the folders count.
        }
        return result;
    }
}
