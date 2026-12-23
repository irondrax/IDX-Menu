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
}
