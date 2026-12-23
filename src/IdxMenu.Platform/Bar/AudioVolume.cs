using System.Runtime.InteropServices;

namespace IdxMenu.Platform.Bar;

/// <summary>Volume of the default playback device; Windows reports every change.</summary>
/// <remarks>Use from one thread. <see cref="Changed"/> comes on a thread of Windows.</remarks>
public sealed class AudioVolume : IDisposable
{
    private readonly Callback _callback;
    private IAudioEndpointVolume? _volume;
    private string? _device;

    public AudioVolume() => _callback = new Callback(this);

    public event EventHandler? Changed;

    /// <summary>Volume in percent (null without a playback device). Follows a change of the default device.</summary>
    public (int? Percent, bool Muted) Read()
    {
        try
        {
            Attach();
            if (_volume is null) return (null, false);
            Marshal.ThrowExceptionForHR(_volume.GetMasterVolumeLevelScalar(out var level));
            Marshal.ThrowExceptionForHR(_volume.GetMute(out var muted));
            return ((int)Math.Round(level * 100), muted);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            Detach(); // the device was unplugged or the audio service restarted: try again next time
            return (null, false);
        }
    }

    private void Attach()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? device = null;
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out device) < 0 || device is null)
            {
                Detach();
                return;
            }
            Marshal.ThrowExceptionForHR(device.GetId(out var id));
            if (id == _device && _volume is not null) return;
            Detach();
            var iid = typeof(IAudioEndpointVolume).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var volume));
            _volume = (IAudioEndpointVolume)volume;
            _device = id;
            Marshal.ThrowExceptionForHR(_volume.RegisterControlChangeNotify(_callback));
        }
        finally
        {
            if (device is not null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private void Detach()
    {
        _device = null;
        if (_volume is null) return;
        _ = _volume.UnregisterControlChangeNotify(_callback); // fails for a device that is gone
        Marshal.ReleaseComObject(_volume);
        _volume = null;
    }

    public void Dispose() => Detach();

    private sealed class Callback(AudioVolume owner) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr data)
        {
            owner.Changed?.Invoke(owner, EventArgs.Empty);
            return 0;
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint states, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr data);
    }

    // The order of the methods is the layout of the interface; the ones not used here only hold their place.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, IntPtr context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, IntPtr context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
