using IdxMenu.Core.Localization;
using IdxMenu.Core.Taskbar.Bar;
using Xunit;

namespace IdxMenu.Core.Tests;

public class ConnectionTextTests
{
    [Fact]
    public void NamesOneDeviceAndCountsSeveral()
    {
        Assert.Equal(Loc.Get("Quick_NotConnected"), ConnectionText.Bluetooth([]));
        Assert.Equal("Headphones", ConnectionText.Bluetooth(["Headphones"]));
        var two = ConnectionText.Bluetooth(["Headphones", "Mouse"]);
        Assert.StartsWith("2 ", two);
        Assert.EndsWith("Headphones, Mouse", two);
    }

    [Fact]
    public void NamesTheNetwork()
    {
        Assert.Equal("Home 5 GHz", ConnectionText.Wifi("Home 5 GHz"));
        Assert.Equal(Loc.Get("Quick_NotConnected"), ConnectionText.Wifi(null));
    }

    [Fact]
    public void DeviceOnBothKindsOfBluetoothCountsOnce() => Assert.Equal(["Phone", "Mouse"], ConnectionText.Devices(
    [
        (@"BTHENUM\DEV_001122334455\7&1", "Phone"),
        (@"BTHLE\Dev_001122334455\7&2", "Phone LE"),
        (@"BTHLE\DEV_AABBCCDDEEFF\7&3", "phone"),
        (@"BTHLE\DEV_0A0B0C0D0E0F\7&4", "Mouse"),
        (@"BTHENUM\{0000110b-0000-1000-8000-00805f9b34fb}_VID\8&5", "Phone Avrcp Transport"),
        (@"BTHLE\DEV_0A0B0C0D0E10\7&6", " "),
    ]));
}
