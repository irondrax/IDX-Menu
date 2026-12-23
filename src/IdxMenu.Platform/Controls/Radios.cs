using IdxMenu.Platform.Interop;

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
            if (((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int>)WinRt.Slot(radio, 6))(radio, on ? StateOn : StateOff, &operation) < 0)
            {
                ok = false;
                return;
            }
            int access;
            ok &= WinRt.Wait(operation)
                  && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)WinRt.Slot(operation, 8))(operation, &access) >= 0
                  && access == 1; // Allowed
            WinRt.Release(operation);
        });
        return ok;
    }

    private static void ForEach(Action<IntPtr, RadioKind, int> action)
    {
        IntPtr factory = default, operation = default, list = default;
        try
        {
            // IRadioStatics.GetRadiosAsync → IAsyncOperation.GetResults → IVectorView
            factory = WinRt.Factory("Windows.Devices.Radios.Radio", StaticsId);
            operation = WinRt.Get(factory, 6);
            if (operation == default || !WinRt.Wait(operation)) return;
            list = WinRt.Get(operation, 8);
            foreach (var radio in WinRt.Items(list))
            {
                int state, kind;
                if (((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)WinRt.Slot(radio, 9))(radio, &state) >= 0
                    && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)WinRt.Slot(radio, 11))(radio, &kind) >= 0)
                    action(radio, (RadioKind)kind, state);
                WinRt.Release(radio);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Very old Windows: no radios to switch.
        }
        finally
        {
            WinRt.Release(list, operation, factory);
        }
    }
}
