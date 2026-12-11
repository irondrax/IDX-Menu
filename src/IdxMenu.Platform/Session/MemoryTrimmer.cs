using System.Diagnostics;
using System.Runtime;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Session;

/// <summary>Gives unused memory back to Windows while the menu is idle.</summary>
public static class MemoryTrimmer
{
    public static void Trim()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        using var process = Process.GetCurrentProcess();
        NativeMethods.EmptyWorkingSet(process.Handle);
    }

    /// <summary>Private working set in MB (what Task Manager shows as "Memory").</summary>
    public static double CurrentMegabytes()
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        return process.PrivateMemorySize64 / 1024.0 / 1024.0;
    }
}
