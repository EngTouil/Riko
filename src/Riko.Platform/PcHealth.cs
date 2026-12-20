using static Riko.Platform.NativeMethods;

namespace Riko.Platform;

/// <summary>CPU load and battery. Both are public counters any program can read; no permissions.</summary>
public sealed class PcHealth
{
    private long _lastIdle, _lastTotal;
    private bool _hasLast;

    /// <summary>CPU load since the last call, 0 (idle) to 1 (fully busy). Null on the first call.</summary>
    public double? CpuLoad()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return null;
        long total = kernel + user;   // kernel time already includes idle time
        double? load = null;
        if (_hasLast)
        {
            long totalDelta = total - _lastTotal;
            long idleDelta = idle - _lastIdle;
            if (totalDelta > 0) load = 1.0 - (double)idleDelta / totalDelta;
        }
        _lastIdle = idle;
        _lastTotal = total;
        _hasLast = true;
        return load;
    }

    /// <summary>Whether the PC runs on battery, and the charge in percent (-1 if unknown or no battery).</summary>
    public static (bool OnBattery, int Percent) Battery()
    {
        if (!GetSystemPowerStatus(out var status)) return (false, -1);
        bool hasBattery = (status.BatteryFlag & 128) == 0 && status.BatteryFlag != 255;
        bool onBattery = hasBattery && status.ACLineStatus == 0;
        int percent = status.BatteryLifePercent == 255 ? -1 : status.BatteryLifePercent;
        return (onBattery, percent);
    }
}
