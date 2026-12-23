using System.Diagnostics;
using System.Runtime.InteropServices;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Platform.Bar;

/// <summary>Physical memory in bytes.</summary>
public readonly record struct MemoryState(long Used, long Total)
{
    public double Percent => Total == 0 ? 0 : 100.0 * Used / Total;
}

/// <summary>Reads how busy the computer is. Processor and memory cost a few microseconds, the processes a few milliseconds.</summary>
public static unsafe class SystemLoadReader
{
    public static CpuTimes Cpu() => GetSystemTimes(out var idle, out var kernel, out var user) ? new CpuTimes(idle, kernel, user) : default;

    public static MemoryState Memory()
    {
        var m = new MemoryStatus { Length = (uint)sizeof(MemoryStatus) };
        return GlobalMemoryStatusEx(ref m) ? new MemoryState((long)(m.Total - m.Available), (long)m.Total) : default;
    }

    /// <summary>All processes in one request, also those of other users: opening each of them would cost far more and often be refused.</summary>
    public static IReadOnlyList<ProcessSample> Processes()
    {
        var size = 1u << 20;
        for (var attempt = 0; attempt < 6; attempt++)
        {
            var buffer = (byte*)NativeMemory.Alloc(size);
            try
            {
                var status = NtQuerySystemInformation(5 /* SystemProcessInformation */, buffer, size, out var needed);
                if (status == 0) return Read(buffer);
                if (status != unchecked((int)0xC0000004)) return []; // anything but "buffer too small"
                size = Math.Max(size, needed) + (256 << 10);
            }
            finally
            {
                NativeMemory.Free(buffer);
            }
        }
        return [];
    }

    private static List<ProcessSample> Read(byte* p)
    {
        var list = new List<ProcessSample>(400);
        while (true)
        {
            var info = (ProcessInformation*)p;
            var id = (int)info->Id;
            if (id != 0) // 0 is the idle time
            {
                var name = info->Name == null ? "System" : new string(info->Name, 0, info->NameBytes / 2);
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
                list.Add(new ProcessSample(id, info->Created, name, info->User + info->Kernel, info->PrivateMemory));
            }
            if (info->Next == 0) return list;
            p += info->Next;
        }
    }

    /// <summary>The name a program gives itself ("Firefox"); null when it has none or may not be read.</summary>
    public static string? DisplayName(int processId)
    {
        var handle = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, processId);
        if (handle == 0) return null;
        try
        {
            var path = stackalloc char[1024];
            var length = 1024u;
            if (!QueryFullProcessImageName(handle, 0, path, ref length)) return null;
            var text = FileVersionInfo.GetVersionInfo(new string(path, 0, (int)length)).FileDescription?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong Total, Available, PageTotal, PageAvailable, VirtualTotal, VirtualAvailable, Extended;
    }

    /// <summary>The beginning of SYSTEM_PROCESS_INFORMATION (64 bit).</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct ProcessInformation
    {
        [FieldOffset(0)] public uint Next;
        [FieldOffset(8)] public long PrivateMemory;
        [FieldOffset(32)] public long Created;
        [FieldOffset(40)] public long User;
        [FieldOffset(48)] public long Kernel;
        [FieldOffset(56)] public ushort NameBytes;
        [FieldOffset(64)] public char* Name;
        [FieldOffset(80)] public nint Id;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int kind, byte* buffer, uint size, out uint needed);
    [DllImport("kernel32.dll")] private static extern nint OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")] private static extern bool QueryFullProcessImageName(nint process, uint flags, char* name, ref uint length);
}
