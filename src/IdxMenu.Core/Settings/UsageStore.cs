namespace IdxMenu.Core.Settings;

/// <summary>Launch statistics of one item.</summary>
public sealed class UsageEntry
{
    public int Count { get; set; }
    public DateTime LastUsedUtc { get; set; }
}

/// <summary>
/// Tracks how often items are launched. Used for "Most used" lists and to rank search results
/// (frecency: frequency weighted by recency, like KRunner/Firefox).
/// </summary>
public sealed class UsageStore
{
    private readonly string? _path;
    private readonly Lock _gate = new();
    private Dictionary<string, UsageEntry> _entries;

    public UsageStore(string? path)
    {
        _path = path;
        var loaded = path is null ? null : JsonStore.Load<Dictionary<string, UsageEntry>>(path);
        _entries = new Dictionary<string, UsageEntry>(StringComparer.OrdinalIgnoreCase);
        if (loaded is not null)
            foreach (var (key, value) in loaded)
                if (value is not null) _entries.TryAdd(key, value);
    }

    public event EventHandler? Changed;

    public void RecordLaunch(string id, DateTime? nowUtc = null)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(id, out var e)) _entries[id] = e = new UsageEntry();
            e.Count++;
            e.LastUsedUtc = nowUtc ?? DateTime.UtcNow;
        }
        Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Forget(string id)
    {
        lock (_gate) _entries.Remove(id);
        Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Frecency score: launch count decayed by age (half-life ~ 2 weeks).</summary>
    public double Score(string id, DateTime? nowUtc = null)
    {
        lock (_gate)
        {
            return _entries.ContainsKey(id) ? ScoreUnlocked(id, nowUtc ?? DateTime.UtcNow) : 0;
        }
    }

    /// <summary>Ids ordered by frecency, best first.</summary>
    public IReadOnlyList<string> MostUsed(int count, DateTime? nowUtc = null)
    {
        lock (_gate)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            return _entries.Keys
                .Select(k => (k, s: ScoreUnlocked(k, now)))
                .Where(t => t.s > 0.05)
                .OrderByDescending(t => t.s)
                .Take(count)
                .Select(t => t.k)
                .ToList();
        }
    }

    private double ScoreUnlocked(string id, DateTime now)
    {
        var e = _entries[id];
        var ageDays = Math.Max(0, (now - e.LastUsedUtc).TotalDays);
        return e.Count * Math.Pow(0.5, ageDays / 14.0);
    }

    private void Save()
    {
        if (_path is null) return;
        Dictionary<string, UsageEntry> copy;
        lock (_gate) copy = new Dictionary<string, UsageEntry>(_entries);
        try { JsonStore.Save(_path, copy); }
        catch (IOException) { /* best effort, statistics are not critical */ }
        catch (UnauthorizedAccessException) { }
    }
}
