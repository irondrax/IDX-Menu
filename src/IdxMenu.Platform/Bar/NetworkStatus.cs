using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using IdxMenu.Core.Taskbar.Bar;

namespace IdxMenu.Platform.Bar;

/// <summary>The current network connection and whether Windows reaches the internet through it.</summary>
public readonly record struct NetworkState(NetworkLink Link, bool Internet);

public static class NetworkStatus
{
    /// <summary>Asks Windows. May take a moment (it can start a service), so not on the UI thread.</summary>
    public static NetworkState Read()
    {
        var link = Link();
        return new(link, link != NetworkLink.None && HasInternet());
    }

    /// <summary>
    /// Name of the connected Wi-Fi as Windows lists it, or null. Out of the network list, because reading the SSID
    /// itself needs the permission for the location. Not on the UI thread.
    /// </summary>
    public static string? WifiName()
    {
        object? manager = null;
        try
        {
            var adapters = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                .Select(n => Guid.TryParse(n.Id, out var id) ? id : Guid.Empty)
                .ToHashSet();
            if (adapters.Count == 0) return null;
            manager = new NetworkListManager();
            var connections = (IEnumNetworkConnections)((INetworkListManager)manager).GetNetworkConnections();
            while (connections.Next(1, out var connection, out var fetched) == 0 && fetched == 1 && connection is not null)
                if (adapters.Contains(connection.GetAdapterId())) return connection.GetNetwork().GetName();
            return null;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or NetworkInformationException)
        {
            return null;
        }
        finally
        {
            if (manager is not null) Marshal.ReleaseComObject(manager);
        }
    }

    private static NetworkLink Link()
    {
        try
        {
            return NetworkSymbol.Best(NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && HasGateway(n))
                .Select(LinkOf));
        }
        catch (NetworkInformationException)
        {
            return NetworkLink.None;
        }
    }

    /// <summary>Virtual adapters (Hyper-V, filter drivers) are "up" too, but lead nowhere: they have no gateway.</summary>
    private static bool HasGateway(NetworkInterface n)
    {
        try { return n.GetIPProperties().GatewayAddresses.Count > 0; }
        catch (NetworkInformationException) { return false; }
    }

    private static NetworkLink LinkOf(NetworkInterface n) => n.NetworkInterfaceType switch
    {
        NetworkInterfaceType.Loopback => NetworkLink.None,
        NetworkInterfaceType.Wireless80211 => NetworkLink.Wireless,
        // A VPN runs over the real connection, which is in the list as well.
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet when !IsVirtual(n) => NetworkLink.Wired,
        _ => NetworkLink.Other,
    };

    private static bool IsVirtual(NetworkInterface n) =>
        n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
        || n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
        || n.Description.Contains("VPN", StringComparison.OrdinalIgnoreCase)
        || n.Description.Contains("TAP-", StringComparison.OrdinalIgnoreCase);

    /// <summary>The same answer the Windows taskbar shows; no own requests to the internet.</summary>
    private static bool HasInternet()
    {
        object? manager = null;
        try
        {
            manager = new NetworkListManager();
            return ((INetworkListManager)manager).IsConnectedToInternet;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            return true; // unknown: no false alarm
        }
        finally
        {
            if (manager is not null) Marshal.ReleaseComObject(manager);
        }
    }

    [ComImport, Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")]
    private class NetworkListManager;

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetNetworks(int flags);
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetNetwork(Guid id);
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetNetworkConnections();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetNetworkConnection(Guid id);
        bool IsConnectedToInternet { [return: MarshalAs(UnmanagedType.VariantBool)] get; }
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IEnumNetworkConnections
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object NewEnum();
        [PreserveSig] int Next(uint count, out INetworkConnection? connection, out uint fetched);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkConnection
    {
        INetwork GetNetwork();
        bool IsConnectedToInternet { [return: MarshalAs(UnmanagedType.VariantBool)] get; }
        bool IsConnected { [return: MarshalAs(UnmanagedType.VariantBool)] get; }
        int GetConnectivity();
        Guid GetConnectionId();
        Guid GetAdapterId();
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetwork
    {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName();
    }
}
