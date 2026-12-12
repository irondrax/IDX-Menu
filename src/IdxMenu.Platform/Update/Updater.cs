using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using IdxMenu.Core.Update;

namespace IdxMenu.Platform.Update;

/// <summary>
/// Finds, downloads, verifies and installs IDX-Menu updates from the GitHub releases.
/// Installing works without a helper script: Windows lets a running program rename its own files, so every file
/// that is replaced is first renamed to "*.old-update" and the new one is copied in its place. The next start
/// removes the old files (<see cref="CleanUp"/>).
/// </summary>
public sealed class Updater
{
    private const string OldSuffix = ".old-update";
    private static readonly HttpClient Http = CreateClient();

    private readonly string _workDirectory;

    /// <param name="workDirectory">Writable folder for downloads, e.g. %LocalAppData%\IDX-Menu\update.</param>
    public Updater(string workDirectory)
    {
        _workDirectory = workDirectory;
    }

    /// <summary>Folder IDX-Menu runs from – the one an update replaces.</summary>
    public static string InstallDirectory => AppContext.BaseDirectory;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        // GitHub requires a user agent; a generic one, nothing about the user.
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("IDX-Menu-Updater", "1"));
        return client;
    }

    /// <summary>The newest release above <paramref name="current"/>, or null when up to date.</summary>
    public async Task<UpdateInfo?> CheckAsync(AppVersion current, bool includePrereleases, CancellationToken cancel = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UpdateFeed.ReleasesApi);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
        return UpdateFeed.PickUpdate(json, current, includePrereleases);
    }

    /// <summary>Downloads the package, checks its SHA-256 and unpacks it. Returns the folder with the new files.</summary>
    public async Task<string> DownloadAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken cancel = default)
    {
        if (update.ChecksumsUrl is null) throw new InvalidDataException("The release has no checksum file.");
        Directory.CreateDirectory(_workDirectory);

        var sums = await Http.GetStringAsync(update.ChecksumsUrl, cancel).ConfigureAwait(false);
        var expected = UpdateFeed.ChecksumFor(sums, update.PackageName)
                       ?? throw new InvalidDataException("The checksum file does not list " + update.PackageName + ".");

        var zip = Path.Combine(_workDirectory, update.PackageName);
        using (var response = await Http.GetAsync(update.PackageUrl, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? 0;
            await using var source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            await using var target = File.Create(zip);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                done += read;
                if (total > 0) progress?.Report((double)done / total);
            }
        }

        string actual;
        await using (var stream = File.OpenRead(zip))
            actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancel).ConfigureAwait(false));
        if (actual != expected)
        {
            File.Delete(zip);
            throw new InvalidDataException("The download is damaged (checksum mismatch).");
        }

        var staging = Path.Combine(_workDirectory, update.Tag);
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        ZipFile.ExtractToDirectory(zip, staging); // rejects entries that point outside the folder
        File.Delete(zip);
        if (!File.Exists(Path.Combine(staging, "IDX-Menu.exe")))
            throw new InvalidDataException("The package does not contain IDX-Menu.exe.");
        return staging;
    }

    /// <summary>
    /// Replaces the program files with those from <paramref name="staging"/>. On any error every file is put back.
    /// Throws <see cref="UnauthorizedAccessException"/> when the program folder is not writable.
    /// </summary>
    public static void Install(string staging, string installDirectory)
    {
        var probe = Path.Combine(installDirectory, ".update-probe");
        File.WriteAllText(probe, string.Empty); // fails early for e.g. C:\Program Files without admin rights
        File.Delete(probe);

        var replaced = new List<(string Target, string? Backup)>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(staging, file);
                var target = Path.Combine(installDirectory, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                string? backup = null;
                if (File.Exists(target))
                {
                    backup = FreeBackupName(target);
                    File.Move(target, backup); // allowed even while the file is in use
                }
                replaced.Add((target, backup));
                File.Copy(file, target);
            }
        }
        catch
        {
            foreach (var (target, backup) in Enumerable.Reverse(replaced))
            {
                try
                {
                    if (File.Exists(target)) File.Delete(target);
                    if (backup is not null) File.Move(backup, target);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            throw;
        }
    }

    private static string FreeBackupName(string target)
    {
        var name = target + OldSuffix;
        for (var i = 1; File.Exists(name); i++)
        {
            try
            {
                File.Delete(name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                name = $"{target}{OldSuffix}{i}"; // still in use from an earlier update
            }
        }
        return name;
    }

    /// <summary>Starts the new version; it waits until this process has ended.</summary>
    public static void Restart(string installDirectory) => Restart(installDirectory, "--after-update");

    /// <summary>
    /// Starts IDX-Menu again from <paramref name="installDirectory"/>; the new process waits until this one has
    /// ended (<c>--wait-for</c>). The caller must shut down right after.
    /// </summary>
    public static void Restart(string installDirectory, string arguments)
    {
        Process.Start(new ProcessStartInfo(Path.Combine(installDirectory, "IDX-Menu.exe"))
        {
            Arguments = $"{arguments} --wait-for {Environment.ProcessId}",
            UseShellExecute = false,
            WorkingDirectory = installDirectory,
        });
    }

    /// <summary>Removes files left by the previous update and old downloads. Never throws.</summary>
    public void CleanUp(string installDirectory)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(installDirectory, "*" + OldSuffix + "*", SearchOption.AllDirectories))
            {
                try { File.Delete(file); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            if (Directory.Exists(_workDirectory)) Directory.Delete(_workDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine("Update clean-up: " + ex.Message);
        }
    }
}
