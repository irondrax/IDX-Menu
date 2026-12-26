using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Bar;

/// <summary>A connected monitor with what recognizes it again and its name.</summary>
/// <param name="Id">Stays the same after a restart or when the monitor is plugged into the same port again.</param>
/// <param name="Name">Model name; empty when the monitor does not tell it.</param>
public sealed record BarScreen(BarMonitor Monitor, string Id, string Name, bool IsBuiltIn);

/// <summary>Reads id and model name of the monitors; their handles change with every new arrangement.</summary>
public static class MonitorNames
{
    /// <summary>In the order of <paramref name="monitors"/>.</summary>
    public static IReadOnlyList<BarScreen> Of(IReadOnlyList<BarMonitor> monitors)
    {
        var known = Read();
        return monitors.Select(m =>
        {
            var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>(), Device = string.Empty };
            var device = GetMonitorInfo(m.Handle, ref info) ? info.Device : m.Key.ToString();
            return known.TryGetValue(device, out var t) ? new BarScreen(m, t.Id, t.Name, t.IsBuiltIn) : new BarScreen(m, device, string.Empty, false);
        }).ToList();
    }

    private static Dictionary<string, (string Id, string Name, bool IsBuiltIn)> Read()
    {
        var result = new Dictionary<string, (string, string, bool)>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Paths())
        {
            var source = new SourceName { Header = Header(1, Marshal.SizeOf<SourceName>(), path.SourceAdapter, path.SourceId) };
            var target = new TargetName { Header = Header(2, Marshal.SizeOf<TargetName>(), path.TargetAdapter, path.TargetId) };
            if (DisplayConfigGetDeviceInfo(ref source) != 0 || DisplayConfigGetDeviceInfo(ref target) != 0) continue;
            if (string.IsNullOrEmpty(target.DevicePath)) continue;
            // Mirrored monitors share one picture: the first one stands for both.
            result.TryAdd(source.Device, (target.DevicePath, target.FriendlyName?.Trim() ?? string.Empty, IsBuiltIn(target.Technology)));
        }
        return result;
    }

    /// <summary>LVDS, embedded DisplayPort, embedded UDI or "internal".</summary>
    private static bool IsBuiltIn(uint technology) => technology is 6 or 11 or 13 or 0x80000000;

    private static PathInfo[] Paths()
    {
        const uint onlyActive = 2;
        const int tooSmall = 122;
        // The arrangement may change between the two calls: ask again then.
        for (var i = 0; i < 3; i++)
        {
            if (GetDisplayConfigBufferSizes(onlyActive, out var paths, out var modes) != 0) return [];
            var pathInfos = new PathInfo[paths];
            var result = QueryDisplayConfig(onlyActive, ref paths, pathInfos, ref modes, new ModeInfo[modes], IntPtr.Zero);
            if (result == 0) return pathInfos[..(int)paths];
            if (result != tooSmall) return [];
        }
        return [];
    }

    private static DeviceHeader Header(int type, int size, long adapter, uint id) => new() { Type = type, Size = size, Adapter = adapter, Id = id };

    // ---------------------------------------------------------------- Windows
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int Size;
        public Interop.ScreenRect Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, Size = 72)]
    private struct PathInfo
    {
        public long SourceAdapter;
        public uint SourceId, SourceMode, SourceFlags;
        public long TargetAdapter;
        public uint TargetId;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, Size = 64)]
    private struct ModeInfo
    {
        public uint Type;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct DeviceHeader
    {
        public int Type, Size;
        public long Adapter;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
    private struct SourceName
    {
        public DeviceHeader Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
    private struct TargetName
    {
        public DeviceHeader Header;
        public uint Flags, Technology;
        public ushort Manufacturer, Product;
        public uint Connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] pathInfos, ref uint modes, [Out] ModeInfo[] modeInfos, IntPtr topology);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref SourceName name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref TargetName name);
}
