using IdxMenu.Core.Taskbar;

namespace IdxMenu.Core.Tests;

public class NightLightDataTests
{
    private static readonly byte[] Off = Convert.FromHexString("434201000A020100" + "2A06F3E1AED906" + "2A2B0E13" + "43420100" + "D00A02C614BA989CA691DAE4EE0100000000" + "00");

    [Fact]
    public void TogglesThereAndBack()
    {
        Assert.False(NightLightData.IsOn(Off));
        var on = NightLightData.Toggle(Off);
        Assert.True(NightLightData.IsOn(on));
        Assert.Equal(Off.Length + 2, on!.Length);
        var off = NightLightData.Toggle(on);
        Assert.False(NightLightData.IsOn(off));
        Assert.Equal(Off[15..], off![15..]); // only the time differs
        Assert.True(off[10] > Off[10]);
    }

    [Fact]
    public void LeavesUnknownDataAlone()
    {
        Assert.Null(NightLightData.Toggle(null));
        Assert.Null(NightLightData.Toggle(new byte[40]));
        var changed = Off.ToArray();
        changed[18] = 0x14;
        Assert.Null(NightLightData.Toggle(changed));
    }
}
