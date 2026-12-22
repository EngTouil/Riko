namespace Riko.Core;

public sealed record FocusPreset(string Name, int FocusMinutes, int BreakMinutes)
{
    public static readonly FocusPreset Short = new("Short", 25, 5);
    public static readonly FocusPreset Long = new("Long", 50, 10);
    public static readonly FocusPreset Deep = new("Deep", 90, 15);
    public static readonly FocusPreset[] All = { Short, Long, Deep };
}

public enum FocusPhase { Off, Focus, Break }

public enum FocusEvent { None, FocusEnded, BreakEnded }

/// <summary>
/// One focus round: focus for the preset's minutes, then a break, then off. Can be paused.
/// Time is passed in, so it can be tested without waiting.
/// </summary>
public sealed class FocusSession
{
    private DateTime _phaseEndsAt;
    private TimeSpan _pausedRemaining;

    public FocusPhase Phase { get; private set; } = FocusPhase.Off;
    public FocusPreset? Preset { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsFocusing => Phase == FocusPhase.Focus;
    /// <summary>Full length of the current phase (for the countdown ring).</summary>
    public TimeSpan PhaseLength { get; private set; }

    public void Start(FocusPreset preset, DateTime now)
    {
        Preset = preset;
        BeginPhase(FocusPhase.Focus, TimeSpan.FromMinutes(preset.FocusMinutes), now);
    }

    public void Stop()
    {
        Phase = FocusPhase.Off;
        Preset = null;
        IsPaused = false;
        PhaseLength = TimeSpan.Zero;
    }

    public void Pause(DateTime now)
    {
        if (Phase == FocusPhase.Off || IsPaused) return;
        _pausedRemaining = Remaining(now);
        IsPaused = true;
    }

    public void Resume(DateTime now)
    {
        if (!IsPaused) return;
        _phaseEndsAt = now + _pausedRemaining;
        IsPaused = false;
    }

    public TimeSpan Remaining(DateTime now)
    {
        if (Phase == FocusPhase.Off) return TimeSpan.Zero;
        if (IsPaused) return _pausedRemaining;
        return _phaseEndsAt > now ? _phaseEndsAt - now : TimeSpan.Zero;
    }

    /// <summary>How long this phase has been running, without the pauses.</summary>
    public TimeSpan Worked(DateTime now) => Phase == FocusPhase.Off ? TimeSpan.Zero : PhaseLength - Remaining(now);

    /// <summary>Call regularly (every second). Reports when the focus or the break ends.</summary>
    public FocusEvent Update(DateTime now)
    {
        if (Phase == FocusPhase.Off || IsPaused || now < _phaseEndsAt) return FocusEvent.None;

        if (Phase == FocusPhase.Focus)
        {
            BeginPhase(FocusPhase.Break, TimeSpan.FromMinutes(Preset!.BreakMinutes), now);
            return FocusEvent.FocusEnded;
        }

        Stop();
        return FocusEvent.BreakEnded;
    }

    /// <summary>Short status, like "Focus · 18 min left".</summary>
    public string Status(DateTime now)
    {
        if (Phase == FocusPhase.Off) return "No focus session";
        int minutes = (int)Math.Ceiling(Remaining(now).TotalMinutes);
        string what = Phase == FocusPhase.Focus ? "Focus" : "Break";
        string left = minutes <= 1 ? "less than a minute left" : $"{minutes} min left";
        return IsPaused ? $"{what} · paused ({left})" : $"{what} · {left}";
    }

    private void BeginPhase(FocusPhase phase, TimeSpan length, DateTime now)
    {
        Phase = phase;
        PhaseLength = length;
        IsPaused = false;
        _phaseEndsAt = now + length;
    }
}
