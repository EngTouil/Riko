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
/// The time you are really here, for the focus timer. It doesn't look at the clock of the PC, so changing that does nothing,
/// and it stands still while the PC sleeps. Call <see cref="Tick"/> every second while the timer runs.
/// </summary>
public sealed class WorkClock
{
    /// <summary>No tick for longer than this: the PC was asleep.</summary>
    public static readonly TimeSpan TooLong = TimeSpan.FromSeconds(30);

    private readonly Func<TimeSpan> _steady;
    private TimeSpan _last;
    private DateTime _at = new(2000, 1, 1);      // any day will do: only the differences count

    /// <param name="steady">Time since any moment, that only goes forward.</param>
    public WorkClock(Func<TimeSpan> steady)
    {
        _steady = steady;
        _last = steady();
    }

    public WorkClock() : this(() => System.Diagnostics.Stopwatch.GetElapsedTime(0)) { }

    public DateTime Now => _steady() - _last is var gap && gap <= TooLong ? _at + gap : _at;

    /// <summary>The timer starts: what was before doesn't count.</summary>
    public void Restart() => _last = _steady();

    /// <summary>Returns how long the PC slept since the last tick. Zero: it didn't.</summary>
    public TimeSpan Tick()
    {
        TimeSpan now = _steady(), gap = now - _last;
        _last = now;
        if (gap > TooLong) return gap;
        _at += gap;
        return TimeSpan.Zero;
    }
}

/// <summary>
/// One focus round: focus for the preset's minutes, then a break, then off. Can be paused.
/// Time is passed in, so it can be tested without waiting.
/// </summary>
public sealed class FocusSession
{
    private DateTime _phaseEndsAt;
    private TimeSpan _pausedRemaining;

    /// <summary>The clock for every "now" below.</summary>
    public WorkClock Time { get; } = new();

    public FocusPhase Phase { get; private set; } = FocusPhase.Off;
    public FocusPreset? Preset { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsFocusing => Phase == FocusPhase.Focus;
    /// <summary>Full length of the current phase (for the countdown ring).</summary>
    public TimeSpan PhaseLength { get; private set; }

    /// <param name="already">What you did of it before (Riko was closed in the middle).</param>
    public void Start(FocusPreset preset, DateTime now, TimeSpan already = default)
    {
        Preset = preset;
        BeginPhase(FocusPhase.Focus, TimeSpan.FromMinutes(preset.FocusMinutes), now);
        _phaseEndsAt -= already;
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

    /// <summary>The PC slept. A focus waits on pause until you say so (true); a break is a break, also asleep.</summary>
    public bool Slept(TimeSpan time, DateTime now)
    {
        if (Phase == FocusPhase.Off || IsPaused || time <= TimeSpan.Zero) return false;
        if (Phase == FocusPhase.Break)
        {
            _phaseEndsAt -= time;
            return false;
        }
        Pause(now);
        return true;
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
