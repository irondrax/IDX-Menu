using System.Runtime.InteropServices;
using IdxMenu.Core.Catalog;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Shell;

/// <summary>
/// Indexes all apps the way the real start menu sees them:
/// <list type="number">
///   <item>shell:AppsFolder lists every Win32 and packaged (Store/MSIX) app with its id,</item>
///   <item>the Start Menu "Programs" folders give the folder structure, descriptions and targets.</item>
/// </list>
/// Must run on an STA thread (see <see cref="StaWorker"/>).
/// </summary>
public sealed class WindowsAppIndexer : IAppIndexer
{
    private readonly StaWorker _worker;

    public WindowsAppIndexer(StaWorker worker)
    {
        _worker = worker;
    }

    /// <summary>The two "Start Menu\Programs" roots (all users and current user).</summary>
    public static IReadOnlyList<string> StartMenuRoots { get; } =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
    ];

    public IReadOnlyList<AppEntry> Index(CancellationToken cancellationToken) =>
        _worker.Invoke(() => IndexOnSta(cancellationToken), cancellationToken).GetAwaiter().GetResult();

    private static IReadOnlyList<AppEntry> IndexOnSta(CancellationToken ct)
    {
        var shortcuts = ScanShortcuts(ct);
        var byName = shortcuts
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var byTarget = shortcuts
            .Where(s => s.Link?.TargetPath is not null)
            .GroupBy(s => s.Link!.Value.TargetPath!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var result = new List<AppEntry>();
        var usedShortcuts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var appsFolder = ShellApi.CreateItem("shell:AppsFolder");
        if (appsFolder is not null)
        {
            try
            {
                foreach (var item in ShellApi.EnumerateChildren(appsFolder))
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var entry = CreateEntry(item, byName, byTarget, usedShortcuts);
                        if (entry is not null) result.Add(entry);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(item);
                    }
                }
            }
            catch (COMException ex)
            {
                System.Diagnostics.Debug.WriteLine("AppsFolder enumeration failed: " + ex);
            }
            finally
            {
                Marshal.ReleaseComObject(appsFolder);
            }
        }

        // Fallback/extra: shortcuts that AppsFolder did not report (or when it failed entirely).
        foreach (var s in shortcuts)
        {
            if (usedShortcuts.Contains(s.Path)) continue;
            result.Add(new AppEntry
            {
                Id = s.Path,
                Name = s.Name,
                Kind = AppKind.Desktop,
                LaunchTarget = s.Path,
                ShortcutPath = s.Path,
                TargetPath = s.Link?.TargetPath,
                Description = s.Link?.Description,
                Folder = s.Folder,
            });
        }

        return result;
    }

    private static AppEntry? CreateEntry(
        IShellItem item,
        Dictionary<string, List<Shortcut>> byName,
        Dictionary<string, Shortcut> byTarget,
        HashSet<string> usedShortcuts)
    {
        var name = ShellApi.GetDisplayName(item, SIGDN.NORMALDISPLAY);
        var id = ShellApi.GetDisplayName(item, SIGDN.PARENTRELATIVEPARSING);
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id)) return null;

        var target = ShellApi.GetString(item, PROPERTYKEY.LinkTargetParsingPath);
        var isPackaged = id.Contains('!') && !id.Contains('\\');
        // Desktop entries without a shortcut are usually URLs or documents (e.g. "...Help.url").
        var isUrl = id.StartsWith("http", StringComparison.OrdinalIgnoreCase);

        Shortcut? shortcut = null;
        if (byName.TryGetValue(name, out var candidates))
        {
            shortcut = candidates.FirstOrDefault(c => !usedShortcuts.Contains(c.Path)) ?? candidates[0];
        }
        else if (target is not null && byTarget.TryGetValue(target, out var t))
        {
            shortcut = t;
        }
        if (shortcut is not null) usedShortcuts.Add(shortcut.Path);

        return new AppEntry
        {
            Id = id,
            Name = name,
            Kind = isPackaged ? AppKind.Packaged : isUrl ? AppKind.Uri : AppKind.Desktop,
            LaunchTarget = @"shell:AppsFolder\" + id,
            TargetPath = target ?? shortcut?.Link?.TargetPath ?? (LooksLikePath(id) ? id : null),
            ShortcutPath = shortcut?.Path,
            Description = shortcut?.Link?.Description,
            Folder = shortcut?.Folder ?? string.Empty,
        };
    }

    private static bool LooksLikePath(string s) => s.Length > 3 && s[1] == ':' && s[2] == '\\';

    private sealed record Shortcut(string Path, string Name, string Folder, ShellApi.LinkInfo? Link);

    private static List<Shortcut> ScanShortcuts(CancellationToken ct)
    {
        var list = new List<Shortcut>();
        foreach (var root in StartMenuRoots)
        {
            if (!Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.*", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.System,
                });
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();
                var ext = System.IO.Path.GetExtension(file);
                if (!ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
                    continue;
                var folder = System.IO.Path.GetRelativePath(root, System.IO.Path.GetDirectoryName(file)!);
                if (folder == ".") folder = string.Empty;
                var link = ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                    ? ShellApi.ReadShortcut(file)
                    : new ShellApi.LinkInfo(file, null, null);
                list.Add(new Shortcut(file, System.IO.Path.GetFileNameWithoutExtension(file), folder, link));
            }
        }
        return list;
    }
}
