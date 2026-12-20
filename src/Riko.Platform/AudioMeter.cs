using System.Runtime.InteropServices;

namespace Riko.Platform;

/// <summary>
/// Reads how loud the speakers are right now (0 to 1), the same number the Windows volume mixer
/// shows as a moving bar. It is the output level only: no audio is recorded or analysed,
/// no microphone is used, and Windows asks for no permission.
/// </summary>
public sealed class AudioMeter : IDisposable
{
    private const int ERender = 0;        // speakers / headphones (not microphones)
    private const int EMultimedia = 1;    // the default device for music and video
    private const int ClsctxAll = 23;
    private static readonly TimeSpan Reconnect = TimeSpan.FromSeconds(30);   // follow a change of default device

    private IAudioMeterInformation? _meter;
    private DateTime _connectedAt;
    private DateTime _retryAt;

    /// <summary>Current peak level, 0 (silent) to 1. Returns 0 if there is no sound device.</summary>
    public float Peak()
    {
        DateTime now = DateTime.UtcNow;
        if (_meter is not null && now - _connectedAt > Reconnect) Release();
        if (_meter is null)
        {
            if (now < _retryAt) return 0;
            Connect();
            if (_meter is null)
            {
                _retryAt = now.AddSeconds(10);
                return 0;
            }
        }

        try
        {
            return _meter.GetPeakValue(out float peak) == 0 ? peak : 0;
        }
        catch (COMException)
        {
            Release();   // the device went away (headphones unplugged); reconnect next time
            return 0;
        }
    }

    private void Connect()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            try
            {
                if (enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out IMMDevice device) != 0) return;
                try
                {
                    Guid iid = typeof(IAudioMeterInformation).GUID;
                    if (device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out object meter) != 0) return;
                    _meter = (IAudioMeterInformation)meter;
                    _connectedAt = DateTime.UtcNow;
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
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            _meter = null;
        }
    }

    private void Release()
    {
        if (_meter is not null)
        {
            try { Marshal.ReleaseComObject(_meter); } catch (ArgumentException) { }
            _meter = null;
        }
    }

    public void Dispose() => Release();
}

// Windows Core Audio interfaces, declared only up to the methods Riko calls (order matters).

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class MMDeviceEnumerator
{
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig]
    int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
                 [MarshalAs(UnmanagedType.IUnknown)] out object instance);
}

[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioMeterInformation
{
    [PreserveSig] int GetPeakValue(out float peak);
}
