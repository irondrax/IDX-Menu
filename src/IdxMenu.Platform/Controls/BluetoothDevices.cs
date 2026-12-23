using System.Runtime.InteropServices;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Platform.Controls;

/// <summary>The Bluetooth devices that are connected right now, out of the device list of Windows.</summary>
public static class BluetoothDevices
{
    private const uint PresentOfEnumerator = 0x1 | 0x100;
    private static PropertyKey _connected = new(new("83DA6326-97A6-4088-9453-A1923F573B29"), 15);
    private static PropertyKey _name = new(new("B725F130-47EF-101A-A5F1-02608C9EEBAC"), 10);

    public static IReadOnlyList<string> Connected() => ConnectionText.Devices(
        new[] { "BTHENUM", "BTHLE" }.SelectMany(Ids).Select(id => (id, Name: NameIfConnected(id))).Where(d => d.Name is not null)!);

    private static string[] Ids(string enumerator)
    {
        if (CM_Get_Device_ID_List_SizeW(out var length, enumerator, PresentOfEnumerator) != 0 || length < 2) return [];
        var buffer = new char[length];
        return CM_Get_Device_ID_ListW(enumerator, buffer, length, PresentOfEnumerator) != 0
            ? []
            : new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string? NameIfConnected(string id)
    {
        if (!id.Contains(@"\DEV_", StringComparison.OrdinalIgnoreCase) || CM_Locate_DevNodeW(out var node, id, 0) != 0) return null;
        if (Read(node, ref _connected) is not [not 0, ..]) return null;
        return Read(node, ref _name) is { } name ? System.Text.Encoding.Unicode.GetString(name).TrimEnd('\0') : null;
    }

    private static byte[]? Read(uint node, ref PropertyKey key)
    {
        uint size = 0;
        _ = CM_Get_DevNode_PropertyW(node, ref key, out _, null, ref size, 0);
        if (size == 0) return null;
        var buffer = new byte[size];
        return CM_Get_DevNode_PropertyW(node, ref key, out _, buffer, ref size, 0) == 0 ? buffer : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey(Guid category, uint id)
    {
        public Guid Category = category;
        public uint Id = id;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, uint length, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll")] private static extern int CM_Get_DevNode_PropertyW(uint node, ref PropertyKey key, out uint type, [Out] byte[]? buffer, ref uint size, uint flags);
}
