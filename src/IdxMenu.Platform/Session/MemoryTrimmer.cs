using System.Diagnostics;

namespace IdxMenu.Platform.Session;

/// <summary>Frees memory that is no longer used while the menu is idle.</summary>
public static class MemoryTrimmer
{
    /// <summary>
    /// Collects in the background. The working set is left alone on purpose: emptying it makes the number in Task
    /// Manager small, but Windows may then have to read the whole menu back from disk at the next open.
    /// </summary>
    public static void Trim() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);

    /// <summary>Private working set in MB (what Task Manager shows as "Memory").</summary>
    public static double CurrentMegabytes()
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        return process.PrivateMemorySize64 / 1024.0 / 1024.0;
    }
}
