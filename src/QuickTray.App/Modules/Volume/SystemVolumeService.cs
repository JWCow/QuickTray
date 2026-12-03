using System.Runtime.InteropServices;

namespace QuickTray.App.Modules.Volume;

/// <summary>
/// Controls Windows master audio endpoint volume via CoreAudio COM interop.
/// </summary>
public sealed class SystemVolumeService
{
    public (int Percent, bool IsMuted) AdjustVolume(int deltaPercent)
    {
        var endpoint = GetAudioEndpointVolume();
        try
        {
            Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out float current));
            float next = Math.Clamp(current + (deltaPercent / 100f), 0f, 1f);
            Marshal.ThrowExceptionForHR(endpoint.SetMasterVolumeLevelScalar(next, Guid.Empty));
            Marshal.ThrowExceptionForHR(endpoint.GetMute(out bool isMuted));
            return ((int)Math.Round(next * 100), isMuted);
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    public (int Percent, bool IsMuted) ToggleMute()
    {
        var endpoint = GetAudioEndpointVolume();
        try
        {
            Marshal.ThrowExceptionForHR(endpoint.GetMute(out bool isMuted));
            Marshal.ThrowExceptionForHR(endpoint.SetMute(!isMuted, Guid.Empty));
            Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out float current));
            return ((int)Math.Round(current * 100), !isMuted);
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    private static IAudioEndpointVolume GetAudioEndpointVolume()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out var device));
            try
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out var obj));
                return (IAudioEndpointVolume)obj;
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private enum EDataFlow { eRender = 0, eCapture = 1, eAll = 2 }
    private enum ERole { eConsole = 0, eMultimedia = 1, eCommunications = 2 }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig]
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppDevice);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
