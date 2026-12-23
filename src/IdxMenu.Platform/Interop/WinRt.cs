using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Interop;

/// <summary>
/// The little that is needed to call Windows Runtime classes through their binary interface: the .NET projection
/// would add 25 MB to the program.
/// </summary>
internal static unsafe class WinRt
{
    private static readonly Guid AsyncInfoId = new("00000036-0000-0000-C000-000000000046");
    private static readonly Lock Gate = new();
    private static bool s_ready;

    /// <summary>Once per process, and finished before anyone goes on: two threads may come at the same time.</summary>
    private static void EnsureReady()
    {
        lock (Gate)
        {
            if (s_ready) return;
            _ = CoIncrementMTAUsage(out _);
            s_ready = true;
        }
    }

    /// <summary>The class itself (its static members); zero when Windows does not know it.</summary>
    public static IntPtr Factory(string name, Guid iid)
    {
        EnsureReady();
        var id = Text(name);
        var created = RoGetActivationFactory(id, ref iid, out var factory);
        Free(id);
        return created < 0 ? default : factory;
    }

    /// <summary>A new object of a class without parameters.</summary>
    public static IntPtr Create(string name)
    {
        EnsureReady();
        var id = Text(name);
        var created = RoActivateInstance(id, out var instance);
        Free(id);
        return created < 0 ? default : instance;
    }

    public static IntPtr Query(IntPtr instance, Guid iid) =>
        instance != default && Marshal.QueryInterface(instance, in iid, out var result) >= 0 ? result : default;

    /// <summary>Calls a member that only returns an object; zero when it failed.</summary>
    public static IntPtr Get(IntPtr instance, int slot)
    {
        if (instance == default) return default;
        IntPtr result = default;
        return ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(instance, slot))(instance, &result) < 0 ? default : result;
    }

    /// <summary>Calls a member that returns a text.</summary>
    public static string? GetText(IntPtr instance, int slot)
    {
        var text = Get(instance, slot);
        if (text == default) return null;
        var buffer = WindowsGetStringRawBuffer(text, out var length);
        var result = new string(buffer, 0, (int)length);
        Free(text);
        return result;
    }

    /// <summary>The items of a list (IVectorView); each has to be released.</summary>
    public static List<IntPtr> Items(IntPtr list)
    {
        var result = new List<IntPtr>();
        uint count;
        if (list == default || ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(list, 7))(list, &count) < 0) return result;
        for (uint i = 0; i < count; i++)
        {
            IntPtr item;
            if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(list, 6))(list, i, &item) >= 0 && item != default) result.Add(item);
        }
        return result;
    }

    /// <summary>Waits for an operation; false when it failed or took too long. Not on the UI thread.</summary>
    public static bool Wait(IntPtr operation)
    {
        var info = Query(operation, AsyncInfoId);
        if (info == default) return false;
        try
        {
            for (var i = 0; i < 400; i++)
            {
                int status;
                if (((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(info, 7))(info, &status) < 0) return false;
                if (status != 0) return status == 1; // 0 = running, 1 = completed
                Thread.Sleep(15);
            }
            return false;
        }
        finally
        {
            Release(info);
        }
    }

    public static void* Slot(IntPtr instance, int index) => (*(void***)instance)[index];

    public static void Release(params ReadOnlySpan<IntPtr> instances)
    {
        foreach (var instance in instances)
            if (instance != default) Marshal.Release(instance);
    }

    public static IntPtr Text(string text) => WindowsCreateString(text, text.Length, out var result) < 0 ? default : result;
    public static void Free(IntPtr text) => _ = WindowsDeleteString(text);

    [DllImport("combase.dll")] private static extern int CoIncrementMTAUsage(out IntPtr cookie);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string source, int length, out IntPtr text);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr text);
    [DllImport("combase.dll")] private static extern char* WindowsGetStringRawBuffer(IntPtr text, out uint length);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);
    [DllImport("combase.dll")] private static extern int RoActivateInstance(IntPtr classId, out IntPtr instance);
}
