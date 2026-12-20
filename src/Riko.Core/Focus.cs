namespace Riko.Core;

public sealed record FocusPreset(string Name, int FocusMinutes, int BreakMinutes)
{
    public static readonly FocusPreset Short = new("Short", 25, 5);
    public static readonly FocusPreset Long = new("Long", 50, 10);
    public static readonly FocusPreset Deep = new("Deep", 90, 15);
    public static readonly FocusPreset[] All = { Short, Long, Deep };

    public string Label => $"{Name}: {FocusMinutes} min focus, {BreakMinutes} min break";
}

public enum FocusPhase { Off, Focus, Break }

public enum FocusEvent { None, FocusEnded, BreakEnded }

/// <summary>
/// One focus round: focus for the preset's minutes, then a break, then off.
/// Time is passed in, so it can be tested without waiting.
/// </summary>
public sealed class FocusSession
{
    private DateTime _phaseEndsAt;

    public FocusPhase Phase { get; private set; } = FocusPhase.Off;
    public FocusPreset? Preset { get; private set; }
    public bool IsFocusing => Phase == FocusPhase.Focus;

    public void Start(FocusPreset preset, DateTime now)
    {
        Preset = preset;
        Phase = FocusPhase.Focus;
        _phaseEndsAt = now.AddMinutes(preset.FocusMinutes);
    }

    public void Stop()
    {
        Phase = FocusPhase.Off;
        Preset = null;
    }

    public TimeSpan Remaining(DateTime now) =>
        Phase == FocusPhase.Off ? TimeSpan.Zero : (_phaseEndsAt > now ? _phaseEndsAt - now : TimeSpan.Zero);

    /// <summary>Call regularly (every second). Reports when the focus or the break ends.</summary>
    public FocusEvent Update(DateTime now)
    {
        if (Phase == FocusPhase.Off || now < _phaseEndsAt) return FocusEvent.None;

        if (Phase == FocusPhase.Focus)
        {
            Phase = FocusPhase.Break;
            _phaseEndsAt = now.AddMinutes(Preset!.BreakMinutes);
            return FocusEvent.FocusEnded;
        }

        Stop();
        return FocusEvent.BreakEnded;
    }

    /// <summary>Short status for the tray, like "Focus · 18 min left".</summary>
    public string Status(DateTime now)
    {
        if (Phase == FocusPhase.Off) return "No focus session";
        int minutes = (int)Math.Ceiling(Remaining(now).TotalMinutes);
        string what = Phase == FocusPhase.Focus ? "Focus" : "Break";
        return minutes <= 1 ? $"{what} · less than a minute left" : $"{what} · {minutes} min left";
    }
}
