namespace Riko.Core;

public enum MischiefKind { CursorThief, Peekaboo, Stare, Tap }

/// <summary>
/// When Riko gets up to mischief. The cursor thief strikes a few times a day (more when bored);
/// peekaboo, staring and tapping each happen a few times an hour (staring more when bored).
/// </summary>
public sealed class MischiefPlanner
{
    /// <summary>The mouse (and keyboard) must have been still this long before the cursor can be stolen.</summary>
    public static readonly TimeSpan StillBeforeTheft = TimeSpan.FromSeconds(15);
    public const int TheftsPerDay = 6, TheftsPerDayBored = 10;

    private readonly Random _rng;
    private readonly Dictionary<MischiefKind, DateTime> _next = new();
    private readonly Dictionary<MischiefKind, DateTime> _since = new();   // when each wait started
    private DateTime _day;
    private int _theftsToday;

    public MischiefPlanner(Random rng, DateTime now)
    {
        _rng = rng;
        _day = now.Date;
        foreach (MischiefKind kind in Enum.GetValues<MischiefKind>())
        {
            _since[kind] = now;
            _next[kind] = now + Gap(kind);
        }
    }

    /// <summary>The time between two of the same trick.</summary>
    private TimeSpan Gap(MischiefKind kind) => kind switch
    {
        MischiefKind.CursorThief => TimeSpan.FromMinutes(_rng.Next(60, 151)),
        _ => TimeSpan.FromMinutes(_rng.Next(12, 26)),          // a few times an hour each
    };

    /// <summary>
    /// Is it time for this trick? <paramref name="idle"/>: how long the mouse and keyboard
    /// have been untouched (only matters for the cursor thief).
    /// </summary>
    public bool IsDue(MischiefKind kind, DateTime now, bool bored, TimeSpan idle)
    {
        NewDay(now);
        if (kind == MischiefKind.CursorThief)
        {
            if (idle < StillBeforeTheft) return false;
            if (_theftsToday >= (bored ? TheftsPerDayBored : TheftsPerDay)) return false;
        }
        DateTime due = _next[kind];
        // Boredom makes the cursor thief and staring come three times sooner.
        if (bored && kind is MischiefKind.CursorThief or MischiefKind.Stare)
            due = _since[kind] + (due - _since[kind]) / 3;
        return now >= due;
    }

    /// <summary>The trick happened (or was tried): plan the next one.</summary>
    public void Done(MischiefKind kind, DateTime now)
    {
        NewDay(now);
        if (kind == MischiefKind.CursorThief) _theftsToday++;
        _since[kind] = now;
        _next[kind] = now + Gap(kind);
    }

    /// <summary>Try again a bit later (for example Riko was busy).</summary>
    public void Postpone(MischiefKind kind, DateTime now)
    {
        _since[kind] = now;
        _next[kind] = now + TimeSpan.FromMinutes(2);
    }

    private void NewDay(DateTime now)
    {
        if (now.Date == _day) return;
        _day = now.Date;
        _theftsToday = 0;
    }

    /// <summary>How long Riko carries the cursor around: 5 to 7 seconds.</summary>
    public TimeSpan HoldTime() => TimeSpan.FromSeconds(5 + _rng.NextDouble() * 2);
}

/// <summary>
/// The path of the cursor while Riko carries it: a gentle eased glide, lifted in the middle,
/// with a little up-and-down wobble from the wing beats (<paramref name="Wobble"/> pixels).
/// </summary>
public readonly record struct CursorCarry(PixelPoint From, PixelPoint To, double Seconds, double Wobble = 0)
{
    public PixelPoint At(double t)
    {
        double u = Math.Clamp(t / Seconds, 0, 1);
        double e = u * u * (3 - 2 * u);
        // a small hop in the middle, like being lifted
        double lift = Math.Sin(Math.PI * u) * Math.Min(30, Math.Abs(To.X - From.X) * 0.3);
        // wing beats: about 3 bobs a second, fading out at both ends so start and end are exact
        double bob = Wobble * Math.Sin(2 * Math.PI * 3 * t) * Math.Sin(Math.PI * u);
        return new PixelPoint((int)Math.Round(From.X + (To.X - From.X) * e),
                              (int)Math.Round(From.Y + (To.Y - From.Y) * e - lift + bob));
    }

    public bool IsFinished(double t) => t >= Seconds;
}

/// <summary>Notices when you move the mouse while Riko holds the cursor.</summary>
public static class TugOfWar
{
    /// <summary>The cursor is not where Riko last put it: you're pulling.</summary>
    public static bool IsPulling(PixelPoint placed, PixelPoint actual, int tolerance = 4) =>
        Math.Abs(placed.X - actual.X) > tolerance || Math.Abs(placed.Y - actual.Y) > tolerance;
}

/// <summary>
/// The cursor thief's rule: every time you step away (no mouse or keyboard for a random
/// 10 to 15 seconds, different each time), Riko steals the cursor once. If you're still away after that, only once in a while
/// (every 4 to 8 minutes). Moving the cursor itself doesn't count as you coming back:
/// only input after the last theft does.
/// </summary>
public sealed class AwayThief
{
    public const double MinStillSeconds = 10, MaxStillSeconds = 15;
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(1.5);

    private readonly Random _rng;
    private DateTime? _lastTheftEnd;
    private DateTime _next;

    public AwayThief(Random rng)
    {
        _rng = rng;
        Rethink();
    }

    /// <summary>How long you must be away this time before Riko goes for the cursor.</summary>
    public TimeSpan StillFor { get; private set; }

    /// <summary>Picks a new random wait (after a theft, or when Riko changed its mind).</summary>
    public void Rethink() =>
        StillFor = TimeSpan.FromSeconds(MinStillSeconds + _rng.NextDouble() * (MaxStillSeconds - MinStillSeconds));

    /// <summary>Time for a theft? <paramref name="idle"/>: how long the mouse and keyboard have been untouched.</summary>
    public bool ShouldSteal(DateTime now, TimeSpan idle)
    {
        DateTime lastInput = now - idle;
        bool cameBack = _lastTheftEnd is not { } end || lastInput > end + Grace;
        if (cameBack) return idle >= StillFor;     // a new time away: steal once after 10–15 s
        return now >= _next;                        // still away: once in a while
    }

    /// <summary>A theft just finished.</summary>
    public void Stole(DateTime end)
    {
        _lastTheftEnd = end;
        _next = end + TimeSpan.FromMinutes(4 + _rng.NextDouble() * 4);
        Rethink();
    }
}
