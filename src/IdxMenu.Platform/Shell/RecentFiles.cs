using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Shell;

public sealed record RecentFile(string Name, string Path, DateTime LastUsed, bool IsFolder);

/// <summary>Reads the user's recently opened files from %AppData%\Microsoft\Windows\Recent.</summary>
public sealed class RecentFiles(StaWorker worker)
{
    public static string RecentFolder =>
        Environment.GetFolderPath(Environment.SpecialFolder.Recent);

    public Task<IReadOnlyList<RecentFile>> GetAsync(int count, bool includeFolders = false) =>
        worker.Invoke<IReadOnlyList<RecentFile>>(() => Read(count, includeFolders));

    private static List<RecentFile> Read(int count, bool includeFolders)
    {
        var result = new List<RecentFile>();
        if (count <= 0) return result;
        DirectoryInfo dir;
        try
        {
            dir = new DirectoryInfo(RecentFolder);
            if (!dir.Exists) return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return result;
        }

        IEnumerable<FileInfo> links;
        try
        {
            links = dir.EnumerateFiles("*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Take(count * 4).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var link in links)
        {
            var info = ShellApi.ReadShortcut(link.FullName);
            var target = info?.TargetPath;
            if (string.IsNullOrEmpty(target) || !seen.Add(target)) continue;

            bool isFolder;
            try
            {
                isFolder = Directory.Exists(target);
                if (!isFolder && !File.Exists(target)) continue; // deleted or on a disconnected drive
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            if (isFolder && !includeFolders) continue;

            var name = isFolder ? new DirectoryInfo(target).Name : System.IO.Path.GetFileName(target);
            result.Add(new RecentFile(name, target, link.LastWriteTime, isFolder));
            if (result.Count >= count) break;
        }
        return result;
    }
}
