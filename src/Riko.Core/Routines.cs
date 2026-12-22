namespace Riko.Core;

/// <summary>
/// Counts working time and says when a break reminder is due.
/// "Working" means the keyboard or mouse was used in the last minute.
/// Being away for 5 minutes counts as a break and resets the count.
/// </summary>
public sealed class BreakTracker
{
    /// <summary>Idle shorter than this still counts as working (reading, thinking).</summary>
    public static readonly TimeSpan StillWorking = TimeSpan.FromSeconds(60);
    /// <summary>Idle this long counts as a real break.</summary>
    public static readonly TimeSpan RealBreak = TimeSpan.FromMinutes(5);

    public TimeSpan Interval { get; set; }
    public TimeSpan WorkedSinceBreak { get; private set; }

    public BreakTracker(TimeSpan interval) => Interval = interval;

    /// <summary>
    /// Call regularly. <paramref name="elapsed"/> is the time since the last call,
    /// <paramref name="idle"/> how long the keyboard and mouse have been untouched.
    /// Returns true once each time a reminder is due.
    /// </summary>
    public bool Update(TimeSpan elapsed, TimeSpan idle)
    {
        if (idle >= RealBreak)
        {
            WorkedSinceBreak = TimeSpan.Zero;
            return false;
        }
        if (idle < StillWorking) WorkedSinceBreak += elapsed;
        if (WorkedSinceBreak < Interval) return false;

        WorkedSinceBreak = TimeSpan.Zero;
        return true;
    }

    /// <summary>The user took a break some other way (for example Riko was asleep).</summary>
    public void Reset() => WorkedSinceBreak = TimeSpan.Zero;
}

public static class NightClock
{
    public const int DefaultStartHour = 21;
    public const int DefaultEndHour = 6;

    /// <summary>True between <paramref name="startHour"/>:00 and <paramref name="endHour"/>:00 (it can wrap past midnight).</summary>
    public static bool IsNight(TimeOnly time, int startHour = DefaultStartHour, int endHour = DefaultEndHour) =>
        startHour == endHour ? false :      // no night at all
        startHour > endHour
            ? time.Hour >= startHour || time.Hour < endHour
            : time.Hour >= startHour && time.Hour < endHour;
}
