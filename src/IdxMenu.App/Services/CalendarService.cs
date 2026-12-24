using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Threading;
using IdxMenu.Core.Calendars;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.Services;

/// <summary>A connected calendar. The address is a secret: whoever has it can read the appointments.</summary>
public sealed record CalendarSource(string Id, string Name, string Address, string? Color = null);

public enum CalendarProblem { None, Address, Refused, Offline, NoCalendar, Known, Storage }

/// <summary>
/// Reads the connected calendars (private iCal addresses, e.g. of Google Calendar) every few minutes and reminds of
/// appointments. Addresses and appointments are stored encrypted for this Windows user, never in the settings file
/// (which can be saved and passed on), and never written to a log.
/// </summary>
public sealed class CalendarService : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15), Retry = TimeSpan.FromMinutes(2);
    private const long MaxSize = 30 * 1024 * 1024;

    /// <summary>Given to new calendars in this order, so they differ from the start.</summary>
    private static readonly string[] Palette = ["#3478F6", "#34C759", "#FF9500", "#AF52DE", "#FF2D55", "#30B0C7", "#FFCC00", "#FF3B30"];

    private readonly string _listPath, _cacheDirectory, _shownPath;
    private readonly Func<int> _minutesBefore;
    private readonly DispatcherTimer _timer, _saveColors;
    private readonly ReminderPlan _plan = new();
    private readonly HttpClient _http;
    private readonly Dictionary<string, CalendarFile> _files = [];
    private readonly HashSet<string> _failed = [];
    private List<CalendarSource> _sources = [];
    private DateTime _nextRefresh = DateTime.MaxValue;
    private bool _refreshing, _disposed;

    /// <param name="minutesBefore">When to remind; negative = never.</param>
    public CalendarService(Dispatcher dispatcher, string directory, string cacheDirectory, Func<int> minutesBefore, HttpMessageHandler? handler = null)
    {
        _http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MaxSize };
        _listPath = Path.Combine(directory, "calendars.dat");
        _cacheDirectory = cacheDirectory;
        _shownPath = Path.Combine(cacheDirectory, "calendar-reminders.dat");
        _minutesBefore = minutesBefore;
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(20) };
        _timer.Tick += (_, _) => Tick();
        _saveColors = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(500) };
        _saveColors.Tick += (_, _) => SaveColors();
    }

    /// <summary>Calendars or their appointments changed. On the UI thread.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<CalendarSource> Sources => _sources;
    public bool IsConnected => _sources.Count > 0;
    /// <summary>The last attempt to read this calendar failed; its previous appointments are still shown.</summary>
    public bool HasFailed(CalendarSource source) => _failed.Contains(source.Id);
    public bool AnyFailed => _sources.Any(HasFailed);

    /// <summary>Loads the stored calendars. Costs nothing while none is connected.</summary>
    public async Task StartAsync()
    {
        var (sources, files, shown) = await Task.Run(() =>
        {
            var list = ReadProtected(_listPath) is { } json ? ParseSources(json) : [];
            var read = new Dictionary<string, CalendarFile>();
            foreach (var source in list)
                if (ReadProtected(CachePath(source.Id)) is { } bytes && Parse(bytes) is { } file) read[source.Id] = file;
            return (list, read, list.Count > 0 && ReadProtected(_shownPath) is { } s ? System.Text.Encoding.UTF8.GetString(s) : null);
        });
        if (_disposed || sources.Count == 0) return;
        _sources = [];
        foreach (var source in sources) _sources.Add(WithColor(source));
        foreach (var (id, file) in files) _files[id] = file;
        if (shown is not null) _plan.Restore(shown);
        _timer.Start();
        Changed?.Invoke(this, EventArgs.Empty);
        await RefreshAsync();
    }

    /// <summary>What takes place in this time in all calendars, in order.</summary>
    public IReadOnlyList<Appointment> Between(DateTime from, DateTime to)
    {
        var lists = _sources.Where(s => _files.ContainsKey(s.Id)).Select(s => _files[s.Id].Between(from, to).Select(a => a with { Color = s.Color }).ToList()).ToList();
        return lists.Count == 1 ? lists[0]
            : lists.SelectMany(l => l).DistinctBy(a => (a.Id, a.Start)).OrderBy(a => a.IsAllDay ? a.Start.Date.AddTicks(-1) : a.Start).ToList();
    }

    /// <summary>The color of a calendar (#RRGGBB). Saved a moment later: a slider sends many.</summary>
    public void SetColor(string id, string color)
    {
        var index = _sources.FindIndex(s => s.Id == id);
        if (index < 0 || _sources[index].Color == color || !ColorUtil.TryParse(color, out _)) return;
        _sources = [.. _sources];
        _sources[index] = _sources[index] with { Color = color };
        _saveColors.Stop();
        _saveColors.Start();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SaveColors()
    {
        _saveColors.Stop();
        if (IsConnected) SaveSources(_sources);
    }

    private CalendarSource WithColor(CalendarSource source) =>
        ColorUtil.TryParse(source.Color, out _) ? source
            : source with { Color = Palette.FirstOrDefault(c => _sources.All(s => s.Color != c)) ?? Palette[_sources.Count % Palette.Length] };

    /// <summary>Tries the address and keeps it when it leads to a calendar.</summary>
    public async Task<CalendarProblem> ConnectAsync(string? text)
    {
        if (CalendarLinks.Address(text) is not { } address) return CalendarProblem.Address;
        if (_sources.Any(s => s.Address == address.AbsoluteUri)) return CalendarProblem.Known;
        var (bytes, file, problem) = await DownloadAsync(address);
        if (file is null || bytes is null) return problem;
        if (_sources.Any(s => s.Address == address.AbsoluteUri)) return CalendarProblem.Known;
        var source = new CalendarSource(Guid.NewGuid().ToString("N"), string.IsNullOrWhiteSpace(file.Name) ? address.Host : file.Name, address.AbsoluteUri);
        source = WithColor(source);
        List<CalendarSource> sources = [.. _sources, source];
        if (!SaveSources(sources)) return CalendarProblem.Storage;
        _sources = sources;
        _files[source.Id] = file;
        await StoreAsync(source, bytes);
        if (!IsConnected) return CalendarProblem.None; // removed again meanwhile
        if (_nextRefresh == DateTime.MaxValue) _nextRefresh = DateTime.UtcNow + Interval;
        _timer.Start();
        Changed?.Invoke(this, EventArgs.Empty);
        return CalendarProblem.None;
    }

    /// <summary>Forgets a calendar with everything stored about it.</summary>
    public void Disconnect(CalendarSource source)
    {
        _sources = _sources.Where(s => s.Id != source.Id).ToList();
        _files.Remove(source.Id);
        _failed.Remove(source.Id);
        Delete(CachePath(source.Id));
        if (_sources.Count == 0)
        {
            _timer.Stop();
            _nextRefresh = DateTime.MaxValue;
            Delete(_listPath);
            Delete(_shownPath);
        }
        else SaveSources(_sources);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private TimeZoneInfo _zone = TimeZoneInfo.Local;

    /// <summary>The clock or the time zone changed. The appointments are kept in local time.</summary>
    public async Task OnTimeChangedAsync()
    {
        if (!IsConnected) return;
        if (!_zone.Equals(TimeZoneInfo.Local))
        {
            _zone = TimeZoneInfo.Local;
            foreach (var id in _sources.Select(s => s.Id).ToList())
            {
                var file = await Task.Run(() => ReadProtected(CachePath(id)) is { } bytes ? Parse(bytes) : null);
                if (_disposed) return;
                if (file is not null && _sources.Any(s => s.Id == id)) _files[id] = file;
            }
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Reads the calendars again unless that just happened.</summary>
    public Task RefreshIfOlderAsync(TimeSpan age) =>
        _nextRefresh - Interval + age <= DateTime.UtcNow || AnyFailed ? RefreshAsync() : Task.CompletedTask;

    private async Task RefreshAsync()
    {
        if (_refreshing || !IsConnected) return;
        _refreshing = true;
        try
        {
            foreach (var source in _sources)
            {
                var (bytes, file, _) = await DownloadAsync(new Uri(source.Address));
                if (_disposed) return;
                if (_sources.All(s => s.Id != source.Id)) continue; // removed meanwhile
                if (file is null || bytes is null)
                {
                    _failed.Add(source.Id);
                    continue;
                }
                _failed.Remove(source.Id);
                _files[source.Id] = file;
                await StoreAsync(source, bytes);
            }
        }
        finally
        {
            _refreshing = false;
            if (IsConnected) _nextRefresh = DateTime.UtcNow + (AnyFailed ? Retry : Interval);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Keeps the appointments for the next start, unless the calendar was removed while they were written.</summary>
    private async Task StoreAsync(CalendarSource source, byte[] bytes)
    {
        await Task.Run(() => WriteProtected(CachePath(source.Id), bytes));
        if (_sources.All(s => s.Id != source.Id)) Delete(CachePath(source.Id));
    }

    private async Task<(byte[]? Bytes, CalendarFile? File, CalendarProblem Problem)> DownloadAsync(Uri address)
    {
        // The exceptions are not logged: their text could name the address.
        try
        {
            return await Task.Run(async () =>
            {
                using var response = await _http.GetAsync(address);
                if (!response.IsSuccessStatusCode)
                    return ((byte[]?)null, (CalendarFile?)null,
                        response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.Gone or HttpStatusCode.BadRequest
                            ? CalendarProblem.Refused : CalendarProblem.Offline);
                var bytes = await response.Content.ReadAsByteArrayAsync();
                return Parse(bytes) is { } file ? (bytes, file, CalendarProblem.None) : (null, null, CalendarProblem.NoCalendar);
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or ObjectDisposedException)
        {
            return (null, null, CalendarProblem.Offline);
        }
    }

    private static CalendarFile? Parse(byte[] bytes)
    {
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes));
            return CalendarFile.Read(reader, TimeZoneInfo.Local, DateTime.Today.AddYears(-1));
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        {
            return null; // impossible times: one bad calendar must not stop the others
        }
    }

    // ------------------------------------------------------------------ reminders
    private void Tick()
    {
        if (DateTime.UtcNow >= _nextRefresh) _ = RefreshAsync();
        var minutes = _minutesBefore();
        if (minutes < 0) return;
        var now = DateTime.Now;
        var due = _plan.Due(Between(now.AddMinutes(-5), now.AddMinutes(minutes + 1)), now, minutes);
        if (due.Count == 0) return;
        var toasts = due.Select(a => ReminderPlan.Toast(TitleOf(a), When(a, now), a.Location, CalendarLinks.Day(a.Start))).ToList();
        var shown = System.Text.Encoding.UTF8.GetBytes(_plan.Save());
        Task.Run(() =>
        {
            WindowsToast.Register("Shimsho Shell", Path.Combine(AppContext.BaseDirectory, "Assets", "idx.ico"));
            foreach (var toast in toasts) WindowsToast.Show(toast);
            WriteProtected(_shownPath, shown);
        });
    }

    public static string TitleOf(Appointment a) => a.Title.Length > 0 ? a.Title : Loc.Get("Cal_NoTitle");

    private static string When(Appointment a, DateTime now)
    {
        var time = a.End > a.Start && a.End.Date == a.Start.Date ? $"{a.Start:t} – {a.End:t}" : $"{a.Start:t}";
        return a.Start.Date == now.Date ? time
            : a.Start.Date == now.Date.AddDays(1) ? $"{Loc.Get("Cal_Tomorrow")}, {time}"
            : $"{a.Start:dddd}, {time}";
    }

    // ------------------------------------------------------------------ storage
    private string CachePath(string id) => Path.Combine(_cacheDirectory, $"calendar-{id}.dat");

    private static List<CalendarSource> ParseSources(byte[] json)
    {
        try
        {
            return (JsonSerializer.Deserialize<List<CalendarSource?>>(json) ?? [])
                .OfType<CalendarSource>()
                .Where(s => Guid.TryParseExact(s.Id, "N", out _) && CalendarLinks.Address(s.Address) is not null)
                .ToList();
        }
        catch (JsonException) { return []; }
    }

    private bool SaveSources(List<CalendarSource> sources) => WriteProtected(_listPath, JsonSerializer.SerializeToUtf8Bytes(sources));

    private static byte[]? ReadProtected(string path)
    {
        try { return File.Exists(path) ? ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException) { return null; }
    }

    private static bool WriteProtected(string path, byte[] content)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllBytes(temporary, ProtectedData.Protect(content, null, DataProtectionScope.CurrentUser));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException) { return false; }
    }

    private static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        if (_saveColors.IsEnabled) SaveColors();
        _disposed = true;
        _timer.Stop();
        _http.Dispose();
    }
}
