using System.Text.RegularExpressions;
using IdxMenu.Core.Localization;

namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>What Wi-Fi and Bluetooth are connected with, as shown in the quick settings.</summary>
public static partial class ConnectionText
{
    public static string Wifi(string? network) => string.IsNullOrWhiteSpace(network) ? Loc.Get("Quick_NotConnected") : network;

    /// <summary>The name of a single device; the number and the names of several.</summary>
    public static string Bluetooth(IReadOnlyList<string> devices) => devices.Count switch
    {
        0 => Loc.Get("Quick_NotConnected"),
        1 => devices[0],
        _ => Loc.Format("Quick_Devices", devices.Count, string.Join(", ", devices)),
    };

    /// <summary>
    /// One name per device: Windows lists a device that uses classic Bluetooth and Bluetooth LE twice, with the same
    /// address in its id ("BTHENUM\DEV_0011…", "BTHLE\DEV_0011…") or, when LE hides the address, only the same name.
    /// </summary>
    public static IReadOnlyList<string> Devices(IEnumerable<(string Id, string Name)> found)
    {
        var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var (id, name) in found)
        {
            if (string.IsNullOrWhiteSpace(name) || Address().Match(id) is not { Success: true } address) continue;
            var newAddress = addresses.Add(address.Groups[1].Value);
            if (names.Add(name.Trim()) && newAddress) result.Add(name.Trim());
        }
        return result;
    }

    [GeneratedRegex(@"\\DEV_([0-9A-F]{12})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Address();
}
