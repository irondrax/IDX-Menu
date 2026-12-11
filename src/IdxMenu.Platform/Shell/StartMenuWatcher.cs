namespace IdxMenu.Platform.Shell;

/// <summary>
/// Watches the Start Menu folders and raises <see cref="Changed"/> (debounced) when shortcuts are
/// added, removed or renamed, e.g. after installing or uninstalling software.
/// </summary>
public sealed class StartMenuWatcher : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly Timer _debounce;

    public StartMenuWatcher(TimeSpan debounce)
    {
        _debounce = new Timer(_ => Changed?.Invoke(this, EventArgs.Empty));
        foreach (var root in WindowsAppIndexer.StartMenuRoots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                var w = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                    InternalBufferSize = 16 * 1024,
                };
                void Handler(object? s, EventArgs e) => _debounce.Change(debounce, Timeout.InfiniteTimeSpan);
                w.Created += Handler;
                w.Deleted += Handler;
                w.Renamed += Handler;
                w.Changed += Handler;
                w.Error += Handler;
                w.EnableRaisingEvents = true;
                _watchers.Add(w);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine("Cannot watch " + root + ": " + ex.Message);
            }
        }
    }

    public event EventHandler? Changed;

    public void Dispose()
    {
        foreach (var w in _watchers) w.Dispose();
        _debounce.Dispose();
    }
}
