using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Controls;

public enum RadioKind { Other, WiFi, MobileBroadband, Bluetooth, FM }

/// <summary>
/// Switches Wi-Fi and Bluetooth (Windows.Devices.Radios). Called through its binary interface: the .NET projection
/// would add 25 MB to the program. Everything here waits, so not on the UI thread.
/// </summary>
public static unsafe class Radios
{
    private const int StateOn = 1, StateOff = 2;
    private static readonly Guid StaticsId = new("5FB6A12E-67CB-46AE-AAE9-65919F86EFF4");
    private static readonly Guid AsyncInfoId = new("00000036-0000-0000-C000-000000000046");
    private static int _ready;

    /// <summary>The radios of this computer that can be switched, and whether they are on.</summary>
    public static IReadOnlyDictionary<RadioKind, bool> Read()
    {
        var result = new Dictionary<RadioKind, bool>();
        ForEach((radio, kind, state) =>
        {
            if (state is StateOn or StateOff) result[kind] = result.GetValueOrDefault(kind) || state == StateOn;
        });
        return result;
    }

    /// <summary>Returns false when Windows refused.</summary>
    public static bool Set(RadioKind wanted, bool on)
    {
        var ok = true;
        ForEach((radio, kind, state) =>
        {
            if (kind != wanted || state is not (StateOn or StateOff)) return;
            IntPtr operation;
            // IRadio.SetStateAsync
            if (((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int>)Slot(radio, 6))(radio, on ? StateOn : StateOff, &operation) < 0)
            {
                ok = false;
                return;
            }
            int access;
            ok &= Wait(operation)
                  && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(operation, 8))(operation, &access) >= 0
                  && access == 1; // Allowed
            Marshal.Release(operation);
        });
        return ok;
    }

    private static void ForEach(Action<IntPtr, RadioKind, int> action)
    {
        IntPtr factory = default, operation = default, list = default;
        try
        {
            if (Interlocked.Exchange(ref _ready, 1) == 0) _ = CoIncrementMTAUsage(out _);
            const string name = "Windows.Devices.Radios.Radio";
            if (WindowsCreateString(name, name.Length, out var id) < 0) return;
            var iid = StaticsId;
            var created = RoGetActivationFactory(id, ref iid, out factory);
            _ = WindowsDeleteString(id);
            if (created < 0) return;

            // IRadioStatics.GetRadiosAsync → IAsyncOperation.GetResults → IVectorView
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(factory, 6))(factory, &operation) < 0 || !Wait(operation)) return;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(operation, 8))(operation, &list) < 0 || list == default) return;
            uint count;
            if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(list, 7))(list, &count) < 0) return;
            for (uint i = 0; i < count; i++)
            {
                IntPtr radio;
                if (((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(list, 6))(list, i, &radio) < 0) continue;
                int state, kind;
                if (((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(radio, 9))(radio, &state) >= 0
                    && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(radio, 11))(radio, &kind) >= 0)
                    action(radio, (RadioKind)kind, state);
                Marshal.Release(radio);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Very old Windows: no radios to switch.
        }
        finally
        {
            if (list != default) Marshal.Release(list);
            if (operation != default) Marshal.Release(operation);
            if (factory != default) Marshal.Release(factory);
        }
    }

    /// <summary>Waits for a WinRT operation; false when it failed or took too long.</summary>
    private static bool Wait(IntPtr operation)
    {
        var iid = AsyncInfoId;
        if (Marshal.QueryInterface(operation, in iid, out var info) < 0) return false;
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
            Marshal.Release(info);
        }
    }

    private static void* Slot(IntPtr instance, int index) => (*(void***)instance)[index];

    [DllImport("combase.dll")] private static extern int CoIncrementMTAUsage(out IntPtr cookie);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string source, int length, out IntPtr text);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr text);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);
}
