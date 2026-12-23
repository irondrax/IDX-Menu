namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>How the computer is connected. The order is the order of preference when several are.</summary>
public enum NetworkLink { None, Other, Wireless, Wired }

/// <summary>Symbol (Segoe Fluent Icons) of the network connection on the IDX bar.</summary>
public static class NetworkSymbol
{
    /// <summary>The connection to show: a cable wins over Wi-Fi, like in Windows.</summary>
    public static NetworkLink Best(IEnumerable<NetworkLink> links) => links.DefaultIfEmpty(NetworkLink.None).Max();

    public static string Glyph(NetworkLink link, bool internet) => (link, internet) switch
    {
        (NetworkLink.Wired, true) => "\uE839",     // screen with cable
        (NetworkLink.Wired, false) => "\uEB56",    // … with a warning sign
        (NetworkLink.Wireless, true) => "\uE701",  // waves
        (NetworkLink.Wireless, false) => "\uEB63", // … with a warning sign
        (NetworkLink.Other, true) => "\uE774",     // globe (mobile network, …)
        _ => "\uF384",                             // crossed out globe
    };
}
