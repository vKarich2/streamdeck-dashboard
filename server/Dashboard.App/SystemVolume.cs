using System.Runtime.InteropServices;
using Dashboard.Core;

namespace Dashboard.App;

/// <summary>Volume of the default playback device, through Windows Core Audio.</summary>
internal static class SystemVolume
{
    private const int NotFound = unchecked((int)0x80070490); // HRESULT of ERROR_NOT_FOUND

    /// <summary>Returns null when the PC has no playback device.</summary>
    public static VolumeState? Read() => Use(volume =>
    {
        volume.GetMasterVolumeLevelScalar(out var level);
        volume.GetMute(out var muted);
        return new VolumeState((int)Math.Round(level * 100), muted);
    });

    /// <summary>Moving the slider up also turns the sound back on, as in Windows.</summary>
    public static void Set(int level)
    {
        var done = Use(volume =>
        {
            volume.SetMasterVolumeLevelScalar(level / 100f, 0);
            if (level > 0) volume.SetMute(false, 0);
            return "";
        });
        if (done is null) throw new InvalidOperationException("На компьютере нет устройства вывода звука");
    }

    // The device is looked up on every call, so switching to headphones needs no extra handling.
    private static T? Use<T>(Func<IAudioEndpointVolume, T> work) where T : class
    {
        object? enumerator = null, device = null, volume = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            var found = ((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(
                0 /* eRender */, 1 /* eMultimedia */, out var endpoint);
            if (found == NotFound) return null;
            Marshal.ThrowExceptionForHR(found);
            device = endpoint;
            endpoint!.Activate(typeof(IAudioEndpointVolume).GUID, 23 /* CLSCTX_ALL */, 0, out volume);
            return work((IAudioEndpointVolume)volume);
        }
        finally
        {
            foreach (var com in new[] { volume, device, enumerator })
                if (com is not null) Marshal.ReleaseComObject(com);
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    // Only the order of methods matters to COM. Unused ones hold their place.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints();
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(in Guid id, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify();
        void UnregisterControlChangeNotify();
        void GetChannelCount();
        void SetMasterVolumeLevel();
        void SetMasterVolumeLevelScalar(float level, nint context);
        void GetMasterVolumeLevel();
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel();
        void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();
        void GetChannelVolumeLevelScalar();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, nint context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
