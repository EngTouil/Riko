namespace Riko.Core;

/// <summary>
/// Decides whether music (or any sound) is playing, from the speaker's volume level only.
/// Starts after about 1.5 s of sound and stops after about 2.5 s of silence, so short beeps
/// don't trigger a dance and short pauses in a song don't stop it.
/// </summary>
public sealed class MusicDetector
{
    /// <summary>Peak level (0 to 1) above which the speakers count as playing something.</summary>
    public const float SoundThreshold = 0.02f;
    private const double TimeConstantSeconds = 1.5;
    private const double StartAbove = 0.6;
    private const double StopBelow = 0.2;

    private double _level;   // 0..1: how much of the recent past had sound

    public bool IsPlaying { get; private set; }

    public void Update(float peak, TimeSpan elapsed)
    {
        double weight = 1 - Math.Exp(-elapsed.TotalSeconds / TimeConstantSeconds);
        double sound = peak > SoundThreshold ? 1 : 0;
        _level += (sound - _level) * weight;

        if (!IsPlaying && _level > StartAbove) IsPlaying = true;
        else if (IsPlaying && _level < StopBelow) IsPlaying = false;
    }

    public void Reset()
    {
        _level = 0;
        IsPlaying = false;
    }
}

/// <summary>
/// Smooths CPU load samples and says when the PC is busy. Busy after roughly 10 s above 80 %,
/// calm again below 60 %, so a short spike (opening an app) doesn't make Riko tired.
/// </summary>
public sealed class LoadTracker
{
    public double BusyAbove { get; init; } = 0.8;
    public double CalmBelow { get; init; } = 0.6;
    /// <summary>How much each new sample counts (0 to 1).</summary>
    public double Smoothing { get; init; } = 0.3;

    private bool _hasSample;

    public double Average { get; private set; }
    public bool IsBusy { get; private set; }

    /// <param name="load">CPU load from 0 (idle) to 1 (fully busy).</param>
    public void Update(double load)
    {
        load = Math.Clamp(load, 0, 1);
        Average = _hasSample ? Average + (load - Average) * Smoothing : load * Smoothing;
        _hasSample = true;

        if (!IsBusy && Average > BusyAbove) IsBusy = true;
        else if (IsBusy && Average < CalmBelow) IsBusy = false;
    }

    public void Reset()
    {
        _hasSample = false;
        Average = 0;
        IsBusy = false;
    }
}

public static class BatteryRule
{
    public const int LowPercent = 20;

    /// <summary>Low = running on battery (not plugged in) with 20 % or less. Unknown levels are never low.</summary>
    public static bool IsLow(bool onBattery, int percent) =>
        onBattery && percent >= 0 && percent <= LowPercent;
}
