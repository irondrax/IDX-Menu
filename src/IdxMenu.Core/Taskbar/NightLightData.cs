namespace IdxMenu.Core.Taskbar;

/// <summary>
/// The state of the Windows night light as Windows stores it in the registry. There is no official interface; the
/// format is only touched when it looks exactly as known.
/// </summary>
public static class NightLightData
{
    private const int StateAt = 18, ExtraAt = 23;
    private const byte On = 0x15, Off = 0x13;

    /// <summary>Null when the format is unknown.</summary>
    public static bool? IsOn(byte[]? data)
    {
        if (data is not { Length: > 26 }) return null;
        if (data is not [0x43, 0x42, 0x01, 0x00, ..]) return null;
        if (data.AsSpan(15, 3) is not [0x2A, 0x2B, 0x0E] || data.AsSpan(19, 4) is not [0x43, 0x42, 0x01, 0x00]) return null;
        return data[StateAt] switch
        {
            On when data[ExtraAt] == 0x10 && data[ExtraAt + 1] == 0x00 => true,
            Off when data[ExtraAt] == 0xD0 => false,
            _ => null,
        };
    }

    /// <summary>The data for the other state, or null when the format is unknown.</summary>
    public static byte[]? Toggle(byte[]? data)
    {
        if (IsOn(data) is not { } on) return null;
        var result = data!.ToList();
        result[StateAt] = on ? Off : On;
        if (on) result.RemoveRange(ExtraAt, 2);
        else result.InsertRange(ExtraAt, [0x10, 0x00]);
        // Windows only takes over data with a newer time (a variable length number, low part first).
        for (var i = 10; i < 15; i++)
        {
            if (result[i] is 0xFF or 0x7F) continue;
            result[i]++;
            break;
        }
        return [.. result];
    }
}
